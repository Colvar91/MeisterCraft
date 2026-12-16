// C# port of raphael-rs (https://github.com/KonaeAkira/raphael-rs), Copyright KonaeAkira,
// licensed under the Apache License 2.0. See NOTICE.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using MeisterCraft.Solver.Simulation;

namespace MeisterCraft.Solver.Solver;

/// <summary>
/// (Progress, Quality) pair. Memory layout: Progress in the low 16 bits, Quality in the high 16 bits,
/// so reinterpreted as <c>uint</c> it orders by Quality first, then Progress.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct ParetoValue(ushort Progress, ushort Quality)
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ParetoValue SaturatingAdd(ParetoValue rhs) => new(
        (ushort)Math.Min(ushort.MaxValue, Progress + rhs.Progress),
        (ushort)Math.Min(ushort.MaxValue, Quality + rhs.Quality));
}

/// <summary>Location of a Pareto front inside a <see cref="ParetoStore"/>. Default = "no front".</summary>
public readonly struct FrontRef
{
    private readonly ulong _v;

    public FrontRef(int chunk, int offset, int length) =>
        _v = ((ulong)(uint)chunk << 40) | ((ulong)(uint)offset << 20) | (uint)length;

    public int Chunk => (int)(_v >> 40);
    public int Offset => (int)((_v >> 20) & 0xFFFFF);
    public int Length => (int)(_v & 0xFFFFF);
    public bool IsValid => _v != 0;
}

/// <summary>
/// Append-only storage for many small Pareto fronts (avoids one array allocation per state).
/// Thread-safe: every thread writes through its own <see cref="Writer"/>; chunks never move, so spans returned by
/// <see cref="Get"/> stay valid. Fronts written in one parallel phase may be read in the next one.
/// </summary>
public sealed class ParetoStore
{
    private const int ChunkSize = 1 << 16;
    private const int MaxChunks = 1 << 20;
    private ParetoValue[]?[] _chunks = new ParetoValue[]?[1024];
    private int _chunkCount;
    private long _totalValues;
    private readonly Stack<Writer> _pool = new();
    private readonly Lock _lock = new();

    public long TotalValues => Interlocked.Read(ref _totalValues);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<ParetoValue> Get(FrontRef r) => new(_chunks[r.Chunk], r.Offset, r.Length);

    private int AllocateChunk(int size)
    {
        lock (_lock)
        {
            if (_chunkCount >= MaxChunks)
                throw new InvalidOperationException("Pareto store is full.");
            if (_chunkCount == _chunks.Length)
            {
                // Readers may still use the old array: it contains the same chunk references.
                var bigger = new ParetoValue[]?[_chunks.Length * 2];
                Array.Copy(_chunks, bigger, _chunks.Length);
                Volatile.Write(ref _chunks, bigger);
            }
            _chunks[_chunkCount] = new ParetoValue[size];
            return _chunkCount++;
        }
    }

    public Writer Rent()
    {
        lock (_lock)
            return _pool.Count > 0 ? _pool.Pop() : new Writer(this);
    }

    public void Return(Writer writer)
    {
        lock (_lock)
            _pool.Push(writer);
    }

    /// <summary>Single-threaded append cursor.</summary>
    public sealed class Writer
    {
        private readonly ParetoStore _store;
        private int _chunk = -1;
        private ParetoValue[]? _current;
        private int _offset;

        internal Writer(ParetoStore store) => _store = store;

        public FrontRef Add(ReadOnlySpan<ParetoValue> values)
        {
            if (values.Length is 0 or > 0xFFFFF)
                throw new ArgumentException("Invalid Pareto front length.");
            if (values.Length > ChunkSize / 4)
            {
                // large front: dedicated chunk
                var id = _store.AllocateChunk(values.Length);
                values.CopyTo(_store._chunks[id]);
                Interlocked.Add(ref _store._totalValues, values.Length);
                return new FrontRef(id, 0, values.Length);
            }
            if (_current is null || _offset + values.Length > ChunkSize)
            {
                _chunk = _store.AllocateChunk(ChunkSize);
                _current = _store._chunks[_chunk];
                _offset = 0;
            }
            values.CopyTo(_current.AsSpan(_offset));
            var r = new FrontRef(_chunk, _offset, values.Length);
            _offset += values.Length;
            Interlocked.Add(ref _store._totalValues, values.Length);
            return r;
        }
    }
}

