// C# port of the MacroSolver of raphael-rs (https://github.com/KonaeAkira/raphael-rs), Copyright KonaeAkira,
// licensed under the Apache License 2.0. See NOTICE.

using System.Diagnostics;
using MeisterCraft.Solver.Simulation;

namespace MeisterCraft.Solver.Solver;

public sealed class SolverOptions
{
    /// <summary>If false, the solver fails when max quality can't be reached. If true, it returns the best possible.</summary>
    public bool AllowNonMaxQualitySolutions { get; init; } = true;

    /// <summary>Number of worker threads (0 = number of logical processors).</summary>
    public int MaxThreads { get; init; }
}

public sealed record SolveResult(
    IReadOnlyList<CraftAction> Actions,
    SimulationState FinalState,
    ushort Quality,
    bool ReachesTargetQuality,
    int Steps,
    int Duration,
    TimeSpan Elapsed,
    long NodesProcessed);

public sealed class NoSolutionException(string message) : Exception(message);

/// <summary>
/// Exhaustive best-first search for the rotation with the highest quality (capped at the target),
/// then the fewest steps, then the shortest duration. Assumes Normal conditions for all future steps.
/// <para>
/// The bound solvers are kept between calls to <see cref="Solve"/>, so solving again from a mid-craft state
/// (e.g. after an expert condition changed the plan) is much faster than the first solve.
/// </para>
/// </summary>
public sealed class MacroSolver
{
    private readonly SimSettings _settings;
    private readonly SolverOptions _options;
    private readonly CancellationToken _cancel;
    private readonly int _threads;
    private readonly Lock _solveLock = new();

    public MacroSolver(SimSettings settings, SolverOptions? options = null, CancellationToken cancel = default)
    {
        _settings = settings;
        _options = options ?? new SolverOptions();
        _cancel = cancel;
        _threads = _options.MaxThreads > 0 ? _options.MaxThreads : Environment.ProcessorCount;
    }

    public SimSettings Settings => _settings;
    public FinishSolver? FinishSolver { get; private set; }
    public QualityUbSolver? QualityUbSolver { get; private set; }
    public StepLbSolver? StepLbSolver { get; private set; }

    /// <summary>Time spent in the precompute phases of the last <see cref="Solve"/> call.</summary>
    public TimeSpan LastPrecomputeTime { get; private set; }

    /// <summary>
    /// Optimistic estimate for a state, available after the first <see cref="Solve"/>: the highest quality that can
    /// possibly still be reached (capped at the target) and the fewest steps that are at least still needed for it.
    /// Null if the synthesis can no longer be finished. Much cheaper than <see cref="Solve"/>; used to rank choices.
    /// </summary>
    public (ushort QualityUpperBound, int StepsLowerBound)? Bounds(SimulationState state)
    {
        lock (_solveLock)
        {
            if (FinishSolver is null || QualityUbSolver is null || StepLbSolver is null)
                throw new InvalidOperationException("Bounds() needs a previous Solve().");
            var max = _settings.MaxQuality;
            if (state.IsFinal(_settings))
                return state.Progress >= _settings.MaxProgress ? (Math.Min(state.Quality, max), 0) : null;
            if (!FinishSolver.CanFinish(state))
                return null;
            ushort qualityUb;
            if (state.Quality >= max)
            {
                qualityUb = max;
            }
            else
            {
                using var shard = QualityUbSolver.CreateShard();
                qualityUb = Math.Min(max, shard.QualityUpperBound(state));
                QualityUbSolver.Merge(shard);
            }
            var stepsLb = qualityUb >= max ? StepLbSolver.StepLowerBound(state, 0) : 0;
            return (qualityUb, stepsLb);
        }
    }

    /// <summary>Solves from the start of the synthesis (or from <paramref name="start"/>, e.g. mid-craft).</summary>
    public SolveResult Solve(SimulationState? start = null) => Solve(start, null);

