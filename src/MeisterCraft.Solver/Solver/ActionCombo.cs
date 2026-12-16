// C# port of raphael-rs (https://github.com/KonaeAkira/raphael-rs), Copyright KonaeAkira,
// licensed under the Apache License 2.0. See NOTICE.

using MeisterCraft.Solver.Simulation;

namespace MeisterCraft.Solver.Solver;

/// <summary>
/// The solver searches over "action combos": single actions plus a few fixed sequences whose
/// intermediate states are never useful on their own. Encoded in one byte.
/// </summary>
public static class ActionCombo
{
    public const byte TricksOfTheTrade = CraftActionInfo.Count;       // Heart and Soul + Tricks of the Trade
    public const byte IntensiveSynthesis = CraftActionInfo.Count + 1; // Heart and Soul + Intensive Synthesis
    public const byte PreciseTouch = CraftActionInfo.Count + 2;       // Heart and Soul + Precise Touch
    public const byte StandardTouch = CraftActionInfo.Count + 3;      // Basic Touch + Standard Touch
    public const byte AdvancedTouch = CraftActionInfo.Count + 4;      // Basic Touch + Standard Touch + Advanced Touch
    public const byte FocusedTouch = CraftActionInfo.Count + 5;       // Observe + Advanced Touch
    public const byte RefinedTouch = CraftActionInfo.Count + 6;       // Basic Touch + Refined Touch
    public const byte None = CraftActionInfo.Count + 7;
    /// <summary>Standard Touch + Advanced Touch: only for a start state right after Basic Touch (mid-craft re-solve).</summary>
    public const byte StandardAdvancedTouch = CraftActionInfo.Count + 8;
    private const byte Last = StandardAdvancedTouch;

    public static byte Single(CraftAction action) => (byte)action;

    private static readonly CraftAction[][] Sequences = BuildSequences();

    private static CraftAction[][] BuildSequences()
    {
        var result = new CraftAction[Last + 1][];
        for (var i = 0; i < CraftActionInfo.Count; i++)
            result[i] = [(CraftAction)i];
        result[TricksOfTheTrade] = [CraftAction.HeartAndSoul, CraftAction.TricksOfTheTrade];
        result[IntensiveSynthesis] = [CraftAction.HeartAndSoul, CraftAction.IntensiveSynthesis];
        result[PreciseTouch] = [CraftAction.HeartAndSoul, CraftAction.PreciseTouch];
        result[StandardTouch] = [CraftAction.BasicTouch, CraftAction.StandardTouch];
        result[AdvancedTouch] = [CraftAction.BasicTouch, CraftAction.StandardTouch, CraftAction.AdvancedTouch];
        result[FocusedTouch] = [CraftAction.Observe, CraftAction.AdvancedTouch];
        result[RefinedTouch] = [CraftAction.BasicTouch, CraftAction.RefinedTouch];
        result[None] = [];
        result[StandardAdvancedTouch] = [CraftAction.StandardTouch, CraftAction.AdvancedTouch];
        return result;
    }

    private static readonly byte[] DurationTable = BuildDurations();

    private static byte[] BuildDurations()
    {
        var d = new byte[Last + 1];
        for (var i = 0; i <= Last; i++)
            d[i] = (byte)Sequences[i].Sum(a => a.TimeCost());
        return d;
    }

    public static CraftAction[] Actions(byte combo) => Sequences[combo];
    public static byte Steps(byte combo) => (byte)Sequences[combo].Length;
    public static byte Duration(byte combo) => DurationTable[combo];

    public static readonly byte[] FullSearch =
    [
        AdvancedTouch,
        TricksOfTheTrade,
        IntensiveSynthesis,
        PreciseTouch,
        StandardTouch,
        FocusedTouch,
        RefinedTouch,
        // progress
        Single(CraftAction.BasicSynthesis),
        Single(CraftAction.Veneration),
        Single(CraftAction.MuscleMemory),
        Single(CraftAction.CarefulSynthesis),
        Single(CraftAction.Groundwork),
        Single(CraftAction.PrudentSynthesis),
        Single(CraftAction.RapidSynthesis),
        // quality
        Single(CraftAction.BasicTouch),
        Single(CraftAction.StandardTouch),
        Single(CraftAction.GreatStrides),
        Single(CraftAction.Innovation),
        Single(CraftAction.ByregotsBlessing),
        Single(CraftAction.PrudentTouch),
        Single(CraftAction.Reflect),
        Single(CraftAction.PreparatoryTouch),
        Single(CraftAction.AdvancedTouch),
        Single(CraftAction.TrainedFinesse),
        Single(CraftAction.TrainedEye),
        Single(CraftAction.QuickInnovation),
        Single(CraftAction.HastyTouch),
        Single(CraftAction.DaringTouch),
        // durability
        Single(CraftAction.MasterMend),
        Single(CraftAction.WasteNot),
        Single(CraftAction.WasteNot2),
        Single(CraftAction.Manipulation),
        Single(CraftAction.ImmaculateMend),
        Single(CraftAction.TrainedPerfection),
        // misc
        Single(CraftAction.DelicateSynthesis),
        Single(CraftAction.StellarSteadyHand),
    ];

    /// <summary>
    /// Combos to search from a state. The search itself never produces mid-combo states (see <see cref="TryUse"/>),
    /// but a mid-craft start state can be right after Basic Touch.
    /// </summary>
    public static byte[] SearchFrom(in SimulationState state) =>
        state.Effects.Combo == Combo.BasicTouch ? FullSearchAfterBasicTouch : FullSearch;

    private static readonly byte[] FullSearchAfterBasicTouch = [StandardAdvancedTouch, .. FullSearch];

    public static readonly byte[] ProgressOnlySearch =
    [
        IntensiveSynthesis,
        TricksOfTheTrade,
        // progress
        Single(CraftAction.BasicSynthesis),
        Single(CraftAction.Veneration),
        Single(CraftAction.MuscleMemory),
        Single(CraftAction.CarefulSynthesis),
        Single(CraftAction.Groundwork),
        Single(CraftAction.PrudentSynthesis),
        Single(CraftAction.RapidSynthesis),
        // durability
        Single(CraftAction.MasterMend),
        Single(CraftAction.WasteNot),
        Single(CraftAction.WasteNot2),
        Single(CraftAction.Manipulation),
        Single(CraftAction.ImmaculateMend),
        Single(CraftAction.TrainedPerfection),
        // misc
        Single(CraftAction.StellarSteadyHand),
    ];

    /// <summary>Applies a combo under Normal conditions.</summary>
    public static bool TryUse(SimSettings settings, in SimulationState state, byte combo, out SimulationState result)
    {
        var s = state;
        foreach (var action in Sequences[combo])
        {
            if (!Simulator.TryUseAction(s, action, Condition.Normal, settings, out s))
            {
                result = state;
                return false;
            }
        }
        // All combos are searched as ActionCombo, so reset the combo when the full combo isn't used (smaller state space).
        if (s.Effects.Combo != Combo.SynthesisBegin)
            s.Effects.Combo = Combo.None;
        // Expedience enables Daring Touch, which is only usable (reliably) under Stellar Steady Hand.
        if (s.Effects.StellarSteadyHand == 0)
            s.Effects.Expedience = false;
        result = s;
        return true;
    }
}