/// <summary>
/// Builds a Pareto front of (Progress, Quality) pairs. The result is sorted by Quality descending,
/// Progress strictly ascending: the first element with Progress &gt;= x holds the best Quality for x.
/// </summary>
public sealed class ParetoFrontBuilder
{
    private ParetoValue _cutoff = new(ushort.MaxValue, ushort.MaxValue);
    private ParetoValue[] _result = new ParetoValue[256];
    private ParetoValue[] _buffer = new ParetoValue[256];
    private ParetoValue[] _incoming = new ParetoValue[256];
    private int _count;

    public void InitializeWithCutoff(ParetoValue cutoff)
    {
        _cutoff = cutoff;
        _count = 0;
    }

    public int Count => _count;

    public ReadOnlySpan<ParetoValue> Result => new(_result, 0, _count);

    public void Push(ParetoValue value)
    {
        if (value.Quality == 0)
        {
            // fast path for the most common case
            value = value with { Progress = Math.Min(value.Progress, _cutoff.Progress) };
            if (_count == 0)
            {
                _result[_count++] = value;
                return;
            }
            var last = _result[_count - 1];
            if (last.Progress < value.Progress)
            {
                if (last.Quality > 0)
                {
                    EnsureCapacity(_count + 1);
                    _result[_count++] = value;
                }
                else
                {
                    _result[_count - 1] = last with { Progress = value.Progress };
                }
            }
            return;
        }
        PushShifted(new ReadOnlySpan<ParetoValue>(in value), default);
    }

    /// <summary>Pushes <paramref name="values"/> shifted by <paramref name="offset"/>.</summary>
    public void PushShifted(ReadOnlySpan<ParetoValue> values, ParetoValue offset)
    {
        var n = values.Length;
        if (n == 0)
            return;
        if (_incoming.Length < n)
            _incoming = new ParetoValue[Math.Max(n, _incoming.Length * 2)];
        var incoming = _incoming.AsSpan(0, n);
        for (var i = 0; i < incoming.Length; i++)
            incoming[i] = values[i].SaturatingAdd(offset);

        // trim incoming to the cutoff
        int start = 0, end = n;
        if (incoming[start].Quality > _cutoff.Quality)
        {
            while (end - start >= 2 && incoming[start + 1].Quality >= _cutoff.Quality)
                start++;
            incoming[start] = incoming[start] with { Quality = _cutoff.Quality };
        }
        if (incoming[end - 1].Progress > _cutoff.Progress)
        {
            while (end - start >= 2 && incoming[end - 2].Progress >= _cutoff.Progress)
                end--;
            incoming[end - 1] = incoming[end - 1] with { Progress = _cutoff.Progress };
        }
        Merge(incoming[start..end]);
    }

    /// <summary>Merges a valid front <paramref name="b"/> into the current result.</summary>
    private void Merge(ReadOnlySpan<ParetoValue> b)
    {
        EnsureCapacity(_count + b.Length);
        var a = new ReadOnlySpan<ParetoValue>(_result, 0, _count);
        var aKeys = MemoryMarshal.Cast<ParetoValue, uint>(a);
        var bKeys = MemoryMarshal.Cast<ParetoValue, uint>(b);
        var output = MemoryMarshal.Cast<ParetoValue, uint>(_buffer.AsSpan());
        int ia = 0, ib = 0, k = 0;
        // lastProgress + 1 of the last output element (0 = nothing written yet)
        uint minProgress = 0;
        while (ia < aKeys.Length && ib < bKeys.Length)
        {
            var ka = aKeys[ia];
            var kb = bKeys[ib];
            uint v;
            if (ka >= kb) { v = ka; ia++; }
            else { v = kb; ib++; }
            if ((v & 0xFFFF) >= minProgress)
            {
                output[k++] = v;
                minProgress = (v & 0xFFFF) + 1;
            }
        }
        // The rest of one front: Progress is strictly ascending, so after the first accepted element all are accepted.
        var rest = ia < aKeys.Length ? aKeys[ia..] : bKeys[ib..];
        var r = 0;
        while (r < rest.Length && (rest[r] & 0xFFFF) < minProgress)
            r++;
        rest[r..].CopyTo(output[k..]);
        k += rest.Length - r;
        (_result, _buffer) = (_buffer, _result);
        _count = k;
    }

