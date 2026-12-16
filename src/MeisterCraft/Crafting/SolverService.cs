using MeisterCraft.Data;
using MeisterCraft.Game;
using MeisterCraft.Solver.Simulation;
using MeisterCraft.Solver.Solver;
using SolverAction = MeisterCraft.Solver.Simulation.CraftAction;

namespace MeisterCraft.Crafting;

/// <summary>A solved recipe: settings, rotation and the expected state before every action.</summary>
public sealed class CraftPlan
{
    public required SimSettings Settings { get; init; }
    public required SolveResult Result { get; init; }
    public required IReadOnlyList<SimulationState> StatesBefore { get; init; }

    public IReadOnlyList<SolverAction> Actions => Result.Actions;

    public static CraftPlan Create(SimSettings settings, SolveResult result, SimulationState start)
    {
        var states = new List<SimulationState>(result.Actions.Count);
        var s = start;
        foreach (var a in result.Actions)
        {
            states.Add(s);
            Simulator.TryUseAction(s, a, Condition.Normal, settings, out s);
        }
        return new CraftPlan { Settings = settings, Result = result, StatesBefore = states };
    }
}

/// <summary>
/// Builds simulator settings from game data + crafter stats and runs the solver in the background.
/// Solvers are cached per settings, so re-solving mid-craft (after a condition change) takes milliseconds.
/// </summary>
public sealed class SolverService : IDisposable
{
    private const int MaxCachedSolvers = 3;
    private readonly Configuration _config;
    private readonly CancellationTokenSource _cts = new();
    private readonly LinkedList<MacroSolver> _solvers = new();
    private readonly Lock _lock = new();

    /// <summary>Recipes that should only be finished (ICE leveling mode: "Progress Only Solver").</summary>
    public HashSet<uint> ProgressOnlyRecipes { get; } = new();

    public SolverService(Configuration config) => _config = config;

    public int Threads => _config.SolverThreads > 0 ? _config.SolverThreads : Math.Max(1, Environment.ProcessorCount - 1);

    public bool IsProgressOnly(uint recipeId)
    {
        lock (ProgressOnlyRecipes)
            return ProgressOnlyRecipes.Contains(recipeId);
    }

    /// <summary>Simulator settings for a recipe and crafter.</summary>
    public SimSettings BuildSettings(RecipeInfo recipe, CrafterStats stats, int stellarSteadyHandCharges)
    {
        var values = GameData.GetRecipeValues(recipe.RowId, stats.Level, stats.Craftsmanship, stats.Control);
        var allowed = ActionMask.All;
        if (!stats.ManipulationUnlocked)
            allowed = allowed.Remove(SolverAction.Manipulation);
        if (!_config.UseTrainedEye || recipe.IsExpert || stats.Level < values.RecipeLevelJobLevel + 10)
            allowed = allowed.Remove(SolverAction.TrainedEye);
        if (!stats.Specialist || !_config.UseSpecialistActions)
            allowed = allowed.Remove(SolverAction.HeartAndSoul).Remove(SolverAction.QuickInnovation);

        var targetQuality = recipe.QualityMatters && !IsProgressOnly(recipe.RowId) ? values.MaxQuality : (ushort)0;
        return new SimSettings
        {
            MaxCp = (ushort)Math.Clamp(stats.Cp, 0, ushort.MaxValue),
            MaxDurability = values.MaxDurability,
            MaxProgress = values.MaxProgress,
            MaxQuality = targetQuality,
            BaseProgress = values.BaseProgress,
            BaseQuality = values.BaseQuality,
            JobLevel = (byte)Math.Clamp(stats.Level, 1, 255),
            AllowedActions = allowed,
            StellarSteadyHandCharges = (byte)Math.Clamp(stellarSteadyHandCharges, 0, 255),
            SplendorousTool = stats.SplendorousTool,
        };
    }

    // Stellar Steady Hand: number of charges chosen per (settings with all charges, items sharing them) and the fewest
    // charges that reach the target quality per settings without charges.
    private readonly Dictionary<(SimSettings Full, int Items, ushort Quality), byte> _chargeChoices = new();
    private readonly Dictionary<(SimSettings None, ushort Quality), byte> _minCharges = new();

