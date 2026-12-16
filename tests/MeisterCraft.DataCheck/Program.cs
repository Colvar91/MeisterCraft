// Offline check of MeisterCraft's data layer against the installed game (read-only).
// Reference values: raphael-rs raphael-data tests (Apache-2.0), several of them verified in-game by its authors.
using LuminaOptions = Lumina.LuminaOptions;
using GameData = MeisterCraft.Data.GameData;
using Lumina.Data;
using MeisterCraft;
using MeisterCraft.Crafting;
using MeisterCraft.Data;
using MeisterCraft.Game;
using MeisterCraft.Solver.Simulation;

LocalizationCheck.Run();
if (args is ["--localization"])
    return 0;

var sqpack = args.Length > 0 ? args[0] : DefaultSqpack();
var english = new Lumina.GameData(sqpack, new LuminaOptions { DefaultExcelLanguage = Language.English, PanicOnSheetChecksumMismatch = false });
GameData.OfflineData = english;

if (Environment.GetEnvironmentVariable("MC_PROBE") == "1")
{
    var probeConfig = new Configuration();
    using var probeSolver = new SolverService(probeConfig);
    var chickenRecipe = GameData.AllRecipes().First(r => r.ItemName == "Roast Chicken");
    var probeSettings = probeSolver.BuildSettings(chickenRecipe, new CrafterStats(chickenRecipe.JobId, 100, 5400, 5400, 700, false, false, true), 0);
    var swp = System.Diagnostics.Stopwatch.StartNew();
    var probePlan = probeSolver.Solve(probeSettings);
    Console.WriteLine($"Erstlösung {swp.Elapsed.TotalSeconds:F2} s, {probePlan.Result.Steps} Schritte: {string.Join(", ", probePlan.Actions)}");
    foreach (var k in new[] { 1, 2, 3, 5, 8, 12, 16, 20, 25 })
    {
        if (k >= probePlan.Actions.Count) break;
        var st = probePlan.StatesBefore[k];
        swp.Restart();
        var r1 = probeSolver.Solve(probeSettings, st);
        var tSolve = swp.Elapsed.TotalSeconds;
        swp.Restart();
        var d = probeSolver.Decide(probeSettings, st, Condition.Good, probePlan, k);
        var tDecide = swp.Elapsed.TotalSeconds;
        Console.WriteLine($"  ab Schritt {k,2}: Neuberechnung {tSolve:F2} s, Entscheidung bei Gut {tDecide:F2} s → {d.Actions[0]}");
    }
    return 0;
}

if (Environment.GetEnvironmentVariable("MC_EXPERT_BENCH") is { Length: > 0 } benchArg)
{
    // Timing of expert recipes: first rotation (cold), then decisions during random runs, split by kind.
    var runs = int.TryParse(benchArg, out var n) && n > 1 ? n : 10;
    var benchMissions = CosmicData.Missions();
    var cosmicExpert = benchMissions.SelectMany(m => m.Crafts.Select(c => (m, c)))
        .Select(x => (x.m, r: GameData.GetRecipe(x.c.RecipeId)!)).Where(x => x.r.IsExpert)
        .GroupBy(x => x.m.LevelGroup).OrderBy(g => g.Key).Select(g => g.First()).ToList();
    var others = GameData.AllRecipes().Where(r => r.IsExpert && !benchMissions.Any(m => m.Crafts.Any(c => c.RecipeId == r.RowId)))
        .OrderByDescending(r => r.RowId).DistinctBy(r => r.ItemName).Take(2).ToList();
    var targets = cosmicExpert.Select(x => (x.r, $"Cosmic Stufe {x.m.LevelGroup}")).Concat(others.Select(r => (r, "Experte"))).ToList();
    if (int.TryParse(Environment.GetEnvironmentVariable("MC_BENCH_TARGETS"), out var maxTargets))
        targets = targets.Take(maxTargets).ToList();
    Condition[] conds = [Condition.Normal, Condition.Good, Condition.Centered, Condition.Sturdy, Condition.Pliant, Condition.Malleable, Condition.Primed, Condition.GoodOmen];
    var statSets = new[] { ("BiS", 5400, 5400, 700), ("mittel", 4800, 4600, 650) };
    var grand = new List<double>();
    foreach (var (r, kind) in targets)
    foreach (var (statName, craft, control, cp) in statSets)
    {
        using var svc = new SolverService(new Configuration());
        var stats = new CrafterStats(r.JobId, 100, craft, control, cp, false, false, true);
        var settings = svc.BuildSettings(r, stats, 0);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        CraftPlan plan;
        try { plan = svc.Solve(settings); }
        catch (Exception e) { Console.WriteLine($"{r.ItemName} ({kind}, {statName}): {e.Message}"); continue; }
        var first = sw.Elapsed.TotalSeconds;
        var precompute = svc.SolverFor(settings).LastPrecomputeTime.TotalSeconds;
        // optional: simulate the in-game animation (ms) during which the look-ahead runs
        var animMs = int.TryParse(Environment.GetEnvironmentVariable("MC_LOOKAHEAD_MS"), out var am) ? am : 0;
        var times = new Dictionary<string, List<double>> { ["Plan folgen"] = new(), ["Normal, neu rechnen"] = new(), ["Sonderzustand"] = new() };
        var perCraft = new List<double>();
        var rng = new Random(4711);
        var reached = 0;
        for (var run = 0; run < runs; run++)
        {
            var state = SimulationState.Initial(settings);
            var p = plan;
            var index = 0;
            var cond = Condition.Normal;
            var craftTime = 0.0;
            for (var step = 0; step < 80 && !state.IsFinal(settings); step++)
            {
                var follows = cond == Condition.Normal && index < p.Actions.Count && p.StatesBefore[index].Equals(state);
                var key = cond != Condition.Normal ? "Sonderzustand" : follows ? "Plan folgen" : "Normal, neu rechnen";
                sw.Restart();
                p = svc.Decide(settings, state, cond, p, index);
                var t = sw.Elapsed.TotalSeconds;
                times[key].Add(t);
                craftTime += t;
                if (Simulator.UseAction(state, p.Actions[0], cond, settings, out var next) != ActionError.None)
                    break;
                if (animMs > 0)
                {
                    svc.LookAhead(settings, next, p, 1, cond == Condition.GoodOmen ? [Condition.Good] : conds.Skip(1).ToList());
                    Thread.Sleep(animMs);
                }
                state = next;
                index = 1;
                cond = cond == Condition.GoodOmen ? Condition.Good : rng.NextDouble() < 0.5 ? Condition.Normal : conds[rng.Next(1, conds.Length)];
            }
            if (state.Quality >= settings.MaxQuality && state.Progress >= settings.MaxProgress)
                reached++;
            perCraft.Add(craftTime);
        }
        grand.Add(perCraft.Average());
        string Fmt(List<double> l)
        {
            if (l.Count == 0) return "-";
            var o = l.OrderBy(x => x).ToList();
            return $"n={l.Count} Ø {1000 * l.Average():F0} ms, p90 {1000 * o[(int)(0.9 * (o.Count - 1))]:F0} ms, max {1000 * o[^1]:F0} ms";
        }
        Console.WriteLine($"{r.ItemName} ({kind}, {statName}, {settings.MaxProgress}/{settings.MaxQuality}/{settings.MaxDurability}): Startrotation {first:F2} s (Tabellen {precompute:F2} s), {plan.Result.Steps} Schritte, Q {Math.Min(plan.Result.Quality, settings.MaxQuality)}");
        foreach (var (k, l) in times)
            Console.WriteLine($"    {k,-20} {Fmt(l)}");
        Console.WriteLine($"    pro Craft gewartet: Ø {perCraft.Average():F2} s, max {perCraft.Max():F2} s; 100 %: {reached}/{runs}; aus Speicher/Vorausberechnung: {svc.DecisionHits}");
    }
    Console.WriteLine($"Summe Ø Rechenzeit pro Craft über alle: {grand.Sum():F2} s");
    return 0;
}

