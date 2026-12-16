// C# port of the MacroSolver search queue and Pareto front of raphael-rs (https://github.com/KonaeAkira/raphael-rs),
// Copyright KonaeAkira, licensed under the Apache License 2.0. See NOTICE.

using MeisterCraft.Solver.Simulation;

namespace MeisterCraft.Solver.Solver;

public readonly struct SearchScore : IComparable<SearchScore>, IEquatable<SearchScore>
{
    public readonly ushort QualityUpperBound;
    public readonly byte StepsLowerBound;
    public readonly byte DurationLowerBound;
    public readonly byte CurrentSteps;
    public readonly byte CurrentDuration;

    public SearchScore(ushort qualityUpperBound, byte stepsLowerBound, byte durationLowerBound, byte currentSteps, byte currentDuration)
    {
        QualityUpperBound = qualityUpperBound;
        StepsLowerBound = stepsLowerBound;
        DurationLowerBound = durationLowerBound;
        CurrentSteps = currentSteps;
        CurrentDuration = currentDuration;
    }

    public static readonly SearchScore Min = new(0, byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);
    public static readonly SearchScore Max = new(ushort.MaxValue, 0, 0, 0, 0);

    /// <summary>Higher is better: more quality, then fewer steps, shorter duration.</summary>
    public ulong Ordinal =>
        ((ulong)QualityUpperBound << 32)
        | ((ulong)(byte)~StepsLowerBound << 24)
        | ((ulong)(byte)~DurationLowerBound << 16)
        | ((ulong)(byte)~CurrentSteps << 8)
        | (byte)~CurrentDuration;

    public int CompareTo(SearchScore other) => Ordinal.CompareTo(other.Ordinal);
    public bool Equals(SearchScore other) => Ordinal == other.Ordinal;
    public override bool Equals(object? obj) => obj is SearchScore s && Equals(s);
    public override int GetHashCode() => Ordinal.GetHashCode();
    public static bool operator <(SearchScore a, SearchScore b) => a.Ordinal < b.Ordinal;
    public static bool operator >(SearchScore a, SearchScore b) => a.Ordinal > b.Ordinal;
    public static bool operator <=(SearchScore a, SearchScore b) => a.Ordinal <= b.Ordinal;
    public static bool operator >=(SearchScore a, SearchScore b) => a.Ordinal >= b.Ordinal;
    public static bool operator ==(SearchScore a, SearchScore b) => a.Ordinal == b.Ordinal;
    public static bool operator !=(SearchScore a, SearchScore b) => a.Ordinal != b.Ordinal;
    public static SearchScore MaxOf(SearchScore a, SearchScore b) => a >= b ? a : b;

    public override string ToString() => $"Q<={QualityUpperBound} steps>={StepsLowerBound} dur>={DurationLowerBound} cur={CurrentSteps}/{CurrentDuration}";
}

internal readonly record struct Candidate(SearchScore Score, int ParentIndex, byte Combo);

internal struct VisitedNode
{
    public int ParentIndex;
    public byte Combo;
    public SimulationState State;
}

/// <summary>
/// Pareto front over complete simulation states, used to drop states that are dominated by an already
/// visited state (less or equal CP, durability, quality and effects with the same "key").
/// </summary>
internal sealed class StateParetoFront
{
    private static readonly ulong ValueMask = Effects.ParetoValueMask;
    private static readonly ulong KeyMask = ~Effects.ParetoValueMask;
    private static readonly uint EffectsGuard = (uint)KeyMask;
    private const uint Lane0Guard = 0x80008000;
    private const uint Lane1Guard = 0x80000000;
    private const int MaxLeafSize = 200;

    private readonly record struct Key(ushort Progress, ulong Effects);

    private readonly struct Value
    {
        public readonly uint Lane0; // cp << 16 | durability
        public readonly uint Lane1; // quality
        public readonly uint Lane2; // effect value bits
        public Value(in SimulationState s)
        {
            Lane0 = ((uint)s.Cp << 16) + s.Durability;
            Lane1 = s.Quality;
            Lane2 = (uint)(s.Effects.Bits & ValueMask);
        }
        public ushort Cp => (ushort)(Lane0 >> 16);

        /// <summary>True if every member of this value is &gt;= the corresponding member of <paramref name="o"/>.</summary>
        public bool Dominates(in Value o) =>
            (((Lane0Guard | Lane0) - o.Lane0) & Lane0Guard) == Lane0Guard
            && (((Lane1Guard | Lane1) - o.Lane1) & Lane1Guard) == Lane1Guard
            && (((EffectsGuard | Lane2) - o.Lane2) & EffectsGuard) == EffectsGuard;
    }

    private sealed class TreeNode
    {
        // leaf data
        public List<Value>? Values = new();
        public ushort RangeMin;
        public ushort RangeMax = ushort.MaxValue;
        // intermediate data
        public ushort PartitionPoint;
        public TreeNode? Lhs, Rhs;
    }