    /// <summary>
    /// Settings for a Cosmic craft if the number of Stellar Steady Hand charges to use is already known, else null
    /// (then <see cref="SolveCosmic"/> decides). <paramref name="itemsSharing"/>: see <see cref="CosmicData.ItemsSharingCharges"/>.
    /// </summary>
    public SimSettings? CosmicSettings(RecipeInfo recipe, CrafterStats stats, int charges, int itemsSharing, ushort initialQuality = 0)
    {
        var full = BuildSettings(recipe, stats, itemsSharing == 0 ? 0 : charges);
        if (full.StellarSteadyHandCharges == 0 || full.MaxQuality == 0)
            return full;
        var none = full with { StellarSteadyHandCharges = 0 };
        lock (_chargeChoices)
        {
            // The fewest charges that reached the target for an earlier piece (with the same or less starting quality)
            // are enough for this one too: every piece of the mission gets the same rotation, nothing is solved again.
            byte? min = null;
            foreach (var (key, value) in _minCharges)
                if (key.None == none && key.Quality <= initialQuality && (min == null || value < min))
                    min = value;
            if (min is { } m && m <= full.StellarSteadyHandCharges)
                return full with { StellarSteadyHandCharges = m };
            if (_chargeChoices.TryGetValue((full, itemsSharing, initialQuality), out var k))
                return full with { StellarSteadyHandCharges = k };
        }
        return null;
    }

    public Task<CraftPlan> SolveCosmicAsync(RecipeInfo recipe, CrafterStats stats, int charges, int itemsSharing, ushort initialQuality = 0, string? label = null) =>
        Task.Run(() =>
        {
            using var _ = Track(label ?? $"Rotation für {recipe.ItemName}");
            return SolveCosmic(recipe, stats, charges, itemsSharing, initialQuality);
        }, _cts.Token);

    // ------------------------------------------------------------------ activity (for the "calculating" indicator)

    private readonly Dictionary<int, (string Text, DateTime Started)> _activity = new();
    private int _nextActivity;

    /// <summary>Running calculations with their start time (for the UI).</summary>
    public List<(string Text, TimeSpan Elapsed)> Activity
    {
        get
        {
            lock (_activity)
                return _activity.Values.OrderBy(a => a.Started).Select(a => (a.Text, DateTime.Now - a.Started)).ToList();
        }
    }

    public bool IsCalculating
    {
        get
        {
            lock (_activity)
                return _activity.Count > 0;
        }
    }

    /// <summary>Registers a running calculation until the returned object is disposed.</summary>
    public IDisposable Track(string text)
    {
        int id;
        lock (_activity)
        {
            id = ++_nextActivity;
            _activity[id] = (text, DateTime.Now);
        }
        return new ActivityScope(() =>
        {
            lock (_activity)
                _activity.Remove(id);
        });
    }

    private sealed class ActivityScope(Action done) : IDisposable
    {
        private Action? _done = done;

        public void Dispose()
        {
            _done?.Invoke();
            _done = null;
        }
    }

    /// <summary>
    /// Solves a Cosmic craft so that the mission's Stellar Steady Hand charges last for every scored item:
    /// pre-crafts use none, an item that is followed by others uses as few as needed for the best quality, and if
    /// 100 % is out of reach each remaining item gets an even share. The last item may use all that are left.
    /// </summary>
    public CraftPlan SolveCosmic(RecipeInfo recipe, CrafterStats stats, int charges, int itemsSharing, ushort initialQuality = 0)
    {
        CraftPlan Solve(SimSettings s) => this.Solve(s, SimulationState.Initial(s, initialQuality));

        if (CosmicSettings(recipe, stats, charges, itemsSharing, initialQuality) is { } known)
            return Solve(known);
        var full = BuildSettings(recipe, stats, charges);
        var none = full with { StellarSteadyHandCharges = 0 };
        var c = full.StellarSteadyHandCharges;

        CraftPlan chosen;
        var withoutCharges = Solve(none);
        if (withoutCharges.Result.ReachesTargetQuality)
        {
            chosen = withoutCharges;
        }
        else
        {
            var withAll = Solve(full);
            if (!withAll.Result.ReachesTargetQuality)
            {
                // 100 % is out of reach: every remaining item gets an even share of the charges
                var share = (byte)((c + itemsSharing - 1) / itemsSharing);
                chosen = share >= c ? withAll : Solve(full with { StellarSteadyHandCharges = share });
            }
            else if (itemsSharing <= 1)
            {
                chosen = withAll; // the last piece: no need to save charges
            }
            else
            {
                chosen = withAll;
                for (byte k = 1; k < c; k++)
                {
                    var p = Solve(full with { StellarSteadyHandCharges = k });
                    if (p.Result.ReachesTargetQuality)
                    {
                        chosen = p;
                        break;
                    }
                }
            }
        }
        lock (_chargeChoices)
        {
            _chargeChoices[(full, itemsSharing, initialQuality)] = chosen.Settings.StellarSteadyHandCharges;
            // only a searched minimum (not "all charges for the last piece")
            if (chosen.Result.ReachesTargetQuality && (chosen.Settings.StellarSteadyHandCharges == 0 || itemsSharing > 1))
                _minCharges[(none, initialQuality)] = chosen.Settings.StellarSteadyHandCharges;
        }
        return chosen;
    }