if (Environment.GetEnvironmentVariable("MC_CACHE_FILE") is { Length: > 0 } cacheFile)
{
    // plan cache: same recipe again = no new search, also after a restart (plan file); starting quality from HQ
    File.Delete(cacheFile);
    var cfg = new Configuration();
    var rcp = GameData.AllRecipes().First(r => r.ItemName == "Roast Chicken");
    var st = new CrafterStats(rcp.JobId, 100, 5400, 5400, 700, false, false, true);
    bool ok = true;
    void CacheCheck(string what, bool cond) { Console.WriteLine($"{(cond ? "PASS" : "FAIL")}  {what}"); ok &= cond; }
    List<string> first;
    ushort firstQuality;
    using (var s1 = new SolverService(cfg))
    {
        s1.UsePlanFile(cacheFile);
        var set = s1.BuildSettings(rcp, st, 0);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var p1 = s1.Solve(set);
        var t1 = sw.Elapsed.TotalSeconds;
        sw.Restart();
        var p2 = s1.Solve(set);
        var t2 = sw.Elapsed.TotalSeconds;
        first = p1.Actions.Select(a => a.ToString()).ToList();
        firstQuality = p1.Result.Quality;
        CacheCheck($"gleiches Rezept erneut: {t1:F2} s → {t2 * 1000:F1} ms, gleiche Rotation", ReferenceEquals(p1, p2) && t2 < 0.05);
        // with starting quality from HQ materials: own entry, plan starts at that quality
        var iqTest = (ushort)3000;
        var p3 = s1.Solve(set, SimulationState.Initial(set, iqTest));
        CacheCheck($"mit Startqualität {iqTest}: eigener Eintrag, Plan beginnt bei {p3.StatesBefore[0].Quality}, Qualität {p3.Result.Quality}/{set.MaxQuality}",
            !ReferenceEquals(p3, p1) && p3.StatesBefore[0].Quality == iqTest && s1.CachedPlan(set, iqTest) == p3 && p3.Result.Quality >= p1.Result.Quality);
        // a mid-craft state is not cached
        var mid = p1.StatesBefore[3];
        var pm = s1.Solve(set, mid);
        CacheCheck("Zwischenstand wird nicht als Startrotation gespeichert", s1.CachedPlan(set, mid.Quality) is null || mid.Quality == 0 && s1.CachedPlan(set, 0) == p1);
    }
    CacheCheck($"Datei geschrieben ({new FileInfo(cacheFile).Length} Bytes)", File.Exists(cacheFile));
    using (var s2 = new SolverService(cfg))
    {
        s2.UsePlanFile(cacheFile);
        var set = s2.BuildSettings(rcp, st, 0);
        var cached = s2.CachedPlan(set);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var p = s2.Solve(set);
        CacheCheck($"nach Neustart aus Datei: {sw.Elapsed.TotalMilliseconds:F1} ms, gleiche Rotation, Qualität {p.Result.Quality}",
            cached != null && ReferenceEquals(cached, p) && p.Actions.Select(a => a.ToString()).SequenceEqual(first) && p.Result.Quality == firstQuality);
        CacheCheck("Eintrag mit Startqualität ebenfalls geladen", s2.CachedPlan(set, 3000) != null);
        var other = s2.BuildSettings(rcp, st with { Cp = 650 }, 0);
        CacheCheck("andere Werte (CP 650) → kein Treffer", s2.CachedPlan(other) == null);
    }
    // a whole mission: only the first piece may be solved, every further piece reuses that rotation
    using (var s3 = new SolverService(cfg))
    {
        var fruitcake = CosmicData.Missions().Where(m => m.Crafts.Any(c => c.IsMain && GameData.GetRecipe(c.RecipeId)?.ItemName == "Stable Fruitcake")).ToList();
        foreach (var m in fruitcake)
            Console.WriteLine($"  Mission „{m.Name.Trim()}“: {string.Join(", ", m.Crafts.Select(c => $"{c.Quantity}× {GameData.GetRecipe(c.RecipeId)?.ItemName}{(c.IsMain ? "" : " (Vorprodukt)")}"))}, {m.StellarSteadyHandCharges} Ladungen");
        var mission = fruitcake.FirstOrDefault(m => m.Name.Trim() == "High-quality Foodstuffs") ?? fruitcake.FirstOrDefault()
                      ?? CosmicData.Missions().First(m => m.StellarSteadyHandCharges > 0 && m.Crafts.Any(c => c.IsMain && c.Quantity > 1));
        var main = mission.Crafts.First(c => c.IsMain);
        var r = GameData.GetRecipe(main.RecipeId)!;
        var stats = new CrafterStats(r.JobId, 100, 5400, 5400, 776, false, false, true);
        var values = GameData.GetRecipeValues(r.RowId, 100, 5400, 5400);
        var hqC = r.Ingredients.Select(i => i.CanBeHq && GameData.RecipesForItem(i.ItemId).Any() ? i.Amount : 0).ToList();
        var iqM = GameData.InitialQuality(r, values.MaxQuality, hqC);
        var charges = mission.StellarSteadyHandCharges;
        var solved = new List<int>();
        var parts = new List<string>();
        for (var i = 0; i < main.Quantity; i++)
        {
            var known = s3.CosmicSettings(r, stats, charges, main.Quantity - i, iqM);
            var plan = known != null ? s3.CachedPlan(known, iqM) : null;
            if (plan == null)
            {
                solved.Add(i + 1);
                plan = known != null ? s3.Solve(known, SimulationState.Initial(known, iqM)) : s3.SolveCosmic(r, stats, charges, main.Quantity - i, iqM);
            }
            var used = plan.Actions.Count(a => a == CraftAction.StellarSteadyHand);
            charges -= used;
            parts.Add($"{plan.Actions.Count} Schritte/{used} L./{Math.Min((int)plan.Result.Quality, plan.Settings.MaxQuality)}");
        }
        CacheCheck($"Mission „{mission.Name.Trim()}“: {main.Quantity}× {r.ItemName} (Startqualität {iqM}, {mission.StellarSteadyHandCharges} Ladungen) – {string.Join(", ", parts)}; neu berechnet: Stück {string.Join(", ", solved)}",
            solved.Count == 1 && solved[0] == 1);
        // more starting quality than last time: the stored rotation is reused
        var set = s3.BuildSettings(r, stats, 0);
        var basePlan = s3.Solve(set, SimulationState.Initial(set, iqM));
        var more = (ushort)Math.Min(values.MaxQuality - 1, iqM + 500);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var reused = s3.CachedPlan(set, more);
        CacheCheck($"mehr Startqualität ({iqM} → {more}): gespeicherte Rotation wiederverwendet ({sw.Elapsed.TotalMilliseconds:F1} ms), erreicht {reused?.Result.Quality}/{set.MaxQuality}",
            basePlan.Result.ReachesTargetQuality ? reused != null && reused.Result.ReachesTargetQuality && reused.StatesBefore[0].Quality == more : reused == null);
        CacheCheck("weniger Startqualität: keine Wiederverwendung", s3.CachedPlan(set, (ushort)Math.Max(0, iqM - 500)) == null || iqM < 500);
    }

    // Cosmic: starting quality of a main item from an HQ intermediate
    var cosmicMain = GameData.AllRecipes().Where(r => r.IsCosmic && r.QualityMatters)
        .FirstOrDefault(r => r.Ingredients.Any(i => i.CanBeHq && GameData.RecipesForItem(i.ItemId).Any(x => GameData.AllRecipes().Any(r2 => r2.RowId == x && r2.IsCosmic))));
    if (cosmicMain != null)
    {
        var inter = cosmicMain.Ingredients.First(i => i.CanBeHq && GameData.RecipesForItem(i.ItemId).Any(x => GameData.AllRecipes().Any(r2 => r2.RowId == x && r2.IsCosmic)));
        var values = GameData.GetRecipeValues(cosmicMain.RowId, 100, 5400, 5400);
        var hqCosmic = cosmicMain.Ingredients.Select(i => i.ItemId == inter.ItemId ? i.Amount : 0).ToList();
        var iqC = GameData.InitialQuality(cosmicMain, values.MaxQuality, hqCosmic);
        Console.WriteLine($"Cosmic {cosmicMain.ItemName}: Vorprodukt {inter.Name} ×{inter.Amount} in HQ → Startqualität {iqC}/{values.MaxQuality} (Faktor {cosmicMain.MaterialQualityFactor} %)");
    }
    else
        Console.WriteLine("Kein Cosmic-Rezept mit HQ-fähigem Vorprodukt gefunden.");
    File.Delete(cacheFile);
    return ok ? 0 : 1;
}