    private readonly Dictionary<Key, TreeNode> _buckets = new();

    /// <summary>Inserts the state if it isn't dominated. Returns true if it was inserted.</summary>
    public bool Insert(in SimulationState state)
    {
        var key = new Key(state.Progress, state.Effects.Bits & KeyMask);
        if (!_buckets.TryGetValue(key, out var node))
        {
            node = new TreeNode();
            _buckets[key] = node;
        }
        var value = new Value(state);
        while (node.Values is null)
            node = value.Cp < node.PartitionPoint ? node.Lhs! : node.Rhs!;

        var values = node.Values;
        foreach (var v in values)
            if (v.Dominates(value))
                return false;
        values.RemoveAll(v => value.Dominates(v));
        values.Add(value);
        if (values.Count > MaxLeafSize && node.RangeMin + 1 != node.RangeMax)
        {
            values.Sort((a, b) => a.Cp.CompareTo(b.Cp));
            var partition = values[MaxLeafSize / 2].Cp;
            if (partition > node.RangeMin)
            {
                node.PartitionPoint = partition;
                node.Lhs = new TreeNode { Values = values.GetRange(0, MaxLeafSize / 2), RangeMin = node.RangeMin, RangeMax = partition };
                node.Rhs = new TreeNode { Values = values.GetRange(MaxLeafSize / 2, values.Count - MaxLeafSize / 2), RangeMin = partition, RangeMax = node.RangeMax };
                node.Values = null;
            }
        }
        return true;
    }
}

internal sealed class SearchQueue
{
    private readonly SimSettings _settings;
    private readonly StateParetoFront _paretoFront = new();
    private readonly SortedSet<ulong> _batchOrdering = new();
    private readonly Dictionary<ulong, (SearchScore Score, List<Candidate> Nodes)> _batches = new();
    private readonly List<VisitedNode> _visited = new();

    public int ProcessedNodes => _visited.Count;
    public long InsertedNodes { get; private set; }

    public SearchQueue(SimSettings settings, SimulationState initialState)
    {
        _settings = settings;
        // The root is stored as visited node 0 by the first PopBatch. Its "parent" is itself.
        _rootState = initialState;
        Push(new Candidate(SearchScore.Max, -1, ActionCombo.None));
    }

    private readonly SimulationState _rootState;

    public void Push(in Candidate candidate)
    {
        var ord = candidate.Score.Ordinal;
        if (!_batches.TryGetValue(ord, out var batch))
        {
            batch = (candidate.Score, new List<Candidate>());
            _batches[ord] = batch;
            _batchOrdering.Add(ord);
        }
        batch.Nodes.Add(candidate);
        InsertedNodes++;
    }

    public void DropNodesBelowScore(SearchScore minScore)
    {
        var min = minScore.Ordinal;
        while (_batchOrdering.Count > 0)
        {
            var first = _batchOrdering.Min;
            if (first >= min)
                break;
            _batchOrdering.Remove(first);
            _batches.Remove(first);
        }
    }

    /// <summary>Pops the batch with the highest score and returns its non-dominated states.</summary>
    public (SearchScore Score, List<(SimulationState State, int Index)> Nodes)? PopBatch()
    {
        if (_batchOrdering.Count == 0)
            return null;
        var ord = _batchOrdering.Max;
        _batchOrdering.Remove(ord);
        var (score, candidates) = _batches[ord];
        _batches.Remove(ord);

        var expanded = new List<(SimulationState State, Candidate Candidate)>(candidates.Count);
        foreach (var c in candidates)
        {
            SimulationState state;
            if (c.ParentIndex < 0)
                state = _rootState;
            else if (!ActionCombo.TryUse(_settings, _visited[c.ParentIndex].State, c.Combo, out state))
                continue; // cannot happen: candidates were created from valid transitions
            expanded.Add((state, c));
        }
        // Sort so that an element cannot be dominated by one that comes later.
        expanded.Sort((a, b) => Weight(b.State).CompareTo(Weight(a.State)));

        var result = new List<(SimulationState, int)>(expanded.Count);
        foreach (var (state, c) in expanded)
        {
            if (!_paretoFront.Insert(state))
                continue;
            var idx = _visited.Count;
            _visited.Add(new VisitedNode { ParentIndex = c.ParentIndex, Combo = c.Combo, State = state });
            result.Add((state, idx));
        }
        return (score, result);
    }

    private static ulong Weight(in SimulationState s) => (ulong)s.Cp + s.Durability + s.Quality + s.Effects.Bits;

    /// <summary>Action combos leading from the root to the visited node <paramref name="index"/>.</summary>
    public List<byte> GetCombosFromNode(int index)
    {
        var combos = new List<byte>();
        while (index >= 0)
        {
            var node = _visited[index];
            if (node.ParentIndex < 0)
                break; // root (action None)
            combos.Add(node.Combo);
            index = node.ParentIndex;
        }
        combos.Reverse();
        return combos;
    }
}