    /// <summary>
    /// Builds the bound tables without searching (what the first <see cref="Solve(SimulationState?)"/> would build).
    /// Afterwards <see cref="Bounds"/> works and solves from mid-craft states start right away.
    /// </summary>
    public void Prepare(SimulationState? start = null)
    {
        lock (_solveLock)
        {
            var initial = start ?? SimulationState.Initial(_settings);
            FinishSolver ??= new FinishSolver(_settings, _cancel);
            if (QualityUbSolver is null)
            {
                var qub = new QualityUbSolver(_settings, _cancel, _threads);
                qub.Precompute();
                QualityUbSolver = qub;
            }
            StepLbSolver ??= new StepLbSolver(_settings, _cancel, _threads);
            if (initial.IsFinal(_settings) || !FinishSolver.CanFinish(initial))
                return;
            ushort qualityUb;
            using (var shard = QualityUbSolver.CreateShard())
            {
                qualityUb = shard.QualityUpperBound(initial);
                QualityUbSolver.Merge(shard);
            }
            if (qualityUb >= _settings.MaxQuality)
                StepLbSolver.StepLowerBound(initial, 0);
        }
    }

    /// <summary>True once the bound tables exist (after <see cref="Prepare"/> or a solve).</summary>
    public bool IsPrepared => FinishSolver is not null && QualityUbSolver is not null && StepLbSolver is not null;

    /// <summary>
    /// Like <see cref="Solve(SimulationState?)"/>, but only looks for rotations that are strictly better than
    /// <paramref name="mustBeat"/> (higher quality, or the same quality in fewer steps). Everything that cannot beat it
    /// is pruned, which makes comparing alternatives much faster. Throws <see cref="NoSolutionException"/> if no
    /// better rotation exists.
    /// </summary>
    /// <remarks>
    /// <paramref name="timeLimit"/> makes the search stop early: once it has passed, the best rotation found so far is
    /// returned; if none was found yet, the search goes on until the first one (with <paramref name="mustBeat"/> it
    /// gives up instead and throws <see cref="NoSolutionException"/>). <paramref name="abort"/> stops the search between
    /// two batches with an <see cref="OperationCanceledException"/>; the solver stays usable.
    /// </remarks>
    public SolveResult Solve(SimulationState? start, (ushort Quality, int Steps)? mustBeat, TimeSpan? timeLimit = null, CancellationToken abort = default)
    {
        lock (_solveLock)
        {
            var sw = Stopwatch.StartNew();
            var initial = start ?? SimulationState.Initial(_settings);
            if (initial.IsFinal(_settings))
                throw new NoSolutionException("Die Synthese ist bereits abgeschlossen.");

            FinishSolver ??= new FinishSolver(_settings, _cancel);
            if (!FinishSolver.CanFinish(initial))
                throw new NoSolutionException("Mit diesen Werten kann der Fortschritt nicht auf 100 % gebracht werden.");

            if (QualityUbSolver is null)
            {
                var qub = new QualityUbSolver(_settings, _cancel, _threads);
                qub.Precompute();
                QualityUbSolver = qub;
            }
            StepLbSolver ??= new StepLbSolver(_settings, _cancel, _threads);

            // The StepLbSolver is only needed if max Quality can be reached at all.
            ushort initialQualityUb;
            using (var shard = QualityUbSolver.CreateShard())
            {
                initialQualityUb = shard.QualityUpperBound(initial);
                QualityUbSolver.Merge(shard);
            }
            if (initialQualityUb >= _settings.MaxQuality)
                StepLbSolver.StepLowerBound(initial, 0); // parallel precompute of the needed states
            LastPrecomputeTime = sw.Elapsed;

            var minAccepted = SearchScore.Min;
            if (mustBeat is { } beat)
            {
                var steps = Math.Clamp(beat.Steps - 1, 0, byte.MaxValue);
                minAccepted = beat.Steps <= 0
                    ? new SearchScore((ushort)Math.Min(ushort.MaxValue, beat.Quality + 1), byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue)
                    : new SearchScore(beat.Quality, (byte)steps, byte.MaxValue, byte.MaxValue, byte.MaxValue);
            }
            var (combos, processed) = DoSolve(initial, minAccepted, sw, timeLimit, mustBeat != null, abort);
            var actions = new List<CraftAction>();
            foreach (var c in combos)
                actions.AddRange(ActionCombo.Actions(c));

            if (!SimulationState.TryFromMacro(_settings, actions, out var final, out var failed, initial))
                throw new InvalidOperationException($"Interner Fehler: Lösung ist ungültig (Aktion {failed}).");
            sw.Stop();
            return new SolveResult(
                actions,
                final,
                final.Quality,
                final.Quality >= _settings.MaxQuality,
                actions.Count,
                actions.Sum(a => a.TimeCost()),
                sw.Elapsed,
                processed);
        }
    }