if (Environment.GetEnvironmentVariable("MC_PLAN") == "1")
{
    // bulk order: 500 crafts of a level-100 recipe that has a craftable ingredient
    var all = GameData.AllRecipes();
    var target = all.Where(r => r.ClassJobLevel == 100 && !r.IsCosmic && !r.IsExpert)
        .FirstOrDefault(r => r.Ingredients.Any(i => GameData.RecipesForItem(i.ItemId).Any()))!;
    var sub = target.Ingredients.First(i => GameData.RecipesForItem(i.ItemId).Any());
    var empty = MaterialPlanner.Plan(target, 500, true, _ => 0);
    Console.WriteLine($"{target.ItemName} ×500 (leeres Inventar): {empty.Intermediates.Count} Vorprodukte, {empty.Raw.Count} Rohstoffe, vollständig: {empty.Complete}");
    foreach (var l in empty.Intermediates) Console.WriteLine($"  Vorprodukt {l.Name}: {l.Needed} benötigt → {l.Crafts}× {l.CraftedWith!.ItemName} (je {l.CraftedWith.AmountResult})");
    foreach (var l in empty.Raw.Take(6)) Console.WriteLine($"  Rohstoff {l.Name}: {l.Needed}");
    var subRecipe = MaterialPlanner.PickRecipe(sub.ItemId, target)!;
    var expect = (sub.Amount * 500 + subRecipe.AmountResult - 1) / subRecipe.AmountResult;
    var ok1 = empty.Intermediates.Any(l => l.ItemId == sub.ItemId && l.Crafts == expect) && !empty.Complete;
    var full = MaterialPlanner.Plan(target, 500, true, _ => 1_000_000);
    var ok2 = full.Complete && full.Intermediates.Count == 0 && full.Raw.All(r => r.Missing == 0);
    // half of the intermediate in stock: only the rest is crafted
    var half = MaterialPlanner.Plan(target, 500, true, id => id == sub.ItemId ? sub.Amount * 250 : 0);
    var expectHalf = (sub.Amount * 250 + subRecipe.AmountResult - 1) / subRecipe.AmountResult;
    var ok3 = half.Intermediates.Any(l => l.ItemId == sub.ItemId && l.Crafts == expectHalf);
    var noInter = MaterialPlanner.Plan(target, 500, false, _ => 0);
    var ok4 = noInter.Intermediates.Count == 0 && noInter.Raw.Any(r => r.ItemId == sub.ItemId && r.Needed == sub.Amount * 500);
    Console.WriteLine($"Vorprodukt-Crafts {expect}: {ok1} · alles im Inventar: {ok2} · halber Vorrat → {expectHalf} Crafts: {ok3} · ohne Vorprodukte: {ok4}");
    // crafting order for every recipe: what an intermediate uses is crafted before it
    int checkedOrders = 0, wrongOrders = 0, shared = 0;
    foreach (var recipe in all)
    {
        var plan = MaterialPlanner.Plan(recipe, 3, true, _ => 0);
        var order = MaterialPlanner.CraftOrder(plan);
        var position = order.Select((l, i) => (l.ItemId, i)).ToDictionary(x => x.ItemId, x => x.i);
        var wrong = order.Count != plan.Intermediates.Count ||
                    order.Where((l, i) => l.CraftedWith!.Ingredients.Any(g => position.TryGetValue(g.ItemId, out var at) && at >= i)).Any();
        checkedOrders++;
        if (wrong) wrongOrders++;
        if (order.Any(l => recipe.Ingredients.Any(g => g.ItemId == l.ItemId) && order.Any(o => o.CraftedWith!.Ingredients.Any(g => g.ItemId == l.ItemId)))) shared++;
    }
    Console.WriteLine($"Vorprodukt-Reihenfolge: {checkedOrders} Rezepte, {wrongOrders} falsch, {shared} mit gemeinsam genutztem Vorprodukt");
    return ok1 && ok2 && ok3 && ok4 && wrongOrders == 0 ? 0 : 1;
}