    // ------------------------------------------------------------------ plan cache (kept on disk between sessions)

    // room for every recipe of all eight jobs (about 14 000 at level 100) twice, e.g. before and after a gear upgrade
    private const int MaxCachedPlans = 40000;
    private const int PlanFileVersion = 1;
    private readonly Dictionary<string, (CraftPlan Plan, ushort Quality)> _plans = new();
    private readonly Lock _planLock = new();
    private string? _planFile;
    private int _bulkSaves;
    private volatile bool _plansDirty;

    /// <summary>Number of rotations kept (in memory and in the file).</summary>
    public int CachedPlanCount
    {
        get
        {
            lock (_planLock)
                return _plans.Count;
        }
    }

    /// <summary>
    /// While the returned object lives, found rotations are not written to the file one by one (that would rewrite the
    /// whole file after every recipe); <see cref="FlushPlans"/> writes them, and so does disposing the object.
    /// </summary>
    public IDisposable BulkSave()
    {
        Interlocked.Increment(ref _bulkSaves);
        return new ActivityScope(() =>
        {
            Interlocked.Decrement(ref _bulkSaves);
            FlushPlans();
        });
    }

    /// <summary>Writes rotations that were found during <see cref="BulkSave"/> and are not in the file yet.</summary>
    public void FlushPlans()
    {
        if (!_plansDirty)
            return;
        _plansDirty = false;
        SavePlans();
    }

    private static string PlanKey(SimSettings s, ushort initialQuality) =>
        $"{s.MaxCp}/{s.MaxDurability}/{s.MaxProgress}/{s.MaxQuality}/{s.BaseProgress}/{s.BaseQuality}/{s.JobLevel}/{s.AllowedActions.Bits:X}/" +
        $"{s.StellarSteadyHandCharges}/{(s.SplendorousTool ? 1 : 0)}/{initialQuality}";

    /// <summary>
    /// The rotation already found for these settings and starting quality, if any. A rotation that reached the target
    /// from less starting quality (e.g. fewer HQ materials last time) reaches it from here too and is used as well.
    /// </summary>
    public CraftPlan? CachedPlan(SimSettings settings, ushort initialQuality = 0)
    {
        lock (_planLock)
        {
            if (_plans.TryGetValue(PlanKey(settings, initialQuality), out var e))
                return e.Plan;
            if (settings.MaxQuality == 0)
                return null;
            var start = SimulationState.Initial(settings, initialQuality);
            foreach (var (plan, quality) in _plans.Values)
            {
                if (quality >= initialQuality || plan.Settings != settings || !plan.Result.ReachesTargetQuality)
                    continue;
                if (!SimulationState.TryFromMacro(settings, plan.Actions, out var final, out _, start) ||
                    final.Progress < settings.MaxProgress || final.Quality < settings.MaxQuality)
                    continue;
                var reused = CraftPlan.Create(settings,
                    plan.Result with { FinalState = final, Quality = final.Quality, ReachesTargetQuality = true, Elapsed = TimeSpan.Zero, NodesProcessed = 0 },
                    start);
                _plans[PlanKey(settings, initialQuality)] = (reused, initialQuality);
                return reused;
            }
        }
        return null;
    }

