// C# port of the QualityUbSolver of raphael-rs (https://github.com/KonaeAkira/raphael-rs), Copyright KonaeAkira,
// licensed under the Apache License 2.0. See NOTICE.

using MeisterCraft.Solver.Simulation;

namespace MeisterCraft.Solver.Solver;

/// <summary>
/// Computes an upper bound of the reachable Quality from a state. Durability is relaxed by converting it to CP
/// (at the cheapest CP-per-durability rate), which makes the problem much smaller while staying optimistic.
/// <para>
/// <see cref="Precompute"/> solves every reachable effect combination ("template") for every CP value in parallel.
/// States that are not covered (e.g. mid-craft states after expert conditions) are solved lazily by a
/// <see cref="Shard"/>; a shard's results can be merged back with <see cref="Merge"/>.
/// </para>
/// </summary>
public sealed class QualityUbSolver
{
    private const ushort RelaxedMaxDurability = 100;

    private readonly SimSettings _settings;       // simulator settings used for the relaxed problem
    private readonly SimSettings _originalSettings;
    private readonly ushort[] _iqQualityLut;
    private readonly ushort _durabilityCost;
    private readonly ushort _largestProgressIncrease;
    private readonly int _minSolvedCp;
    private readonly int _precomputeMaxCp;
    private readonly ParetoStore _store = new();
    private readonly Dictionary<ulong, TemplateRecord> _templates = new();
    private readonly CancellationToken _cancel;
    private readonly int _maxThreads;
    private long _statesPrecomputed, _statesOnShards;

    private sealed class TemplateRecord
    {
        /// <summary>Indexed by (cp - minSolvedCp) / 2.</summary>
        public FrontRef[] Slots = [];
        /// <summary>Smallest CP at which max Progress and max Quality are reached (-1 = never).</summary>
        public int RequiredCpForMax = -1;
        /// <summary>Precompute only: the CP-independent outgoing transitions.</summary>
        public Transition[]? Transitions;

        public FrontRef Lookup(int cp, int minSolvedCp)
        {
            var required = RequiredCpForMax;
            if (required >= 0 && cp >= required)
                cp = required; // the front doesn't change anymore above this CP
            var index = (cp - minSolvedCp) / 2;
            var slots = Slots;
            return (uint)index < (uint)slots.Length ? slots[index] : default;
        }
    }

    /// <summary>
    /// An action combo's effect on a template. Everything except the CP is independent of the CP, so it is
    /// simulated once per template instead of once per (template, CP) state.
    /// </summary>
    private sealed class Transition
    {
        public byte Combo;
        /// <summary>CP spent including the durability cost (child CP = cp - CpReduction, rounded up to even).</summary>
        public int CpReduction;
        /// <summary>Tricks of the Trade: the CP gain is capped, simulate it for every CP.</summary>
        public bool CpDependent;
        public ParetoValue Value;
        public TemplateRecord? Child;
    }

    public QualityUbSolver(SimSettings settings, CancellationToken cancel = default, int maxThreads = 0)
    {
        _originalSettings = settings;
        _cancel = cancel;
        _maxThreads = maxThreads > 0 ? maxThreads : Environment.ProcessorCount;
        _durabilityCost = DurabilityCost(settings);
        _iqQualityLut = SolverUtils.ComputeIqQualityLut(settings);
        _largestProgressIncrease = SolverUtils.MaximumMuscleMemoryUtilization(settings);
        _minSolvedCp = 2 * _durabilityCost;
        _precomputeMaxCp = Reduce(SimulationState.Initial(settings)).Cp;
        // The relaxed CP limit (only relevant for Tricks of the Trade) must be at least as high as any reduced state
        // that can occur, also mid-craft (e.g. after a Primed Manipulation), to keep the bound optimistic.
        var largest = SimulationState.Initial(settings);
        largest.Effects.Manipulation = 10;
        largest.Effects.TrainedPerfectionAvailable = true;
        var largestCp = Reduce(largest).Cp;
        _settings = settings with { MaxCp = (ushort)Math.Max(_precomputeMaxCp, largestCp) };
    }

