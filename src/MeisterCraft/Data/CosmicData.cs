#pragma warning disable PendingExcelSchema // WKSMissionToDo is only available as an experimental sheet
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.WKS;
using Lumina.Excel.Sheets;
using WKSMissionToDo = Lumina.Excel.Sheets.Experimental.WKSMissionToDo;

namespace MeisterCraft.Data;

public sealed record CosmicZone(string Name, uint TerritoryId, uint FirstMissionId);

/// <summary>A recipe the mission needs, with the number of items to hand in (0 for pre-crafts).</summary>
public sealed record CosmicMissionCraft(uint RecipeId, int Quantity, bool IsMain);

public sealed class CosmicMission
{
    public required uint MissionId { get; init; }
    public required string Name { get; init; }
    public required CosmicZone Zone { get; init; }
    public required uint JobId { get; init; }
    public required bool IsCritical { get; init; }
    public required int LevelGroup { get; init; }
    public required int StellarSteadyHandCharges { get; init; }
    public required IReadOnlyList<CosmicMissionCraft> Crafts { get; init; }
}

/// <summary>All crafting missions of Cosmic Exploration, read from the game data.</summary>
public static unsafe class CosmicData
{
    public const uint StellarSteadyHandActionId = 46843;

    /// <summary>The Cosmic Exploration zones (first mission row of each zone, see Ice's Cosmic Exploration).</summary>
    public static readonly CosmicZone[] Zones =
    [
        new("Sinus Ardorum", 1237, 1),
        new("Phaenna", 1291, 545),
        new("Oizys", 1310, 1040),
        new("Auxesia", 1319, 1370),
    ];

    private static List<CosmicMission>? _missions;
    private static Dictionary<uint, CosmicMission>? _byId;
    private static Dictionary<uint, CosmicMission>? _byRecipe;
    private static readonly Lock InitLock = new();

    public static CosmicZone ZoneOf(uint missionId)
    {
        var zone = Zones[0];
        foreach (var z in Zones)
            if (missionId >= z.FirstMissionId)
                zone = z;
        return zone;
    }

    public static IReadOnlyList<CosmicMission> Missions()
    {
        lock (InitLock)
        {
            if (_missions != null)
                return _missions;
            var list = new List<CosmicMission>();
            var units = GameData.Sheet<WKSMissionUnit>();
            var todoSheet = GameData.Sheet<WKSMissionToDo>();
            var itemInfoSheet = GameData.Sheet<WKSItemInfo>();
            var recipeSheet = GameData.Sheet<Recipe>();
            foreach (var unit in units)
            {
                if (unit.RowId == 0 || unit.Name.IsEmpty || unit.WKSMissionRecipe.RowId == 0 || !unit.WKSMissionRecipe.IsValid)
                    continue;
                var recipeRow = unit.WKSMissionRecipe.Value;

                // recipe ids in the order Ice's Cosmic Exploration uses (last slot first)
                var recipeIds = new List<uint>();
                for (var x = recipeRow.Recipe.Count - 1; x >= 0; x--)
                {
                    var id = recipeRow.Recipe[x].RowId;
                    if (id != 0 && !recipeIds.Contains(id) && recipeSheet.TryGetRow(id, out var r) && r.ItemResult.RowId != 0)
                        recipeIds.Add(id);
                }
                if (recipeIds.Count == 0)
                    continue;

                var jobId = recipeSheet.GetRow(recipeIds[0]).CraftType.RowId + 8;
                var todoId = unit.MissionToDo.Count > 0 ? unit.MissionToDo[0].RowId : 0;
                var hasTodo = todoSheet.TryGetRow(todoId, out var todo);

                // quantity per handed-in item
                var quantities = new Dictionary<uint, int>();
                if (hasTodo)
                {
                    for (var k = 0; k < todo.RequiredItem.Count && k < todo.RequiredItemQuantity.Count; k++)
                    {
                        var infoId = todo.RequiredItem[k].RowId;
                        if (infoId == 0 || !itemInfoSheet.TryGetRow(infoId, out var info) || info.Item.RowId == 0)
                            continue;
                        quantities[info.Item.RowId] = todo.RequiredItemQuantity[k];
                    }
                }

                var crafts = new List<CosmicMissionCraft>();
                var resultItems = recipeIds.ToDictionary(id => id, id => recipeSheet.GetRow(id).ItemResult.RowId);
                for (var i = 0; i < recipeIds.Count; i++)
                {
                    var id = recipeIds[i];
                    // a recipe whose result is an ingredient of another mission recipe is a pre-craft
                    var isPre = recipeIds.Any(other => other != id && IsIngredientOf(recipeSheet.GetRow(other), resultItems[id]));
                    int quantity;
                    if (unit.IsSpecialQuest)
                        quantity = i == 0 ? (ZoneOf(unit.RowId) == Zones[0] ? 3 : 2) : 0;
                    else if (isPre)
                        quantity = 0;
                    else if (quantities.TryGetValue(resultItems[id], out var q) && q > 0)
                        quantity = q;
                    else if (hasTodo && i < todo.RequiredItemQuantity.Count && todo.RequiredItemQuantity[i] > 0)
                        quantity = todo.RequiredItemQuantity[i];
                    else
                        quantity = 1;
                    if (unit.IsSpecialQuest && i > 0 && !isPre)
                        continue; // critical missions only need the first recipe
                    crafts.Add(new CosmicMissionCraft(id, quantity, !isPre));
                }

                list.Add(new CosmicMission
                {
                    MissionId = unit.RowId,
                    Name = unit.Name.ExtractText(),
                    Zone = ZoneOf(unit.RowId),
                    JobId = jobId,
                    IsCritical = unit.IsSpecialQuest,
                    LevelGroup = unit.LevelGroup,
                    StellarSteadyHandCharges = hasTodo && todo.TemporaryAction.RowId == StellarSteadyHandActionId ? todo.TemporaryActionCount : 0,
                    Crafts = crafts,
                });
            }
            _missions = list;
            _byId = list.ToDictionary(m => m.MissionId);
            _byRecipe = new Dictionary<uint, CosmicMission>();
            foreach (var m in list)
                foreach (var c in m.Crafts)
                    _byRecipe.TryAdd(c.RecipeId, m);
            return list;
        }
    }

