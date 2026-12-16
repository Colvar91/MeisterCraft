using MeisterCraft.Data;
using MeisterCraft.Game;
using MeisterCraft.Solver.Solver;

namespace MeisterCraft.Crafting;

/// <summary>
/// Works out and stores the rotation of every recipe a crafter can make with the current stats, so later crafts start
/// without solving. Either for the current job, or for every crafter with a gearset: then it switches gearsets one after
/// another (game side in <see cref="Update"/> on the framework thread, solving on a worker thread).
/// Pauses while MeisterCraft crafts.
/// </summary>
public sealed class RotationBatch : IDisposable
{
    private const uint FirstCrafter = 8;
    private const uint LastCrafter = 15;

    private enum Phase
    {
        Idle,
        Switching,
        Settling,
        Solving,
        Returning,
    }

    private readonly Configuration _config;
    private readonly SolverService _solver;
    private readonly CraftExecutor _executor;
    private readonly ConsumableManager _consumables;

    private Phase _phase;
    private CancellationTokenSource? _cts;
    private Task? _task;
    private readonly List<uint> _jobs = new();
    private int _jobIndex;
    private uint _originalJob;
    private int _attempts;
    private DateTime _nextStep;
    private CrafterStats? _lastStats;
    private volatile bool _paused;
    private readonly List<string> _notes = new();
    private readonly Lock _lock = new();

    // progress (written by the worker, read by the UI)
    private int _total, _done, _solved, _cached, _failed;
    private int _sumDone, _sumSolved, _sumCached, _sumFailed;
    private volatile string _current = "";
    private volatile string _status = "";
    private string _statusBeforePause = "";
    private DateTime _currentStarted;

    public RotationBatch(Configuration config, SolverService solver, CraftExecutor executor, ConsumableManager consumables)
    {
        _config = config;
        _solver = solver;
        _executor = executor;
        _consumables = consumables;
    }

    public bool Running => _phase != Phase.Idle;

    /// <summary>Stopped, but the search that was running has not ended yet (a new run waits for it).</summary>
    public bool Stopping => _phase == Phase.Idle && _task is { IsCompleted: false };

    public bool AllJobs { get; private set; }
    public bool Paused => _paused;
    public DateTime Started { get; private set; }

    /// <summary>What the batch does right now (switching job, solving …).</summary>
    public string Status => _status;

    /// <summary>Recipe being solved right now and for how long (empty between recipes).</summary>
    public (string Name, TimeSpan Elapsed) Current => (_current, _current.Length > 0 ? DateTime.Now - _currentStarted : TimeSpan.Zero);

    /// <summary>Job being worked on (1-based) and the number of jobs.</summary>
    public (int Index, int Count, uint JobId) Job => (Math.Min(_jobIndex + 1, _jobs.Count), _jobs.Count, _jobIndex < _jobs.Count ? _jobs[_jobIndex] : 0);

    /// <summary>Recipes of the current job: done / total.</summary>
    public (int Done, int Total) JobProgress => (_done, _total);

    /// <summary>All jobs so far: newly solved, already stored, not possible with these stats.</summary>
    public (int Solved, int Cached, int Failed) Counts => (_sumSolved + _solved, _sumCached + _cached, _sumFailed + _failed);

    /// <summary>Overall fraction (jobs done plus the share of the current one).</summary>
    public float Fraction => _jobs.Count == 0 ? 0 : (Math.Min(_jobIndex, _jobs.Count) + (_total > 0 ? (float)_done / _total : 0)) / _jobs.Count;

    /// <summary>Result of the last run (null before the first one).</summary>
    public string? LastSummary { get; private set; }

    /// <summary>Jobs that were skipped in the last run, and why.</summary>
    public IReadOnlyList<string> Notes
    {
        get
        {
            lock (_lock)
                return _notes.ToList();
        }
    }

    // ------------------------------------------------------------------ recipes

