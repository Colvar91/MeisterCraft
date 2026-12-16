// Based on the FinishSolver of raphael-rs (https://github.com/KonaeAkira/raphael-rs), Copyright KonaeAkira,
// licensed under the Apache License 2.0. See NOTICE.
// Changed to lazy, memoized evaluation so that any state (also mid-craft states after expert conditions) can be queried.

using System.Collections.Concurrent;
using MeisterCraft.Solver.Simulation;

namespace MeisterCraft.Solver.Solver;

/// <summary>
/// Answers "can Progress still reach 100% from this state?" using only Progress/durability actions.
/// For every (durability, effects) key it stores the maximum reachable additional Progress per CP value.
/// Thread-safe: concurrent queries may compute the same value twice, but always store the same result.
/// </summary>
public sealed class FinishSolver
{
    private readonly SimSettings _settings;
    private readonly ConcurrentDictionary<ulong, Entry> _entries = new();
    private readonly CancellationToken _cancel;

    private sealed class Entry
    {
        // progress[cp] + 1, 0 = not computed yet
        public volatile ushort[] Values = null!;
        /// <summary>Smallest CP known to reach max Progress (all higher CP also reach it).</summary>
        public int SaturatedFrom = int.MaxValue;
    }

    public FinishSolver(SimSettings settings, CancellationToken cancel = default)
    {
        _settings = settings;
        _cancel = cancel;
    }

    public int StatesSolved => _entries.Count;

    public bool CanFinish(in SimulationState state)
    {
        var required = _settings.MaxProgress - state.Progress;
        if (required <= 0)
            return true;
        return MaxAdditionalProgress(state.Durability, state.Effects.StripQualityEffects(), state.Cp) >= required;
    }

    private int MaxAdditionalProgress(ushort durability, Effects effects, int cp)
    {
        var key = ((ulong)durability << 48) | effects.Bits;
        if (!_entries.TryGetValue(key, out var entry))
            entry = _entries.GetOrAdd(key, _ => new Entry { Values = new ushort[_settings.MaxCp + 1 + 64] });
        if (cp >= Volatile.Read(ref entry.SaturatedFrom))
            return _settings.MaxProgress;
        var values = entry.Values;
        if (cp >= values.Length)
        {
            // Tricks of the Trade can push CP above MaxCp only by a tiny margin; grow if needed.
            lock (entry)
            {
                if (cp >= entry.Values.Length)
                {
                    var bigger = new ushort[cp + 64];
                    Array.Copy(entry.Values, bigger, entry.Values.Length);
                    entry.Values = bigger;
                }
                values = entry.Values;
            }
        }
        var cached = values[cp];
        if (cached != 0)
            return cached - 1;

        _cancel.ThrowIfCancellationRequested();

        var state = new SimulationState { Cp = (ushort)cp, Durability = durability, Progress = 0, Quality = 0, Effects = effects };
        var best = 0;
        foreach (var combo in ActionCombo.ProgressOnlySearch)
        {
            if (!ActionCombo.TryUse(_settings, state, combo, out var child))
                continue;
            if (child.IsFinal(_settings))
            {
                best = Math.Max(best, child.Progress);
            }
            else
            {
                var childEffects = child.Effects.StripQualityEffects();
                if (child.Durability == durability && childEffects.Bits == effects.Bits && child.Cp >= cp)
                    continue; // would loop forever; never happens with the current action set
                best = Math.Max(best, child.Progress + MaxAdditionalProgress(child.Durability, childEffects, child.Cp));
            }
            if (best >= _settings.MaxProgress)
                break;
        }
        best = Math.Min(best, _settings.MaxProgress);
        // entry may have been resized by a recursive call (a lost write to an old array is harmless: recomputed later)
        entry.Values[cp] = (ushort)(best + 1);
        if (best >= _settings.MaxProgress)
        {
            // Any CP that reaches max Progress is a valid "saturated from" value; keep the smallest one seen.
            int current;
            while (cp < (current = Volatile.Read(ref entry.SaturatedFrom)))
                if (Interlocked.CompareExchange(ref entry.SaturatedFrom, cp, current) == current)
                    break;
        }
        return best;
    }
}
