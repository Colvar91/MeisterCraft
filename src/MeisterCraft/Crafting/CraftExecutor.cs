using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using MeisterCraft.Data;
using MeisterCraft.Game;
using MeisterCraft.Solver.Simulation;
using MeisterCraft.Solver.Solver;
using SolverAction = MeisterCraft.Solver.Simulation.CraftAction;

namespace MeisterCraft.Crafting;

public enum JobOrigin
{
    Manual,
    Intermediate,
    Mission,
    Ice,
}

/// <summary>One queue entry: craft a recipe n times.</summary>
public sealed class CraftJob
{
    public required RecipeInfo Recipe { get; init; }
    public required int Total { get; set; }
    public required JobOrigin Origin { get; init; }
    public int Done { get; set; }
    public int Failed { get; set; }

    /// <summary>Finished crafts that reached the target quality (100 %).</summary>
    public int AtTarget { get; set; }
    public bool ChainResolved { get; set; }
    public CraftJob? Parent { get; init; }

    public int Remaining => Math.Max(0, Total - Done);

    /// <summary>The order this job belongs to (itself, or the job its intermediate material is for).</summary>
    public CraftJob Root => Parent?.Root ?? this;

    /// <summary>On the order (<see cref="Root"/>): when its first craft started.</summary>
    public DateTime? StartedAt { get; set; }

    /// <summary>Seconds per craft according to the job's rotation (before calibration); null while it is not known.</summary>
    public double? PlanSeconds { get; set; }

    /// <summary>Average time from one finished craft of this job to the next; null before two crafts in a row.</summary>
    public double? MeasuredSeconds => _measured.Count == 0 ? null : _measured.Average();

    internal DateTime NextPlanLookup;
    private readonly Queue<double> _measured = new();

    public void AddMeasured(double seconds)
    {
        _measured.Enqueue(seconds);
        while (_measured.Count > 10)
            _measured.Dequeue();
    }

    /// <summary>0 for jobs from the user/ICE, +1 for every level of intermediate materials.</summary>
    public int Depth => Parent == null ? 0 : Parent.Depth + 1;

    public string OriginText => Origin switch
    {
        JobOrigin.Intermediate => "Vorprodukt",
        JobOrigin.Mission => "Mission",
        JobOrigin.Ice => "ICE",
        _ => "Manuell",
    };
}

/// <summary>Statistics of the current run (for the progress window).</summary>
public sealed class RunStats
{
    private readonly Queue<double> _durations = new();
    private readonly Queue<double> _craftDurations = new();

    public DateTime StartedAt { get; } = DateTime.Now;
    public DateTime? FinishedAt { get; set; }
    public int Crafts { get; set; }
    public int Failed { get; set; }
    public int AtTarget { get; set; }

    /// <summary>Orders that were given up (missing material, wrong level, …) while the rest went on.</summary>
    public int Skipped { get; set; }
    public string? LastSkip { get; set; }
    public long QualitySum { get; set; }
    public int QualityCount { get; set; }

    /// <summary>Average time from one finished craft to the next (food, repairs and solving included), last 20 crafts.</summary>
    public double AverageSeconds => _durations.Count == 0 ? 0 : _durations.Average();

    public void AddDuration(double seconds)
    {
        _durations.Enqueue(seconds);
        while (_durations.Count > 20)
            _durations.Dequeue();
    }

    /// <summary>Average length of the synthesis itself (start to last action), last 20 crafts.</summary>
    public double AverageCraftSeconds => _craftDurations.Count == 0 ? 0 : _craftDurations.Average();

    /// <summary>Length of the last synthesis (0 before the first one).</summary>
    public double LastCraftSeconds { get; private set; }

    public void AddCraftDuration(double seconds)
    {
        LastCraftSeconds = seconds;
        _craftDurations.Enqueue(seconds);
        while (_craftDurations.Count > 20)
            _craftDurations.Dequeue();
    }
}

public enum ExecutorPhase
{
    Idle,
    Preparing,
    Solving,
    Starting,
    Crafting,
    Deciding,
    WaitingAction,
    AfterAction,
    Finishing,
}

/// <summary>
/// Works through the craft queue: switches the job, keeps food/potions/manuals up, opens the recipe (normal or Cosmic
/// notebook), starts the synthesis and executes the solver's actions. After every action the real game state
/// (progress, quality, durability, CP, condition) is compared with the plan; on any difference or a special condition
/// the rest of the craft is solved again.
/// </summary>
public sealed class CraftExecutor : IDisposable
{
    private const string ChatPrefix = "[MeisterCraft] ";
    private readonly Configuration _config;
    private readonly SolverService _solver;
    private readonly ConsumableManager _consumables;
    private readonly List<CraftJob> _queue = new();
    private readonly Lock _lock = new();

    // timing
    private DateTime _waitUntil;
    private DateTime _phaseStarted;

    // preparation
    private int _openAttempts;
    private int _cosmicIndex;
    private int _materialChecks;
    private readonly Dictionary<uint, int> _consumableAttempts = new();
    private readonly HashSet<uint> _consumableWarned = new();
    private Task<CraftPlan>? _solveTask;
    private CraftPlan? _initialPlan;
    private ushort _initialQuality;

    // synthesis
    private CraftJob? _craftJob; // the order the running synthesis belongs to (it may be removed from the queue meanwhile)
    private int _startAttempts;
    private SimSettings? _settings;
    private CraftPlan? _plan;
    private int _planIndex;
    private SimulationState _state;
    private SimulationState _predicted;
    private Condition _condition;
    private SolverAction _pendingAction;
    private int _lastStep;
    private bool _sawExecuting;
    private DateTime _actionSentAt;
    private int _actionRetries;
    private int _useActionFailures;
    private Task<CraftPlan>? _decideTask;
    private int _cpWaits;

    // taking over a synthesis again after a stop or an error
    private bool _openSynthesis; // the synthesis window belongs to the craft described by _craftJob, _settings and _state
    private bool _actionPending; // an action was sent, its result is not in _state yet
    private int _synthesisErrors;
    private bool _openSynthesisWarned;

    // run statistics, repairs
    private DateTime? _lastCraftEnd;
    private CraftJob? _lastCraftJob;
    private int _repairAttempts;
    private bool _repairWarned;
    private DateTime _repairClickedAt;

    public CraftExecutor(Configuration config, SolverService solver, ConsumableManager consumables)
    {
        _config = config;
        _solver = solver;
        _consumables = consumables;
        Svc.Framework.Update += OnUpdate;
    }

    public bool Running { get; private set; }
    public ExecutorPhase Phase { get; private set; }
    public string Status { get; private set; } = "Bereit";
    public string? LastError { get; private set; }
    public bool StopRequested { get; private set; }

    /// <summary>Statistics of the current (or last) run.</summary>
    public RunStats Run { get; private set; } = new();

    /// <summary>Set by "pause after this craft": the executor stops as soon as the running synthesis is finished.</summary>
    public bool PauseRequested { get; private set; }

    /// <summary>Simulated state and settings of the running synthesis (for the UI).</summary>
    public SimulationState CurrentState => _state;
    public SimSettings? CurrentSettings => _settings;
    /// <summary>
    /// The current craft has reached full progress, but is counted only when the game has closed the synthesis
    /// window. Displays add it already, so bars reach the end together with the craft.
    /// </summary>
    public bool CraftCompleting => Phase == ExecutorPhase.Finishing && _settings != null && _state.Progress >= _settings.MaxProgress;