    /// <summary>
    /// Recipes of a job a crafter of this level can make, highest level first (those matter most if the run is stopped
    /// early). Level-scaling Cosmic recipes count at every level.
    /// </summary>
    public static List<RecipeInfo> RecipesFor(uint jobId, int level, bool specialist) =>
        GameData.AllRecipes()
            .Where(r => r.JobId == jobId && (r.MaxAdjustableJobLevel != 0 || r.ClassJobLevel <= level) && (specialist || !r.RequiresSpecialist))
            .OrderByDescending(r => r.ClassJobLevel).ThenByDescending(r => r.Stars)
            .ToList();

    /// <summary>Crafter jobs that are unlocked (level &gt; 0), the current one first.</summary>
    public static List<uint> UnlockedCrafters(uint currentJob)
    {
        var jobs = new List<uint>();
        for (var j = FirstCrafter; j <= LastCrafter; j++)
            if (PlayerStats.JobLevel(j) > 0)
                jobs.Add(j);
        if (jobs.Remove(currentJob))
            jobs.Insert(0, currentJob);
        return jobs;
    }

    /// <summary>
    /// The stats the executor will have when it solves: the current ones plus configured food/potion that is not active
    /// yet (the executor uses them before every craft).
    /// </summary>
    public CrafterStats WithConsumables(CrafterStats stats, out bool added)
    {
        int dCraft = 0, dControl = 0, dCp = 0;
        foreach (var (slot, setting) in new[] { (ConsumableSlot.Food, _config.Food), (ConsumableSlot.Potion, _config.Potion) })
        {
            if (!setting.IsSet || _consumables.IsActive(slot, setting, ignoreThreshold: true))
                continue;
            var (c, k, p) = GameData.ConsumableBonus(setting.ItemId, setting.Hq, stats.Craftsmanship, stats.Control, stats.Cp);
            dCraft += c;
            dControl += k;
            dCp += p;
        }
        added = dCraft + dControl + dCp > 0;
        return added ? stats with { Craftsmanship = stats.Craftsmanship + dCraft, Control = stats.Control + dControl, Cp = stats.Cp + dCp } : stats;
    }

    // ------------------------------------------------------------------ control

    /// <summary>Starts the batch (framework thread). False if there is nothing to do (not logged in, no crafter).</summary>
    public bool Start(bool allJobs)
    {
        if (Running || Stopping)
            return false;
        var stats = PlayerStats.Current(_config);
        if (stats == null)
            return false;
        _jobs.Clear();
        if (allJobs)
            _jobs.AddRange(UnlockedCrafters(stats.JobId));
        else if (stats.IsCrafter)
            _jobs.Add(stats.JobId);
        if (_jobs.Count == 0)
            return false;

        AllJobs = allJobs;
        _originalJob = stats.JobId;
        _jobIndex = 0;
        _attempts = 0;
        _lastStats = null;
        _nextStep = DateTime.MinValue;
        _total = _done = _solved = _cached = _failed = 0;
        _sumDone = _sumSolved = _sumCached = _sumFailed = 0;
        _current = "";
        lock (_lock)
            _notes.Clear();
        LastSummary = null;
        Started = DateTime.Now;
        _cts = new CancellationTokenSource();
        _phase = Phase.Switching;
        _status = "Startet";
        Svc.Log.Info($"Rotationen für alle Rezepte: Start ({(allJobs ? $"{_jobs.Count} Jobs" : GameData.JobAbbreviation(stats.JobId))}).");
        return true;
    }

    /// <summary>Stops after the search that is running (it is aborted within moments).</summary>
    public void Stop()
    {
        if (!Running)
            return;
        _cts?.Cancel();
        Finish(stopped: true);
    }

