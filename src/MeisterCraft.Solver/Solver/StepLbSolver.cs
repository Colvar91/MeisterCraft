// C# port of the StepLbSolver of raphael-rs (https://github.com/KonaeAkira/raphael-rs), Copyright KonaeAkira,
// licensed under the Apache License 2.0. See NOTICE.

using MeisterCraft.Solver.Simulation;

namespace MeisterCraft.Solver.Solver;

/// <summary>
/// Lower bound on the number of steps needed to reach max Quality (and Progress) from a state.
/// CP is ignored entirely; some effects are relaxed to keep the state space small.
/// <para>
/// The main instance solves in parallel (layer by layer); <see cref="Shard"/>s solve missing states sequentially
/// into a local table that is merged back with <see cref="Merge"/>.
/// </para>
/// </summary>
public sealed class StepLbSolver
{
    private readonly SimSettings _settings;
    private readonly SimSettings _originalSettings;
    private readonly ushort[] _iqQualityLut;
    private readonly ushort _largestProgressIncrease;
    private readonly Dictionary<ulong, FrontRef> _solved = new();
    private readonly ParetoStore _store = new();
    private readonly CancellationToken _cancel;
    private readonly int _maxThreads;
    private long _statesOnShards;

    /// <summary>Packed key: effects in bits 0..47, durability (clamped) in 48..55, steps budget in 56..63.</summary>
    private readonly record struct ReducedState(byte StepsBudget, ushort Durability, ulong Effects)
    {
        public ulong Key => Effects | ((ulong)Durability << 48) | ((ulong)StepsBudget << 56);
    }

    public StepLbSolver(SimSettings settings, CancellationToken cancel = default, int maxThreads = 0)
    {
        _originalSettings = settings;
        _cancel = cancel;
        _maxThreads = maxThreads > 0 ? maxThreads : Environment.ProcessorCount;
        _iqQualityLut = SolverUtils.ComputeIqQualityLut(settings);
        var mask = settings.AllowedActions;
        // Observe is only useful to make Advanced Touch cheaper, CP doesn't exist here.
        mask = mask.Remove(CraftAction.Observe);
        // Tricks of the Trade only restores CP.
        mask = mask.Remove(CraftAction.TricksOfTheTrade);
        if (settings.IsActionAllowed(CraftAction.WasteNot2)) mask = mask.Remove(CraftAction.WasteNot);
        if (settings.IsActionAllowed(CraftAction.CarefulSynthesis)) mask = mask.Remove(CraftAction.BasicSynthesis);
        if (settings.IsActionAllowed(CraftAction.AdvancedTouch)) mask = mask.Remove(CraftAction.StandardTouch);
        if (settings.IsActionAllowed(CraftAction.ImmaculateMend)) mask = mask.Remove(CraftAction.MasterMend);
        _settings = settings with { AllowedActions = mask };
        _largestProgressIncrease = SolverUtils.MaximumMuscleMemoryUtilization(_settings);
    }

    public int StatesSolved => _solved.Count;
    public long StatesOnShards => _statesOnShards;

    private static ReducedState Reduce(in SimulationState state, byte stepsBudget)
    {
        var e = state.Effects;
        // Trained Perfection / Quick Innovation become usable any number of times (fewer distinct states).
        e.TrainedPerfectionAvailable = true;
        e.QuickInnovationAvailable = true;
        // Great Strides and Waste Not last forever.
        if (e.GreatStrides != 0) e.GreatStrides = 3;
        if (e.WasteNot != 0) e.WasteNot = 8;
        // Innovation and Veneration both active: use the same value for both.
        if (e.Innovation != 0 && e.Veneration != 0)
        {
            var v = Math.Max(e.Innovation, e.Veneration);
            e.Innovation = v;
            e.Veneration = v;
        }
        // Remaining Stellar Steady Hand lasts until the end: no need to use it again.
        if (e.StellarSteadyHand >= stepsBudget)
            e.StellarSteadyHandCharges = 0;
        // Clamp effects to the steps budget.
        if (e.Manipulation > stepsBudget - 1) e.Manipulation = stepsBudget - 1;
        if (e.Veneration > stepsBudget) e.Veneration = stepsBudget;
        if (e.Innovation > stepsBudget) e.Innovation = stepsBudget;
        if (e.StellarSteadyHand > stepsBudget) e.StellarSteadyHand = stepsBudget;

        // Don't keep more durability than can be used within the budget.
        var maxUsable = stepsBudget * 20;
        maxUsable -= e.Manipulation * 5;
        maxUsable -= Math.Min(e.WasteNot, (int)stepsBudget) * 10;
        // (capped at 255 for the packed key; more durability than that is never usable within one craft)
        var durability = (ushort)Math.Clamp(Math.Min(maxUsable, (int)state.Durability), 0, 255);
        return new ReducedState(stepsBudget, durability, e.Bits);
    }

