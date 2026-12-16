using Lumina.Excel;
using Lumina.Excel.Sheets;
using MeisterCraft.Solver.Simulation;
using GameAction = Lumina.Excel.Sheets.Action;
using SolverAction = MeisterCraft.Solver.Simulation.CraftAction;

namespace MeisterCraft.Data;

public sealed record IngredientInfo(uint ItemId, int Amount, string Name, int ItemLevel, bool CanBeHq);

/// <summary>Static information about a recipe, read from the game data.</summary>
public sealed class RecipeInfo
{
    public required uint RowId { get; init; }
    public required uint ItemId { get; init; }
    public required string ItemName { get; init; }
    public required uint JobId { get; init; }
    public required string JobAbbreviation { get; init; }
    public required int ClassJobLevel { get; init; }
    public required int Stars { get; init; }
    public required bool IsExpert { get; init; }
    /// <summary>Conditions the game can show for this recipe (bit <c>1 &lt;&lt; (int)Condition</c>); 15 = Normal, Good, Excellent, Poor.</summary>
    public uint ConditionsFlag { get; init; } = 15;
    public required bool IsCosmic { get; init; }
    public required bool CanHq { get; init; }
    public required bool IsCollectable { get; init; }
    public required bool RequiresSpecialist { get; init; }
    public required int AmountResult { get; init; }
    public required uint MaxAdjustableJobLevel { get; init; }
    public required uint RequiredQuality { get; init; }
    public required int MaterialQualityFactor { get; init; }
    public required IReadOnlyList<IngredientInfo> Ingredients { get; init; }

    /// <summary>Quality matters for this recipe (HQ, collectable, Cosmic score or a quality requirement).</summary>
    public bool QualityMatters => CanHq || IsCollectable || IsCosmic || RequiredQuality > 0;

    public string Display => $"{ItemName} ({JobAbbreviation} {ClassJobLevel}{new string('★', Stars)})";
}

/// <summary>The crafting values of the recipe for a given crafter (what the simulator needs).</summary>
public sealed record RecipeValues(ushort MaxProgress, ushort MaxQuality, ushort MaxDurability, ushort BaseProgress, ushort BaseQuality, int RecipeLevelJobLevel);

/// <summary>A usable item that grants a status (food, potion, manual, squadron manual).</summary>
public sealed record ConsumableItem(uint ItemId, string Name, bool CanBeHq, uint[] StatusIds, string BonusText, ConsumableKind Kind);

public enum ConsumableKind
{
    Food,
    Medicine,
    Manual,
    SquadronManual,
}

public static class GameData
{
    public const uint StatusWellFed = 48;
    public const uint StatusMedicated = 49;
    public static readonly uint[] ManualStatuses = [45];
    public static readonly uint[] SquadronManualStatuses = [1082, 1083, 1084, 1085];
    private const uint ItemUiCategoryOther = 63;
    private const uint ItemActionManual = 816;
    private const uint BaseParamCraftsmanship = 70;
    private const uint BaseParamControl = 71;
    private const uint BaseParamCp = 11;

    private static readonly Dictionary<uint, RecipeInfo> RecipeCache = new();
    private static Dictionary<uint, List<uint>>? _recipesByItem;
    private static List<RecipeInfo>? _allRecipes;
    private static Dictionary<(SolverAction, uint), (uint Id, string Name, uint Icon)>? _actions;
    private static List<ConsumableItem>? _consumables;
    private static UiLanguage _consumableLanguage;
    private static readonly Lock InitLock = new();

    /// <summary>Game data read directly from the game folder, for checks outside of the game (null in the plugin).</summary>
    public static Lumina.GameData? OfflineData { get; set; }

    /// <summary>Forgets cached names/values (after a language change of the offline data).</summary>
    public static void ClearCaches()
    {
        lock (InitLock)
        {
            RecipeCache.Clear();
            _recipesByItem = null;
            _allRecipes = null;
            _actions = null;
            _consumables = null;
        }
    }

    public static ExcelSheet<T> Sheet<T>() where T : struct, IExcelRow<T> =>
        OfflineData != null ? OfflineData.GetExcelSheet<T>()! : Svc.Data.GetExcelSheet<T>();

    // ------------------------------------------------------------------ recipes

    public static RecipeInfo? GetRecipe(uint recipeId)
    {
        lock (InitLock)
        {
            if (RecipeCache.TryGetValue(recipeId, out var cached))
                return cached;
            if (!Sheet<Recipe>().TryGetRow(recipeId, out var row) || row.ItemResult.RowId == 0)
                return null;
            var info = Create(row);
            RecipeCache[recipeId] = info;
            return info;
        }
    }