    /// <summary>Drives job switching and starts the solving of each job. Call on every framework update.</summary>
    public void Update()
    {
        if (_phase == Phase.Idle)
            return;

        // never get in the way of a craft: no job switches, no solving while MeisterCraft (or ICE through it) crafts
        if (_executor.IsBusy)
        {
            if (!_paused)
            {
                _statusBeforePause = _status;
                _status = "Pausiert – MeisterCraft craftet gerade.";
                _paused = true;
            }
            return;
        }
        if (_paused)
        {
            _paused = false;
            _status = _statusBeforePause;
        }
        if (DateTime.Now < _nextStep)
            return;

        switch (_phase)
        {
            case Phase.Switching:
                UpdateSwitching();
                break;
            case Phase.Settling:
                UpdateSettling();
                break;
            case Phase.Solving:
                if (_task is { IsCompleted: true })
                    NextJob();
                break;
            case Phase.Returning:
                UpdateReturning();
                break;
        }
    }

    private void UpdateSwitching()
    {
        if (_jobIndex >= _jobs.Count)
        {
            _phase = AllJobs ? Phase.Returning : Phase.Idle;
            _attempts = 0;
            if (_phase == Phase.Idle)
                Finish(stopped: false);
            return;
        }
        var job = _jobs[_jobIndex];
        var stats = PlayerStats.Current(_config);
        if (stats == null || GameUi.IsBusyElsewhere)
        {
            _status = "Warte (Kampf, Ladebildschirm, Reittier)";
            _nextStep = DateTime.Now.AddMilliseconds(500);
            return;
        }
        if (stats.JobId == job)
        {
            // after a gearset change the stats arrive a moment later: wait, then read until they are stable
            _phase = Phase.Settling;
            _lastStats = null;
            _nextStep = DateTime.Now.AddMilliseconds(_attempts > 0 ? 2000 : 0);
            _status = $"Lese Werte von {GameData.JobAbbreviation(job)}";
            return;
        }
        if (++_attempts > 10)
        {
            SkipJob(job, "der Jobwechsel hat nicht geklappt");
            return;
        }
        if (GameUi.IsCraftingStance)
        {
            GameUi.CloseCraftingLog();
            _status = "Schließe Rezeptbuch für den Jobwechsel";
            _nextStep = DateTime.Now.AddMilliseconds(1000);
            return;
        }
        var gearset = GameUi.FindGearset(job);
        if (gearset < 0)
        {
            SkipJob(job, "kein Ausrüstungsset");
            return;
        }
        GameUi.EquipGearset(gearset);
        _status = $"Wechsle zu {GameData.JobAbbreviation(job)}";
        _nextStep = DateTime.Now.AddMilliseconds(1500);
    }

    private void UpdateSettling()
    {
        var job = _jobs[_jobIndex];
        var stats = PlayerStats.Current(_config);
        if (stats == null || stats.JobId != job)
        {
            _phase = Phase.Switching;
            return;
        }
        if (stats != _lastStats)
        {
            _lastStats = stats;
            _nextStep = DateTime.Now.AddMilliseconds(500);
            return;
        }

        var effective = WithConsumables(stats, out _);
        var recipes = RecipesFor(job, stats.Level, stats.Specialist);
        _total = recipes.Count;
        _done = _solved = _cached = _failed = 0;
        _status = effective.ToString();
        Svc.Log.Info($"Rotationen für alle Rezepte: {recipes.Count} Rezepte für {effective}.");
        var token = _cts!.Token;
        _task = Task.Run(() => SolveAll(recipes, effective, token), token);
        _phase = Phase.Solving;
    }

    private void UpdateReturning()
    {
        var stats = PlayerStats.Current(_config);
        if (stats == null || stats.JobId == _originalJob || ++_attempts > 5)
        {
            Finish(stopped: false);
            return;
        }
        if (GameUi.IsCraftingStance)
        {
            GameUi.CloseCraftingLog();
            _nextStep = DateTime.Now.AddMilliseconds(1000);
            return;
        }
        var gearset = GameUi.FindGearset(_originalJob);
        if (gearset < 0)
        {
            Finish(stopped: false);
            return;
        }
        GameUi.EquipGearset(gearset);
        _status = $"Zurück zu {GameData.JobAbbreviation(_originalJob)}";
        _nextStep = DateTime.Now.AddMilliseconds(1500);
    }