    private void Remember(CraftPlan plan, ushort initialQuality)
    {
        lock (_planLock)
        {
            if (_plans.Count >= MaxCachedPlans)
                _plans.Remove(_plans.Keys.First());
            _plans[PlanKey(plan.Settings, initialQuality)] = (plan, initialQuality);
        }
        if (Volatile.Read(ref _bulkSaves) > 0)
            _plansDirty = true;
        else
            SavePlans();
    }

    /// <summary>Keeps found rotations in <paramref name="path"/>, so the same recipe is not solved again after a restart.</summary>
    public void UsePlanFile(string path)
    {
        _planFile = path;
        try
        {
            if (!File.Exists(path))
                return;
            var file = System.Text.Json.JsonSerializer.Deserialize<PlanFile>(File.ReadAllText(path));
            if (file == null || file.Version != PlanFileVersion)
                return;
            var loaded = 0;
            foreach (var p in file.Plans)
            {
                var settings = new SimSettings
                {
                    MaxCp = p.Cp, MaxDurability = p.Durability, MaxProgress = p.Progress, MaxQuality = p.Quality,
                    BaseProgress = p.BaseProgress, BaseQuality = p.BaseQuality, JobLevel = p.Level, AllowedActions = new ActionMask(p.Allowed),
                    StellarSteadyHandCharges = p.Ssh, SplendorousTool = p.Splendorous,
                };
                var actions = new List<SolverAction>();
                foreach (var name in p.Actions)
                    if (Enum.TryParse<SolverAction>(name, out var a))
                        actions.Add(a);
                var start = SimulationState.Initial(settings, p.InitialQuality);
                if (actions.Count != p.Actions.Count || !SimulationState.TryFromMacro(settings, actions, out var final, out _, start) ||
                    final.Progress < settings.MaxProgress)
                    continue;
                var result = new SolveResult(actions, final, final.Quality, final.Quality >= settings.MaxQuality, actions.Count,
                    actions.Sum(x => x.TimeCost()), TimeSpan.Zero, 0);
                lock (_planLock)
                    _plans[PlanKey(settings, p.InitialQuality)] = (CraftPlan.Create(settings, result, start), p.InitialQuality);
                loaded++;
            }
            Svc.Log?.Info($"{loaded} gespeicherte Rotationen geladen.");
        }
        catch (Exception e)
        {
            Svc.Log?.Warning($"Gespeicherte Rotationen konnten nicht geladen werden: {e.Message}");
        }
    }

    private void SavePlans()
    {
        if (_planFile == null)
            return;
        lock (_saveLock) // two solves may finish at once: one temporary file, one writer
            WritePlans();
    }

    private readonly Lock _saveLock = new();

    private void WritePlans()
    {
        try
        {
            PlanFile file;
            lock (_planLock)
            {
                file = new PlanFile
                {
                    Version = PlanFileVersion,
                    Plans = _plans.Values.Select(e => new PlanEntry
                    {
                        Cp = e.Plan.Settings.MaxCp, Durability = e.Plan.Settings.MaxDurability, Progress = e.Plan.Settings.MaxProgress,
                        Quality = e.Plan.Settings.MaxQuality, BaseProgress = e.Plan.Settings.BaseProgress, BaseQuality = e.Plan.Settings.BaseQuality,
                        Level = e.Plan.Settings.JobLevel, Allowed = e.Plan.Settings.AllowedActions.Bits, Ssh = e.Plan.Settings.StellarSteadyHandCharges,
                        Splendorous = e.Plan.Settings.SplendorousTool, InitialQuality = e.Quality,
                        Actions = e.Plan.Actions.Select(a => a.ToString()).ToList(),
                    }).ToList(),
                };
            }
            var tmp = _planFile + ".tmp";
            File.WriteAllText(tmp, System.Text.Json.JsonSerializer.Serialize(file));
            File.Move(tmp, _planFile!, true);
        }
        catch (Exception e)
        {
            Svc.Log?.Warning($"Rotationen konnten nicht gespeichert werden: {e.Message}");
        }
    }

    private sealed class PlanFile
    {
        public int Version { get; set; }
        public List<PlanEntry> Plans { get; set; } = new();
    }