if (Environment.GetEnvironmentVariable("MC_SCORE") == "1")
{
#pragma warning disable PendingExcelSchema
    var recipeSheet = english.GetExcelSheet<Lumina.Excel.Sheets.Recipe>()!;
    var refin = english.GetExcelSheet<Lumina.Excel.Sheets.Experimental.WKSMissionToDoEvalutionRefin>()!;
    var units = english.GetExcelSheet<Lumina.Excel.Sheets.Experimental.WKSMissionUnit>()!;

    var ms = CosmicData.Missions();
    var keys = new Dictionary<string, int>();
    foreach (var m in ms)
        foreach (var c in m.Crafts)
        {
            var row = recipeSheet.GetRow(c.RecipeId);
            var k = $"{(c.IsMain ? "Haupt" : "Vor")} key={row.CollectableMetadataKey} meta={(row.CollectableMetadata.RowId != 0 ? "ja" : "nein")} canHq={row.CanHq} alwaysColl={row.ItemResult.Value.AlwaysCollectable}";
            keys[k] = keys.GetValueOrDefault(k) + 1;
        }
    foreach (var (k, v) in keys) Console.WriteLine($"{v,5}  {k}");
    var percents = new Dictionary<string, int>();
    foreach (var m in ms)
        foreach (var c in m.Crafts.Where(c => c.IsMain))
        {
            var row = recipeSheet.GetRow(c.RecipeId);
            if (row.CollectableMetadataKey != 7) continue;
            var r = refin.GetRow(row.CollectableMetadata.RowId);
            var k = $"{r.LowPercent}/{r.MidPercent}/{r.HighPercent}";
            percents[k] = percents.GetValueOrDefault(k) + 1;
        }
    foreach (var (k, v) in percents.OrderByDescending(x => x.Value)) Console.WriteLine($"{v,5}  Low/Mid/High {k}");
    foreach (var m in ms.Where(m => m.Crafts.Any(c => c.IsMain && GameData.GetRecipe(c.RecipeId)?.ItemName == "Large Enrichment Oven")))
    {
        var c = m.Crafts.First(c => c.IsMain);
        var row = recipeSheet.GetRow(c.RecipeId);
        var r = refin.GetRow(row.CollectableMetadata.RowId);
        Console.WriteLine($"  Oven: Mission #{m.MissionId} {m.Name} [{m.Zone.Name}] Gruppe {m.LevelGroup} Rezept {c.RecipeId} meta {row.CollectableMetadata.RowId}: {r.LowPercent}/{r.MidPercent}/{r.HighPercent}");
    }
    var groups = new Dictionary<string, int>();
    foreach (var m in ms)
        foreach (var c in m.Crafts.Where(c => c.IsMain))
        {
            var row = recipeSheet.GetRow(c.RecipeId);
            if (row.CollectableMetadataKey != 7) continue;
            var r = refin.GetRow(row.CollectableMetadata.RowId);
            var k = $"Gruppe {m.LevelGroup}: {r.LowPercent}/{r.MidPercent}/{r.HighPercent}";
            groups[k] = groups.GetValueOrDefault(k) + 1;
        }
    foreach (var (k, v) in groups.OrderBy(x => x.Key)) Console.WriteLine($"{v,5}  {k}");
    foreach (var rr in english.GetExcelSheet<Lumina.Excel.Sheets.Experimental.WKSMissionToDoEvalutionRefin>()!) Console.WriteLine($"  refin {rr.RowId}: {rr.LowPercent}/{rr.MidPercent}/{rr.HighPercent}");
    var sshMissions = ms.Where(m => m.StellarSteadyHandCharges > 0).ToList();
    Console.WriteLine($"SSH-Missionen: {sshMissions.Count}, davon mit Vorprodukten {sshMissions.Count(m => m.Crafts.Any(c => !c.IsMain))}, mit mehr als einem Hauptstück {sshMissions.Count(m => m.Crafts.Where(c => c.IsMain).Sum(c => c.Quantity) > 1)}, Ladungen {string.Join("/", sshMissions.Select(m => m.StellarSteadyHandCharges).Distinct())}");
    foreach (var m in sshMissions.Where(m => m.Crafts.Any(c => !c.IsMain) || m.Crafts.Where(c => c.IsMain).Sum(c => c.Quantity) > 1).Take(4))
        Console.WriteLine($"  #{m.MissionId} {m.Name}: " + string.Join(", ", m.Crafts.Select(c => $"{(c.IsMain ? c.Quantity + "×" : "Vor")} {GameData.GetRecipe(c.RecipeId)?.ItemName}")));
    foreach (var id in new uint[] { 1, 2, 3, 545, 600, 1040, 1100, 1370, 1403, 1407 })
    {
        var m = ms.FirstOrDefault(x => x.MissionId == id);
        if (m == null) continue;
        var u = units.GetRow(id);
        var todo = u.MissionToDo[0].Value;
        var main = m.Crafts.Where(c => c.IsMain).Select(c =>
        {
            var row = recipeSheet.GetRow(c.RecipeId);
            var rv = GameData.GetRecipeValues(c.RecipeId, 100, 5000, 5000);
            var tiers = row.CollectableMetadataKey == 7 ? refin.GetRow(row.CollectableMetadata.RowId) : (Lumina.Excel.Sheets.Experimental.WKSMissionToDoEvalutionRefin?)null;
            return $"{row.ItemResult.Value.Name}×{c.Quantity} maxQ {rv.MaxQuality} canHq={row.CanHq} " + (tiers is { } t ? $"({t.LowPercent}/{t.MidPercent}/{t.HighPercent})" : "(keine Stufen)");
        });
        Console.WriteLine($"#{id} {m.Name} [{m.Zone}] kritisch={m.IsCritical} Bronze {todo.BronzeScore} Silber {u.SilverStarRequirement} Gold {u.GoldStarRequirement} Typ {todo.MissionType}: {string.Join(", ", main)}");
    }
    return 0;
}

var failures = 0;
var checks = 0;
void Check(bool ok, string what)
{
    checks++;
    if (!ok)
    {
        failures++;
        Console.WriteLine($"  FEHLER: {what}");
    }
}

RecipeInfo FindRecipe(string name) =>
    GameData.AllRecipes().FirstOrDefault(r => r.ItemName == name)
    ?? GameData.AllRecipes().First(r => r.ItemName.StartsWith(name));

