using System.Diagnostics;
using System.Text.Json;
using MeisterCraft.Solver.Simulation;
using MeisterCraft.Solver.Solver;

// Regression tests: the expected results are the optimal solutions from the raphael-rs test-suite
// (raphael-solver/tests/00_edge_cases.rs and 02_exhaustive.rs).
var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "raphael_cases.json"));
var cases = JsonDocument.Parse(json).RootElement.EnumerateArray().ToList();
var filter = args.Length > 0 ? args[0] : null;
int passed = 0, failed = 0, warnings = 0;
var total = Stopwatch.StartNew();

var simFailures = SimulatorTests.Run();
failed += simFailures;

foreach (var c in cases)
{
    var name = c.GetProperty("name").GetString()!;
    if (filter != null && !name.Contains(filter)) continue;
    var mask = c.GetProperty("mask_base").GetString() == "all" ? ActionMask.All : ActionMask.Regular;
    foreach (var op in c.GetProperty("mask_ops").EnumerateArray())
    {
        var action = Enum.Parse<CraftAction>(op[1].GetString()!);
        mask = op[0].GetString() == "remove" ? mask.Remove(action) : mask.Add(action);
    }
    var settings = new SimSettings
    {
        MaxCp = (ushort)c.GetProperty("max_cp").GetInt32(),
        MaxDurability = (ushort)c.GetProperty("max_durability").GetInt32(),
        MaxProgress = (ushort)c.GetProperty("max_progress").GetInt32(),
        MaxQuality = (ushort)c.GetProperty("max_quality").GetInt32(),
        BaseProgress = (ushort)c.GetProperty("base_progress").GetInt32(),
        BaseQuality = (ushort)c.GetProperty("base_quality").GetInt32(),
        JobLevel = (byte)c.GetProperty("job_level").GetInt32(),
        AllowedActions = mask,
        StellarSteadyHandCharges = (byte)c.GetProperty("ssh").GetInt32(),
    };
    var options = new SolverOptions { AllowNonMaxQualitySolutions = c.GetProperty("allow_non_max").GetBoolean() };
    var expected = c.GetProperty("expected");
    string actual;
    SolveResult? result = null;
    MacroSolver? solver = null;
    try
    {
        var threads = int.TryParse(Environment.GetEnvironmentVariable("MC_THREADS"), out var t) ? t : 0;
        solver = new MacroSolver(settings, new SolverOptions { AllowNonMaxQualitySolutions = options.AllowNonMaxQualitySolutions, MaxThreads = threads });
        result = solver.Solve();
        if (Environment.GetEnvironmentVariable("MC_PROFILE") == "1")
            Console.WriteLine($"      profile: precompute {solver.LastPrecomputeTime.TotalSeconds:F2}s, finish {solver.FinishSolver!.StatesSolved} st, qub {solver.QualityUbSolver!.StatesPrecomputed}+{solver.QualityUbSolver.StatesOnShards} st ({solver.QualityUbSolver.TotalFrontValues} vals), steplb {solver.StepLbSolver!.StatesSolved} st ({solver.StepLbSolver.StatesOnShards} on shards)");
        var capped = Math.Min(result.Quality, settings.MaxQuality);
        actual = $"Q={capped} steps={result.Steps} dur={result.Duration} overflow={Math.Max(0, result.Quality - settings.MaxQuality)}";
    }
    catch (NoSolutionException)
    {
        actual = "NoSolution";
    }

    string exp = expected.ValueKind == JsonValueKind.Null
        ? "NoSolution"
        : $"Q={expected.GetProperty("capped_quality").GetInt32()} steps={expected.GetProperty("steps").GetInt32()} dur={expected.GetProperty("duration").GetInt32()} overflow={expected.GetProperty("overflow_quality").GetInt32()}";

    var core = (string s) => s.Contains("overflow") ? s[..s.IndexOf(" overflow")] : s;
    var ok = core(actual) == core(exp);
    var time = result != null ? $"{result.Elapsed.TotalSeconds:F2}s, {result.NodesProcessed} nodes" : "";
    if (ok && actual != exp) { warnings++; Console.WriteLine($"PASS* {name}: {actual} (expected {exp}, only overflow differs) [{time}]"); }
    else if (ok) Console.WriteLine($"PASS  {name}: {actual} [{time}]");
    else Console.WriteLine($"FAIL  {name}: got {actual}, expected {exp} [{time}]");
    if (ok) passed++; else failed++;
    if (result != null && filter != null)
        Console.WriteLine("      " + string.Join(", ", result.Actions.Select(a => a.EnglishName())));

    // Mid-craft re-solve with the same (warm) solver: the rest of an optimal rotation is optimal for the sub-state.
    if (ok && result != null && result.Actions.Count > 6 && result.ReachesTargetQuality)
    {
        var k = result.Actions.Count / 3;
        SimulationState.TryFromMacro(settings, result.Actions.Take(k), out var mid, out _);
        var re = solver!.Solve(mid);
        var expSteps = result.Steps - k;
        var expDur = result.Duration - result.Actions.Take(k).Sum(x => x.TimeCost());
        var reOk = re.ReachesTargetQuality && re.Steps == expSteps && re.Duration == expDur;
        Console.WriteLine($"{(reOk ? "PASS " : "FAIL ")} {name} [re-solve after {k}]: steps={re.Steps}/{expSteps} dur={re.Duration}/{expDur} [{re.Elapsed.TotalSeconds:F2}s]");
        if (reOk) passed++; else failed++;

        // "Must beat" search: the optimum cannot beat itself; a target one step worse must give the optimum again.
        var cappedQ = (ushort)Math.Min(re.Quality, settings.MaxQuality);
        bool beatsItself;
        try
        {
            solver.Solve(mid, (cappedQ, re.Steps));
            beatsItself = true;
        }
        catch (NoSolutionException)
        {
            beatsItself = false;
        }
        var beat = solver.Solve(mid, (cappedQ, re.Steps + 1));
        var beatOk = !beatsItself && beat.Steps == re.Steps && Math.Min(beat.Quality, settings.MaxQuality) == cappedQ;
        Console.WriteLine($"{(beatOk ? "PASS " : "FAIL ")} {name} [must beat]: optimum beats itself={beatsItself}, steps={beat.Steps}/{re.Steps} [{beat.Elapsed.TotalSeconds:F2}s]");
        if (beatOk) passed++; else failed++;

        // Sturdy condition on a durability action: odd durability values that the precompute never saw.
        var first = result.Actions[k];
        if (Simulator.TryUseAction(mid, first, Condition.Sturdy, settings, out var sturdy) && !sturdy.IsFinal(settings))
        {
            try
            {
                var re2 = solver.Solve(sturdy);
                var valid = SimulationState.TryFromMacro(settings, re2.Actions, out var fin, out _, sturdy) && fin.Progress >= settings.MaxProgress;
                var q2 = Math.Min(re2.Quality, settings.MaxQuality);
                Console.WriteLine($"{(valid ? "PASS " : "FAIL ")} {name} [after Sturdy {first}, dur {sturdy.Durability}]: Q={q2} steps={re2.Steps} [{re2.Elapsed.TotalSeconds:F2}s]");
                if (valid) passed++; else failed++;
            }
            catch (NoSolutionException e)
            {
                Console.WriteLine($"FAIL  {name} [after Sturdy]: {e.Message}");
                failed++;
            }
        }
    }
}
Console.WriteLine($"\n{passed} passed, {failed} failed, {warnings} with different overflow quality. Total {total.Elapsed.TotalSeconds:F1}s");
return failed == 0 ? 0 : 1;