    private sealed class PlanEntry
    {
        public ushort Cp { get; set; }
        public ushort Durability { get; set; }
        public ushort Progress { get; set; }
        public ushort Quality { get; set; }
        public ushort BaseProgress { get; set; }
        public ushort BaseQuality { get; set; }
        public byte Level { get; set; }
        public ulong Allowed { get; set; }
        public byte Ssh { get; set; }
        public bool Splendorous { get; set; }
        public ushort InitialQuality { get; set; }
        public List<string> Actions { get; set; } = new();
    }

    /// <summary>The cached solver for these settings (created on first use).</summary>
    public MacroSolver SolverFor(SimSettings settings)
    {
        lock (_lock)
        {
            for (var node = _solvers.First; node != null; node = node.Next)
            {
                if (node.Value.Settings != settings)
                    continue;
                _solvers.Remove(node);
                _solvers.AddFirst(node);
                return node.Value;
            }
            var solver = new MacroSolver(settings, new SolverOptions { MaxThreads = Threads }, _cts.Token);
            _solvers.AddFirst(solver);
            // drop the least recently used tables, but never those of the running craft
            for (var node = _solvers.Last; _solvers.Count > MaxCachedSolvers && node != null;)
            {
                var prev = node.Previous;
                if (node.Value.Settings != _pinned && node.Value != solver)
                    _solvers.Remove(node);
                node = prev;
            }
            return solver;
        }
    }

    private SimSettings? _pinned;

    /// <summary>Keeps the tables for <paramref name="settings"/> (the running craft) even while other rotations are solved.</summary>
    public void Pin(SimSettings? settings)
    {
        lock (_lock)
            _pinned = settings;
    }

    private void Forget(MacroSolver solver)
    {
        lock (_lock)
            _solvers.Remove(solver);
    }

    /// <summary>Solves from <paramref name="start"/> (default: start of the synthesis) on a worker thread.</summary>
    public Task<CraftPlan> SolveAsync(SimSettings settings, SimulationState? start = null, string? label = null) =>
        Task.Run(() =>
        {
            using var _ = Track(label ?? "Rotation");
            return Solve(settings, start);
        }, _cts.Token);

    public CraftPlan Solve(SimSettings settings, SimulationState? start = null) => Solve(settings, start, null, default);

    /// <summary>Whole rotation from the start of the synthesis; <paramref name="abort"/> stops the search (the solver stays usable).</summary>
    public CraftPlan Solve(SimSettings settings, CancellationToken abort) => Solve(settings, null, null, abort);

    private CraftPlan Solve(SimSettings settings, SimulationState? start, TimeSpan? timeLimit, CancellationToken abort)
    {
        var initial = start ?? SimulationState.Initial(settings);
        // a fresh synthesis (only the starting quality from HQ materials may differ): answer from the plan cache
        var fresh = initial.Equals(SimulationState.Initial(settings, initial.Quality));
        if (!fresh)
            return SolveFrom(settings, initial, timeLimit, abort);
        if (CachedPlan(settings, initial.Quality) is { } cached)
            return cached;

        // the same rotation may be solving already (e.g. worked out in advance for the next job): wait for it
        var key = PlanKey(settings, initial.Quality);
        Task<CraftPlan>? running;
        TaskCompletionSource<CraftPlan>? mine = null;
        lock (_planLock)
        {
            if (!_solving.TryGetValue(key, out running))
            {
                mine = new TaskCompletionSource<CraftPlan>(TaskCreationOptions.RunContinuationsAsynchronously);
                _solving[key] = mine.Task;
            }
        }
        if (running != null)
        {
            try
            {
                return running.GetAwaiter().GetResult();
            }
            catch (OperationCanceledException) when (!_cts.IsCancellationRequested)
            {
                return Solve(settings, start, timeLimit, abort); // the other solve was only a look-ahead: solve here
            }
        }
        try
        {
            var plan = CachedPlan(settings, initial.Quality);
            if (plan == null)
            {
                plan = SolveFrom(settings, initial, null, abort); // a whole rotation is never cut short
                Interlocked.Increment(ref _rotationsSolved);
                Remember(plan, initial.Quality);
            }
            mine!.SetResult(plan);
            return plan;
        }
        catch (Exception e)
        {
            mine!.SetException(e);
            throw;
        }
        finally
        {
            lock (_planLock)
                _solving.Remove(key);
        }
    }

    private readonly Dictionary<string, Task<CraftPlan>> _solving = new();
    private int _rotationsSolved;