    private static RecipeInfo Create(Recipe row)
    {
        var item = row.ItemResult.Value;
        var jobId = 8 + row.CraftType.RowId;
        var job = Sheet<ClassJob>().GetRowOrDefault(jobId);
        var ingredients = new List<IngredientInfo>();
        for (var i = 0; i < row.Ingredient.Count; i++)
        {
            var ing = row.Ingredient[i];
            var amount = row.AmountIngredient[i];
            if (ing.RowId == 0 || amount == 0)
                continue;
            var ingItem = ing.Value;
            ingredients.Add(new IngredientInfo(ing.RowId, amount, ingItem.Name.ExtractText(), (int)ingItem.LevelItem.RowId, ingItem.CanBeHq));
        }
        var lt = row.RecipeLevelTable.Value;
        var isExpert = row.IsExpert && lt.ConditionsFlag != 15; // some recipes are flagged expert but only have normal conditions
        return new RecipeInfo
        {
            RowId = row.RowId,
            ItemId = item.RowId,
            ItemName = item.Name.ExtractText(),
            JobId = jobId,
            JobAbbreviation = job?.Abbreviation.ExtractText() ?? "?",
            ClassJobLevel = row.MaxAdjustableJobLevel.RowId != 0 ? (int)row.MaxAdjustableJobLevel.RowId : lt.ClassJobLevel,
            Stars = lt.Stars,
            IsExpert = isExpert,
            ConditionsFlag = (uint)lt.ConditionsFlag,
            IsCosmic = row.Number == 0,
            CanHq = row.CanHq,
            IsCollectable = item.AlwaysCollectable || row.CollectableMetadataKey != 0,
            RequiresSpecialist = row.IsSpecializationRequired,
            AmountResult = Math.Max(1, (int)row.AmountResult),
            MaxAdjustableJobLevel = row.MaxAdjustableJobLevel.RowId,
            RequiredQuality = row.RequiredQuality,
            MaterialQualityFactor = row.MaterialQualityFactor,
            Ingredients = ingredients,
        };
    }

    /// <summary>All craftable recipes (with a result item), for the recipe search.</summary>
    public static IReadOnlyList<RecipeInfo> AllRecipes()
    {
        if (_allRecipes != null)
            return _allRecipes;
        var list = new List<RecipeInfo>();
        foreach (var row in Sheet<Recipe>())
        {
            if (row.ItemResult.RowId == 0 || row.RecipeLevelTable.RowId == 0)
                continue;
            var info = GetRecipe(row.RowId);
            if (info != null && info.ItemName.Length > 0)
                list.Add(info);
        }
        _allRecipes = list;
        return list;
    }

    /// <summary>Recipes that produce <paramref name="itemId"/>.</summary>
    public static IReadOnlyList<uint> RecipesForItem(uint itemId)
    {
        if (_recipesByItem == null)
        {
            var dict = new Dictionary<uint, List<uint>>();
            foreach (var row in Sheet<Recipe>())
            {
                if (row.ItemResult.RowId == 0 || row.RecipeLevelTable.RowId == 0)
                    continue;
                if (!dict.TryGetValue(row.ItemResult.RowId, out var l))
                    dict[row.ItemResult.RowId] = l = new List<uint>();
                l.Add(row.RowId);
            }
            _recipesByItem = dict;
        }
        return _recipesByItem.TryGetValue(itemId, out var list) ? list : [];
    }

    /// <summary>
    /// The recipe's crafting values for a crafter. Level-scaling recipes (Cosmic Exploration) use the recipe level
    /// of the crafter's level and a base durability of 80.
    /// </summary>
    public static RecipeValues GetRecipeValues(uint recipeId, int level, int craftsmanship, int control)
    {
        var row = Sheet<Recipe>().GetRow(recipeId);
        RecipeLevelTable lt;
        int durabilityBase;
        if (row.MaxAdjustableJobLevel.RowId != 0)
        {
            var scaledLevel = (uint)Math.Clamp(level, 1, (int)row.MaxAdjustableJobLevel.RowId);
            lt = Sheet<GathererCrafterLvAdjustTable>().GetRow(scaledLevel).RecipeLevel.Value;
            durabilityBase = 80;
        }
        else
        {
            lt = row.RecipeLevelTable.Value;
            durabilityBase = lt.Durability;
        }
        var maxDurability = durabilityBase * row.DurabilityFactor / 100;
        var maxProgress = lt.Difficulty * row.DifficultyFactor / 100;
        var maxQuality = lt.Quality * row.QualityFactor / 100;

        var baseProgress = craftsmanship * 10f / lt.ProgressDivider + 2f;
        var baseQuality = control * 10f / lt.QualityDivider + 35f;
        if (level <= lt.ClassJobLevel)
        {
            baseProgress = baseProgress * lt.ProgressModifier / 100f;
            baseQuality = baseQuality * lt.QualityModifier / 100f;
        }
        return new RecipeValues(
            (ushort)maxProgress,
            (ushort)Math.Min(ushort.MaxValue, maxQuality),
            (ushort)maxDurability,
            (ushort)baseProgress,
            (ushort)baseQuality,
            lt.ClassJobLevel);
    }