    /// <summary>Finished crafts of <paramref name="job"/> for displays, including the craft that is completing right now.</summary>
    public int DisplayDone(CraftJob job) => Math.Min(job.Total, job.Done + (CraftCompleting && job == _craftJob ? 1 : 0));

    /// <summary>Finished and total crafts of the whole queue for displays (see <see cref="DisplayDone"/>).</summary>
    public (int Done, int Total) QueueProgress()
    {
        var queue = Queue;
        return (queue.Sum(DisplayDone), queue.Sum(j => j.Total));
    }

    /// <summary>When the running synthesis was started (null between crafts).</summary>
    public DateTime? CraftStartedAt { get; private set; }

    /// <summary>When the running synthesis reached its end, or when it was stopped (null while it runs).</summary>
    public DateTime? CraftEndedAt { get; private set; }

    /// <summary>Time the current synthesis has taken so far (stands still once it is finished or stopped).</summary>
    public TimeSpan? CraftElapsed => CraftStartedAt is { } s ? (CraftEndedAt ?? DateTime.Now) - s : null;

    // ------------------------------------------------------------------ time estimates

    // Measured in game (Cosmic crafts through ICE, 150 ms extra delay per action): about 5.5 s per craft plus 2.05 s for
    // every synthesis/touch action and 1.25 s for every buff, the extra delay included. Crafts of the run correct it.
    private const double CraftBaseSeconds = 5.5, StepSeconds = 2.05, BuffSeconds = 1.25, MeasuredDelayMs = 150;
    private double _timeFactor = 1.0;

    /// <summary>Seconds one craft with these actions takes according to the model (before the run's correction).</summary>
    public double ModelSeconds(IReadOnlyList<SolverAction> actions) =>
        CraftBaseSeconds + actions.Sum(a => a.TimeCost() == 2 ? BuffSeconds : StepSeconds) +
        actions.Count * (_config.ActionDelayMs - MeasuredDelayMs) / 1000.0;

    /// <summary>Estimated seconds for one craft with this rotation, corrected by how long the crafts so far took.</summary>
    public double EstimateCraftSeconds(CraftPlan plan) => ModelSeconds(plan.Actions) * _timeFactor;

    /// <summary>
    /// Estimated seconds for one craft of a recipe from the rotation stored for it with the current stats; null if
    /// there is none yet (or the recipe is for another job than the current one, whose stats are unknown).
    /// </summary>
    public double? RecipeCraftSeconds(RecipeInfo recipe) => StoredActions(recipe) is { } actions ? ModelSeconds(actions) * _timeFactor : null;

    private IReadOnlyList<SolverAction>? StoredActions(RecipeInfo recipe)
    {
        var stats = PlayerStats.Current(_config);
        if (stats == null || stats.JobId != recipe.JobId)
            return null;
        return _solver.CachedPlan(_solver.BuildSettings(recipe, stats, 0))?.Actions;
    }

    /// <summary>
    /// Estimated time for an order of <paramref name="crafts"/> crafts plus its intermediate materials. Per craft from
    /// <paramref name="rotation"/> (just solved) or the rotation stored for the recipe; intermediates from theirs, else
    /// like the main craft. Null while no rotation is known.
    /// </summary>
    public TimeSpan? OrderEstimate(RecipeInfo recipe, int crafts, MaterialPlan? plan, CraftPlan? rotation = null)
    {
        var perCraft = rotation != null ? EstimateCraftSeconds(rotation) : RecipeCraftSeconds(recipe);
        if (perCraft is not { } per)
            return null;
        var seconds = crafts * per;
        if (plan != null)
            foreach (var line in plan.Intermediates.Where(l => l.Crafts > 0))
                seconds += line.Crafts * (line.CraftedWith != null ? RecipeCraftSeconds(line.CraftedWith) ?? per : per);
        return TimeSpan.FromSeconds(seconds);
    }

    /// <summary>Estimated seconds per craft of a job: measured crafts of it, else its rotation, else the others' average.</summary>
    public double CraftSeconds(CraftJob job)
    {
        if (job.MeasuredSeconds is { } measured)
            return measured;
        if (job.PlanSeconds == null && DateTime.Now >= job.NextPlanLookup)
        {
            job.NextPlanLookup = DateTime.Now.AddSeconds(5);
            if (StoredActions(job.Recipe) is { } actions)
                job.PlanSeconds = ModelSeconds(actions);
        }
        if (job.PlanSeconds is { } planned)
            return planned * _timeFactor;
        var known = Queue.Where(j => j != job && (j.MeasuredSeconds != null || j.PlanSeconds != null))
            .Select(j => j.MeasuredSeconds ?? j.PlanSeconds!.Value * _timeFactor).ToList();
        return known.Count > 0 ? known.Average() : Run.AverageSeconds > 0 ? Run.AverageSeconds : 30;
    }

    /// <summary>
    /// Time left for the order <paramref name="job"/> belongs to (all its crafts, intermediate materials included), the
    /// time it has taken so far and its number of crafts. The craft being worked on counts as partly done, so the time
    /// left goes down continuously while MeisterCraft crafts. Null when the order is no longer in the queue.
    /// </summary>
    public (TimeSpan Left, TimeSpan Taken, int Crafts)? OrderTime(CraftJob job)
    {
        var root = job.Root;
        var jobs = Queue.Where(j => j.Root == root).ToList();
        if (jobs.Count == 0)
            return null;
        var left = jobs.Sum(j => j.Remaining * CraftSeconds(j));
        var current = CurrentJob;
        if (Running && current != null && current.Root == root)
        {
            var since = _lastCraftEnd is { } end && _lastCraftJob?.Root == root ? end : CraftStartedAt;
            if (since is { } s)
                left -= Math.Min(CraftSeconds(current) * 0.97, (DateTime.Now - s).TotalSeconds);
        }
        var taken = root.StartedAt is { } started ? DateTime.Now - started : TimeSpan.Zero;
        return (TimeSpan.FromSeconds(Math.Max(0, left)), taken, jobs.Sum(j => j.Total));
    }

    public bool InSynthesis => Phase is ExecutorPhase.Starting or ExecutorPhase.Crafting or ExecutorPhase.Deciding or ExecutorPhase.WaitingAction or ExecutorPhase.AfterAction;

    /// <summary>Crafts still to do in the whole queue.</summary>
    public int RemainingCrafts
    {
        get
        {
            lock (_lock)
                return _queue.Sum(j => j.Remaining);
        }
    }

    /// <summary>Estimated time until the queue is done (null until the first craft is measured).</summary>
    public TimeSpan? EstimatedRemaining => Run.AverageSeconds > 0 ? TimeSpan.FromSeconds(Run.AverageSeconds * RemainingCrafts) : null;

    /// <summary>The plan of the current craft (for the UI).</summary>
    public CraftPlan? CurrentPlan => _plan;
    public int CurrentPlanIndex => _planIndex;
    public Condition CurrentCondition => _condition;

    /// <summary>True while crafting or while jobs are waiting (what ICE asks through "Artisan.IsBusy").</summary>
    public bool IsBusy => Running || Phase != ExecutorPhase.Idle;

    public IReadOnlyList<CraftJob> Queue
    {
        get
        {
            lock (_lock)
                return _queue.ToList();
        }
    }

    public CraftJob? CurrentJob
    {
        get
        {
            lock (_lock)
                return _queue.FirstOrDefault(j => j.Remaining > 0);
        }
    }

    // ------------------------------------------------------------------ queue control

