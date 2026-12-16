// Portions of this file are a C# port of raphael-rs (https://github.com/KonaeAkira/raphael-rs),
// Copyright KonaeAkira, licensed under the Apache License 2.0. See NOTICE.
// Extended with the expert/cosmic conditions (Centered, Sturdy, Pliant, Malleable, Primed, Good Omen, Robust).

using System.Runtime.CompilerServices;

namespace MeisterCraft.Solver.Simulation;

public enum ActionError : byte
{
    None,
    Disabled,
    StateIsFinal,
    InsufficientLevel,
    InsufficientCp,
    /// <summary>Action has a success rate below 100% (only allowed under Stellar Steady Hand).</summary>
    UnreliableAction,
    NoRemainingUses,
    ComboRequirementNotMet,
    SpecialConditionNotMet,
}

/// <summary>
/// Exact, integer-based crafting simulator (Dawntrail formulas, patch 7.x).
/// </summary>
public static class Simulator
{
    public static byte LevelRequirement(CraftAction action) => action switch
    {
        CraftAction.BasicSynthesis => 1,
        CraftAction.BasicTouch => 5,
        CraftAction.MasterMend => 7,
        CraftAction.Observe => 13,
        CraftAction.TricksOfTheTrade => 13,
        CraftAction.WasteNot => 15,
        CraftAction.Veneration => 15,
        CraftAction.StandardTouch => 18,
        CraftAction.GreatStrides => 21,
        CraftAction.Innovation => 26,
        CraftAction.WasteNot2 => 47,
        CraftAction.ByregotsBlessing => 50,
        CraftAction.PreciseTouch => 53,
        CraftAction.MuscleMemory => 54,
        CraftAction.CarefulSynthesis => 62,
        CraftAction.Manipulation => 65,
        CraftAction.PrudentTouch => 66,
        CraftAction.AdvancedTouch => 68,
        CraftAction.Reflect => 69,
        CraftAction.PreparatoryTouch => 71,
        CraftAction.Groundwork => 72,
        CraftAction.DelicateSynthesis => 76,
        CraftAction.IntensiveSynthesis => 78,
        CraftAction.TrainedEye => 80,
        CraftAction.HeartAndSoul => 86,
        CraftAction.PrudentSynthesis => 88,
        CraftAction.TrainedFinesse => 90,
        CraftAction.RefinedTouch => 92,
        CraftAction.QuickInnovation => 96,
        CraftAction.ImmaculateMend => 98,
        CraftAction.TrainedPerfection => 100,
        CraftAction.StellarSteadyHand => 90,
        CraftAction.RapidSynthesis => 9,
        CraftAction.HastyTouch => 9,
        CraftAction.DaringTouch => 96,
        _ => 255,
    };

    /// <summary>Daring Touch is enabled/disabled together with Hasty Touch.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static CraftAction MaskAction(CraftAction action) => action == CraftAction.DaringTouch ? CraftAction.HastyTouch : action;

    /// <summary>Heart and Soul and Quick Innovation don't use up a step (buffs don't tick, combos survive).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IncreasesStepCount(CraftAction action) => action is not (CraftAction.HeartAndSoul or CraftAction.QuickInnovation);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsGoodOrExcellent(Condition c) => c is Condition.Good or Condition.Excellent;