    /// <summary>
    /// Starting quality from HQ ingredients (number of HQ items per entry of <see cref="RecipeInfo.Ingredients"/>).
    /// Only ingredients that exist in HQ count (crystals and NQ-only items are ignored).
    /// </summary>
    public static ushort InitialQuality(RecipeInfo recipe, ushort maxQuality, IReadOnlyList<int> hqCounts)
    {
        long maxIlvl = 0, providedIlvl = 0;
        for (var i = 0; i < recipe.Ingredients.Count; i++)
        {
            var ing = recipe.Ingredients[i];
            if (!ing.CanBeHq)
                continue;
            maxIlvl += (long)ing.Amount * ing.ItemLevel;
            if (i < hqCounts.Count)
                providedIlvl += (long)hqCounts[i] * ing.ItemLevel;
        }
        return maxIlvl == 0 ? (ushort)0 : (ushort)(maxQuality * (long)recipe.MaterialQualityFactor * providedIlvl / maxIlvl / 100);
    }

    // ------------------------------------------------------------------ actions

    private static void BuildActions()
    {
        if (_actions != null)
            return;
        var result = new Dictionary<(SolverAction, uint), (uint, string, uint)>();
        var craftSheet = Sheet<Lumina.Excel.Sheets.CraftAction>();
        var actionSheet = Sheet<GameAction>();

        // job-specific Action rows (buffs etc.) by name
        var byName = new Dictionary<(string, uint), uint>();
        foreach (var row in actionSheet)
        {
            var job = row.ClassJob.RowId;
            if (job < 8 || job > 15 || !row.IsPlayerAction)
                continue;
            var name = row.Name.ExtractText();
            if (name.Length > 0)
                byName.TryAdd((name, job), row.RowId);
        }

        foreach (var action in CraftActionInfo.All)
        {
            var crpId = action.CarpenterActionId();
            if (crpId >= 100000)
            {
                if (!craftSheet.TryGetRow(crpId, out var crp))
                    continue;
                uint[] ids = [crp.CRP.RowId, crp.BSM.RowId, crp.ARM.RowId, crp.GSM.RowId, crp.LTW.RowId, crp.WVR.RowId, crp.ALC.RowId, crp.CUL.RowId];
                for (var j = 0; j < 8; j++)
                {
                    var id = ids[j] != 0 ? ids[j] : crpId;
                    var has = craftSheet.TryGetRow(id, out var r);
                    var name = has ? r.Name.ExtractText() : crp.Name.ExtractText();
                    var icon = has ? (uint)r.Icon : crp.Icon;
                    result[(action, 8 + (uint)j)] = (id, name, icon);
                }
            }
            else
            {
                if (!actionSheet.TryGetRow(crpId, out var row))
                    continue;
                var name = row.Name.ExtractText();
                for (uint job = 8; job <= 15; job++)
                {
                    var id = row.ClassJob.RowId is >= 8 and <= 15 && byName.TryGetValue((name, job), out var jobId) ? jobId : crpId;
                    var icon = actionSheet.TryGetRow(id, out var jobRow) ? (uint)jobRow.Icon : row.Icon;
                    result[(action, job)] = (id, name, icon);
                }
            }
        }
        _actions = result;
    }

    /// <summary>The game's action id of <paramref name="action"/> for a crafter job (8 = CRP ... 15 = CUL).</summary>
    public static uint ActionId(SolverAction action, uint jobId)
    {
        lock (InitLock)
            BuildActions();
        return _actions!.TryGetValue((action, jobId), out var v) ? v.Id : action.CarpenterActionId();
    }

    /// <summary>Localized action name (client language), as used in macros.</summary>
    public static string ActionName(SolverAction action, uint jobId = 8)
    {
        lock (InitLock)
            BuildActions();
        return _actions!.TryGetValue((action, jobId), out var v) ? v.Name : action.EnglishName();
    }

