namespace MeisterCraft.Solver.Simulation;

public struct SimulationState : IEquatable<SimulationState>
{
    public ushort Cp;
    public ushort Durability;
    public ushort Progress;
    public ushort Quality;
    public Effects Effects;

    public static SimulationState Initial(SimSettings settings, ushort initialQuality = 0) => new()
    {
        Cp = settings.MaxCp,
        Durability = settings.MaxDurability,
        Progress = 0,
        Quality = initialQuality,
        Effects = Effects.Initial(settings),
    };

    public readonly bool IsFinal(SimSettings settings) => Durability == 0 || Progress >= settings.MaxProgress;

    public readonly bool Equals(SimulationState o) =>
        Cp == o.Cp && Durability == o.Durability && Progress == o.Progress && Quality == o.Quality && Effects.Bits == o.Effects.Bits;

    public override readonly bool Equals(object? obj) => obj is SimulationState s && Equals(s);
    public override readonly int GetHashCode() => HashCode.Combine(Cp, Durability, Progress, Quality, Effects.Bits);

    public override readonly string ToString() =>
        $"Progress {Progress}, Quality {Quality}, Durability {Durability}, CP {Cp}, {Effects}";

    /// <summary>Runs a sequence of actions under Normal conditions. Returns false at the first invalid action.</summary>
    public static bool TryFromMacro(SimSettings settings, IEnumerable<CraftAction> actions, out SimulationState state, out int failedIndex, SimulationState? start = null)
    {
        state = start ?? Initial(settings);
        failedIndex = -1;
        var i = 0;
        foreach (var action in actions)
        {
            if (!Simulator.TryUseAction(state, action, Condition.Normal, settings, out var next))
            {
                failedIndex = i;
                return false;
            }
            state = next;
            i++;
        }
        return true;
    }
}