    public static int BaseCpCost(in SimulationState s, CraftAction action) => action switch
    {
        CraftAction.BasicTouch => 18,
        CraftAction.MasterMend => 88,
        CraftAction.Observe => 7,
        CraftAction.WasteNot => 56,
        CraftAction.Veneration => 18,
        CraftAction.StandardTouch => s.Effects.Combo == Combo.BasicTouch ? 18 : 32,
        CraftAction.GreatStrides => 32,
        CraftAction.Innovation => 18,
        CraftAction.WasteNot2 => 98,
        CraftAction.ByregotsBlessing => 24,
        CraftAction.PreciseTouch => 18,
        CraftAction.MuscleMemory => 6,
        CraftAction.CarefulSynthesis => 7,
        CraftAction.Manipulation => 96,
        CraftAction.PrudentTouch => 25,
        CraftAction.AdvancedTouch => s.Effects.Combo == Combo.StandardTouch ? 18 : 46,
        CraftAction.Reflect => 6,
        CraftAction.PreparatoryTouch => 40,
        CraftAction.Groundwork => 18,
        CraftAction.DelicateSynthesis => 32,
        CraftAction.IntensiveSynthesis => 6,
        CraftAction.TrainedEye => 250,
        CraftAction.PrudentSynthesis => 18,
        CraftAction.TrainedFinesse => 32,
        CraftAction.RefinedTouch => 24,
        CraftAction.ImmaculateMend => 112,
        _ => 0,
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int CpCost(in SimulationState s, CraftAction action, Condition condition)
    {
        var cost = BaseCpCost(s, action);
        if (condition == Condition.Pliant)
            cost -= cost / 2; // rounds up
        return cost;
    }

    public static int BaseDurabilityCost(CraftAction action) => action switch
    {
        CraftAction.BasicSynthesis or CraftAction.BasicTouch or CraftAction.StandardTouch or CraftAction.ByregotsBlessing
            or CraftAction.PreciseTouch or CraftAction.MuscleMemory or CraftAction.CarefulSynthesis or CraftAction.AdvancedTouch
            or CraftAction.Reflect or CraftAction.DelicateSynthesis or CraftAction.IntensiveSynthesis or CraftAction.TrainedEye
            or CraftAction.RefinedTouch or CraftAction.RapidSynthesis or CraftAction.HastyTouch or CraftAction.DaringTouch => 10,
        CraftAction.PreparatoryTouch or CraftAction.Groundwork => 20,
        CraftAction.PrudentTouch or CraftAction.PrudentSynthesis => 5,
        _ => 0,
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int DurabilityCost(in SimulationState s, CraftAction action, Condition condition)
    {
        if (s.Effects.TrainedPerfectionActive)
            return 0;
        var cost = BaseDurabilityCost(action);
        if (s.Effects.WasteNot != 0)
            cost -= cost / 2; // rounds up
        if (condition is Condition.Sturdy or Condition.Robust)
            cost -= cost / 2;
        return cost;
    }

    private static int ActionProgressModifier(in SimulationState s, CraftAction action, Condition condition, SimSettings settings) => action switch
    {
        CraftAction.BasicSynthesis => settings.JobLevel < 31 ? 100 : 120,
        CraftAction.MuscleMemory => 300,
        CraftAction.CarefulSynthesis => settings.JobLevel < 82 ? 150 : 180,
        CraftAction.Groundwork => GroundworkModifier(s, condition, settings),
        CraftAction.DelicateSynthesis => settings.JobLevel < 94 ? 100 : 150,
        CraftAction.IntensiveSynthesis => 400,
        CraftAction.PrudentSynthesis => 180,
        CraftAction.RapidSynthesis => settings.JobLevel < 63 ? 250 : 500,
        _ => 0,
    };

    private static int GroundworkModifier(in SimulationState s, Condition condition, SimSettings settings)
    {
        var mod = settings.JobLevel < 86 ? 300 : 360;
        // Efficiency is halved if there is not enough durability left to pay the full cost.
        if (DurabilityCost(s, CraftAction.Groundwork, condition) > s.Durability)
            mod /= 2;
        return mod;
    }

    private static int ActionQualityModifier(in SimulationState s, CraftAction action) => action switch
    {
        CraftAction.BasicTouch => 100,
        CraftAction.StandardTouch => 125,
        CraftAction.ByregotsBlessing => 100 + 20 * s.Effects.InnerQuiet,
        CraftAction.PreciseTouch => 150,
        CraftAction.PrudentTouch => 100,
        CraftAction.AdvancedTouch => 150,
        CraftAction.Reflect => 300,
        CraftAction.PreparatoryTouch => 200,
        CraftAction.DelicateSynthesis => 100,
        CraftAction.TrainedFinesse => 100,
        CraftAction.RefinedTouch => 100,
        CraftAction.HastyTouch => 100,
        CraftAction.DaringTouch => 150,
        _ => 0,
    };

    public static int ProgressIncrease(in SimulationState s, CraftAction action, Condition condition, SimSettings settings)
    {
        var mod = ActionProgressModifier(s, action, condition, settings);
        if (mod == 0)
            return 0;
        var malleable = condition == Condition.Malleable ? 3UL : 2UL;
        var p = (ulong)settings.BaseProgress * (ulong)mod * (ulong)s.Effects.ProgressModifier * malleable / 2000UL;
        return (int)Math.Min(p, ushort.MaxValue);
    }

    public static int QualityIncrease(in SimulationState s, CraftAction action, Condition condition, SimSettings settings)
    {
        if (action == CraftAction.TrainedEye)
            return Math.Max(0, settings.MaxQuality - s.Quality);
        var mod = ActionQualityModifier(s, action);
        if (mod == 0)
            return 0;
        ulong quarters = condition switch
        {
            Condition.Good => settings.SplendorousTool ? 7UL : 6UL,
            Condition.Excellent => 16UL,
            Condition.Poor => 2UL,
            _ => 4UL,
        };
        var q = (ulong)settings.BaseQuality * (ulong)mod * (ulong)s.Effects.QualityModifier * quarters / 40000UL;
        return (int)Math.Min(q, ushort.MaxValue);
    }

    private static ActionError Precondition(in SimulationState s, CraftAction action, Condition condition)
    {
        var e = s.Effects;
        switch (action)
        {
            case CraftAction.TricksOfTheTrade:
            case CraftAction.PreciseTouch:
            case CraftAction.IntensiveSynthesis:
                return e.HeartAndSoulActive || IsGoodOrExcellent(condition) ? ActionError.None : ActionError.SpecialConditionNotMet;
            case CraftAction.ByregotsBlessing:
                return e.InnerQuiet == 0 ? ActionError.SpecialConditionNotMet : ActionError.None;
            case CraftAction.MuscleMemory:
            case CraftAction.Reflect:
            case CraftAction.TrainedEye:
                return e.Combo != Combo.SynthesisBegin ? ActionError.ComboRequirementNotMet : ActionError.None;
            case CraftAction.PrudentTouch:
            case CraftAction.PrudentSynthesis:
                return e.WasteNot != 0 ? ActionError.SpecialConditionNotMet : ActionError.None;
            case CraftAction.HeartAndSoul:
                return e.HeartAndSoulAvailable ? ActionError.None : ActionError.NoRemainingUses;
            case CraftAction.TrainedFinesse:
                return e.InnerQuiet < 10 ? ActionError.SpecialConditionNotMet : ActionError.None;
            case CraftAction.RefinedTouch:
                return e.Combo != Combo.BasicTouch ? ActionError.ComboRequirementNotMet : ActionError.None;
            case CraftAction.QuickInnovation:
                if (e.Innovation != 0) return ActionError.SpecialConditionNotMet;
                return e.QuickInnovationAvailable ? ActionError.None : ActionError.NoRemainingUses;
            case CraftAction.TrainedPerfection:
                return e.TrainedPerfectionAvailable ? ActionError.None : ActionError.NoRemainingUses;
            case CraftAction.StellarSteadyHand:
                return e.StellarSteadyHandCharges == 0 ? ActionError.NoRemainingUses : ActionError.None;
            case CraftAction.RapidSynthesis:
                // Only actions with a 100% success rate are allowed; Stellar Steady Hand makes this one reliable.
                return e.StellarSteadyHand == 0 ? ActionError.UnreliableAction : ActionError.None;
            case CraftAction.HastyTouch:
                if (e.StellarSteadyHand == 0) return ActionError.UnreliableAction;
                return e.Expedience ? ActionError.SpecialConditionNotMet : ActionError.None; // upgraded to Daring Touch
            case CraftAction.DaringTouch:
                if (e.StellarSteadyHand == 0) return ActionError.UnreliableAction;
                return e.Expedience ? ActionError.None : ActionError.SpecialConditionNotMet;
            default:
                return ActionError.None;
        }
    }

    private static void ApplyResetMask(ref Effects e, CraftAction action)
    {
        switch (action)
        {
            case CraftAction.StandardTouch:
                // keeps the combo, see Transform
                e.GreatStrides = 0;
                e.TrainedPerfectionActive = false;
                return;
        }

        e.Combo = Combo.None;
        switch (action)
        {
            case CraftAction.BasicSynthesis:
            case CraftAction.MuscleMemory:
            case CraftAction.CarefulSynthesis:
            case CraftAction.Groundwork:
            case CraftAction.IntensiveSynthesis:
            case CraftAction.PrudentSynthesis:
            case CraftAction.RapidSynthesis:
                e.MuscleMemory = 0;
                e.TrainedPerfectionActive = false;
                break;
            case CraftAction.BasicTouch:
            case CraftAction.PreciseTouch:
            case CraftAction.PrudentTouch:
            case CraftAction.AdvancedTouch:
            case CraftAction.PreparatoryTouch:
            case CraftAction.TrainedEye:
            case CraftAction.RefinedTouch:
            case CraftAction.HastyTouch:
            case CraftAction.DaringTouch:
                e.GreatStrides = 0;
                e.TrainedPerfectionActive = false;
                break;
            case CraftAction.ByregotsBlessing:
                e.GreatStrides = 0;
                e.InnerQuiet = 0;
                e.TrainedPerfectionActive = false;
                break;
            case CraftAction.DelicateSynthesis:
                e.MuscleMemory = 0;
                e.GreatStrides = 0;
                e.TrainedPerfectionActive = false;
                break;
            case CraftAction.Reflect:
                e.TrainedPerfectionActive = false;
                break;
            case CraftAction.TrainedFinesse:
                e.GreatStrides = 0;
                break;
            case CraftAction.WasteNot:
            case CraftAction.WasteNot2:
                e.WasteNot = 0;
                break;
            case CraftAction.Veneration:
                e.Veneration = 0;
                break;
            case CraftAction.GreatStrides:
                e.GreatStrides = 0;
                break;
            case CraftAction.Innovation:
                e.Innovation = 0;
                break;
            case CraftAction.Manipulation:
                e.Manipulation = 0;
                break;
            case CraftAction.HeartAndSoul:
                e.HeartAndSoulAvailable = false;
                break;
            case CraftAction.QuickInnovation:
                e.QuickInnovationAvailable = false;
                e.Innovation = 0;
                break;
            case CraftAction.TrainedPerfection:
                e.TrainedPerfectionAvailable = false;
                break;
            case CraftAction.StellarSteadyHand:
                e.StellarSteadyHand = 0;
                break;
        }
    }

    private static void Transform(ref SimulationState s, CraftAction action, Condition condition, SimSettings settings)
    {
        switch (action)
        {
            case CraftAction.MasterMend:
                s.Durability = (ushort)Math.Min(settings.MaxDurability, s.Durability + 30);
                break;
            case CraftAction.TricksOfTheTrade:
                s.Cp = (ushort)Math.Min(settings.MaxCp, s.Cp + 20);
                if (!IsGoodOrExcellent(condition))
                    s.Effects.HeartAndSoulActive = false;
                break;
            case CraftAction.StandardTouch:
                s.Effects.Combo = s.Effects.Combo == Combo.BasicTouch ? Combo.StandardTouch : Combo.None;
                break;
            case CraftAction.PreciseTouch:
                s.Effects.InnerQuiet = Math.Min(10, s.Effects.InnerQuiet + 1);
                if (!IsGoodOrExcellent(condition))
                    s.Effects.HeartAndSoulActive = false;
                break;
            case CraftAction.Reflect:
            case CraftAction.PreparatoryTouch:
            case CraftAction.RefinedTouch:
                s.Effects.InnerQuiet = Math.Min(10, s.Effects.InnerQuiet + 1);
                break;
            case CraftAction.IntensiveSynthesis:
                if (!IsGoodOrExcellent(condition))
                    s.Effects.HeartAndSoulActive = false;
                break;
            case CraftAction.ImmaculateMend:
                s.Durability = settings.MaxDurability;
                break;
            case CraftAction.StellarSteadyHand:
                s.Effects.StellarSteadyHandCharges = Math.Max(0, s.Effects.StellarSteadyHandCharges - 1);
                break;
            case CraftAction.HastyTouch:
                if (settings.JobLevel >= LevelRequirement(CraftAction.DaringTouch))
                    s.Effects.Expedience = true;
                break;
        }
    }

    private static void ApplySetMask(ref Effects e, CraftAction action, Condition condition)
    {
        // "Primed": the next buff applied lasts two steps longer.
        var primed = condition == Condition.Primed ? 2 : 0;
        switch (action)
        {
            case CraftAction.BasicTouch: e.Combo = Combo.BasicTouch; break;
            case CraftAction.Observe: e.Combo = Combo.StandardTouch; break;
            case CraftAction.WasteNot: e.WasteNot = 4 + primed; break;
            case CraftAction.WasteNot2: e.WasteNot = 8 + primed; break;
            case CraftAction.Veneration: e.Veneration = 4 + primed; break;
            case CraftAction.GreatStrides: e.GreatStrides = 3 + primed; break;
            case CraftAction.Innovation: e.Innovation = 4 + primed; break;
            case CraftAction.Manipulation: e.Manipulation = 8 + primed; break;
            case CraftAction.MuscleMemory: e.MuscleMemory = 5 + primed; break;
            case CraftAction.HeartAndSoul: e.HeartAndSoulActive = true; break;
            case CraftAction.QuickInnovation: e.Innovation = 1 + primed; break;
            case CraftAction.TrainedPerfection: e.TrainedPerfectionActive = true; break;
            case CraftAction.StellarSteadyHand: e.StellarSteadyHand = 3; break;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryUseAction(in SimulationState state, CraftAction action, Condition condition, SimSettings settings, out SimulationState result)
        => UseAction(state, action, condition, settings, out result) == ActionError.None;

    /// <summary>
    /// Applies one action. <paramref name="condition"/> is the condition shown while the action is executed.
    /// </summary>
    public static ActionError UseAction(in SimulationState state, CraftAction action, Condition condition, SimSettings settings, out SimulationState result)
    {
        result = state;
        if (settings.JobLevel < LevelRequirement(action))
            return ActionError.InsufficientLevel;
        if (!settings.AllowedActions.Has(MaskAction(action)))
            return ActionError.Disabled;
        if (state.IsFinal(settings))
            return ActionError.StateIsFinal;
        var cpCost = CpCost(state, action, condition);
        if (cpCost > state.Cp)
            return ActionError.InsufficientCp;
        var error = Precondition(state, action, condition);
        if (error != ActionError.None)
            return error;

        var s = state;
        if (BaseDurabilityCost(action) != 0)
            s.Durability = (ushort)Math.Max(0, s.Durability - DurabilityCost(state, action, condition));

        s.Cp = (ushort)(s.Cp - cpCost);

        var quality = QualityIncrease(state, action, condition, settings);
        s.Quality = (ushort)Math.Min(ushort.MaxValue, s.Quality + quality);
        if (quality != 0 && settings.JobLevel >= 11)
            s.Effects.InnerQuiet = Math.Min(10, s.Effects.InnerQuiet + 1);

        var progress = ProgressIncrease(state, action, condition, settings);
        s.Progress = (ushort)Math.Min(ushort.MaxValue, s.Progress + progress);

        if (s.IsFinal(settings))
        {
            result = s;
            return ActionError.None;
        }

        var isSynthesisBegin = s.Effects.Combo == Combo.SynthesisBegin;
        ApplyResetMask(ref s.Effects, action);
        var increasesStep = IncreasesStepCount(action);
        if (!increasesStep && isSynthesisBegin)
            s.Effects.Combo = Combo.SynthesisBegin; // the "combo" really is a step-count check

        if (increasesStep)
        {
            if (s.Effects.Manipulation != 0)
                s.Durability = (ushort)Math.Min(settings.MaxDurability, s.Durability + 5);
            s.Effects = s.Effects.TickDown();
        }

        Transform(ref s, action, condition, settings);
        ApplySetMask(ref s.Effects, action, condition);

        result = s;
        return ActionError.None;
    }
}