    /// <summary>Game icon of an action for a crafter job (0 if unknown).</summary>
    public static uint ActionIcon(SolverAction action, uint jobId = 8)
    {
        lock (InitLock)
            BuildActions();
        return _actions!.TryGetValue((action, jobId), out var v) ? v.Icon : 0;
    }

    /// <summary>Unlock link of an Action row (0 = unlocked by level only).</summary>
    public static uint ActionUnlockLink(uint actionId) =>
        actionId < 100000 && Sheet<GameAction>().TryGetRow(actionId, out var row) ? row.UnlockLink.RowId : 0;

    // ------------------------------------------------------------------ consumables

    public static IReadOnlyList<ConsumableItem> Consumables()
    {
        lock (InitLock)
        {
            // The bonus summaries use the UI language, unlike the item names.
            var language = UiText.Current;
            if (_consumables != null && _consumableLanguage == language)
                return _consumables;
            var list = new List<ConsumableItem>();
            foreach (var item in Sheet<Item>())
            {
                if (item.ItemAction.RowId == 0 || item.Name.IsEmpty)
                    continue;
                var action = item.ItemAction.Value;
                if (action.Data.Count < 2)
                    continue;
                var data0 = (uint)action.Data[0];
                if (data0 is StatusWellFed or StatusMedicated)
                {
                    var bonus = DescribeFood(action.Data[1], action.DataHQ[1], item.CanBeHq);
                    if (bonus == null)
                        continue; // food without crafting stats
                    list.Add(new ConsumableItem(item.RowId, item.Name.ExtractText(), item.CanBeHq, [data0], bonus,
                        data0 == StatusWellFed ? ConsumableKind.Food : ConsumableKind.Medicine));
                }
                else if (item.ItemUICategory.RowId == ItemUiCategoryOther && action.Action.RowId == ItemActionManual)
                {
                    // crafting/gathering manuals and squadron manuals
                    if (data0 is 300 or 301 or 1751 or 5329)
                        list.Add(new ConsumableItem(item.RowId, item.Name.ExtractText(), false, ManualStatuses, Loc.EXPBonus, ConsumableKind.Manual));
                    else if (data0 is 2291 or 2292 or 2293 or 2294)
                        list.Add(new ConsumableItem(item.RowId, item.Name.ExtractText(), false, SquadronManualStatuses, Loc.SquadronManual, ConsumableKind.SquadronManual));
                }
            }
            _consumableLanguage = language;
            _consumables = list;
            return list;
        }
    }

    public static ConsumableItem? GetConsumable(uint itemId) => Consumables().FirstOrDefault(c => c.ItemId == itemId);