// ---------------------------------------------------------------- A. recipe values
Console.WriteLine("A. Rezeptwerte (Fortschritt/Qualität/Haltbarkeit/Basiswerte)");
(string Name, int Craft, int Control, int Level, int Dur, int Prog, int Qual, int BP, int BQ)[] cases =
[
    ("Roast Chicken", 4956, 4963, 100, 70, 7500, 16500, 264, 274),
    ("Turali Pineapple Ponzecake", 4321, 4321, 94, 80, 5100, 9800, 280, 355),
    ("Smaller Water Otter Fountain Hardware", 3858, 4057, 100, 60, 7920, 17240, 216, 260),
    ("Grade 8 Tincture of Intelligence", 3858, 4057, 100, 70, 6600, 14040, 298, 387),
    ("Claro Walnut Spinning Wheel", 4000, 3962, 99, 80, 6300, 11400, 241, 304),
    ("Habitat Chair", 3849, 4282, 100, 70, 3564, 10440, 205, 240),
    ("Habitat Chair", 3796, 3447, 97, 70, 3078, 9222, 237, 279),
    ("Habitat Chair", 3796, 3447, 98, 70, 3240, 9570, 233, 274),
    ("Standard Indurate Rings", 3796, 3447, 93, 40, 2790, 4500, 256, 302),
    ("Lunar Alloy Ingot", 3796, 3447, 90, 80, 2345, 4248, 264, 267),
    ("Standard High-density Fiberboard", 3796, 3447, 91, 40, 2440, 3936, 267, 315),
    ("Lunar Alloy Ingot", 3796, 3447, 10, 80, 30, 147, 761, 1184),
];
foreach (var c in cases)
{
    var r = FindRecipe(c.Name);
    var v = GameData.GetRecipeValues(r.RowId, c.Level, c.Craft, c.Control);
    var ok = v.MaxDurability == c.Dur && v.MaxProgress == c.Prog && v.MaxQuality == c.Qual && v.BaseProgress == c.BP && v.BaseQuality == c.BQ;
    Console.WriteLine($"  {(ok ? "ok " : "XX ")} {r.ItemName} (#{r.RowId}, Lv{c.Level}): Dur {v.MaxDurability} Prog {v.MaxProgress} Qual {v.MaxQuality} BP {v.BaseProgress} BQ {v.BaseQuality}" +
                      (ok ? "" : $"  erwartet {c.Dur}/{c.Prog}/{c.Qual}/{c.BP}/{c.BQ}"));
    Check(ok, c.Name);
}
var ponzecake = FindRecipe("Turali Pineapple Ponzecake");
var hq = ponzecake.Ingredients.Select(i => i.Name == "Garlean Cheese" ? 1 : 0).ToList();
Console.WriteLine($"  Zutaten Ponzecake: {string.Join(", ", ponzecake.Ingredients.Select(i => $"{i.Amount}× {i.Name}{(i.CanBeHq ? "" : " (kein HQ)")}"))}");
var iq = GameData.InitialQuality(ponzecake, 9800, hq);
Console.WriteLine($"  Startqualität Ponzecake mit 1 HQ-Garlean Cheese: {iq} (erwartet 2180)");
Check(iq == 2180, "initial quality");
var otter = FindRecipe("Smaller Water Otter Fountain Hardware");
Check(otter.IsExpert, "otter hardware is expert");

// ---------------------------------------------------------------- B. cosmic missions
Console.WriteLine();
Console.WriteLine("B. Cosmic-Exploration-Missionen");
var missions = CosmicData.Missions();
foreach (var zone in CosmicData.Zones)
{
    var zm = missions.Where(m => m.Zone == zone).ToList();
    Console.WriteLine($"  {zone.Name}: {zm.Count} Handwerker-Missionen, {zm.Sum(m => m.Crafts.Count)} Rezepte, " +
                      $"{zm.Count(m => m.Crafts.Any(c => !c.IsMain))} mit Vorprodukten, {zm.Count(m => m.StellarSteadyHandCharges > 0)} mit Stellarer Ruhiger Hand");
    Check(zm.Count > 0, $"missions in {zone.Name}");
}
if (Environment.GetEnvironmentVariable("MC_EXPORT_MISSIONS") is { Length: > 0 } exportPath)
    File.WriteAllLines(exportPath, missions.Select(m => $"{m.MissionId};{m.StellarSteadyHandCharges};{m.JobId - 8};{string.Join(",", m.Crafts.Select(c => c.RecipeId).OrderBy(x => x))}"));
var allCosmicRecipes = missions.SelectMany(m => m.Crafts).Select(c => c.RecipeId).Distinct().ToList();
Console.WriteLine($"  insgesamt {missions.Count} Missionen, {allCosmicRecipes.Count} verschiedene Rezepte");
Check(allCosmicRecipes.All(id => GameData.GetRecipe(id) != null), "all mission recipes exist");

void ShowMission(CosmicMission m)
{
    Console.WriteLine($"  · {m.Name} [{m.Zone.Name}, {GameData.JobAbbreviation(m.JobId)}{(m.IsCritical ? ", kritisch" : "")}, SSH {m.StellarSteadyHandCharges}]");
    foreach (var c in m.Crafts)
    {
        var r = GameData.GetRecipe(c.RecipeId)!;
        var v = GameData.GetRecipeValues(r.RowId, 100, 5000, 5000);
        Console.WriteLine($"      {(c.IsMain ? $"{c.Quantity}×" : "Vorprodukt")} {r.ItemName} (#{r.RowId}) Prog {v.MaxProgress} Qual {v.MaxQuality} Dur {v.MaxDurability}{(r.IsExpert ? " Experte" : "")}{(r.IsCollectable ? " Sammel" : "")}");
    }
}
var bracelet = missions.FirstOrDefault(m => m.Crafts.Any(c => c.RecipeId == 36167));
if (bracelet != null)
{
    ShowMission(bracelet);
    var v = GameData.GetRecipeValues(36167, 100, 5000, 5000);
    Check(v.MaxProgress == 4422 && v.MaxQuality == 7080 && v.MaxDurability == 80, "Survey Bracelet values");
}
else Check(false, "mission with recipe 36167");
var meteoric = missions.Where(m => m.Crafts.Any(c => c.RecipeId is 36259 or 36322 or 36385)).ToList();
foreach (var m in meteoric)
    ShowMission(m);
Check(meteoric.Count > 0 && meteoric.All(m => m.Crafts.Count(c => c.IsMain) == 3), "3-recipe missions have 3 main crafts");
foreach (var m in missions.Where(m => m.Crafts.Any(c => !c.IsMain)).Take(3))
    ShowMission(m);
foreach (var m in missions.Where(m => m.IsCritical).Take(2))
    ShowMission(m);
foreach (var m in missions.Where(m => m.StellarSteadyHandCharges > 0).Take(2))
    ShowMission(m);
foreach (var zone in CosmicData.Zones.Skip(3))
    foreach (var m in missions.Where(m => m.Zone == zone).Take(2))
        ShowMission(m);
// every pre-craft must really be an ingredient of a main craft of the same mission
var preOk = missions.All(m => m.Crafts.Where(c => !c.IsMain).All(pre =>
{
    var item = GameData.GetRecipe(pre.RecipeId)!.ItemId;
    return m.Crafts.Where(c => c.IsMain).Any(main => GameData.GetRecipe(main.RecipeId)!.Ingredients.Any(i => i.ItemId == item));
}));
Check(preOk, "pre-crafts are ingredients of main crafts");
Check(missions.Where(m => !m.IsCritical).All(m => m.Crafts.Where(c => c.IsMain).All(c => c.Quantity >= 1)), "quantities >= 1");

// ---------------------------------------------------------------- C. actions
Console.WriteLine();
Console.WriteLine("C. Aktionen (Spiel-IDs je Job)");
foreach (var a in new[] { CraftAction.BasicSynthesis, CraftAction.BasicTouch, CraftAction.Veneration, CraftAction.Innovation, CraftAction.Manipulation,
             CraftAction.MuscleMemory, CraftAction.ByregotsBlessing, CraftAction.TrainedPerfection, CraftAction.QuickInnovation, CraftAction.StellarSteadyHand })
{
    var ids = Enumerable.Range(8, 8).Select(j => GameData.ActionId(a, (uint)j)).ToList();
    Console.WriteLine($"  {GameData.ActionName(a),-24} {string.Join(" ", ids)}");
    Check(ids.All(id => id != 0), $"action id {a}");
    if (a != CraftAction.StellarSteadyHand)
        Check(ids.Distinct().Count() == 8, $"8 job-specific ids for {a}");
}
Check(CraftActionInfo.All.All(a => GameData.ActionName(a).Length > 0), "all action names");
Check(CraftActionInfo.All.All(a => Enumerable.Range(8, 8).All(job => GameData.ActionIcon(a, (uint)job) != 0)), "all action icons for every crafter (rotation display)");