    private static SimulationState ToState(in ReducedState r) => new()
    {
        Durability = r.Durability,
        Cp = 1000,
        Progress = 0,
        Quality = 0,
        Effects = new Effects(r.Effects),
    };

    /// <summary>Solves the states needed for the initial state (in parallel).</summary>
    public void Precompute()
    {
        StepLowerBound(SimulationState.Initial(_originalSettings), 0);
    }

    /// <summary>Main-instance query; missing states are solved in parallel. Not thread-safe.</summary>
    public byte StepLowerBound(SimulationState state, byte hint) =>
        StepLowerBoundCore(state, hint, (reduced) =>
            _solved.TryGetValue(reduced.Key, out var r) ? r : SolveParallel(reduced));

    private byte StepLowerBoundCore(SimulationState state, byte hint, Func<ReducedState, FrontRef> getFront)
    {
        _cancel.ThrowIfCancellationRequested();
        int budget = Math.Max((int)hint, 1);
        var requiredProgress = _originalSettings.MaxProgress - state.Progress;
        if (state.Effects.MuscleMemory != 0)
        {
            requiredProgress = Math.Max(0, requiredProgress - _largestProgressIncrease);
            state.Effects.MuscleMemory = 0;
        }
        while (true)
        {
            var front = _store.Get(getFront(Reduce(state, (byte)budget)));
            var idx = ParetoFrontBuilder.FindFirst(front, requiredProgress);
            if (idx >= 0 && state.Quality + front[idx].Quality >= _originalSettings.MaxQuality)
                return (byte)budget;
            budget++;
            if (budget > 254)
                return 255;
        }
    }

    private IEnumerable<(byte Combo, ReducedState Child)> Children(ReducedState parent)
    {
        var full = ToState(parent);
        foreach (var combo in ActionCombo.FullSearch)
        {
            var steps = ActionCombo.Steps(combo);
            if (parent.StepsBudget <= steps)
                continue;
            if (!ActionCombo.TryUse(_settings, full, combo, out var child) || child.IsFinal(_settings))
                continue;
            yield return (combo, Reduce(child, (byte)(parent.StepsBudget - steps)));
        }
    }

    private static readonly ParetoValue[] ZeroFront = [new ParetoValue(0, 0)];

    private ReadOnlySpan<ParetoValue> Construct(in ReducedState state, ParetoFrontBuilder builder, Func<ulong, FrontRef> lookup)
    {
        var cutoff = new ParetoValue(
            _originalSettings.MaxProgress,
            (ushort)Math.Max(0, _originalSettings.MaxQuality - _iqQualityLut[new Effects(state.Effects).InnerQuiet]));
        builder.InitializeWithCutoff(cutoff);
        var full = ToState(state);
        foreach (var combo in ActionCombo.FullSearch)
        {
            var steps = ActionCombo.Steps(combo);
            if (state.StepsBudget < steps)
                continue;
            if (!ActionCombo.TryUse(_settings, full, combo, out var child))
                continue;
            var value = new ParetoValue(child.Progress, child.Quality);
            var newBudget = state.StepsBudget - steps;
            if (newBudget >= 1 && !child.IsFinal(_settings))
            {
                var childFront = lookup(Reduce(child, (byte)newBudget).Key);
                if (!childFront.IsValid)
                    throw new InvalidOperationException("StepLbSolver: required child state missing.");
                builder.PushShifted(_store.Get(childFront), value);
            }
            else if (value.Progress != 0)
            {
                builder.Push(value);
            }
        }
        return builder.Count == 0 ? ZeroFront : builder.Result;
    }

    // ------------------------------------------------------------------ parallel (main instance)

