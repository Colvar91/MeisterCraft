// Portions of this file are a C# port of raphael-rs (https://github.com/KonaeAkira/raphael-rs),
// Copyright KonaeAkira, licensed under the Apache License 2.0. See NOTICE.

namespace MeisterCraft.Solver.Simulation;

/// <summary>
/// All crafting actions the simulator and solver know about.
/// The numeric values are used as bit indices in <see cref="ActionMask"/> and must stay stable.
/// </summary>
public enum CraftAction : byte
{
    BasicSynthesis,
    BasicTouch,
    MasterMend,
    Observe,
    TricksOfTheTrade,
    WasteNot,
    Veneration,
    StandardTouch,
    GreatStrides,
    Innovation,
    WasteNot2,
    ByregotsBlessing,
    PreciseTouch,
    MuscleMemory,
    CarefulSynthesis,
    Manipulation,
    PrudentTouch,
    AdvancedTouch,
    Reflect,
    PreparatoryTouch,
    Groundwork,
    DelicateSynthesis,
    IntensiveSynthesis,
    TrainedEye,
    HeartAndSoul,
    PrudentSynthesis,
    TrainedFinesse,
    RefinedTouch,
    QuickInnovation,
    ImmaculateMend,
    TrainedPerfection,
    StellarSteadyHand,
    RapidSynthesis,
    HastyTouch,
    DaringTouch,
}

public static class CraftActionInfo
{
    public const int Count = 35;

    public static readonly CraftAction[] All = Enum.GetValues<CraftAction>();

    /// <summary>Animation lock in seconds, used for macro &lt;wait.N&gt; values.</summary>
    public static int TimeCost(this CraftAction action) => action switch
    {
        CraftAction.WasteNot or CraftAction.Veneration or CraftAction.GreatStrides or CraftAction.Innovation
            or CraftAction.WasteNot2 or CraftAction.Manipulation or CraftAction.StellarSteadyHand => 2,
        _ => 3,
    };

    /// <summary>
    /// Action ID of the Carpenter version of the action. Actions above 100000 live in the CraftAction sheet,
    /// the others in the Action sheet. Other crafting jobs use different IDs; the plugin maps them by name.
    /// </summary>
    public static uint CarpenterActionId(this CraftAction action) => action switch
    {
        CraftAction.BasicSynthesis => 100001,
        CraftAction.BasicTouch => 100002,
        CraftAction.MasterMend => 100003,
        CraftAction.Observe => 100010,
        CraftAction.TricksOfTheTrade => 100371,
        CraftAction.WasteNot => 4631,
        CraftAction.Veneration => 19297,
        CraftAction.StandardTouch => 100004,
        CraftAction.GreatStrides => 260,
        CraftAction.Innovation => 19004,
        CraftAction.WasteNot2 => 4639,
        CraftAction.ByregotsBlessing => 100339,
        CraftAction.PreciseTouch => 100128,
        CraftAction.MuscleMemory => 100379,
        CraftAction.CarefulSynthesis => 100203,
        CraftAction.Manipulation => 4574,
        CraftAction.PrudentTouch => 100227,
        CraftAction.AdvancedTouch => 100411,
        CraftAction.Reflect => 100387,
        CraftAction.PreparatoryTouch => 100299,
        CraftAction.Groundwork => 100403,
        CraftAction.DelicateSynthesis => 100323,
        CraftAction.IntensiveSynthesis => 100315,
        CraftAction.TrainedEye => 100283,
        CraftAction.HeartAndSoul => 100419,
        CraftAction.PrudentSynthesis => 100427,
        CraftAction.TrainedFinesse => 100435,
        CraftAction.RefinedTouch => 100443,
        CraftAction.QuickInnovation => 100459,
        CraftAction.ImmaculateMend => 100467,
        CraftAction.TrainedPerfection => 100475,
        CraftAction.StellarSteadyHand => 46843,
        CraftAction.RapidSynthesis => 100363,
        CraftAction.HastyTouch => 100355,
        CraftAction.DaringTouch => 100451,
        _ => 0,
    };