    public CraftJob? Enqueue(uint recipeId, int count, JobOrigin origin, bool start = true)
    {
        var recipe = GameData.GetRecipe(recipeId);
        if (recipe == null || count <= 0)
            return null;
        CraftJob job;
        lock (_lock)
        {
            var existing = _queue.LastOrDefault(j => j.Recipe.RowId == recipeId && j.Origin == origin && j.Parent == null && j.Remaining > 0);
            if (existing != null && existing == _queue.LastOrDefault())
            {
                existing.Total += count;
                existing.ChainResolved = false; // the additional crafts need intermediates too
                job = existing;
            }
            else
            {
                job = new CraftJob { Recipe = recipe, Total = count, Origin = origin };
                _queue.Add(job);
            }
        }
        if (start)
            Start();
        return job;
    }

    /// <summary>
    /// "Artisan.CraftItem": ICE asks for the number of crafts that are still missing, so the amount replaces what is left
    /// of an earlier request instead of being added to it.
    /// </summary>
    public void EnqueueForIce(uint recipeId, int count)
    {
        var recipe = GameData.GetRecipe(recipeId);
        if (recipe == null || count <= 0)
        {
            Svc.Log.Warning($"ICE-Auftrag ignoriert: Rezept {recipeId}, Menge {count}.");
            return;
        }
        lock (_lock)
        {
            // left over from a stopped or failed run: ICE asks again for everything it still needs
            if (!Running)
                foreach (var stale in _queue.Where(j => j.Origin == JobOrigin.Ice).ToList())
                    Remove(stale);
            var existing = _queue.FirstOrDefault(j => j.Recipe.RowId == recipeId && j.Origin == JobOrigin.Ice && j.Remaining > 0);
            if (existing == null)
            {
                _queue.Add(new CraftJob { Recipe = recipe, Total = count, Origin = JobOrigin.Ice });
            }
            else
            {
                if (existing.Done + count > existing.Total)
                    existing.ChainResolved = false; // the additional crafts need intermediates too
                existing.Total = existing.Done + count;
            }
        }
        Start();
    }

    public void Remove(CraftJob job)
    {
        lock (_lock)
        {
            _queue.Remove(job);
            _queue.RemoveAll(j => IsIntermediateOf(j, job));
        }
    }

    private static bool IsIntermediateOf(CraftJob job, CraftJob of)
    {
        for (var p = job.Parent; p != null; p = p.Parent)
            if (p == of)
                return true;
        return false;
    }

    public void ClearQueue()
    {
        lock (_lock)
            _queue.Clear();
    }

    public void Start()
    {
        if (Running)
            return;
        if (Run.FinishedAt != null || (Run.Crafts == 0 && Run.Failed == 0))
            Run = new RunStats();
        Running = true;
        StopRequested = false;
        PauseRequested = false;
        LastError = null;
        _lastCraftEnd = null;
        _repairAttempts = 0;
        _repairWarned = false;
        _repairClickedAt = default;
        _openAttempts = 0;
        _materialChecks = 0;
        _startAttempts = 0;
        _consumableAttempts.Clear();
        _consumableWarned.Clear();
        if (Phase == ExecutorPhase.Idle)
            SetPhase(ExecutorPhase.Preparing, "Starte");
    }

    /// <summary>Stops after the current action. A running synthesis is left open (finish it by hand).</summary>
    public void Stop(bool clearQueue = false)
    {
        if (Running || Phase != ExecutorPhase.Idle)
            Svc.Log.Info($"Gestoppt in Phase {Phase}{(clearQueue ? ", Warteschlange geleert" : "")}.");
        Running = false;
        StopRequested = clearQueue;
        _solveTask = null;
        _decideTask = null;
        _solver.CancelLookAhead();
        _solver.Pin(null);
        if (CraftStartedAt != null)
            CraftEndedAt ??= DateTime.Now;
        if (clearQueue)
            ClearQueue();
        SetPhase(ExecutorPhase.Idle, "Gestoppt");
    }

    /// <summary>Finishes the running synthesis, then pauses (Start continues). Pauses at once between crafts.</summary>
    public void PauseAfterCurrentCraft()
    {
        if (!Running)
            return;
        if (InSynthesis || Phase == ExecutorPhase.Finishing)
        {
            PauseRequested = true;
            Status = "Pausiert nach diesem Craft";
            return;
        }
        Pause();
    }

    private void Pause()
    {
        Svc.Log.Info("Pausiert.");
        PauseRequested = false;
        Running = false;
        _solveTask = null;
        SetPhase(ExecutorPhase.Idle, "Pausiert");
        Chat("Pausiert. Mit „Fortsetzen“ geht es weiter.");
    }

    /// <summary>Called by ICE through "Artisan.SetStopRequest".</summary>
    public void RequestStop(bool stop)
    {
        if (stop)
            Stop(true);
        else
            StopRequested = false;
    }

    // ------------------------------------------------------------------ main loop

    private void OnUpdate(IFramework framework)
    {
        if (!Running && Phase == ExecutorPhase.Idle)
        {
            // finished by hand while we were stopped: nothing to take over any more
            if (_openSynthesis && GameUi.ReadSynthesis() == null)
                _openSynthesis = false;
            return;
        }
        if (DateTime.Now < _waitUntil)
            return;
        try
        {
            Tick();
        }
        catch (Exception e)
        {
            Svc.Log.Error(e, "CraftExecutor");
            Fail($"Interner Fehler: {e.Message}");
        }
    }

    private void Tick()
    {
        switch (Phase)
        {
            case ExecutorPhase.Idle:
            case ExecutorPhase.Preparing:
                if (!Running)
                {
                    SetPhase(ExecutorPhase.Idle, "Bereit");
                    return;
                }
                Prepare();
                break;
            case ExecutorPhase.Solving:
                TickSolving();
                break;
            case ExecutorPhase.Starting:
                TickStarting();
                break;
            case ExecutorPhase.Crafting:
                TickCrafting();
                break;
            case ExecutorPhase.Deciding:
                TickDeciding();
                break;
            case ExecutorPhase.WaitingAction:
                TickWaitingAction();
                break;
            case ExecutorPhase.AfterAction:
                TickAfterAction();
                break;
            case ExecutorPhase.Finishing:
                TickFinishing();
                break;
        }
    }

    // ------------------------------------------------------------------ preparation