// ---------------------------------------------------------------- D. consumables
Console.WriteLine();
Console.WriteLine("D. Verbrauchsgüter");
var cons = GameData.Consumables();
foreach (var kind in Enum.GetValues<ConsumableKind>())
    Console.WriteLine($"  {kind}: {cons.Count(c => c.Kind == kind)}");
foreach (var c in cons.Where(c => c.Kind is ConsumableKind.Food or ConsumableKind.Medicine).OrderByDescending(c => c.ItemId).Take(6))
    Console.WriteLine($"    {c.Name} – {c.BonusText}");
Check(cons.Count(c => c.Kind == ConsumableKind.Food) > 20 && cons.Count(c => c.Kind == ConsumableKind.Medicine) > 5, "food/medicine list");
var food = cons.Where(c => c.Kind == ConsumableKind.Food).OrderByDescending(c => c.ItemId).First();
var bonus = GameData.ConsumableBonus(food.ItemId, true, 4000, 4000, 600);
Console.WriteLine($"    Bonus {food.Name} (HQ) bei 4000/4000/600: +{bonus.Craftsmanship}/+{bonus.Control}/+{bonus.Cp}");
Check(bonus.Craftsmanship + bonus.Control + bonus.Cp > 0, "food bonus");

// ---------------------------------------------------------------- E. end to end: solve + macro
Console.WriteLine();
Console.WriteLine("E. Solver mit echten Rezeptdaten");
var config = new Configuration();
using var solver = new SolverService(config);
void Solve(RecipeInfo r, CrafterStats stats, int ssh)
{
    var settings = solver.BuildSettings(r, stats, ssh);
    var sw = System.Diagnostics.Stopwatch.StartNew();
    var plan = solver.Solve(settings);
    Console.WriteLine($"  {r.ItemName} (#{r.RowId}{(r.IsCosmic ? ", Cosmic" : "")}{(r.IsExpert ? ", Experte" : "")}): Qualität {plan.Result.Quality}/{settings.MaxQuality}, " +
                      $"{plan.Result.Steps} Schritte, {sw.Elapsed.TotalSeconds:F1} s, SSH {ssh}");
    Check(plan.Result.FinalState.Progress >= settings.MaxProgress, $"{r.ItemName} finishes");
    // follow the plan under Normal conditions: the executor's decision must reproduce it
    var state = SimulationState.Initial(settings);
    var p = plan;
    var index = 0;
    var steps = 0;
    while (!state.IsFinal(settings) && steps < 100)
    {
        p = solver.Decide(settings, state, Condition.Normal, p, index);
        Simulator.TryUseAction(state, p.Actions[0], Condition.Normal, settings, out state);
        index = 1;
        steps++;
    }
    Check(state.Quality == plan.Result.FinalState.Quality && steps == plan.Result.Steps, $"{r.ItemName}: executor follows plan");
    // a Good condition in the middle: the decision must still lead to a finished craft with at least the same quality
    var s2 = SimulationState.Initial(settings);
    var p2 = plan;
    for (var i = 0; i < plan.Result.Steps / 2; i++)
        Simulator.TryUseAction(s2, plan.Actions[i], Condition.Normal, settings, out s2);
    p2 = solver.Decide(settings, s2, Condition.Good, plan, plan.Result.Steps / 2);
    Simulator.TryUseAction(s2, p2.Actions[0], Condition.Good, settings, out s2);
    Check(SimulationState.TryFromMacro(settings, p2.Actions.Skip(1), out var f2, out _, s2) && f2.Progress >= settings.MaxProgress &&
          Math.Min(f2.Quality, settings.MaxQuality) >= Math.Min(plan.Result.Quality, settings.MaxQuality), $"{r.ItemName}: Good condition replanning");
}
var lv100 = new CrafterStats(8, 100, 5400, 5400, 700, false, false, true);
var rc = FindRecipe("Roast Chicken");
Solve(rc, lv100 with { JobId = rc.JobId }, 0);
var survey = GameData.GetRecipe(36167)!;
Solve(survey, lv100 with { JobId = survey.JobId }, 0);
var sshMission = missions.FirstOrDefault(m => m.StellarSteadyHandCharges > 0 && m.Crafts.Any(c => c.IsMain));
if (sshMission != null)
{
    var r = GameData.GetRecipe(sshMission.Crafts.First(c => c.IsMain).RecipeId)!;
    Solve(r, lv100 with { JobId = r.JobId, Craftsmanship = 4800, Control = 4600, Cp = 650 }, sshMission.StellarSteadyHandCharges);
}
var expertCosmic = missions.SelectMany(m => m.Crafts).Select(c => GameData.GetRecipe(c.RecipeId)!).FirstOrDefault(r => r.IsExpert);
if (expertCosmic != null)
    Solve(expertCosmic, lv100 with { JobId = expertCosmic.JobId }, 0);