    private static string? DescribeFood(uint foodRow, uint foodRowHq, bool canBeHq)
    {
        if (!Sheet<ItemFood>().TryGetRow(foodRow, out var food))
            return null;
        var parts = new List<string>();
        foreach (var p in food.Params)
        {
            var name = p.BaseParam.RowId switch
            {
                BaseParamCraftsmanship => Loc.Craftsmanship,
                BaseParamControl => Loc.Control,
                BaseParamCp => Loc.CP,
                _ => null,
            };
            if (name == null)
                continue;
            parts.Add(p.IsRelative
                ? string.Format(Loc.Max, name, (canBeHq ? p.ValueHQ : p.Value), (canBeHq ? p.MaxHQ : p.Max))
                : $"{name} +{(canBeHq ? p.ValueHQ : p.Value)}");
        }
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>Stat bonus of a food/medicine for given base stats.</summary>
    public static (int Craftsmanship, int Control, int Cp) ConsumableBonus(uint itemId, bool hq, int craftsmanship, int control, int cp)
    {
        if (!Sheet<Item>().TryGetRow(itemId, out var item) || item.ItemAction.RowId == 0)
            return (0, 0, 0);
        var action = item.ItemAction.Value;
        if (action.Data.Count < 2 || (action.Data[0] != StatusWellFed && action.Data[0] != StatusMedicated))
            return (0, 0, 0);
        var foodRow = hq && item.CanBeHq ? action.DataHQ[1] : action.Data[1];
        if (!Sheet<ItemFood>().TryGetRow(foodRow, out var food))
            return (0, 0, 0);
        int dCraft = 0, dControl = 0, dCp = 0;
        foreach (var p in food.Params)
        {
            var value = hq ? p.ValueHQ : p.Value;
            var max = hq ? p.MaxHQ : p.Max;
            int Bonus(int stat) => p.IsRelative ? Math.Min(stat * value / 100, (int)max) : value;
            switch (p.BaseParam.RowId)
            {
                case BaseParamCraftsmanship: dCraft += Bonus(craftsmanship); break;
                case BaseParamControl: dControl += Bonus(control); break;
                case BaseParamCp: dCp += Bonus(cp); break;
            }
        }
        return (dCraft, dControl, dCp);
    }

    /// <summary>Status parameter the game uses for a food/medicine buff (ItemFood row, +10000 for HQ).</summary>
    public static uint ExpectedStatusParam(uint itemId, bool hq)
    {
        if (!Sheet<Item>().TryGetRow(itemId, out var item) || item.ItemAction.RowId == 0)
            return 0;
        var action = item.ItemAction.Value;
        if (action.Data.Count < 2)
            return 0;
        return hq && item.CanBeHq ? (uint)action.DataHQ[1] + 10000 : action.Data[1];
    }

    /// <summary>
    /// Score tiers of a Cosmic Exploration item (percent of the maximum quality for score tier 1/2/3), or null if the
    /// item has none. The score rises inside the top tier up to the full score at 100 % quality.
    /// </summary>
    public static (int Low, int Mid, int High)? CosmicScoreTiers(uint recipeId)
    {
        if (Sheet<Recipe>().GetRowOrDefault(recipeId) is not { } row || row.CollectableMetadataKey != 7)
            return null;
#pragma warning disable PendingExcelSchema
        if (Sheet<Lumina.Excel.Sheets.Experimental.WKSMissionToDoEvalutionRefin>().GetRowOrDefault(row.CollectableMetadata.RowId) is not { } t)
            return null;
#pragma warning restore PendingExcelSchema
        return (t.LowPercent, t.MidPercent, t.HighPercent);
    }

    /// <summary>Quality needed for a score tier (the game rounds down to whole collectability points).</summary>
    public static int TierQuality(int percent, int maxQuality) => (int)((long)percent * maxQuality / 1000) * 10;

    /// <summary>Score tier reached with this quality (0–3), or null for items without tiers.</summary>
    public static int? CosmicScoreTier(uint recipeId, int quality, int maxQuality)
    {
        if (CosmicScoreTiers(recipeId) is not { } t || maxQuality <= 0)
            return null;
        return quality >= TierQuality(t.High, maxQuality) ? 3 : quality >= TierQuality(t.Mid, maxQuality) ? 2 : quality >= TierQuality(t.Low, maxQuality) ? 1 : 0;
    }

    /// <summary>Short German description of the score reached with this quality, e.g. "Punktestufe 3/3 · volle Punktzahl".</summary>
    public static string? CosmicScoreText(uint recipeId, int quality, int maxQuality)
    {
        if (CosmicScoreTiers(recipeId) is not { } t || CosmicScoreTier(recipeId, quality, maxQuality) is not { } tier)
            return null;
        var text = tier == 0 ? string.Format(Loc.BelowTierRequired, t.Low) : string.Format(Loc.ScoreTier, tier);
        if (quality >= maxQuality)
            return text + Loc.FullScore;
        if (tier == 3)
            return text + Loc.FullScoreRequires;
        var next = tier == 0 ? t.Low : tier == 1 ? t.Mid : t.High;
        return tier == 0 ? text : text + string.Format(Loc.TierAt, tier + 1, next, TierQuality(next, maxQuality));
    }

    /// <summary>Icon id of an item (0 if unknown).</summary>
    public static uint ItemIcon(uint itemId) => Sheet<Item>().GetRowOrDefault(itemId) is { } item ? item.Icon : 0u;

    private static uint[]? _darkMatter;

    /// <summary>All items that can be used for self-repair (Dark Matter grades).</summary>
    public static uint[] DarkMatterItems => _darkMatter ??= Sheet<ItemRepairResource>()
        .Select(r => r.Item.RowId).Where(id => id != 0).Distinct().ToArray();

    public static string ItemName(uint itemId) =>
        Sheet<Item>().TryGetRow(itemId, out var item) ? item.Name.ExtractText() : $"#{itemId}";

    public static string JobAbbreviation(uint jobId) =>
        Sheet<ClassJob>().TryGetRow(jobId, out var job) ? job.Abbreviation.ExtractText() : $"#{jobId}";

    public static string TerritoryName(uint territoryId) =>
        Sheet<TerritoryType>().TryGetRow(territoryId, out var t) && t.PlaceName.IsValid ? t.PlaceName.Value.Name.ExtractText() : $"#{territoryId}";
}