    private void Prepare()
    {
        var job = CurrentJob;
        if (job == null)
        {
            lock (_lock)
                _queue.RemoveAll(j => j.Remaining == 0);
            Running = false;
            Run.FinishedAt = DateTime.Now;
            var skipped = Run.Skipped > 0 ? $" {Run.Skipped} übersprungen." : "";
            SetPhase(ExecutorPhase.Idle, Run.Skipped > 0 ? $"Fertig, {Run.Skipped} übersprungen" : "Alle Aufträge erledigt");
            Svc.Log.Info($"Warteschlange fertig: {Run.Crafts} Crafts, {Run.Failed} fehlgeschlagen, {Run.Skipped} übersprungen.");
            var took = Run.FinishedAt.Value - Run.StartedAt;
            Chat((Run.Crafts > 0 ? $"Alle Aufträge erledigt: {Run.Crafts} Crafts in {took:h\\:mm\\:ss}, davon {Run.AtTarget}× Zielqualität." : "Alle Aufträge erledigt.") + skipped);
            return;
        }
        var recipe = job.Recipe;

        if (GameUi.ReadSynthesis() is { } open)
        {
            if (GameUi.IsExecutingAction)
                Wait(250, "Warte");
            else if (CanResume(open))
                Resume(open);
            else
            {
                const string hint = "Warte auf die offene Synthese – bitte von Hand zu Ende craften.";
                if (!_openSynthesisWarned)
                {
                    _openSynthesisWarned = true;
                    Svc.Log.Warning(hint);
                    Chat(hint, true);
                }
                Wait(500, hint);
            }
            return;
        }
        _openSynthesis = false;
        _openSynthesisWarned = false;

        if (_config.CraftIntermediates && !job.ChainResolved && job.Depth < 5)
        {
            job.ChainResolved = true;
            if (ResolveIntermediates(job))
                return; // intermediates come first
        }

        if (GameUi.IsBusyElsewhere)
        {
            Wait(500, "Warte (Kampf, Ladebildschirm, Reittier)");
            return;
        }

        var stats = PlayerStats.Current(_config);
        if (stats == null)
        {
            Wait(500, "Warte auf Charakterdaten");
            return;
        }

        // 0. gear condition and inventory space (long runs)
        if (_config.AutoRepair && !HandleRepair())
            return;
        if (_config.StopWhenInventoryFull && GameUi.FreeBagSlots == 0)
        {
            Fail("Inventar voll – bitte Platz schaffen und dann fortsetzen.");
            return;
        }

        // 1. job
        if (stats.JobId != recipe.JobId)
        {
            if (GameUi.IsCraftingStance)
            {
                GameUi.CloseCraftingLog();
                Wait(1000, "Schließe Rezeptbuch für Jobwechsel");
                return;
            }
            if (!_config.AutoSwitchGearset)
            {
                Fail($"Falscher Job: {recipe.JobAbbreviation} wird benötigt (automatischer Wechsel ist aus).");
                return;
            }
            var gearset = GameUi.FindGearset(recipe.JobId);
            if (gearset < 0)
            {
                Fail($"Kein Ausrüstungsset für {recipe.JobAbbreviation} gefunden.");
                return;
            }
            GameUi.EquipGearset(gearset);
            Wait(1500, $"Wechsle zu {recipe.JobAbbreviation}");
            return;
        }

        if (!recipe.IsCosmic && stats.Level < recipe.ClassJobLevel)
        {
            SkipJob(job, $"{recipe.ItemName}: Stufe {recipe.ClassJobLevel} benötigt (du hast {stats.Level}).");
            return;
        }

        // 2. food, potion, manuals
        if (!HandleConsumables(job))
            return;

        // 3. recipe
        if (!OpenRecipe(recipe))
            return;

        // 4. materials. The game fills only NQ items on its own: HQ-only materials (e.g. a Cosmic intermediate crafted
        //    in the step before) are assigned here.
        var materials = GameUi.SelectedRecipeMaterials();
        if (materials == null || materials.Any(m => m.Assigned < m.Amount))
        {
            var enough = materials != null && materials.All(m => m.Available >= m.Amount);
            if (++_materialChecks <= 8)
            {
                if (enough)
                    GameUi.AssignMaterials(direct: _materialChecks > 3);
                Wait(400, enough ? "Wähle Material" : "Prüfe Materialien");
                return;
            }
            _materialChecks = 0;
            var missing = materials?.Where(m => m.Available < m.Amount).Select(m => $"{GameData.ItemName(m.ItemId)} {m.Available}/{m.Amount}") ?? [];
            SkipJob(job, $"{recipe.ItemName}: nicht genug Material" + (missing.Any() ? $" ({string.Join(", ", missing)})." : "."));
            return;
        }
        _materialChecks = 0;
        var hqCounts = recipe.Ingredients.Select(i => materials.Where(m => m.ItemId == i.ItemId).Sum(m => m.AssignedHq)).ToList();

        // 5. solve (cached per stats + recipe). Cosmic: Stellar Steady Hand charges are shared by the whole mission.
        SimSettings? settings;
        if (recipe.IsCosmic)
        {
            var charges = CosmicData.StellarSteadyHandCharges();
            var items = CosmicData.ItemsSharingCharges(recipe.RowId);
            var iqCosmic = InitialQuality(recipe, stats, hqCounts);
            settings = _solver.CosmicSettings(recipe, stats, charges, items, iqCosmic);
            if (settings == null)
            {
                _initialPlan = null;
                _initialQuality = iqCosmic;
                _solveTask = _solver.SolveCosmicAsync(recipe, stats, charges, items, iqCosmic);
                SetPhase(ExecutorPhase.Solving, $"Berechne Rotation für {recipe.ItemName} (verteile {charges} Ladungen auf {items} Stück)");
                return;
            }
        }
        else
        {
            settings = _solver.BuildSettings(recipe, stats, 0);
        }
        var iq = settings.MaxQuality > 0 ? GameData.InitialQuality(recipe, settings.MaxQuality, hqCounts) : (ushort)0;
        if (_initialPlan == null || _initialPlan.Settings != settings || _initialQuality != iq)
        {
            _initialQuality = iq;
            _initialPlan = _solver.CachedPlan(settings, iq);
            if (_initialPlan == null)
            {
                _solveTask = _solver.SolveAsync(settings, SimulationState.Initial(settings, iq), $"Rotation für {recipe.ItemName}");
                SetPhase(ExecutorPhase.Solving, $"Berechne Rotation für {recipe.ItemName}");
                return;
            }
        }

        // 6. start
        _settings = settings;
        _craftJob = job;
        if (_config.LookAhead && settings.MaxQuality > 0)
            _solver.WarmUp(settings, SimulationState.Initial(settings, iq));
        if (!GameUi.StartSynthesis())
        {
            Wait(500, "Starte Synthese");
            return;
        }
        CraftStartedAt = DateTime.Now;
        CraftEndedAt = null;
        job.Root.StartedAt ??= CraftStartedAt;
        if (_initialPlan != null)
            job.PlanSeconds = ModelSeconds(_initialPlan.Actions);
        SetPhase(ExecutorPhase.Starting, $"Starte {recipe.ItemName} ({job.Done + 1}/{job.Total})");
        _waitUntil = DateTime.Now.AddMilliseconds(300);
    }

    /// <summary>True if the open synthesis is the one we started and it has not failed too often.</summary>
    private bool CanResume(SynthesisStep s) =>
        _openSynthesis && _synthesisErrors < 3 && _craftJob != null && _settings != null &&
        s.MaxProgress == _settings.MaxProgress && s.MaxDurability == _settings.MaxDurability && s.Step >= _lastStep;

    /// <summary>Continues a synthesis that was left open by a stop or an error.</summary>
    private void Resume(SynthesisStep s)
    {
        CraftStartedAt ??= DateTime.Now;
        CraftEndedAt = null; // the clock goes on (the pause counts as part of the craft)
        // the order may have been replaced meanwhile (ICE asked again)
        var queue = Queue;
        if (!queue.Contains(_craftJob!))
            _craftJob = queue.FirstOrDefault(j => j.Recipe.RowId == _craftJob!.Recipe.RowId && j.Remaining > 0) ?? _craftJob;
        // the last action may have gone through after all
        if (_actionPending && (s.Step != _lastStep || BuffVisible(_pendingAction)))
            _state = _predicted;
        _actionPending = false;
        _plan = null;
        _planIndex = 0;
        _useActionFailures = 0;
        _solver.Pin(_settings);
        Svc.Log.Info($"Offene Synthese übernommen: {_craftJob!.Recipe.ItemName}, Schritt {s.Step}.");
        Chat($"Mache mit der offenen Synthese weiter ({_craftJob.Recipe.ItemName}).");
        SetPhase(ExecutorPhase.Crafting, "Synthese läuft");
    }

