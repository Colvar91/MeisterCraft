namespace MeisterCraft.Solver.Simulation;

/// <summary>
/// Crafting conditions. The numeric values match the index the game shows in the Synthesis window.
/// </summary>
public enum Condition : byte
{
    Normal = 0,
    Good = 1,
    Excellent = 2,
    Poor = 3,
    Centered = 4,
    Sturdy = 5,
    Pliant = 6,
    Malleable = 7,
    Primed = 8,
    GoodOmen = 9,
    Robust = 10,
}

/// <summary>Everything about a recipe + crafter that the simulator needs.</summary>
public sealed record SimSettings
{
    public required ushort MaxCp { get; init; }
    public required ushort MaxDurability { get; init; }
    public required ushort MaxProgress { get; init; }
    /// <summary>The quality the solver aims for (usually the recipe's max quality, or a lower target).</summary>
    public required ushort MaxQuality { get; init; }
    public required ushort BaseProgress { get; init; }
    public required ushort BaseQuality { get; init; }
    public required byte JobLevel { get; init; }
    public ActionMask AllowedActions { get; init; } = ActionMask.Regular;
    /// <summary>Uses of Stellar Steady Hand granted by the current Cosmic Exploration mission.</summary>
    public byte StellarSteadyHandCharges { get; init; }
    /// <summary>Splendorous/Cosmic main hand tool equipped: "Good" gives 1.75x instead of 1.5x quality.</summary>
    public bool SplendorousTool { get; init; }

    public bool IsActionAllowed(CraftAction action) =>
        JobLevel >= Simulator.LevelRequirement(action) && AllowedActions.Has(Simulator.MaskAction(action));

    public override string ToString() =>
        $"CP {MaxCp}, Dur {MaxDurability}, Progress {MaxProgress}, Quality {MaxQuality}, BaseP {BaseProgress}, BaseQ {BaseQuality}, Lv {JobLevel}, SSH {StellarSteadyHandCharges}";
}