    public long StatesPrecomputed => _statesPrecomputed;
    public long StatesOnShards => _statesOnShards;
    public long TotalFrontValues => _store.TotalValues;

    /// <summary>CP cost to "magically" restore 5 durability.</summary>
    private static ushort DurabilityCost(SimSettings settings)
    {
        var cost = 100;
        if (settings.IsActionAllowed(CraftAction.MasterMend))
            cost = Math.Min(cost, 88 / Math.Max(1, Math.Min(6, settings.MaxDurability / 5 - 1)));
        if (settings.IsActionAllowed(CraftAction.Manipulation))
            cost = Math.Min(cost, 96 / 8);
        if (settings.IsActionAllowed(CraftAction.ImmaculateMend))
            cost = Math.Min(cost, 112 / Math.Max(1, settings.MaxDurability / 5 - 1));
        return (ushort)cost;
    }

    private readonly record struct ReducedState(ushort Cp, Effects Effects)
    {
        public ulong Key => ((ulong)Cp << 48) | Effects.Bits;
    }

    private ReducedState Reduce(SimulationState state)
    {
        // Turn all current durability (+5 extra) into CP. The +5 accounts for a final 10-durability action at 5 durability.
        var refunded = state.Durability / 5 + 1;
        // Assume Manipulation will be used to its full potential.
        refunded += state.Effects.Manipulation;
        state.Effects.Manipulation = 0;
        // Assume Trained Perfection will save a full 20 durability.
        if (state.Effects.TrainedPerfectionActive || state.Effects.TrainedPerfectionAvailable)
        {
            refunded += 4;
            state.Effects.TrainedPerfectionActive = false;
            state.Effects.TrainedPerfectionAvailable = false;
        }
        var cp = Math.Min(ushort.MaxValue - 2, state.Cp + refunded * _durabilityCost);
        state.Cp = (ushort)cp;
        state.Durability = RelaxedMaxDurability;
        return ReduceInner(state)!.Value;
    }

    private ReducedState? ReduceInner(in SimulationState state)
    {
        var used = (RelaxedMaxDurability - state.Durability) / 5 * _durabilityCost;
        if (state.Cp < used)
            return null;
        var cp = state.Cp - used;
        if ((cp & 1) != 0) cp++; // next multiple of 2
        var effects = state.Effects;
        if (effects.GreatStrides != 0)
            effects.GreatStrides = 3;
        return new ReducedState((ushort)cp, effects);
    }

    private bool IsFinal(in ReducedState s) => s.Cp < _minSolvedCp;

    private bool TryUseAction(in ReducedState s, byte combo, out ReducedState child, out ushort progress, out ushort quality)
    {
        child = default;
        progress = 0;
        quality = 0;
        if (combo is (byte)CraftAction.MasterMend or (byte)CraftAction.ImmaculateMend or (byte)CraftAction.Manipulation)
            return false;
        var state = new SimulationState { Durability = RelaxedMaxDurability, Cp = s.Cp, Progress = 0, Quality = 0, Effects = s.Effects };
        if (!ActionCombo.TryUse(_settings, state, combo, out var next))
            return false;
        if (next.Effects.MuscleMemory != 0)
        {
            next.Effects.MuscleMemory = 0;
            next.Progress = (ushort)Math.Min(ushort.MaxValue, next.Progress + _largestProgressIncrease);
        }
        var reduced = ReduceInner(next);
        if (reduced is null)
            return false;
        child = reduced.Value;
        progress = next.Progress;
        quality = next.Quality;
        return true;
    }

    private ParetoValue Cutoff(in Effects effects) => new(
        _originalSettings.MaxProgress,
        (ushort)Math.Max(0, _originalSettings.MaxQuality - _iqQualityLut[effects.InnerQuiet]));

    /// <summary>Looks up an already solved state (precomputed or merged from a shard). Thread-safe for readers.</summary>
    private FrontRef LookupShared(in ReducedState state)
    {
        return _templates.TryGetValue(state.Effects.Bits, out var record)
            ? record.Lookup(state.Cp, _minSolvedCp)
            : default;
    }

