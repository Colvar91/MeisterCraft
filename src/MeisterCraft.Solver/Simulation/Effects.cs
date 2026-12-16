// Portions of this file are a C# port of raphael-rs (https://github.com/KonaeAkira/raphael-rs),
// Copyright KonaeAkira, licensed under the Apache License 2.0. See NOTICE.

using System.Runtime.CompilerServices;

namespace MeisterCraft.Solver.Simulation;

public enum Combo : byte
{
    None = 0,
    BasicTouch = 1,
    StandardTouch = 2,
    SynthesisBegin = 3,
}

/// <summary>
/// All buffs and per-synthesis flags packed into one 64-bit value.
/// Durations are "remaining steps". Packing lets the solver hash/compare states cheaply and
/// tick all buffs down with a single subtraction.
/// </summary>
public struct Effects : IEquatable<Effects>
{
    // bit layout (shift, width)
    private const int IqShift = 0, IqWidth = 4;
    private const int WnShift = 4, WnWidth = 4;
    private const int InnoShift = 8, InnoWidth = 3;
    private const int VenShift = 11, VenWidth = 3;
    private const int GsShift = 14, GsWidth = 3;
    private const int MmShift = 17, MmWidth = 3;
    private const int ManipShift = 20, ManipWidth = 4;
    private const int TpAvailBit = 24;
    private const int HsAvailBit = 25;
    private const int QiAvailBit = 26;
    private const int TpActiveBit = 27;
    private const int HsActiveBit = 28;
    private const int ComboShift = 29, ComboWidth = 2;
    private const int ExpedienceBit = 31;
    private const int SshChargesShift = 32, SshChargesWidth = 8;
    private const int SshShift = 40, SshWidth = 3;

    public ulong Bits;