// ---------------------------------------------------------------- F. executor decisions under random conditions
Console.WriteLine();
Console.WriteLine("F. Ausführung mit zufälligen Zuständen (wie im Spiel)");
void RandomRuns(RecipeInfo r, CrafterStats stats, int ssh, int runs)
{
    var settings = solver.BuildSettings(r, stats, ssh);
    var plan = solver.Solve(settings);
    var rng = new Random(12345);
    Condition[] expertConditions = [Condition.Normal, Condition.Good, Condition.Centered, Condition.Sturdy, Condition.Pliant, Condition.Malleable, Condition.Primed, Condition.GoodOmen];
    var finished = 0;
    var atTarget = 0;
    var totalQuality = 0L;
    var maxDecide = 0.0;
    var maxWhere = "";
    var sumDecide = 0.0;
    var decisions = 0;
    for (var run = 0; run < runs; run++)
    {
        var state = SimulationState.Initial(settings);
        var p = plan;
        var index = 0;
        var cond = Condition.Normal;
        var steps = 0;
        while (!state.IsFinal(settings) && steps < 80)
        {
            var prepared = solver.SolverFor(settings).IsPrepared;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            p = solver.Decide(settings, state, cond, p, index);
            var t = sw.Elapsed.TotalSeconds;
            if (t > maxDecide)
                maxWhere = $"Schritt {steps + 1}, {cond}{(prepared ? "" : ", mit Aufbau der Tabellen")}";
            maxDecide = Math.Max(maxDecide, t);
            sumDecide += t;
            decisions++;
            if (Simulator.UseAction(state, p.Actions[0], cond, settings, out var next) != ActionError.None)
                break;
            state = next;
            index = 1;
            steps++;
            // next condition
            if (cond == Condition.GoodOmen)
                cond = Condition.Good;
            else if (cond == Condition.Excellent)
                cond = Condition.Poor;
            else if (r.IsExpert)
                cond = rng.NextDouble() < 0.5 ? Condition.Normal : expertConditions[rng.Next(1, expertConditions.Length)];
            else
            {
                var x = rng.NextDouble();
                cond = x < 0.04 ? Condition.Excellent : x < 0.24 ? Condition.Good : Condition.Normal;
            }
        }
        if (state.Progress >= settings.MaxProgress)
            finished++;
        if (state.Quality >= settings.MaxQuality)
            atTarget++;
        totalQuality += Math.Min(state.Quality, settings.MaxQuality);
    }
    Console.WriteLine($"  {r.ItemName}: {finished}/{runs} abgeschlossen, {atTarget}/{runs} mit Zielqualität {settings.MaxQuality} " +
                      $"(Plan ohne Zustände: {Math.Min(plan.Result.Quality, settings.MaxQuality)}), Ø Qualität {totalQuality / runs}, " +
                      $"Entscheidung Ø {1000 * sumDecide / Math.Max(1, decisions):F0} ms / max {1000 * maxDecide:F0} ms ({maxWhere})");
    Check(finished == runs, $"{r.ItemName}: all random runs finish");
    Check(totalQuality / runs >= Math.Min(plan.Result.Quality, settings.MaxQuality), $"{r.ItemName}: conditions never make quality worse on average");
}
var randomRuns = Environment.GetEnvironmentVariable("MC_SKIP_F") == "1" ? 0 : 20;
if (randomRuns > 0)
RandomRuns(rc, lv100 with { JobId = rc.JobId }, 0, 20);
if (randomRuns > 0)
    RandomRuns(survey, lv100 with { JobId = survey.JobId }, 0, 20);
if (expertCosmic != null && randomRuns > 0)
    RandomRuns(expertCosmic, lv100 with { JobId = expertCosmic.JobId }, 0, 20);
if (sshMission != null && randomRuns > 0)
{
    var r = GameData.GetRecipe(sshMission.Crafts.First(c => c.IsMain).RecipeId)!;
    RandomRuns(r, lv100 with { JobId = r.JobId, Craftsmanship = 4800, Control = 4600, Cp = 650 }, sshMission.StellarSteadyHandCharges, 20);
}

// ---------------------------------------------------------------- G. Cosmic score
Console.WriteLine();
Console.WriteLine("G. Cosmic-Punkte (Punktestufen, Verteilung der Stellaren Ruhigen Hand)");
// wiki example (Template:Cosmic Collectable Item Mission Score table): an EX+ item with max. collectability 1500 has its
// tiers at 900 / 1050 / 1350. EX+ missions use 60/70/90 % in the game data.
var exPlus = missions.Where(m => m.LevelGroup == 6).SelectMany(m => m.Crafts.Where(c => c.IsMain))
    .Select(c => GameData.GetRecipe(c.RecipeId)!).FirstOrDefault(r => GameData.CosmicScoreTiers(r.RowId) == (60, 70, 90));
Check(exPlus != null, "EX+ items with 60/70/90 % tiers");
var wiki = new[] { 60, 70, 90 }.Select(p => GameData.TierQuality(p, 15000)).ToArray();
Console.WriteLine($"  Formel mit dem Wiki-Beispiel (EX+, max. 15000): {string.Join("/", wiki)} (Wiki: 9000/10500/13500)");
Check(wiki.SequenceEqual([9000, 10500, 13500]), "score tier formula matches the wiki example");
if (exPlus != null)
{
    var max = GameData.GetRecipeValues(exPlus.RowId, 100, 5000, 5000).MaxQuality;
    var high = GameData.TierQuality(90, max);
    Console.WriteLine($"  {exPlus.ItemName}: max. Qualität {max}, Stufe 3 ab {high}; {high - 10}: {GameData.CosmicScoreText(exPlus.RowId, high - 10, max)}; 100 %: {GameData.CosmicScoreText(exPlus.RowId, max, max)}");
    Check(GameData.CosmicScoreTier(exPlus.RowId, max, max) == 3 && GameData.CosmicScoreTier(exPlus.RowId, high - 10, max) == 2, "score tier boundaries");
}
var tierCount = missions.SelectMany(m => m.Crafts.Where(c => c.IsMain)).Select(c => c.RecipeId).Distinct().Count(id => GameData.CosmicScoreTiers(id) != null);
Console.WriteLine($"  Hauptstücke mit Punktestufen: {tierCount}");
Check(tierCount > 300, "main items with score tiers");

// pre-crafts keep the charges for the scored items
var preMission = missions.FirstOrDefault(m => m.StellarSteadyHandCharges > 0 && m.Crafts.Any(c => !c.IsMain));
if (preMission != null)
{
    var pre = GameData.GetRecipe(preMission.Crafts.First(c => !c.IsMain).RecipeId)!;
    Check(CosmicData.ItemsSharingCharges(pre.RowId, preMission) == 0, "pre-craft shares no charges");
    var prePlan = solver.SolveCosmic(pre, lv100 with { JobId = pre.JobId }, preMission.StellarSteadyHandCharges, 0);
    Console.WriteLine($"  Vorprodukt {pre.ItemName}: {prePlan.Actions.Count(a => a == CraftAction.StellarSteadyHand)} Ladungen genutzt, Qualität {Math.Min(prePlan.Result.Quality, prePlan.Settings.MaxQuality)}/{prePlan.Settings.MaxQuality}");
    Check(!prePlan.Actions.Contains(CraftAction.StellarSteadyHand), "pre-craft uses no Stellar Steady Hand");
}

// several scored items share the mission's charges: compare with spending them greedily on the first item
var shareMission = missions.FirstOrDefault(m => m.StellarSteadyHandCharges > 1 && m.Crafts.Count(c => c.IsMain) == 1 && m.Crafts.First(c => c.IsMain).Quantity > 1);
if (shareMission != null)
{
    var main = shareMission.Crafts.First(c => c.IsMain);
    var r = GameData.GetRecipe(main.RecipeId)!;
    foreach (var (craft, control) in new[] { (4800, 4600), (4500, 4000) })
    {
        var stats = lv100 with { JobId = r.JobId, Craftsmanship = craft, Control = control, Cp = 620 };
        string Run(bool shared, out int[] qualities)
        {
            var charges = shareMission.StellarSteadyHandCharges;
            var parts = new List<string>();
            var qs = new List<int>();
            for (var i = 0; i < main.Quantity; i++)
            {
                var plan = shared ? solver.SolveCosmic(r, stats, charges, main.Quantity - i) : solver.Solve(solver.BuildSettings(r, stats, charges));
                var used = plan.Actions.Count(a => a == CraftAction.StellarSteadyHand);
                charges -= used;
                var q = Math.Min((int)plan.Result.Quality, plan.Settings.MaxQuality);
                qs.Add(q);
                parts.Add($"{q} ({used} L.)");
            }
            qualities = qs.ToArray();
            return string.Join(", ", parts);
        }
        var greedyText = Run(false, out var greedy);
        var sharedText = Run(true, out var sharedQ);
        Console.WriteLine($"  {shareMission.Name} ({main.Quantity}× {r.ItemName}, {shareMission.StellarSteadyHandCharges} Ladungen, {craft}/{control}):");
        Console.WriteLine($"    alle Ladungen sofort: {greedyText}");
        Console.WriteLine($"    verteilt:             {sharedText}");
        Check(sharedQ.Min() >= greedy.Min() && sharedQ.Sum() >= greedy.Sum(), $"sharing charges ({craft}/{control}) is never worse");
    }
}
else
{
    Check(false, "mission with several items and charges");
}