    private bool HandleRepair()
    {
        var condition = GameUi.MinGearCondition();
        if (condition > _config.RepairThresholdPercent)
        {
            if (_repairAttempts > 0)
            {
                Chat($"Ausrüstung repariert ({condition} %).");
                _repairAttempts = 0;
            }
            if (GameUi.IsReady("Repair"))
            {
                GameUi.CloseAddon("Repair");
                Wait(500, "Schließe Reparaturfenster");
                return false;
            }
            return true;
        }
        if (_repairAttempts >= 3 || GameUi.DarkMatterCount == 0)
        {
            if (!_repairWarned)
            {
                _repairWarned = true;
                GameUi.CloseAddon("Repair");
                var msg = GameUi.DarkMatterCount == 0
                    ? $"Ausrüstung bei {condition} %, aber keine Dunkle Materie im Inventar."
                    : $"Ausrüstung bei {condition} % konnte nicht selbst repariert werden (Stufe zu niedrig?).";
                if (_config.StopWhenRepairFails)
                {
                    Fail(msg + " Angehalten.");
                    return false;
                }
                Chat(msg + " Es geht ohne Reparatur weiter.", true);
            }
            return true;
        }
        if (GameUi.IsCraftingStance)
        {
            GameUi.CloseCraftingLog();
            Wait(1200, "Schließe Rezeptbuch für die Reparatur");
            return false;
        }
        if (GameUi.IsReady("SelectYesno"))
        {
            // only the confirmation of our own "Repair All" is answered; any other question is the player's
            if ((DateTime.Now - _repairClickedAt).TotalSeconds >= 5)
            {
                Wait(500, "Warte, bis der offene Dialog beantwortet ist");
                return false;
            }
            _repairClickedAt = default;
            GameUi.ConfirmYesNo();
            Wait(2500, "Repariere Ausrüstung");
            return false;
        }
        if (GameUi.IsReady("Repair"))
        {
            _repairAttempts++;
            _repairClickedAt = DateTime.Now;
            GameUi.ClickRepairAll();
            Wait(1000, "Repariere Ausrüstung");
            return false;
        }
        GameUi.OpenRepairWindow();
        Wait(1000, $"Ausrüstung bei {condition} % – öffne Reparatur");
        return false;
    }

    private bool HandleConsumables(CraftJob job)
    {
        var needs = _consumables.Needed(job.Recipe.RowId);
        foreach (var id in _consumableAttempts.Keys.ToList())
            if (needs.All(n => n.ItemId != id))
                _consumableAttempts.Remove(id); // buff is active now
        foreach (var need in needs)
        {
            if (need.InInventory && _consumableAttempts.GetValueOrDefault(need.ItemId) < 3)
                continue;
            if (_consumableWarned.Add(need.ItemId))
            {
                Chat(need.InInventory ? $"{need.Name} konnte nicht benutzt werden." : $"{need.Name} ist nicht im Inventar.");
                if (!_config.ContinueWithoutConsumables)
                {
                    Fail($"{need.Name} fehlt – angehalten (Einstellung „Ohne Verbrauchsgüter weitermachen“ ist aus).");
                    return false;
                }
            }
        }
        var usable = needs.FirstOrDefault(n => n.InInventory && _consumableAttempts.GetValueOrDefault(n.ItemId) < 3);
        if (usable == null)
            return true;

        if (GameUi.IsCraftingStance)
        {
            GameUi.CloseCraftingLog();
            Wait(1200, $"Schließe Rezeptbuch, um {usable.Name} zu benutzen");
            return false;
        }
        if (Svc.Condition[ConditionFlag.Crafting] || GameUi.AnimationLock > 0)
        {
            Wait(250, "Warte");
            return false;
        }
        _consumableAttempts[usable.ItemId] = _consumableAttempts.GetValueOrDefault(usable.ItemId) + 1;
        if (GameUi.UseItem(usable.ItemId, usable.Hq))
            Chat($"Benutze {usable.Name}.");
        Wait(2500, $"Benutze {usable.Name}");
        return false;
    }

    /// <summary>Starting quality from the assigned HQ materials (0 if quality does not matter for the recipe).</summary>
    private static ushort InitialQuality(RecipeInfo recipe, CrafterStats stats, IReadOnlyList<int> hqCounts)
    {
        if (!recipe.QualityMatters || hqCounts.All(c => c == 0))
            return 0;
        var values = GameData.GetRecipeValues(recipe.RowId, stats.Level, stats.Craftsmanship, stats.Control);
        return GameData.InitialQuality(recipe, values.MaxQuality, hqCounts);
    }

    private bool OpenRecipe(RecipeInfo recipe)
    {
        var selected = GameUi.SelectedRecipeId;
        if (!recipe.IsCosmic)
        {
            if (GameUi.IsReady(GameUi.RecipeNoteAddon) && selected == recipe.RowId)
            {
                _openAttempts = 0;
                return true;
            }
            if (++_openAttempts > 12)
            {
                _openAttempts = 0;
                SkipJob(CurrentJob!, $"{recipe.ItemName}: Rezept konnte nicht geöffnet werden.");
                return false;
            }
            GameUi.OpenRecipe(recipe.RowId);
            Wait(800, $"Öffne Rezept {recipe.ItemName}");
            return false;
        }

        // Cosmic Exploration notebook
        if (!GameUi.IsReady(GameUi.CosmicNoteAddon))
        {
            _cosmicIndex = 0;
            if (++_openAttempts > 12)
            {
                _openAttempts = 0;
                SkipJob(CurrentJob!, $"{recipe.ItemName}: Cosmic-Rezeptbuch lässt sich nicht öffnen (Mission angenommen?).");
                return false;
            }
            GameUi.OpenRecipe(recipe.RowId);
            Wait(1000, "Öffne Cosmic-Rezeptbuch");
            return false;
        }
        _openAttempts = 0;
        if (selected == recipe.RowId)
        {
            _cosmicIndex = 0;
            return true;
        }
        if (_cosmicIndex >= Math.Max(1, GameUi.RecipeListCount))
        {
            _cosmicIndex = 0;
            SkipJob(CurrentJob!, $"{recipe.ItemName}: Rezept ist nicht im Cosmic-Rezeptbuch der aktuellen Mission.");
            return false;
        }
        GameUi.SelectCosmicRecipe(_cosmicIndex++);
        Wait(300, $"Wähle {recipe.ItemName}");
        return false;
    }

    /// <summary>Puts missing craftable ingredients in front of the job. True if anything was added.</summary>
    private bool ResolveIntermediates(CraftJob job)
    {
        // all levels at once: a material that the recipe and one of its intermediates both use is counted for both
        var order = MaterialPlanner.CraftOrder(MaterialPlanner.Plan(job.Recipe, job.Remaining, true));
        if (order.Count == 0)
            return false;
        var added = new CraftJob[order.Count];
        // users before their materials, so that every parent exists already
        for (var i = order.Count - 1; i >= 0; i--)
        {
            var line = order[i];
            bool Uses(CraftJob j) => j.Recipe.Ingredients.Any(g => g.ItemId == line.ItemId);
            var parent = Uses(job) ? job : added.Skip(i + 1).FirstOrDefault(Uses) ?? job;
            added[i] = new CraftJob { Recipe = line.CraftedWith!, Total = line.Crafts, Origin = JobOrigin.Intermediate, Parent = parent, ChainResolved = true };
        }
        lock (_lock)
        {
            var index = _queue.IndexOf(job);
            _queue.InsertRange(Math.Max(0, index), added);
        }
        Chat("Vorprodukte eingeplant: " + string.Join(", ", added.Select(j => $"{j.Total}× {j.Recipe.ItemName}")));
        return true;
    }