    private void EnsureCapacity(int needed)
    {
        if (_result.Length >= needed && _buffer.Length >= needed)
            return;
        var size = Math.Max(needed, _result.Length * 2);
        Array.Resize(ref _result, size);
        _buffer = new ParetoValue[size];
    }

    public bool IsMaximal(ParetoValue cutoff) =>
        _count > 0 && _result[0].Progress >= cutoff.Progress && _result[0].Quality >= cutoff.Quality;

    /// <summary>Index of the first value with Progress &gt;= <paramref name="requiredProgress"/>, or -1.</summary>
    public static int FindFirst(ReadOnlySpan<ParetoValue> front, int requiredProgress)
    {
        int lo = 0, hi = front.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) >> 1;
            if (front[mid].Progress < requiredProgress)
                lo = mid + 1;
            else
                hi = mid;
        }
        return lo < front.Length ? lo : -1;
    }
}

internal static class SolverUtils
{
    /// <summary>
    /// The only way to gain Inner Quiet is to use Quality actions, so a state with n Inner Quiet already has
    /// at least some Quality. Returns a lower bound of that Quality for each n.
    /// </summary>
    public static ushort[] ComputeIqQualityLut(SimSettings settings)
    {
        var result = new ushort[11];
        if (settings.IsActionAllowed(CraftAction.HeartAndSoul))
            return result; // not implemented for Heart and Soul (same as upstream)
        Array.Fill(result, ushort.MaxValue);
        result[0] = 0;
        for (var iq = 0; iq < 10; iq++)
        {
            var state = new SimulationState { Cp = 500, Durability = 100, Progress = 0, Quality = 0 };
            state.Effects.InnerQuiet = iq;
            foreach (var combo in ActionCombo.FullSearch)
            {
                if (ActionCombo.TryUse(settings, state, combo, out var next))
                {
                    var newIq = next.Effects.InnerQuiet;
                    if (newIq > iq && result[iq] != ushort.MaxValue)
                        result[newIq] = (ushort)Math.Min(result[newIq], Math.Min(ushort.MaxValue, result[iq] + next.Quality));
                }
            }
        }
        for (var i = 0; i < 11; i++)
            if (result[i] == ushort.MaxValue) result[i] = 0;
        return result;
    }

    /// <summary>Maximum additional Progress that the Muscle Memory effect can give.</summary>
    public static ushort MaximumMuscleMemoryUtilization(SimSettings settings)
    {
        var state = SimulationState.Initial(settings);
        state.Effects.MuscleMemory = 0;
        var result = 0;
        void Consider(CraftAction a, in SimulationState s)
        {
            result = Math.Max(result, Simulator.ProgressIncrease(s, a, Condition.Normal, settings));
        }
        if (settings.IsActionAllowed(CraftAction.BasicSynthesis)) Consider(CraftAction.BasicSynthesis, state);
        if (settings.IsActionAllowed(CraftAction.CarefulSynthesis)) Consider(CraftAction.CarefulSynthesis, state);
        if (settings.IsActionAllowed(CraftAction.Groundwork))
        {
            var tp = state;
            tp.Effects.TrainedPerfectionActive = true; // don't let low durability halve Groundwork here
            Consider(CraftAction.Groundwork, tp);
        }
        if (settings.IsActionAllowed(CraftAction.PrudentSynthesis)) Consider(CraftAction.PrudentSynthesis, state);
        if (settings.IsActionAllowed(CraftAction.DelicateSynthesis)) Consider(CraftAction.DelicateSynthesis, state);
        if (settings.IsActionAllowed(CraftAction.HeartAndSoul) && settings.IsActionAllowed(CraftAction.IntensiveSynthesis))
            Consider(CraftAction.IntensiveSynthesis, state);
        if (settings.StellarSteadyHandCharges != 0 && settings.IsActionAllowed(CraftAction.StellarSteadyHand)
            && settings.IsActionAllowed(CraftAction.RapidSynthesis))
            Consider(CraftAction.RapidSynthesis, state);
        return (ushort)result;
    }
}