    // ------------------------------------------------------------------ precompute

    private struct Template
    {
        public ulong Effects;
        public int MaxInstantiatedCp;
        public bool Saturated;
        public TemplateRecord Record;
    }

    /// <summary>All effect combinations reachable from the initial state, with the highest CP they can occur with.</summary>
    private Dictionary<ulong, int> GenerateTemplates()
    {
        var seed = Effects.Initial(_originalSettings);
        seed.TrainedPerfectionAvailable = false;
        seed.Combo = Combo.None;
        var result = new Dictionary<ulong, int>();
        var heap = new PriorityQueue<ulong, int>(); // max-heap on CP via negated priority
        heap.Enqueue(seed.Bits, -_precomputeMaxCp);
        while (heap.TryDequeue(out var effects, out var negCp))
        {
            var cp = -negCp;
            if (result.TryGetValue(effects, out var known) && known >= cp)
                continue;
            result[effects] = cp;
            var state = new ReducedState((ushort)cp, new Effects(effects));
            foreach (var combo in ActionCombo.FullSearch)
            {
                if (!TryUseAction(state, combo, out var child, out _, out _))
                    continue;
                if (!result.TryGetValue(child.Effects.Bits, out var childKnown) || childKnown < child.Cp)
                    heap.Enqueue(child.Effects.Bits, -child.Cp);
            }
        }
        return result;
    }

    /// <summary>Solves all states reachable from the initial state, in parallel.</summary>
    public void Precompute()
    {
        var generated = GenerateTemplates();
        var all = new List<Template>(generated.Count);
        foreach (var (effects, maxCp) in generated.OrderBy(kv => kv.Key))
        {
            var record = new TemplateRecord { Slots = new FrontRef[Math.Max(0, maxCp - _minSolvedCp) / 2 + 1] };
            _templates[effects] = record;
            all.Add(new Template { Effects = effects, MaxInstantiatedCp = maxCp, Record = record });
        }

        var parallel = new ParallelOptions { MaxDegreeOfParallelism = _maxThreads, CancellationToken = _cancel };
        Parallel.For(0, all.Count, parallel, i => all[i].Record.Transitions = ComputeTransitions(all[i].Effects));
        var maxSsh = _originalSettings.StellarSteadyHandCharges;
        // States are computed from low CP to high CP; children always have less CP, or the same CP but fewer
        // one-time resources (Heart and Soul, Quick Innovation, Stellar Steady Hand). Hence the groups.
        foreach (var (hs, qi) in new[] { (false, false), (false, true), (true, false), (true, true) })
        {
            for (var ssh = 0; ssh <= maxSsh; ssh++)
            {
                var group = all.Where(t =>
                {
                    var e = new Effects(t.Effects);
                    return e.HeartAndSoulAvailable == hs && e.QuickInnovationAvailable == qi && e.StellarSteadyHandCharges == ssh;
                }).ToArray();
                if (group.Length == 0)
                    continue;
                var active = new List<int>(group.Length);
                // (Tricks of the Trade can lead to states with more CP than the initial state)
                var groupMaxCp = group.Max(t => t.MaxInstantiatedCp);
                for (var cp = _minSolvedCp; cp <= groupMaxCp; cp += 2)
                {
                    _cancel.ThrowIfCancellationRequested();
                    active.Clear();
                    for (var i = 0; i < group.Length; i++)
                        if (cp <= group[i].MaxInstantiatedCp && !group[i].Saturated)
                            active.Add(i);
                    if (active.Count == 0)
                        continue;
                    var level = cp;
                    var activeArr = active.ToArray();
                    RunParallel(activeArr.Length, parallel, (worker, i) =>
                    {
                        ref var template = ref group[activeArr[i]];
                        var state = new ReducedState((ushort)level, new Effects(template.Effects));
                        var front = SolvePrecomputeState(worker.Builder, state, template.Record.Transitions!);
                        var cutoff = Cutoff(state.Effects);
                        template.Record.Slots[(level - _minSolvedCp) / 2] = worker.Writer.Add(front);
                        if (front[0].Progress >= cutoff.Progress && front[0].Quality >= cutoff.Quality)
                            template.Saturated = true;
                    });
                    // Publish saturation only after the level: lookups during the level must not depend on timing.
                    foreach (var i in activeArr)
                        if (group[i].Saturated && group[i].Record.RequiredCpForMax < 0)
                            group[i].Record.RequiredCpForMax = level;
                    _statesPrecomputed += activeArr.Length;
                }
            }
        }
    }