    private FrontRef SolveParallel(ReducedState seed)
    {
        // Discover all unsolved states, layer by layer (children always have a smaller budget).
        var maxBudget = seed.StepsBudget;
        var pending = new List<ReducedState>[maxBudget + 1];
        for (var i = 0; i <= maxBudget; i++)
            pending[i] = new List<ReducedState>();
        var discovered = new HashSet<ulong> { seed.Key };
        pending[maxBudget].Add(seed);
        var layers = new List<ReducedState[]>();
        var options = new ParallelOptions { MaxDegreeOfParallelism = _maxThreads, CancellationToken = _cancel };
        for (var budget = (int)maxBudget; budget >= 1; budget--)
        {
            var layer = pending[budget].ToArray();
            pending[budget].Clear();
            if (layer.Length == 0)
                continue;
            // deterministic order independent of thread scheduling
            Array.Sort(layer, (a, b) => a.Key.CompareTo(b.Key));
            var children = new List<ReducedState>[layer.Length];
            if (layer.Length < 256 || _maxThreads == 1)
            {
                for (var i = 0; i < layer.Length; i++)
                    children[i] = CollectNewChildren(layer[i]);
            }
            else
            {
                Parallel.For(0, layer.Length, options, i => children[i] = CollectNewChildren(layer[i]));
            }
            foreach (var list in children)
                foreach (var child in list)
                    if (discovered.Add(child.Key))
                        pending[child.StepsBudget].Add(child);
            layers.Add(layer);
        }

        // Construct the solutions bottom-up; every layer only depends on the layers below it.
        for (var li = layers.Count - 1; li >= 0; li--)
        {
            _cancel.ThrowIfCancellationRequested();
            var layer = layers[li];
            var results = new FrontRef[layer.Length];
            if (layer.Length < 128 || _maxThreads == 1)
            {
                var builder = new ParetoFrontBuilder();
                var writer = _store.Rent();
                try
                {
                    for (var i = 0; i < layer.Length; i++)
                        results[i] = writer.Add(Construct(layer[i], builder, LookupSolved));
                }
                finally
                {
                    _store.Return(writer);
                }
            }
            else
            {
                var chunk = Math.Max(16, layer.Length / (_maxThreads * 4));
                var chunks = (layer.Length + chunk - 1) / chunk;
                Parallel.For(0, chunks, options,
                    () => (Builder: new ParetoFrontBuilder(), Writer: _store.Rent()),
                    (c, _, w) =>
                    {
                        var end = Math.Min(layer.Length, (c + 1) * chunk);
                        for (var i = c * chunk; i < end; i++)
                            results[i] = w.Writer.Add(Construct(layer[i], w.Builder, LookupSolved));
                        return w;
                    },
                    w => _store.Return(w.Writer));
            }
            for (var i = 0; i < layer.Length; i++)
                _solved[layer[i].Key] = results[i];
        }
        return _solved[seed.Key];
    }

    private FrontRef LookupSolved(ulong key) => _solved.TryGetValue(key, out var r) ? r : default;

    private List<ReducedState> CollectNewChildren(ReducedState parent)
    {
        var list = new List<ReducedState>();
        foreach (var (_, child) in Children(parent))
            if (!_solved.ContainsKey(child.Key))
                list.Add(child);
        return list;
    }

    // ------------------------------------------------------------------ shards

    public Shard CreateShard() => new(this);

    /// <summary>Moves the states solved by a shard into the shared table. Not thread-safe: call between parallel phases.</summary>
    public void Merge(Shard shard)
    {
        foreach (var (key, front) in shard.LocalStates)
            if (_solved.TryAdd(key, front))
                _statesOnShards++;
        shard.LocalStates.Clear();
    }

    public sealed class Shard : IDisposable
    {
        private readonly StepLbSolver _solver;
        private readonly Dictionary<ulong, FrontRef> _local = new();
        private readonly ParetoFrontBuilder _builder = new();
        private ParetoStore.Writer? _writer;
        private readonly Func<ulong, FrontRef> _lookup;

        internal Shard(StepLbSolver solver)
        {
            _solver = solver;
            _writer = solver._store.Rent();
            _lookup = Lookup;
        }

        internal Dictionary<ulong, FrontRef> LocalStates => _local;

        /// <summary>Returns the shard's write buffer. Merge it first, otherwise its states are lost.</summary>
        public void Dispose()
        {
            if (_writer != null)
                _solver._store.Return(_writer);
            _writer = null;
            _local.Clear();
        }

        private FrontRef Lookup(ulong key)
        {
            if (_solver._solved.TryGetValue(key, out var r))
                return r;
            return _local.TryGetValue(key, out r) ? r : default;
        }

        public byte StepLowerBound(SimulationState state, byte hint) =>
            _solver.StepLowerBoundCore(state, hint, reduced =>
            {
                var r = Lookup(reduced.Key);
                return r.IsValid ? r : SolveSequential(reduced);
            });

        private FrontRef SolveSequential(ReducedState seed)
        {
            var s = _solver;
            var unsolved = new List<ReducedState> { seed };
            var seen = new HashSet<ulong> { seed.Key };
            for (var idx = 0; idx < unsolved.Count; idx++)
            {
                if ((idx & 255) == 0)
                    s._cancel.ThrowIfCancellationRequested();
                foreach (var (_, child) in s.Children(unsolved[idx]))
                {
                    var key = child.Key;
                    if (!Lookup(key).IsValid && seen.Add(key))
                        unsolved.Add(child);
                }
            }
            unsolved.Sort((a, b) => a.StepsBudget.CompareTo(b.StepsBudget));
            foreach (var state in unsolved)
                _local[state.Key] = _writer!.Add(s.Construct(state, _builder, _lookup));
            return _local[seed.Key];
        }
    }
}