    private sealed class Solution
    {
        public SearchScore Score;
        public ushort Quality;
        public List<byte> Combos = new();

        public bool IsBetterThan(Solution? other) =>
            other is null || Score > other.Score || (Score == other.Score && Quality > other.Quality);
    }

    /// <summary>Per-chunk worker state. Persistent across batches (the shards keep their write buffers).</summary>
    private sealed class Worker(QualityUbSolver qub, StepLbSolver stepLb) : IDisposable
    {
        public readonly QualityUbSolver.Shard QualityUb = qub.CreateShard();
        public readonly StepLbSolver.Shard StepLb = stepLb.CreateShard();
        public readonly List<Candidate> Candidates = new(256);
        public SearchScore MinAccepted;
        public Solution? Solution;
        /// <summary>Only one worker is running: use the main StepLbSolver, which solves missing states in parallel.</summary>
        public bool Exclusive;

        public void Reset(SearchScore minAccepted)
        {
            Candidates.Clear();
            MinAccepted = minAccepted;
            Solution = null;
        }

        public void Dispose()
        {
            QualityUb.Dispose();
            StepLb.Dispose();
        }
    }

    private (List<byte> Combos, long Processed) DoSolve(SimulationState initial, SearchScore minAccepted,
        Stopwatch clock, TimeSpan? timeLimit, bool mayGiveUp, CancellationToken abort)
    {
        var floor = minAccepted;
        var queue = new SearchQueue(_settings, initial);
        Solution? solution = null;
        var maxChunks = _threads <= 1 ? 1 : _threads * 4;
        var workers = new Worker?[maxChunks];
        var options = new ParallelOptions { MaxDegreeOfParallelism = _threads, CancellationToken = _cancel };
        try
        {
            while (queue.PopBatch() is { } batch && batch.Score >= minAccepted)
            {
                _cancel.ThrowIfCancellationRequested();
                abort.ThrowIfCancellationRequested();
                if (timeLimit is { } limit && clock.Elapsed > limit && (solution != null || mayGiveUp))
                    break; // out of time: take the best rotation found so far
                var nodes = batch.Nodes;
                var score = batch.Score;
                // At least a few nodes per chunk, so that tiny batches don't pay for thread hand-offs.
                var chunkLen = Math.Max(8, (nodes.Count + maxChunks - 1) / maxChunks);
                var chunks = Math.Min(maxChunks, (nodes.Count + chunkLen - 1) / chunkLen);
                for (var i = 0; i < chunks; i++)
                {
                    workers[i] ??= new Worker(QualityUbSolver!, StepLbSolver!);
                    workers[i]!.Reset(minAccepted);
                    workers[i]!.Exclusive = chunks == 1;
                }

                void RunChunk(int c)
                {
                    var worker = workers[c]!;
                    var end = Math.Min(nodes.Count, (c + 1) * chunkLen);
                    for (var i = c * chunkLen; i < end; i++)
                        ProcessNode(worker, queue, nodes[i].State, nodes[i].Index, score);
                }

                if (chunks <= 1)
                    RunChunk(0);
                else
                    Parallel.For(0, chunks, options, RunChunk);

                // Merge the chunk results in a fixed order, so the result doesn't depend on thread scheduling.
                for (var i = 0; i < chunks; i++)
                {
                    var w = workers[i]!;
                    if (w.Solution != null && w.Solution.IsBetterThan(solution))
                        solution = w.Solution;
                    minAccepted = SearchScore.MaxOf(minAccepted, w.MinAccepted);
                }
                queue.DropNodesBelowScore(minAccepted);
                for (var i = 0; i < chunks; i++)
                {
                    var w = workers[i]!;
                    foreach (var c in w.Candidates)
                        if (c.Score >= minAccepted)
                            queue.Push(c);
                    QualityUbSolver!.Merge(w.QualityUb);
                    StepLbSolver!.Merge(w.StepLb);
                }
            }
        }
        finally
        {
            foreach (var w in workers)
            {
                if (w is null) continue;
                // keep what the shards solved: useful for later re-solves from mid-craft states
                QualityUbSolver!.Merge(w.QualityUb);
                StepLbSolver!.Merge(w.StepLb);
                w.Dispose();
            }
        }

        if (solution is null || solution.Score < floor)
            throw new NoSolutionException("Keine Lösung gefunden.");
        if (!_options.AllowNonMaxQualitySolutions && solution.Score.QualityUpperBound < _settings.MaxQuality)
            throw new NoSolutionException("Die Zielqualität ist mit diesen Werten nicht erreichbar.");
        return (solution.Combos, queue.ProcessedNodes);
    }