    /// <summary>Adds the current job's counts to the run's totals.</summary>
    private void SumUp()
    {
        _sumDone += _done;
        _sumSolved += _solved;
        _sumCached += _cached;
        _sumFailed += _failed;
        _total = _done = _solved = _cached = _failed = 0;
    }

    private void NextJob()
    {
        SumUp();
        if (_task is { IsFaulted: true } t)
            Svc.Log.Warning(t.Exception, "Rotationen für alle Rezepte: Fehler");
        _task = null;
        _jobIndex++;
        _attempts = 0;
        _phase = Phase.Switching;
    }

    private void SkipJob(uint job, string reason)
    {
        lock (_lock)
            _notes.Add($"{GameData.JobAbbreviation(job)} übersprungen: {reason}.");
        Svc.Log.Info($"Rotationen für alle Rezepte: {GameData.JobAbbreviation(job)} übersprungen ({reason}).");
        _jobIndex++;
        _attempts = 0;
        _phase = Phase.Switching;
    }

    private void Finish(bool stopped)
    {
        SumUp();
        _phase = Phase.Idle;
        _paused = false;
        _current = "";
        _status = "";
        var elapsed = DateTime.Now - Started;
        LastSummary = (stopped ? "Gestoppt" : "Fertig") +
                      $" nach {FormatDuration(elapsed)}: {_sumDone:N0} Rezepte – {_sumSolved:N0} neu berechnet, {_sumCached:N0} schon gespeichert" +
                      (_sumFailed > 0 ? $", {_sumFailed:N0} mit deinen Werten nicht machbar." : ".");
        Svc.Log.Info($"Rotationen für alle Rezepte: {LastSummary}");
        if (_config.ChatMessages)
            Svc.Chat.Print($"[MeisterCraft] Rotationen für alle Rezepte: {LastSummary}");
    }

    private static string FormatDuration(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} min" : t.TotalMinutes >= 1 ? $"{t.Minutes} min {t.Seconds:00} s" : $"{t.Seconds} s";

    // ------------------------------------------------------------------ worker

    private void SolveAll(List<RecipeInfo> recipes, CrafterStats stats, CancellationToken token)
    {
        using var bulk = _solver.BulkSave();
        var lastFlush = DateTime.Now;
        foreach (var recipe in recipes)
        {
            while (_paused && !token.IsCancellationRequested)
                Thread.Sleep(250);
            if (token.IsCancellationRequested)
                return;
            try
            {
                var settings = _solver.BuildSettings(recipe, stats, 0);
                if (_solver.CachedPlan(settings) != null)
                {
                    Interlocked.Increment(ref _cached);
                }
                else
                {
                    _currentStarted = DateTime.Now;
                    _current = recipe.ItemName;
                    using (_solver.Track($"Alle Rezepte: {recipe.ItemName} ({_done + 1}/{_total})"))
                        _solver.Solve(settings, token);
                    Interlocked.Increment(ref _solved);
                }
            }
            catch (NoSolutionException)
            {
                Interlocked.Increment(ref _failed); // e.g. progress out of reach with these stats
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                Interlocked.Increment(ref _failed);
                Svc.Log.Warning(e, $"Rotationen für alle Rezepte: {recipe.ItemName} fehlgeschlagen");
            }
            finally
            {
                _current = "";
            }
            Interlocked.Increment(ref _done);
            if (DateTime.Now - lastFlush > TimeSpan.FromSeconds(30))
            {
                _solver.FlushPlans();
                lastFlush = DateTime.Now;
            }
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        try
        {
            _task?.Wait(TimeSpan.FromSeconds(3));
        }
        catch (AggregateException)
        {
        }
        _phase = Phase.Idle;
    }
}