// ---------------------------------------------------------------- H. next job in advance
Console.WriteLine();
Console.WriteLine("H. Nächster Auftrag vorab (Cosmic-Mission mit Vorprodukt)");
{
    var hm = missions.FirstOrDefault(m => m.Crafts.Any(c => !c.IsMain) && m.Crafts.Any(c => c.IsMain && GameData.GetRecipe(c.RecipeId)?.ItemName == "Stable Fruitcake"))
             ?? missions.First(m => m.Crafts.Any(c => !c.IsMain) && m.Crafts.Any(c => c.IsMain));
    var preCraft = hm.Crafts.First(c => !c.IsMain);
    var pre = GameData.GetRecipe(preCraft.RecipeId)!;
    var mainCraft = hm.Crafts.First(c => c.IsMain);
    var main = GameData.GetRecipe(mainCraft.RecipeId)!;
    var slot = main.Ingredients.ToList().FindIndex(i => i.ItemId == pre.ItemId);
    // the mission data names the pre-craft without an amount: the executor queues as many as the main items need
    var preNeeded = slot >= 0 ? main.Ingredients[slot].Amount * mainCraft.Quantity : 0;
    Console.WriteLine($"  Mission „{hm.Name.Trim()}“: {preNeeded}× {pre.ItemName} (Vorprodukt), dann {mainCraft.Quantity}× {main.ItemName}; " +
                      $"Zutaten: {string.Join(", ", main.Ingredients.Select(i => $"{i.Amount}× {i.Name}{(i.CanBeHq ? " (HQ möglich)" : "")}"))}");
    // nothing in the bag yet, the pre-craft job still produces its pieces (in HQ)
    var predicted = CraftExecutor.PredictHqCounts(main, _ => 0, _ => 0, id => id == pre.ItemId ? preNeeded : 0);
    var expected = main.Ingredients.Select(i => i.ItemId == pre.ItemId && i.CanBeHq ? i.Amount : 0).ToList();
    Check(slot >= 0 && predicted.SequenceEqual(expected) && predicted.Sum() > 0, "next job: HQ intermediate predicted");
    // NQ pieces in the bag are used first by the game
    var withNq = CraftExecutor.PredictHqCounts(main, id => id == pre.ItemId ? 1 : 0, _ => 0, id => id == pre.ItemId ? 99 : 0);
    Check(slot < 0 || withNq[slot] == Math.Max(0, expected[slot] - 1), "next job: NQ in the bag comes first");

    var hStats = lv100 with { JobId = main.JobId, Cp = 776 };
    var hValues = GameData.GetRecipeValues(main.RowId, 100, hStats.Craftsmanship, hStats.Control);
    var hIq = GameData.InitialQuality(main, hValues.MaxQuality, predicted);
    var hCharges = hm.StellarSteadyHandCharges;
    using var ahead = new SolverService(config);
    var hsw = System.Diagnostics.Stopwatch.StartNew();
    var aheadTask = ahead.SolveCosmicAsync(main, hStats, hCharges, mainCraft.Quantity, hIq, "Vorab");
    Thread.Sleep(300); // the job starts while the solve in advance is still running
    var atStart = ahead.SolveCosmic(main, hStats, hCharges, mainCraft.Quantity, hIq);
    var hBoth = hsw.Elapsed.TotalSeconds;
    var aheadPlan = aheadTask.Result;
    using var reference = new SolverService(config);
    hsw.Restart();
    reference.SolveCosmic(main, hStats, hCharges, mainCraft.Quantity, hIq);
    var hOnce = hsw.Elapsed.TotalSeconds;
    Console.WriteLine($"  Startqualität vorhergesagt {hIq}; vorab + Auftragsstart zusammen {hBoth:F2} s, allein {hOnce:F2} s; " +
                      $"Suchen: {ahead.RotationsSolved} (allein {reference.RotationsSolved})");
    Check(atStart.Actions.SequenceEqual(aheadPlan.Actions), "next job: same rotation as worked out in advance");
    Check(ahead.RotationsSolved == reference.RotationsSolved, "next job: the job start waits for the solve in advance (no second search)");
    Check(ahead.CosmicSettings(main, hStats, hCharges, mainCraft.Quantity, hIq) is { } hk && ahead.CachedPlan(hk, hIq) != null,
        "next job: the job start finds the rotation in the cache");

    // the tables of the running craft stay while other rotations are solved
    using var pinTest = new SolverService(config);
    var pinned = pinTest.BuildSettings(survey, lv100 with { JobId = survey.JobId }, 0);
    pinTest.Solve(pinned);
    pinTest.Pin(pinned);
    for (var k = 1; k <= 4; k++)
        pinTest.Solve(pinTest.BuildSettings(survey, lv100 with { JobId = survey.JobId, Cp = (ushort)(700 - 20 * k) }, 0));
    Check(pinTest.SolverFor(pinned).IsPrepared, "tables of the running craft are kept");
}

// the game folder XIVLauncher uses (Windows), else the one of XIVLauncher.Core (Linux)
static string DefaultSqpack()
{
    if (!OperatingSystem.IsWindows())
        return Path.Combine(Environment.GetEnvironmentVariable("HOME")!, ".xlcore/ffxiv/game/sqpack");
    var launcher = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher", "launcherConfigV3.json");
    var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(launcher));
    return Path.Combine(json.RootElement.GetProperty("GamePath").GetString()!, "game", "sqpack");
}

// German macro
var german =new Lumina.GameData(sqpack, new LuminaOptions { DefaultExcelLanguage = Language.German, PanicOnSheetChecksumMismatch = false });
GameData.OfflineData = german;
GameData.ClearCaches();
var chicken = solver.Solve(solver.BuildSettings(rc, lv100 with { JobId = rc.JobId }, 0));
var macros = MacroGenerator.Generate(chicken.Actions, rc.JobId, config);
Console.WriteLine();
Console.WriteLine($"  Makros (deutsch) für {GameData.GetRecipe(rc.RowId)?.ItemName}: {macros.Count}");
Console.WriteLine("  " + macros[0].Replace("\n", "\n  "));
Check(macros.All(m => m.Split('\n').Length <= 15), "macro length");

Console.WriteLine();
Console.WriteLine(failures == 0 ? $"Alle {checks} Prüfungen bestanden." : $"{failures} von {checks} Prüfungen fehlgeschlagen.");
return failures == 0 ? 0 : 1;