    /// <summary>English fallback names (used when no game data is available, e.g. in tests).</summary>
    public static string EnglishName(this CraftAction action) => action switch
    {
        CraftAction.BasicSynthesis => "Basic Synthesis",
        CraftAction.BasicTouch => "Basic Touch",
        CraftAction.MasterMend => "Master's Mend",
        CraftAction.Observe => "Observe",
        CraftAction.TricksOfTheTrade => "Tricks of the Trade",
        CraftAction.WasteNot => "Waste Not",
        CraftAction.Veneration => "Veneration",
        CraftAction.StandardTouch => "Standard Touch",
        CraftAction.GreatStrides => "Great Strides",
        CraftAction.Innovation => "Innovation",
        CraftAction.WasteNot2 => "Waste Not II",
        CraftAction.ByregotsBlessing => "Byregot's Blessing",
        CraftAction.PreciseTouch => "Precise Touch",
        CraftAction.MuscleMemory => "Muscle Memory",
        CraftAction.CarefulSynthesis => "Careful Synthesis",
        CraftAction.Manipulation => "Manipulation",
        CraftAction.PrudentTouch => "Prudent Touch",
        CraftAction.AdvancedTouch => "Advanced Touch",
        CraftAction.Reflect => "Reflect",
        CraftAction.PreparatoryTouch => "Preparatory Touch",
        CraftAction.Groundwork => "Groundwork",
        CraftAction.DelicateSynthesis => "Delicate Synthesis",
        CraftAction.IntensiveSynthesis => "Intensive Synthesis",
        CraftAction.TrainedEye => "Trained Eye",
        CraftAction.HeartAndSoul => "Heart and Soul",
        CraftAction.PrudentSynthesis => "Prudent Synthesis",
        CraftAction.TrainedFinesse => "Trained Finesse",
        CraftAction.RefinedTouch => "Refined Touch",
        CraftAction.QuickInnovation => "Quick Innovation",
        CraftAction.ImmaculateMend => "Immaculate Mend",
        CraftAction.TrainedPerfection => "Trained Perfection",
        CraftAction.StellarSteadyHand => "Stellar Steady Hand",
        CraftAction.RapidSynthesis => "Rapid Synthesis",
        CraftAction.HastyTouch => "Hasty Touch",
        CraftAction.DaringTouch => "Daring Touch",
        _ => action.ToString(),
    };

    public static bool IncreasesQuality(this CraftAction action) => action switch
    {
        CraftAction.BasicTouch or CraftAction.StandardTouch or CraftAction.ByregotsBlessing or CraftAction.PreciseTouch
            or CraftAction.PrudentTouch or CraftAction.AdvancedTouch or CraftAction.Reflect or CraftAction.PreparatoryTouch
            or CraftAction.DelicateSynthesis or CraftAction.TrainedEye or CraftAction.TrainedFinesse or CraftAction.RefinedTouch
            or CraftAction.HastyTouch or CraftAction.DaringTouch => true,
        _ => false,
    };

    public static bool IncreasesProgress(this CraftAction action) => action switch
    {
        CraftAction.BasicSynthesis or CraftAction.MuscleMemory or CraftAction.CarefulSynthesis or CraftAction.Groundwork
            or CraftAction.DelicateSynthesis or CraftAction.IntensiveSynthesis or CraftAction.PrudentSynthesis
            or CraftAction.RapidSynthesis => true,
        _ => false,
    };
}

/// <summary>Bit set of allowed actions.</summary>
public readonly record struct ActionMask(ulong Bits)
{
    public static ActionMask None => new(0);
    public static ActionMask All => new((1UL << CraftActionInfo.Count) - 1);

    /// <summary>All actions except Trained Eye and the specialist-only actions.</summary>
    public static ActionMask Regular => All.Remove(CraftAction.TrainedEye).Remove(CraftAction.HeartAndSoul).Remove(CraftAction.QuickInnovation);

    public bool Has(CraftAction action) => (Bits & (1UL << (int)action)) != 0;
    public ActionMask Add(CraftAction action) => new(Bits | (1UL << (int)action));
    public ActionMask Remove(CraftAction action) => new(Bits & ~(1UL << (int)action));
}