    public Effects(ulong bits) => Bits = bits;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private readonly int Get(int shift, int width) => (int)((Bits >> shift) & ((1UL << width) - 1));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Set(int shift, int width, int value)
    {
        var mask = ((1UL << width) - 1) << shift;
        Bits = (Bits & ~mask) | (((ulong)value << shift) & mask);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private readonly bool GetBit(int bit) => (Bits & (1UL << bit)) != 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetBit(int bit, bool value)
    {
        if (value) Bits |= 1UL << bit;
        else Bits &= ~(1UL << bit);
    }

    public int InnerQuiet { readonly get => Get(IqShift, IqWidth); set => Set(IqShift, IqWidth, value); }
    public int WasteNot { readonly get => Get(WnShift, WnWidth); set => Set(WnShift, WnWidth, value); }
    public int Innovation { readonly get => Get(InnoShift, InnoWidth); set => Set(InnoShift, InnoWidth, value); }
    public int Veneration { readonly get => Get(VenShift, VenWidth); set => Set(VenShift, VenWidth, value); }
    public int GreatStrides { readonly get => Get(GsShift, GsWidth); set => Set(GsShift, GsWidth, value); }
    public int MuscleMemory { readonly get => Get(MmShift, MmWidth); set => Set(MmShift, MmWidth, value); }
    public int Manipulation { readonly get => Get(ManipShift, ManipWidth); set => Set(ManipShift, ManipWidth, value); }
    public bool TrainedPerfectionAvailable { readonly get => GetBit(TpAvailBit); set => SetBit(TpAvailBit, value); }
    public bool HeartAndSoulAvailable { readonly get => GetBit(HsAvailBit); set => SetBit(HsAvailBit, value); }
    public bool QuickInnovationAvailable { readonly get => GetBit(QiAvailBit); set => SetBit(QiAvailBit, value); }
    public bool TrainedPerfectionActive { readonly get => GetBit(TpActiveBit); set => SetBit(TpActiveBit, value); }
    public bool HeartAndSoulActive { readonly get => GetBit(HsActiveBit); set => SetBit(HsActiveBit, value); }
    public Combo Combo { readonly get => (Combo)Get(ComboShift, ComboWidth); set => Set(ComboShift, ComboWidth, (int)value); }
    /// <summary>Set after a successful Hasty Touch, allows Daring Touch on the next step.</summary>
    public bool Expedience { readonly get => GetBit(ExpedienceBit); set => SetBit(ExpedienceBit, value); }
    /// <summary>Remaining uses of the Cosmic Exploration action Stellar Steady Hand.</summary>
    public int StellarSteadyHandCharges { readonly get => Get(SshChargesShift, SshChargesWidth); set => Set(SshChargesShift, SshChargesWidth, value); }
    /// <summary>Remaining steps of the Stellar Steady Hand effect (100% success rate).</summary>
    public int StellarSteadyHand { readonly get => Get(SshShift, SshWidth); set => Set(SshShift, SshWidth, value); }

    // ---------- masks ----------

    private static ulong FieldBit(int shift, int width, int bit) => bit < width ? 1UL << (shift + bit) : 0UL;

    private static ulong TickBits(int bit) =>
        FieldBit(WnShift, WnWidth, bit) | FieldBit(InnoShift, InnoWidth, bit) | FieldBit(VenShift, VenWidth, bit)
        | FieldBit(GsShift, GsWidth, bit) | FieldBit(MmShift, MmWidth, bit) | FieldBit(ManipShift, ManipWidth, bit)
        | FieldBit(ExpedienceBit, 1, bit) | FieldBit(SshShift, SshWidth, bit);

    private static readonly ulong Tick0 = TickBits(0);
    private static readonly ulong Tick1 = TickBits(1);
    private static readonly ulong Tick2 = TickBits(2);
    private static readonly ulong Tick3 = TickBits(3);

    /// <summary>
    /// Bits that the Pareto-front comparison treats as "more is better" values. Every value sub-field has a
    /// non-value bit directly above it, which acts as a borrow guard in <c>ParetoFront.Dominates</c>.
    /// All value bits lie in the low 32 bits.
    /// </summary>
    public static readonly ulong ParetoValueMask =
        (1UL << IqShift)
        | (3UL << WnShift)
        | (3UL << InnoShift)
        | (3UL << VenShift)
        | (1UL << GsShift)
        | (3UL << ManipShift);

    /// <summary>Decrements every active timed effect by one step.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly Effects TickDown()
    {
        var b = Bits;
        var tick = (b & Tick0) | ((b & Tick1) >> 1) | ((b & Tick2) >> 2) | ((b & Tick3) >> 3);
        return new Effects(b - tick);
    }

    /// <summary>Removes everything that only matters for Quality (used by the Progress-only finish solver).</summary>
    public readonly Effects StripQualityEffects()
    {
        var e = this;
        e.InnerQuiet = 0;
        e.Innovation = 0;
        e.GreatStrides = 0;
        e.Expedience = false;
        e.QuickInnovationAvailable = false;
        return e;
    }

    public static Effects Initial(SimSettings settings)
    {
        var e = new Effects();
        e.TrainedPerfectionAvailable = settings.IsActionAllowed(CraftAction.TrainedPerfection);
        e.HeartAndSoulAvailable = settings.IsActionAllowed(CraftAction.HeartAndSoul);
        e.QuickInnovationAvailable = settings.IsActionAllowed(CraftAction.QuickInnovation);
        e.Combo = Combo.SynthesisBegin;
        e.StellarSteadyHandCharges = settings.StellarSteadyHandCharges;
        return e;
    }

    public readonly int ProgressModifier => 10 + (MuscleMemory != 0 ? 10 : 0) + (Veneration != 0 ? 5 : 0);
    public readonly int QualityModifier => (InnerQuiet + 10) * (10 + (GreatStrides != 0 ? 10 : 0) + (Innovation != 0 ? 5 : 0));

    public readonly bool Equals(Effects other) => Bits == other.Bits;
    public override readonly bool Equals(object? obj) => obj is Effects e && e.Bits == Bits;
    public override readonly int GetHashCode() => Bits.GetHashCode();
    public static bool operator ==(Effects a, Effects b) => a.Bits == b.Bits;
    public static bool operator !=(Effects a, Effects b) => a.Bits != b.Bits;

    public override readonly string ToString() =>
        $"IQ={InnerQuiet} WN={WasteNot} Inno={Innovation} Ven={Veneration} GS={GreatStrides} MM={MuscleMemory} Manip={Manipulation} " +
        $"TP={(TrainedPerfectionActive ? "active" : TrainedPerfectionAvailable ? "avail" : "-")} HS={(HeartAndSoulActive ? "active" : HeartAndSoulAvailable ? "avail" : "-")} " +
        $"QI={(QuickInnovationAvailable ? "avail" : "-")} Combo={Combo} Exp={Expedience} SSH={StellarSteadyHand}/{StellarSteadyHandCharges}";
}