    /// <summary>Whole rotations actually searched (not taken from the cache or from a solve already running).</summary>
    public int RotationsSolved => _rotationsSolved;

    private CraftPlan SolveFrom(SimSettings settings, SimulationState initial, TimeSpan? timeLimit, CancellationToken abort)
    {
        var solver = SolverFor(settings);
        try
        {
            var result = solver.Solve(initial, null, timeLimit, abort);
            return CraftPlan.Create(settings, result, initial);
        }
        catch (Exception e) when (e is not NoSolutionException && !(e is OperationCanceledException && abort.IsCancellationRequested && !_cts.IsCancellationRequested))
        {
            Forget(solver); // a cancelled/failed precompute leaves the solver unusable
            throw;
        }
    }

    // ------------------------------------------------------------------ decisions: cache and look-ahead

    private readonly record struct DecisionKey(SimSettings Settings, SimulationState State, Condition Condition);

    private const int MaxCachedDecisions = 50000;
    private readonly Dictionary<DecisionKey, CraftPlan> _decisions = new();
    private readonly Lock _decisionLock = new();
    private CancellationTokenSource? _lookAheadCts;
    private DecisionKey? _lookAheadKey;
    private TaskCompletionSource<CraftPlan?>? _lookAheadResult;

    /// <summary>Number of decisions answered from the cache or the look-ahead (for tests and the log).</summary>
    public int DecisionHits { get; private set; }

    private static bool FollowsPlan(SimulationState state, Condition condition, CraftPlan? plan, int planIndex) =>
        condition == Condition.Normal && plan != null && planIndex < plan.Actions.Count && plan.StatesBefore[planIndex].Equals(state);

    private void Remember(DecisionKey key, CraftPlan plan)
    {
        lock (_decisionLock)
        {
            if (_decisions.Count >= MaxCachedDecisions)
                _decisions.Clear();
            _decisions[key] = plan;
        }
    }