    private void ProcessNode(Worker worker, SearchQueue queue, in SimulationState state, int backtrackId, SearchScore score)
    {
        var maxQuality = _settings.MaxQuality;
        var maxProgress = _settings.MaxProgress;
        foreach (var combo in ActionCombo.SearchFrom(state))
        {
            if (!ActionCombo.TryUse(_settings, state, combo, out var child))
                continue;
            var steps = ActionCombo.Steps(combo);
            var duration = ActionCombo.Duration(combo);
            var curSteps = (byte)Math.Min(255, score.CurrentSteps + steps);
            var curDuration = (byte)Math.Min(255, score.CurrentDuration + duration);

            if (!child.IsFinal(_settings))
            {
                if (!FinishSolver!.CanFinish(child))
                    continue;

                worker.MinAccepted = SearchScore.MaxOf(worker.MinAccepted,
                    new SearchScore(Math.Min(child.Quality, maxQuality), byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue));

                ushort qualityUb = child.Quality >= maxQuality
                    ? maxQuality
                    : Math.Min(score.QualityUpperBound, worker.QualityUb.QualityUpperBound(child));

                if (!_options.AllowNonMaxQualitySolutions && qualityUb < maxQuality)
                    continue;

                var stepLbHint = (byte)Math.Max(0, score.StepsLowerBound - curSteps);
                byte stepsLb = qualityUb >= maxQuality
                    ? (byte)Math.Min(255, (worker.Exclusive
                        ? StepLbSolver!.StepLowerBound(child, stepLbHint)
                        : worker.StepLb.StepLowerBound(child, stepLbHint)) + curSteps)
                    : curSteps;

                var childScore = new SearchScore(qualityUb, stepsLb, (byte)Math.Min(255, curDuration + 3), curSteps, curDuration);
                if (childScore >= worker.MinAccepted)
                    worker.Candidates.Add(new Candidate(childScore, backtrackId, combo));
            }
            else if (child.Progress >= maxProgress)
            {
                var solutionScore = new SearchScore(Math.Min(child.Quality, maxQuality), curSteps, curDuration, curSteps, curDuration);
                worker.MinAccepted = SearchScore.MaxOf(worker.MinAccepted, solutionScore);
                var candidateSolution = new Solution { Score = solutionScore, Quality = child.Quality };
                if (candidateSolution.IsBetterThan(worker.Solution))
                {
                    candidateSolution.Combos = queue.GetCombosFromNode(backtrackId);
                    candidateSolution.Combos.Add(combo);
                    worker.Solution = candidateSolution;
                }
            }
        }
    }
}
