using MeisterCraft.Solver.Simulation;
using static MeisterCraft.Solver.Simulation.CraftAction;

/// <summary>Exact-value simulator checks (expected values from the raphael-rs simulator tests, verified in-game upstream).</summary>
internal static class SimulatorTests
{
    private static int _failures;

    private static void Check(string name, bool ok, string details)
    {
        Console.WriteLine($"{(ok ? "PASS " : "FAIL ")} sim:{name} {details}");
        if (!ok) _failures++;
    }

    private static SimSettings Settings(ushort cp, ushort dur, ushort progress, ushort quality, ushort bp, ushort bq, byte level) => new()
    {
        MaxCp = cp, MaxDurability = dur, MaxProgress = progress, MaxQuality = quality,
        BaseProgress = bp, BaseQuality = bq, JobLevel = level, AllowedActions = ActionMask.All,
    };

    private static void Macro(string name, SimSettings s, CraftAction[] actions, int cp, int dur, int progress, int quality, int? iq = null)
    {
        var ok = SimulationState.TryFromMacro(s, actions, out var st, out var failed);
        var match = ok && st.Cp == cp && st.Durability == dur && st.Progress == progress && st.Quality == quality && (iq is null || st.Effects.InnerQuiet == iq);
        Check(name, match, ok ? $"cp={st.Cp} dur={st.Durability} p={st.Progress} q={st.Quality} iq={st.Effects.InnerQuiet}" : $"invalid at {failed}");
    }

    public static int Run()
    {
        _failures = 0;
        {
            var s = Settings(50, 60, 33, 150, 4, 38, 50);
            var err = Simulator.UseAction(SimulationState.Initial(s), ImmaculateMend, Condition.Normal, s, out _);
            Check("level_requirement", err == ActionError.InsufficientLevel, err.ToString());
        }
        Macro("copper_gorget", Settings(50, 60, 33, 150, 4, 38, 10), [BasicSynthesis, BasicTouch, BasicTouch], 14, 30, 4, 76, 0);
        Macro("ironwood_spear", Settings(500, 80, 3100, 6800, 240, 307, 85),
            [MuscleMemory, Veneration, WasteNot, Groundwork, Manipulation, Innovation, PreparatoryTouch, PrudentTouch], 223, 60, 2520, 1473);
        Macro("skybuilders_stone", Settings(427, 60, 1080, 9900, 204, 253, 81),
            [Veneration, CarefulSynthesis, CarefulSynthesis, PreparatoryTouch, MasterMend, Innovation, PrudentTouch, BasicTouch, StandardTouch], 188, 25, 918, 2118, 5);
        Macro("diadochos_wristband", Settings(700, 70, 6600, 14040, 248, 270, 90),
            [MuscleMemory, WasteNot, Veneration, Groundwork, Groundwork, Groundwork, PrudentSynthesis, MasterMend, PrudentTouch, Innovation,
             PrudentTouch, PrudentTouch, PrudentTouch, PrudentTouch, MasterMend, Innovation, PrudentTouch, BasicTouch, StandardTouch, AdvancedTouch,
             GreatStrides, Innovation, Observe, AdvancedTouch, GreatStrides, ByregotsBlessing], 1, 5, 6323, 11475);

        // Condition handling (expert/cosmic conditions)
        {
            var s = Settings(500, 80, 3000, 6800, 240, 300, 100);
            var start = SimulationState.Initial(s);
            Simulator.TryUseAction(start, BasicTouch, Condition.Normal, s, out var normal);
            Simulator.TryUseAction(start, BasicTouch, Condition.Good, s, out var good);
            Simulator.TryUseAction(start, BasicTouch, Condition.Excellent, s, out var excellent);
            Simulator.TryUseAction(start, BasicTouch, Condition.Poor, s, out var poor);
            Check("condition_quality", normal.Quality == 300 && good.Quality == 450 && excellent.Quality == 1200 && poor.Quality == 150,
                $"N={normal.Quality} G={good.Quality} E={excellent.Quality} P={poor.Quality}");
            var splendor = s with { SplendorousTool = true };
            Simulator.TryUseAction(start, BasicTouch, Condition.Good, splendor, out var good2);
            Check("splendorous_good", good2.Quality == 525, $"q={good2.Quality}");
            Simulator.TryUseAction(start, BasicSynthesis, Condition.Malleable, s, out var mall);
            Check("malleable", mall.Progress == 432, $"p={mall.Progress}");
            Simulator.TryUseAction(start, MasterMend, Condition.Pliant, s, out var pliant);
            Check("pliant_cp", pliant.Cp == 500 - 44, $"cp={pliant.Cp}");
            Simulator.TryUseAction(start, Groundwork, Condition.Sturdy, s, out var sturdy);
            Check("sturdy_durability", sturdy.Durability == 70, $"dur={sturdy.Durability}");
            Simulator.TryUseAction(start, Innovation, Condition.Primed, s, out var primed);
            Check("primed_duration", primed.Effects.Innovation == 6, $"inno={primed.Effects.Innovation}");
            var tricksFails = Simulator.UseAction(start, TricksOfTheTrade, Condition.Normal, s, out _) == ActionError.SpecialConditionNotMet;
            var tricksGood = Simulator.TryUseAction(start with { Cp = 100 }, TricksOfTheTrade, Condition.Good, s, out var tricks) && tricks.Cp == 120;
            Check("tricks_of_the_trade", tricksFails && tricksGood, $"cp={tricks.Cp}");
        }
        return _failures;
    }
}