    private static bool IsIngredientOf(Recipe recipe, uint itemId)
    {
        for (var i = 0; i < recipe.Ingredient.Count; i++)
            if (recipe.Ingredient[i].RowId == itemId && recipe.AmountIngredient[i] > 0)
                return true;
        return false;
    }

    public static CosmicMission? GetMission(uint missionId)
    {
        Missions();
        return _byId!.GetValueOrDefault(missionId);
    }

    public static CosmicMission? MissionForRecipe(uint recipeId)
    {
        Missions();
        return _byRecipe!.GetValueOrDefault(recipeId);
    }

    /// <summary>The mission currently accepted in Cosmic Exploration (0 = none).</summary>
    public static uint CurrentMissionId
    {
        get
        {
            var wks = WKSManager.Instance();
            return wks != null ? wks->State.CurrentMission.MissionUnitRowId : 0u;
        }
    }

    public static bool IsMissionCompleted(uint missionId)
    {
        var wks = WKSManager.Instance();
        return wks != null && wks->IsMissionCompleted(missionId);
    }

    /// <summary>
    /// Stellar Steady Hand charges belong to the whole mission. Returns how many scored items (including the next one)
    /// still have to share them: 0 for a pre-craft (its quality is not scored), otherwise the main items still missing
    /// from the inventory (at least 1). Without a matching mission: 1.
    /// </summary>
    public static int ItemsSharingCharges(uint recipeId, CosmicMission? mission = null)
    {
        mission ??= GetMission(CurrentMissionId);
        var craft = mission?.Crafts.FirstOrDefault(c => c.RecipeId == recipeId);
        if (mission == null || craft == null)
            return 1;
        if (!craft.IsMain)
            return 0;
        var missing = mission.Crafts.Where(c => c.IsMain)
            .Sum(c => Math.Max(0, c.Quantity - (GameData.GetRecipe(c.RecipeId) is { } r ? Game.GameUi.ItemCountAny(r.ItemId) : 0)));
        return Math.Max(1, missing);
    }

    /// <summary>
    /// Remaining Stellar Steady Hand charges of the current mission (duty action), or the mission's default
    /// when the duty action bar is not ready yet. 0 outside of missions.
    /// </summary>
    public static int StellarSteadyHandCharges()
    {
        var mission = CurrentMissionId;
        if (mission == 0)
            return 0;
        var dam = DutyActionManager.GetInstanceIfReady();
        if (dam != null && dam->ActionsPresent)
        {
            for (var i = 0; i < dam->NumValidSlots && i < dam->ActionId.Length; i++)
                if (dam->ActionId[i] == StellarSteadyHandActionId)
                    return dam->CurCharges[i];
            return 0;
        }
        return GetMission(mission)?.StellarSteadyHandCharges ?? 0;
    }
}