    private void TickSolving()
    {
        var task = _solveTask;
        if (task == null)
        {
            SetPhase(ExecutorPhase.Preparing, "");
            return;
        }
        if (!task.IsCompleted)
            return;
        _solveTask = null;
        if (task.IsFaulted || task.IsCanceled)
        {
            var msg = task.Exception?.InnerException?.Message ?? "abgebrochen";
            SkipJob(CurrentJob, $"Keine Lösung: {msg}");
            SetPhase(ExecutorPhase.Preparing, "");
            return;
        }
        _initialPlan = task.Result;
        var r = _initialPlan.Result;
        Svc.Log.Info($"Rotation: {r.Steps} Schritte, Qualität {r.Quality}/{_initialPlan.Settings.MaxQuality}, {r.Elapsed.TotalSeconds:F1} s");
        if (_initialPlan.Settings.MaxQuality > 0 && !r.ReachesTargetQuality)
            Chat($"Hinweis: Mit deinen Werten sind höchstens {r.Quality}/{_initialPlan.Settings.MaxQuality} Qualität ({100 * r.Quality / Math.Max(1, (int)_initialPlan.Settings.MaxQuality)} %) möglich.");
        SetPhase(ExecutorPhase.Preparing, "");
    }

    // ------------------------------------------------------------------ synthesis

    private void TickStarting()
    {
        var synth = GameUi.ReadSynthesis();
        if (synth == null || synth.Value.MaxProgress == 0)
        {
            if ((DateTime.Now - _phaseStarted).TotalSeconds > 8)
            {
                if (++_startAttempts >= 3)
                {
                    _startAttempts = 0;
                    var name = _craftJob!.Recipe.ItemName;
                    SkipJob(_craftJob, $"{name}: Die Synthese ließ sich dreimal nicht starten (Mindestwerte des Rezepts erfüllt?).");
                    return;
                }
                Chat("Die Synthese hat nicht begonnen – neuer Versuch.");
                SetPhase(ExecutorPhase.Preparing, "");
            }
            return;
        }
        _startAttempts = 0;
        var s = synth.Value;
        var settings = _settings!;
        if (s.MaxProgress != settings.MaxProgress || s.MaxDurability != settings.MaxDurability)
        {
            Svc.Log.Warning($"Rezeptwerte weichen ab: Spiel {s.MaxProgress}/{s.MaxDurability}, berechnet {settings.MaxProgress}/{settings.MaxDurability}");
            settings = settings with { MaxProgress = (ushort)s.MaxProgress, MaxDurability = (ushort)s.MaxDurability };
            _settings = settings;
        }
        if (s.Quality != _initialQuality)
            Svc.Log.Info($"Startqualität im Spiel {s.Quality}, berechnet {_initialQuality}.");
        _state = SimulationState.Initial(settings, (ushort)Math.Min(s.Quality, ushort.MaxValue));
        _plan = _initialPlan != null && _initialPlan.Settings == settings ? _initialPlan : null;
        _planIndex = 0;
        _useActionFailures = 0;
        _openSynthesis = true;
        _actionPending = false;
        _synthesisErrors = 0;
        _lastStep = s.Step;
        _solver.Pin(settings);
        SetPhase(ExecutorPhase.Crafting, "Synthese läuft");
        if (_config.PrecomputeNextJob)
            PrecomputeNextJob();
    }

    // ------------------------------------------------------------------ next job in advance

    private Task? _nextJobTask;

    /// <summary>
    /// Works out the rotation of the next queued job (another recipe of the same job class, e.g. the main item after
    /// its intermediate) in the background while the current one crafts. Its starting values are predicted: same stats,
    /// HQ materials from the crafts before it, and for Cosmic the charges left after the current job. If a prediction
    /// turns out wrong, the job simply solves at its start as before.
    /// </summary>
    private void PrecomputeNextJob()
    {
        if (_nextJobTask is { IsCompleted: false })
            return;
        var current = CurrentJob;
        if (current == null || current != _craftJob || _initialPlan == null)
            return;
        var queue = Queue.ToList();
        var at = queue.IndexOf(current);
        var next = queue.Skip(at + 1).FirstOrDefault(j => j.Remaining > 0 && j.Recipe.RowId != current.Recipe.RowId);
        if (next == null || next.Recipe.JobId != current.Recipe.JobId || (_config.CraftIntermediates && !next.ChainResolved))
            return;
        var stats = PlayerStats.Current(_config);
        if (stats == null || stats.JobId != next.Recipe.JobId)
            return;
        var recipe = next.Recipe;

        // HQ pieces the jobs before `next` still produce (the current one: only if its rotation reaches the target)
        var before = queue.Take(queue.IndexOf(next)).ToList();
        int ProducedHq(uint itemId) => before.Where(j => j.Recipe.ItemId == itemId && j.Recipe.CanHq &&
                                                         (j != current || _initialPlan.Result.ReachesTargetQuality))
            .Sum(j => j.Remaining * j.Recipe.AmountResult);
        var hqCounts = PredictHqCounts(recipe, id => GameUi.ItemCount(id, false), id => GameUi.ItemCount(id, true), ProducedHq);
        var label = $"Vorab: Rotation für {recipe.ItemName}";

        if (recipe.IsCosmic)
        {
            var iq = InitialQuality(recipe, stats, hqCounts);
            var used = _initialPlan.Actions.Count(a => a == SolverAction.StellarSteadyHand);
            var charges = Math.Max(0, CosmicData.StellarSteadyHandCharges() - used * current.Remaining);
            var items = CosmicData.ItemsSharingCharges(recipe.RowId);
            if (items > 0 && CosmicData.ItemsSharingCharges(current.Recipe.RowId) > 0)
                items = Math.Max(1, items - current.Remaining * current.Recipe.AmountResult); // the current main item still counts as missing
            if (_solver.CosmicSettings(recipe, stats, charges, items, iq) is { } known && _solver.CachedPlan(known, iq) != null)
                return;
            _nextJobTask = _solver.SolveCosmicAsync(recipe, stats, charges, items, iq, label);
        }
        else
        {
            var settings = _solver.BuildSettings(recipe, stats, 0);
            var iq = settings.MaxQuality > 0 ? GameData.InitialQuality(recipe, settings.MaxQuality, hqCounts) : (ushort)0;
            if (_solver.CachedPlan(settings, iq) != null)
                return;
            _nextJobTask = _solver.SolveAsync(settings, SimulationState.Initial(settings, iq), label);
        }
        Svc.Log.Info($"Rotation für den nächsten Auftrag ({recipe.ItemName}) wird vorab berechnet.");
        _nextJobTask.ContinueWith(t => Svc.Log.Info($"Vorabberechnung {recipe.ItemName}: {(t.IsCompletedSuccessfully ? "fertig" : t.Exception?.InnerException?.Message ?? "abgebrochen")}"));
    }