    private sealed class PrecomputeWorker
    {
        public readonly ParetoFrontBuilder Builder = new();
        public ParetoStore.Writer Writer = null!;
    }

    private void RunParallel(int count, ParallelOptions options, Action<PrecomputeWorker, int> body)
    {
        if (count < 64 || _maxThreads == 1)
        {
            var w = new PrecomputeWorker { Writer = _store.Rent() };
            try
            {
                for (var i = 0; i < count; i++)
                    body(w, i);
            }
            finally
            {
                _store.Return(w.Writer);
            }
            return;
        }
        var chunk = Math.Max(16, count / (_maxThreads * 4));
        var chunks = (count + chunk - 1) / chunk;
        Parallel.For(0, chunks, options,
            () => new PrecomputeWorker { Writer = _store.Rent() },
            (c, _, w) =>
            {
                var end = Math.Min(count, (c + 1) * chunk);
                for (var i = c * chunk; i < end; i++)
                    body(w, i);
                return w;
            },
            w => _store.Return(w.Writer));
    }

    private Transition[] ComputeTransitions(ulong effects)
    {
        const ushort highCp = 60000; // every action is affordable
        var result = new List<Transition>();
        var state = new SimulationState { Durability = RelaxedMaxDurability, Cp = highCp, Effects = new Effects(effects) };
        foreach (var combo in ActionCombo.FullSearch)
        {
            if (combo is (byte)CraftAction.MasterMend or (byte)CraftAction.ImmaculateMend or (byte)CraftAction.Manipulation)
                continue;
            if (!ActionCombo.TryUse(_settings, state, combo, out var next))
                continue;
            var e = next.Effects;
            var progress = next.Progress;
            if (e.MuscleMemory != 0)
            {
                e.MuscleMemory = 0;
                progress = (ushort)Math.Min(ushort.MaxValue, progress + _largestProgressIncrease);
            }
            if (e.GreatStrides != 0)
                e.GreatStrides = 3;
            result.Add(new Transition
            {
                Combo = combo,
                CpReduction = highCp - next.Cp + (RelaxedMaxDurability - next.Durability) / 5 * _durabilityCost,
                CpDependent = Array.IndexOf(ActionCombo.Actions(combo), CraftAction.TricksOfTheTrade) >= 0,
                Value = new ParetoValue(progress, next.Quality),
                Child = _templates.GetValueOrDefault(e.Bits),
            });
        }
        return result.ToArray();
    }

    private ReadOnlySpan<ParetoValue> SolvePrecomputeState(ParetoFrontBuilder builder, ReducedState state, Transition[] transitions)
    {
        var cutoff = Cutoff(state.Effects);
        builder.InitializeWithCutoff(cutoff);
        foreach (var t in transitions)
        {
            int childCp;
            var value = t.Value;
            var childRecord = t.Child;
            if (t.CpDependent)
            {
                if (!TryUseAction(state, t.Combo, out var c, out var p, out var q))
                    continue;
                childCp = c.Cp;
                value = new ParetoValue(p, q);
                childRecord = _templates.GetValueOrDefault(c.Effects.Bits);
            }
            else
            {
                var raw = state.Cp - t.CpReduction;
                if (raw < 0)
                    continue;
                childCp = raw + (raw & 1);
            }
            if (childCp >= _minSolvedCp)
            {
                var childFront = childRecord?.Lookup(childCp, _minSolvedCp) ?? default;
                if (!childFront.IsValid)
                    throw new InvalidOperationException($"QualityUbSolver: required precompute state missing (cp {childCp}, combo {t.Combo}).");
                builder.PushShifted(_store.Get(childFront), value);
            }
            else if (value.Progress != 0)
            {
                builder.Push(value);
            }
            if (builder.IsMaximal(cutoff))
                break;
        }
        return builder.Count == 0 ? ZeroFront : builder.Result;
    }

