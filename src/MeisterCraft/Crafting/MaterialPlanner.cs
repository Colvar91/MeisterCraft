using MeisterCraft.Data;
using MeisterCraft.Game;

namespace MeisterCraft.Crafting;

/// <summary>One line of a material list.</summary>
public sealed record MaterialLine(uint ItemId, string Name, int Needed, int Have, RecipeInfo? CraftedWith, int Crafts)
{
    public int Missing => Math.Max(0, Needed - Have);
    public bool IsCrafted => CraftedWith != null && Crafts > 0;
}

/// <summary>Everything a bulk order needs: intermediates that will be crafted first and raw materials.</summary>
public sealed class MaterialPlan
{
    public required RecipeInfo Recipe { get; init; }
    public required int Crafts { get; init; }
    public List<MaterialLine> Intermediates { get; } = new();
    public List<MaterialLine> Raw { get; } = new();

    public int Items => Crafts * Recipe.AmountResult;
    public bool Complete => Raw.All(r => r.Missing == 0);
}

/// <summary>
/// Expands a recipe into everything needed for n crafts, taking the inventory into account. Missing ingredients that
/// can be crafted become intermediate crafts (if enabled), everything else is a raw material.
/// Must be called on the framework thread (reads the inventory).
/// </summary>
public static class MaterialPlanner
{
    public static MaterialPlan Plan(RecipeInfo recipe, int crafts, bool craftIntermediates, Func<uint, int>? inventory = null)
    {
        inventory ??= GameUi.ItemCountAny;
        var plan = new MaterialPlan { Recipe = recipe, Crafts = crafts };
        var used = new Dictionary<uint, int>();          // inventory already assigned to earlier lines
        var raw = new Dictionary<uint, (string Name, int Needed)>();
        var inter = new Dictionary<uint, (string Name, int Needed, int Have, RecipeInfo Recipe, int Crafts)>();
        Expand(recipe, crafts, 0, [recipe.RowId]);

        foreach (var (id, r) in raw)
            plan.Raw.Add(new MaterialLine(id, r.Name, r.Needed, inventory(id), null, 0));
        foreach (var (id, i) in inter)
            plan.Intermediates.Add(new MaterialLine(id, i.Name, i.Needed, i.Have, i.Recipe, i.Crafts));
        plan.Raw.Sort((a, b) => b.Missing.CompareTo(a.Missing) != 0 ? b.Missing.CompareTo(a.Missing) : string.CompareOrdinal(a.Name, b.Name));
        return plan;

        void Expand(RecipeInfo r, int n, int depth, HashSet<uint> chain)
        {
            foreach (var ing in r.Ingredients)
            {
                var need = ing.Amount * n;
                var free = Math.Max(0, inventory(ing.ItemId) - used.GetValueOrDefault(ing.ItemId));
                var fromInventory = Math.Min(free, need);
                used[ing.ItemId] = used.GetValueOrDefault(ing.ItemId) + fromInventory;
                var missing = need - fromInventory;
                var sub = missing > 0 && craftIntermediates && depth < 5 ? PickRecipe(ing.ItemId, r) : null;
                if (sub != null && !chain.Contains(sub.RowId))
                {
                    var subCrafts = (missing + sub.AmountResult - 1) / sub.AmountResult;
                    var prev = inter.GetValueOrDefault(ing.ItemId);
                    inter[ing.ItemId] = (ing.Name, prev.Needed + need, prev.Have + fromInventory, sub, prev.Crafts + subCrafts);
                    Expand(sub, subCrafts, depth + 1, [.. chain, sub.RowId]);
                }
                else
                {
                    var prev = raw.GetValueOrDefault(ing.ItemId);
                    raw[ing.ItemId] = (ing.Name, prev.Needed + need);
                }
            }
        }
    }

    /// <summary>The intermediates of a plan in the order they have to be crafted: what another one uses comes first.</summary>
    public static List<MaterialLine> CraftOrder(MaterialPlan plan)
    {
        var byItem = plan.Intermediates.ToDictionary(l => l.ItemId);
        var order = new List<MaterialLine>(byItem.Count);
        var seen = new HashSet<uint>();
        foreach (var line in plan.Intermediates)
            Visit(line);
        return order;

        void Visit(MaterialLine line)
        {
            if (!seen.Add(line.ItemId))
                return;
            foreach (var ing in line.CraftedWith!.Ingredients)
                if (byItem.TryGetValue(ing.ItemId, out var sub))
                    Visit(sub);
            order.Add(line);
        }
    }

    /// <summary>The largest number of crafts (up to <paramref name="limit"/>) the inventory allows, intermediates included.</summary>
    public static int MaxCrafts(RecipeInfo recipe, bool craftIntermediates, int limit = 9999)
    {
        // read the inventory once, then search
        var cache = new Dictionary<uint, int>();
        int Inventory(uint id) => cache.TryGetValue(id, out var c) ? c : cache[id] = GameUi.ItemCountAny(id);
        if (!Plan(recipe, 1, craftIntermediates, Inventory).Complete)
            return 0;
        int lo = 1, hi = limit;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (Plan(recipe, mid, craftIntermediates, Inventory).Complete)
                lo = mid;
            else
                hi = mid - 1;
        }
        return lo;
    }

    /// <summary>Picks the recipe used to craft a missing ingredient: same kind (Cosmic or not), same job, unlocked level.</summary>
    public static RecipeInfo? PickRecipe(uint itemId, RecipeInfo parent)
    {
        RecipeInfo? best = null;
        var bestScore = int.MinValue;
        foreach (var id in GameData.RecipesForItem(itemId))
        {
            var r = GameData.GetRecipe(id);
            if (r == null)
                continue;
            var level = PlayerStats.JobLevel(r.JobId);
            var score = 0;
            if (r.IsCosmic == parent.IsCosmic) score += 100;
            if (r.JobId == parent.JobId) score += 50;
            if (r.IsCosmic || level >= r.ClassJobLevel) score += 200;
            score -= r.Stars;
            if (score > bestScore)
            {
                bestScore = score;
                best = r;
            }
        }
        return best;
    }
}