    /// <summary>
    /// The HQ count per ingredient the game will assign when the recipe starts: NQ first, HQ for the rest, from the
    /// stock now plus the HQ pieces still produced before it.
    /// </summary>
    public static List<int> PredictHqCounts(RecipeInfo recipe, Func<uint, int> nqStock, Func<uint, int> hqStock, Func<uint, int> producedHq)
    {
        var counts = new List<int>(recipe.Ingredients.Count);
        foreach (var ing in recipe.Ingredients)
        {
            if (!ing.CanBeHq)
            {
                counts.Add(0);
                continue;
            }
            var nq = Math.Min(ing.Amount, nqStock(ing.ItemId));
            counts.Add(Math.Max(0, Math.Min(hqStock(ing.ItemId) + producedHq(ing.ItemId), ing.Amount - nq)));
        }
        return counts;
    }

    private void TickCrafting()
    {
        if (GameUi.IsExecutingAction)
            return;
        var synth = GameUi.ReadSynthesis();
        if (synth == null)
        {
            SetPhase(ExecutorPhase.Finishing, "Synthese beendet");
            return;
        }
        var s = synth.Value;
        SyncState(s);
        if (_state.IsFinal(_settings!))
        {
            SetPhase(ExecutorPhase.Finishing, "Synthese beendet");
            return;
        }
        _condition = s.Condition;
        var settings = _settings!;
        var state = _state;
        var condition = s.Condition;
        var plan = _plan;
        var index = _planIndex;
        _lastStep = s.Step;
        var label = $"Nächste Aktion ({condition})";
        _decideTask = Task.Run(() =>
        {
            using var _ = _solver.Track(label);
            return _solver.Decide(settings, state, condition, plan, index);
        });
        SetPhase(ExecutorPhase.Deciding, "Synthese läuft");
    }

    /// <summary>Takes progress, quality, durability and CP from the game (the simulated buffs are kept).</summary>
    /// <summary>
    /// "Good" gives +75 % quality with a tool that has the splendorous bonus, +50 % otherwise. After a quality action
    /// under "Good" the game shows which one the equipped tool gives: if it is the other one, the setting follows the
    /// game (for this tool, from now on) and the rest of the craft is planned with it.
    /// </summary>
    private void CheckGoodBonus(SimulationState before, SynthesisStep s)
    {
        var settings = _settings!;
        if (_condition != Condition.Good || settings.MaxQuality == 0 || s.Quality >= s.MaxQuality)
            return;
        var other = settings with { SplendorousTool = !settings.SplendorousTool };
        if (!Simulator.TryUseAction(before, _pendingAction, Condition.Good, settings, out var withSetting) ||
            !Simulator.TryUseAction(before, _pendingAction, Condition.Good, other, out var withOther) ||
            withSetting.Quality == withOther.Quality)
            return; // no quality from this action
        if (s.Quality != withOther.Quality || s.Quality == withSetting.Quality)
            return; // only clear evidence counts
        var manual = PlayerStats.LearnGoodBonus(_config, other.SplendorousTool);
        Svc.Log.Info($"\"Good\" gibt mit diesem Werkzeug {(other.SplendorousTool ? "+75" : "+50")} % Qualität (erwartet {withSetting.Quality}, Spiel {s.Quality}).");
        Chat($"Dein Werkzeug gibt bei „Good“ {(other.SplendorousTool ? "+75" : "+50")} % Qualität. " +
             (manual ? "„Prunk-/Kosmo-Werkzeug“ steht deshalb wieder auf „Automatisch“, " : "") +
             "ab jetzt wird damit gerechnet.");
        _settings = other;
        _solver.Pin(other);
        _plan = null;
    }

    private void SyncState(SynthesisStep s)
    {
        _state.Progress = (ushort)Math.Clamp(s.Progress, 0, ushort.MaxValue);
        // the game caps quality at the recipe maximum, the simulator does not: only take differences beyond that cap
        var cappedPrediction = s.MaxQuality > 0 ? Math.Min((int)_state.Quality, s.MaxQuality) : _state.Quality;
        if (s.Quality != cappedPrediction)
            _state.Quality = (ushort)Math.Clamp(s.Quality, 0, ushort.MaxValue);
        _state.Durability = (ushort)Math.Clamp(s.Durability, 0, ushort.MaxValue);
        var cp = GameUi.CurrentCp;
        if (cp > 0 || _state.Cp == 0)
            _state.Cp = (ushort)Math.Clamp(cp, 0, _settings!.MaxCp);
    }

    private void TickDeciding()
    {
        var task = _decideTask;
        if (task == null || !task.IsCompleted)
            return;
        _decideTask = null;
        if (task.IsFaulted || task.IsCanceled)
        {
            var msg = task.Exception?.InnerException?.Message ?? "abgebrochen";
            Fail($"Keine weitere Aktion möglich ({msg}). Bitte die Synthese von Hand beenden.");
            return;
        }
        _plan = task.Result;
        _planIndex = 0;
        _pendingAction = _plan.Actions[0];
        _actionRetries = 0;
        SendAction();
    }

    private void SendAction()
    {
        var job = _craftJob;
        var jobId = job?.Recipe.JobId ?? 8;
        var actionId = GameData.ActionId(_pendingAction, jobId);
        var type = GameUi.CraftActionType(actionId);
        if (!GameUi.UseAction(type, actionId))
        {
            if (++_useActionFailures > 30)
            {
                Fail($"Aktion „{GameData.ActionName(_pendingAction, jobId)}“ kann nicht ausgeführt werden. Bitte von Hand beenden.");
                return;
            }
            SetPhase(ExecutorPhase.Deciding, "Synthese läuft");
            _decideTask = Task.FromResult(_plan!);
            _waitUntil = DateTime.Now.AddMilliseconds(100);
            return;
        }
        _useActionFailures = 0;
        Simulator.UseAction(_state, _pendingAction, _condition, _settings!, out _predicted);
        if (_config.LookAhead && _plan != null && job != null)
            _solver.LookAhead(_settings!, _predicted, _plan, 1, NextConditions(_condition, job.Recipe));
        _actionPending = true;
        _sawExecuting = false;
        _actionSentAt = DateTime.Now;
        _cpWaits = 0;
        SetPhase(ExecutorPhase.WaitingAction, GameData.ActionName(_pendingAction, jobId));
    }

    // most likely first (expert recipes: roughly equally likely; Normal follows the plan and needs no calculation)
    private static readonly Condition[] LookAheadOrder =
    [
        Condition.Good, Condition.Sturdy, Condition.Centered, Condition.Pliant, Condition.Malleable, Condition.Primed,
        Condition.GoodOmen, Condition.Robust, Condition.Excellent,
    ];

    /// <summary>The conditions the game may show after the current step, most likely first.</summary>
    private static IReadOnlyList<Condition> NextConditions(Condition current, RecipeInfo recipe)
    {
        if (current == Condition.GoodOmen)
            return [Condition.Good];
        if (current == Condition.Excellent)
            return [Condition.Poor];
        var flags = recipe.ConditionsFlag == 0 ? 15u : recipe.ConditionsFlag;
        return LookAheadOrder.Where(c => (flags & (1u << (int)c)) != 0).ToList();
    }