    /// <summary>
    /// Works out the decisions for the state after the action that is running right now, for each condition the game
    /// may show next (most likely first), while the action's animation plays. <see cref="Decide"/> then answers
    /// from the cache. Stops by itself as soon as a real decision needs the solver.
    /// </summary>
    public void LookAhead(SimSettings settings, SimulationState state, CraftPlan? plan, int planIndex, IReadOnlyList<Condition> conditions)
    {
        if (state.IsFinal(settings))
            return;
        var cts = new CancellationTokenSource();
        lock (_decisionLock)
        {
            _lookAheadCts?.Cancel();
            _lookAheadCts = cts;
        }
        Task.Run(() =>
        {
            try
            {
                foreach (var condition in conditions)
                {
                    if (cts.IsCancellationRequested)
                        return;
                    if (FollowsPlan(state, condition, plan, planIndex))
                        continue;
                    var key = new DecisionKey(settings, state, condition);
                    TaskCompletionSource<CraftPlan?> done;
                    lock (_decisionLock)
                    {
                        if (_decisions.ContainsKey(key) || cts.IsCancellationRequested)
                            continue;
                        done = new TaskCompletionSource<CraftPlan?>(TaskCreationOptions.RunContinuationsAsynchronously);
                        _lookAheadKey = key;
                        _lookAheadResult = done;
                    }
                    CraftPlan? result = null;
                    try
                    {
                        result = DecideCore(settings, state, condition, plan, planIndex, cts.Token);
                        Remember(key, result);
                    }
                    catch (NoSolutionException)
                    {
                    }
                    finally
                    {
                        lock (_decisionLock)
                        {
                            if (_lookAheadResult == done)
                            {
                                _lookAheadKey = null;
                                _lookAheadResult = null;
                            }
                        }
                        done.TrySetResult(result);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                Svc.Log?.Warning(e, "Vorausberechnung fehlgeschlagen");
            }
        });
    }

    /// <summary>Stops a running look-ahead (e.g. when crafting stops).</summary>
    public void CancelLookAhead()
    {
        lock (_decisionLock)
            _lookAheadCts?.Cancel();
    }

    /// <summary>Builds the solver's bound tables in the background, so the first decision under a special condition need not wait for them.</summary>
    public void WarmUp(SimSettings settings, SimulationState start)
    {
        var solver = SolverFor(settings);
        lock (_decisionLock)
        {
            if (solver.IsPrepared || !_warming.Add(solver))
                return;
        }
        Task.Run(() =>
        {
            try
            {
                using var _ = Track("Vorbereitung für Sonderzustände");
                solver.Prepare(start);
            }
            catch (Exception e) when (e is OperationCanceledException or NoSolutionException)
            {
            }
            catch (Exception e)
            {
                Forget(solver);
                Svc.Log?.Warning(e, "Vorbereitung fehlgeschlagen");
            }
            finally
            {
                lock (_decisionLock)
                    _warming.Remove(solver);
            }
        });
    }

    private readonly HashSet<MacroSolver> _warming = new();

    /// <summary>
    /// Chooses the next action for the actual state and condition. Under Normal conditions the plan is followed while
    /// the state matches it (otherwise the rest is solved again). Under any other condition every possible action is
    /// tried under the real condition and the best continuation is found by branch and bound. Returns the new plan
    /// starting with the chosen action.
    /// </summary>
    public CraftPlan Decide(SimSettings settings, SimulationState state, Condition condition, CraftPlan? plan, int planIndex)
    {
        if (FollowsPlan(state, condition, plan, planIndex))
            return Rebase(plan!, planIndex);

        // the same state and condition were decided before (earlier craft of this recipe, or the look-ahead)
        var key = new DecisionKey(settings, state, condition);
        Task<CraftPlan?>? running = null;
        lock (_decisionLock)
        {
            if (_decisions.TryGetValue(key, out var known))
            {
                DecisionHits++;
                return known;
            }
            if (_lookAheadKey == key && _lookAheadResult != null)
                running = _lookAheadResult.Task;
            else
                _lookAheadCts?.Cancel(); // the solver is needed for this decision now
        }
        if (running != null && running.Result is { } ahead)
        {
            DecisionHits++;
            return ahead;
        }
        var result = DecideCore(settings, state, condition, plan, planIndex, default);
        Remember(key, result);
        return result;
    }

    private CraftPlan DecideCore(SimSettings settings, SimulationState state, Condition condition, CraftPlan? plan, int planIndex, CancellationToken abort)
    {
        if (condition == Condition.Normal)
            return Solve(settings, state, DecisionTimeBudget, abort);

        var solver = SolverFor(settings);
        if (!solver.IsPrepared)
            solver.Prepare(state); // first use of these settings: build the bound tables
        abort.ThrowIfCancellationRequested();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var preferred = plan != null && planIndex < plan.Actions.Count ? plan.Actions[planIndex] : (SolverAction?)null;
        Value? best = null;

        // 0. starting point: the current plan, continued under the real condition (no solving needed)
        if (preferred is { } p && settings.IsActionAllowed(p) && Simulator.TryUseAction(state, p, condition, settings, out var planChild))
        {
            var tail = plan!.Actions.Skip(planIndex + 1).ToList();
            if (SimulationState.TryFromMacro(settings, tail, out var planFinal, out _, planChild) && planFinal.Progress >= settings.MaxProgress)
                best = new Value(p, tail, Math.Min(planFinal.Quality, settings.MaxQuality), 1 + tail.Count,
                    p.TimeCost() + tail.Sum(a => a.TimeCost()));
        }

        // 1. every possible action under the real condition, rated with cheap optimistic bounds
        var candidates = new List<(SolverAction Action, SimulationState Child, bool Exact, int Quality, int Steps, int Duration)>();
        foreach (var action in CraftActionInfo.All)
        {
            if (action is SolverAction.RapidSynthesis or SolverAction.HastyTouch or SolverAction.DaringTouch)
                continue; // success chance < 100 %
            if (!settings.IsActionAllowed(action) || !Simulator.TryUseAction(state, action, condition, settings, out var child))
                continue;
            if (child.Progress >= settings.MaxProgress)
            {
                candidates.Add((action, child, true, Math.Min(child.Quality, settings.MaxQuality), StepCount(action), action.TimeCost()));
                continue;
            }
            if (child.Durability == 0 || solver.Bounds(child) is not { } bounds)
                continue;
            candidates.Add((action, child, false, bounds.QualityUpperBound, StepCount(action) + bounds.StepsLowerBound, action.TimeCost()));
        }

        // 2. branch and bound: solve exactly in the order of the bounds, each solve only searching for rotations that
        //    beat the best one so far; stop as soon as no remaining bound can beat it
        candidates.Sort((a, b) =>
            a.Quality != b.Quality ? b.Quality.CompareTo(a.Quality)
            : a.Steps != b.Steps ? a.Steps.CompareTo(b.Steps)
            : (b.Action == preferred).CompareTo(a.Action == preferred));
        foreach (var c in candidates)
        {
            abort.ThrowIfCancellationRequested();
            if (best is { } b && (c.Quality < b.Quality || (c.Quality == b.Quality && c.Steps >= b.Steps)))
                break;
            if (best != null && clock.Elapsed > DecisionTimeBudget)
            {
                Svc.Log?.Debug($"Entscheidung nach {clock.Elapsed.TotalSeconds:F1} s mit der besten bisherigen Lösung beendet.");
                break;
            }
            Value value;
            if (c.Exact)
            {
                value = new Value(c.Action, [], c.Quality, c.Steps, c.Duration);
            }
            else
            {
                SolveResult tail;
                try
                {
                    (ushort, int)? mustBeat = best is { } bb ? ((ushort)bb.Quality, bb.Steps - StepCount(c.Action)) : null;
                    // the time budget also holds inside a search: afterwards it keeps the best rotation found so far
                    var left = DecisionTimeBudget - clock.Elapsed;
                    tail = solver.Solve(c.Child, mustBeat, left > TimeSpan.Zero ? left : TimeSpan.Zero, abort);
                }
                catch (NoSolutionException)
                {
                    continue; // cannot beat the best so far
                }
                value = new Value(c.Action, tail.Actions, Math.Min((int)tail.Quality, settings.MaxQuality),
                    1 + tail.Actions.Count, c.Duration + tail.Duration);
            }
            if (best == null || IsBetter(value, best, preferred))
                best = value;
        }
        if (best == null)
            throw new NoSolutionException("Für diesen Zustand gibt es keine Aktion mehr, die den Craft abschließt.");

        var actions = new List<SolverAction> { best.Action };
        actions.AddRange(best.Tail);
        Simulator.TryUseAction(state, best.Action, condition, settings, out var afterFirst);
        SimulationState.TryFromMacro(settings, actions.Skip(1), out var final, out _, afterFirst);
        var result = new SolveResult(actions, final, final.Quality, final.Quality >= settings.MaxQuality, actions.Count,
            actions.Sum(a => a.TimeCost()), clock.Elapsed, 0);
        var states = new List<SimulationState> { state };
        var s = afterFirst;
        foreach (var a in actions.Skip(1))
        {
            states.Add(s);
            Simulator.TryUseAction(s, a, Condition.Normal, settings, out s);
        }
        return new CraftPlan { Settings = settings, Result = result, StatesBefore = states };
    }

    /// <summary>After this time a decision takes the best rotation found so far (only matters early in long crafts).</summary>
    public static readonly TimeSpan DecisionTimeBudget = TimeSpan.FromSeconds(3);

    /// <summary>Like the solver's search, every action counts as one step.</summary>
    private static int StepCount(SolverAction action) => 1;

    private sealed record Value(SolverAction Action, IReadOnlyList<SolverAction> Tail, int Quality, int Steps, int Duration);

    private static bool IsBetter(Value a, Value b, SolverAction? preferred)
    {
        if (a.Quality != b.Quality)
            return a.Quality > b.Quality;
        if (a.Steps != b.Steps)
            return a.Steps < b.Steps;
        if (a.Duration != b.Duration)
            return a.Duration < b.Duration;
        return a.Action == preferred && b.Action != preferred;
    }

    private static CraftPlan Rebase(CraftPlan plan, int index)
    {
        if (index == 0)
            return plan;
        var actions = plan.Actions.Skip(index).ToList();
        var r = plan.Result;
        var result = r with { Actions = actions, Steps = actions.Count, Duration = actions.Sum(a => a.TimeCost()) };
        return new CraftPlan { Settings = plan.Settings, Result = result, StatesBefore = plan.StatesBefore.Skip(index).ToList() };
    }

    public void Dispose()
    {
        FlushPlans();
        CancelLookAhead();
        _cts.Cancel();
        lock (_lock)
            _solvers.Clear();
        _cts.Dispose();
    }
}