    private static readonly ParetoValue[] ZeroFront = [new ParetoValue(0, 0)];

    // ------------------------------------------------------------------ shards

    public Shard CreateShard() => new(this);

    /// <summary>Moves the states solved by a shard into the shared table. Not thread-safe: call between parallel phases.</summary>
    public void Merge(Shard shard)
    {
        foreach (var (key, front) in shard.LocalStates)
        {
            var effects = key & ((1UL << 48) - 1);
            var cp = (int)(key >> 48);
            var index = (cp - _minSolvedCp) / 2;
            if (index < 0)
                continue;
            if (!_templates.TryGetValue(effects, out var record))
            {
                record = new TemplateRecord();
                _templates[effects] = record;
            }
            if (record.Slots.Length <= index)
                Array.Resize(ref record.Slots, Math.Max(index + 1, record.Slots.Length + 8));
            if (!record.Slots[index].IsValid)
            {
                record.Slots[index] = front;
                _statesOnShards++;
            }
        }
        shard.LocalStates.Clear();
    }

    /// <summary>
    /// Per-thread view: reads the shared (precomputed) table and solves missing states into a local table.
    /// </summary>
    public sealed class Shard : IDisposable
    {
        private readonly QualityUbSolver _solver;
        private readonly Dictionary<ulong, FrontRef> _local = new();
        private readonly List<ParetoFrontBuilder> _builders = new();
        private ParetoStore.Writer? _writer;

        internal Shard(QualityUbSolver solver)
        {
            _solver = solver;
            _writer = solver._store.Rent();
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

        public ushort QualityUpperBound(SimulationState state)
        {
            var s = _solver;
            var requiredProgress = s._originalSettings.MaxProgress - state.Progress;
            if (state.Effects.MuscleMemory != 0)
            {
                // Assume Muscle Memory is used to its max potential.
                requiredProgress = Math.Max(0, requiredProgress - s._largestProgressIncrease);
                state.Effects.MuscleMemory = 0;
            }
            var reduced = s.Reduce(state);
            if (s.IsFinal(reduced))
                return Math.Min(s._originalSettings.MaxQuality, state.Quality);
            var front = s._store.Get(Solve(reduced, 0));
            var i = ParetoFrontBuilder.FindFirst(front, requiredProgress);
            var quality = i < 0 ? 0 : Math.Min(ushort.MaxValue, state.Quality + front[i].Quality);
            return (ushort)Math.Min(s._originalSettings.MaxQuality, quality);
        }

        private FrontRef Solve(ReducedState state, int depth)
        {
            var s = _solver;
            var shared = s.LookupShared(state);
            if (shared.IsValid)
                return shared;
            var key = state.Key;
            if (_local.TryGetValue(key, out var cached))
                return cached;
            if ((depth & 7) == 0)
                s._cancel.ThrowIfCancellationRequested();

            while (_builders.Count <= depth)
                _builders.Add(new ParetoFrontBuilder());
            var builder = _builders[depth];

            var cutoff = s.Cutoff(state.Effects);
            builder.InitializeWithCutoff(cutoff);
            foreach (var combo in ActionCombo.FullSearch)
            {
                if (!s.TryUseAction(state, combo, out var child, out var progress, out var quality))
                    continue;
                var value = new ParetoValue(progress, quality);
                if (!s.IsFinal(child))
                {
                    var childFront = Solve(child, depth + 1);
                    builder.PushShifted(s._store.Get(childFront), value);
                }
                else if (value.Progress != 0)
                {
                    builder.Push(value);
                }
                if (builder.IsMaximal(cutoff))
                    break;
            }
            var result = _writer!.Add(builder.Count == 0 ? ZeroFront : builder.Result);
            _local[key] = result;
            return result;
        }
    }
}