    private void TickWaitingAction()
    {
        if (GameUi.IsExecutingAction)
        {
            _sawExecuting = true;
            // The action that ends the craft keeps the game busy through the closing animation, but the synthesis window
            // already shows the final numbers: take them now, so progress and quality reach the end right away.
            if (GameUi.ReadSynthesis() is { } end && (end.Progress >= _settings!.MaxProgress || end.Durability <= 0))
            {
                _state = _predicted;
                _actionPending = false;
                SyncState(end);
                SetPhase(ExecutorPhase.Finishing, "Synthese beendet");
            }
            return;
        }
        var synth = GameUi.ReadSynthesis();
        if (!_sawExecuting)
        {
            var stepChanged = synth == null || synth.Value.Step != _lastStep || BuffVisible(_pendingAction);
            if (!stepChanged && (DateTime.Now - _actionSentAt).TotalSeconds < 2.5)
                return;
            if (!stepChanged)
            {
                if (++_actionRetries > 3)
                {
                    Fail("Das Spiel hat die Aktion nicht ausgeführt. Bitte von Hand beenden.");
                    return;
                }
                SendAction();
                return;
            }
        }
        SetPhase(ExecutorPhase.AfterAction, Status);
        _waitUntil = DateTime.Now.AddMilliseconds(Math.Max(0, _config.ActionDelayMs));
    }

    private void TickAfterAction()
    {
        var settings = _settings!;
        var expected = _predicted;
        var synth = GameUi.ReadSynthesis();
        if (synth == null)
        {
            _actionPending = false;
            _state = expected;
            SetPhase(ExecutorPhase.Finishing, "Synthese beendet");
            return;
        }
        var s = synth.Value;
        var gameFinal = s.Progress >= settings.MaxProgress || s.Durability <= 0;
        // the window and CP can lag a moment behind: wait briefly while they differ from the prediction
        if ((gameFinal != expected.IsFinal(settings) || (!gameFinal && GameUi.CurrentCp != expected.Cp)) && _cpWaits++ < 8)
        {
            _waitUntil = DateTime.Now.AddMilliseconds(100);
            return;
        }
        // keep the simulated buffs, take the numbers from the game
        var before = _state;
        _actionPending = false;
        _state = expected;
        SyncState(s);
        CheckGoodBonus(before, s);
        if (!_state.Equals(expected))
            Svc.Log.Info($"Zustand weicht ab: erwartet {expected}, Spiel {_state} – plane neu");
        if (gameFinal)
        {
            SetPhase(ExecutorPhase.Finishing, "Synthese beendet");
            return;
        }
        _planIndex = 1;
        SetPhase(ExecutorPhase.Crafting, "Synthese läuft");
    }

    /// <summary>Heart and Soul / Quick Innovation do not advance the step counter: check their buff instead.</summary>
    private static bool BuffVisible(SolverAction action)
    {
        uint status = action switch
        {
            SolverAction.HeartAndSoul => 2665,
            SolverAction.QuickInnovation => 2189,
            _ => 0,
        };
        if (status == 0)
            return false;
        var player = Svc.Objects.LocalPlayer;
        if (player == null)
            return false;
        foreach (var st in player.StatusList)
            if (st.StatusId == status)
                return true;
        return false;
    }

    private void TickFinishing()
    {
        if (GameUi.IsExecutingAction || GameUi.ReadSynthesis() != null)
        {
            if ((DateTime.Now - _phaseStarted).TotalSeconds < 20)
                return;
        }
        var logOpen = GameUi.IsReady(GameUi.RecipeNoteAddon) || GameUi.IsReady(GameUi.CosmicNoteAddon) || !GameUi.IsCraftingStance;
        if (!logOpen && (DateTime.Now - _phaseStarted).TotalSeconds < 20)
            return;

        var job = _craftJob;
        _craftJob = null;
        _openSynthesis = false;
        var success = _settings != null && _state.Progress >= _settings.MaxProgress;
        if (job != null)
        {
            var now = DateTime.Now;
            if (_lastCraftEnd is { } last && (now - last).TotalMinutes < 10)
            {
                var cycle = (now - last).TotalSeconds;
                Run.AddDuration(cycle);
                // two crafts of the same job in a row: the time between them is what one craft really takes
                if (job == _lastCraftJob)
                {
                    job.AddMeasured(cycle);
                    if (job.PlanSeconds is { } planned && planned > 0)
                        _timeFactor = Math.Clamp(0.7 * _timeFactor + 0.3 * (cycle / planned), 0.5, 2.5);
                }
            }
            _lastCraftEnd = now;
            _lastCraftJob = job;
            if (CraftStartedAt is { } started)
                Run.AddCraftDuration(((CraftEndedAt ?? now) - started).TotalSeconds);
            CraftStartedAt = null;
            CraftEndedAt = null;
            if (success)
            {
                job.Done++;
                Run.Crafts++;
                var capped = Math.Min((int)_state.Quality, _settings!.MaxQuality);
                if (_settings.MaxQuality > 0)
                {
                    Run.QualitySum += 1000L * capped / _settings.MaxQuality;
                    Run.QualityCount++;
                }
                if (capped >= _settings.MaxQuality)
                {
                    job.AtTarget++;
                    Run.AtTarget++;
                }
                var quality = _settings.MaxQuality > 0 ? $" · Qualität {capped}/{_settings.MaxQuality} ({100 * capped / Math.Max(1, (int)_settings.MaxQuality)} %)" : "";
                if (_settings.MaxQuality > 0 && GameData.CosmicScoreText(job.Recipe.RowId, capped, _settings.MaxQuality) is { } score)
                    quality += $" · {score}";
                if (_config.ChatMessages)
                    Chat($"✓ {job.Recipe.ItemName} ({job.Done}/{job.Total}){quality}");
            }
            else
            {
                job.Failed++;
                Run.Failed++;
                Chat($"✗ {job.Recipe.ItemName} fehlgeschlagen.");
                if (job.Failed >= 3)
                    SkipJob(job, $"{job.Recipe.ItemName}: dreimal fehlgeschlagen, übersprungen.");
            }
        }
        _plan = null;
        if (PauseRequested && Running)
        {
            Pause();
            return;
        }
        SetPhase(Running ? ExecutorPhase.Preparing : ExecutorPhase.Idle, Running ? "" : "Gestoppt");
        _waitUntil = DateTime.Now.AddMilliseconds(600);
    }

    // ------------------------------------------------------------------ helpers

    private void SkipJob(CraftJob? job, string message)
    {
        Svc.Log.Warning($"Auftrag übersprungen: {message}");
        Chat(message, true);
        Run.Skipped++;
        Run.LastSkip = message;
        if (job != null)
            Remove(job);
        SetPhase(ExecutorPhase.Preparing, "");
        _waitUntil = DateTime.Now.AddMilliseconds(500);
    }

    private void Fail(string message)
    {
        Svc.Log.Warning($"Angehalten in Phase {Phase}: {message}");
        if (_openSynthesis)
            _synthesisErrors++;
        Chat(message, true);
        LastError = message;
        Running = false;
        _solveTask = null;
        _decideTask = null;
        _solver.CancelLookAhead();
        SetPhase(ExecutorPhase.Idle, "Angehalten");
    }

    private void Wait(int ms, string status)
    {
        Status = status;
        _waitUntil = DateTime.Now.AddMilliseconds(ms);
    }

    private void SetPhase(ExecutorPhase phase, string status)
    {
        if (phase != Phase)
            _phaseStarted = DateTime.Now;
        if (phase == ExecutorPhase.Finishing && CraftStartedAt != null)
            CraftEndedAt ??= DateTime.Now; // the last action is done: the craft's time stands still
        Phase = phase;
        if (status.Length > 0)
            Status = status;
    }

    private void Chat(string message, bool error = false)
    {
        if (error)
            Svc.Chat.PrintError(ChatPrefix + message);
        else if (_config.ChatMessages)
            Svc.Chat.Print(ChatPrefix + message);
    }

    public void Dispose() => Svc.Framework.Update -= OnUpdate;
}
