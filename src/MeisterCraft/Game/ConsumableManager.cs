using MeisterCraft.Data;

namespace MeisterCraft.Game;

public enum ConsumableSlot
{
    Food,
    Potion,
    Manual,
    SquadronManual,
}

/// <summary>A consumable that needs to be (re)used before the next craft.</summary>
public sealed record ConsumableNeed(ConsumableSlot Slot, uint ItemId, bool Hq, string Name, bool InInventory);

/// <summary>
/// Keeps food, potions and manuals active: before every craft it checks the buffs and names what has run out
/// (or runs out within the configured threshold).
/// </summary>
public sealed class ConsumableManager(Configuration config)
{
    /// <summary>Per-recipe overrides (set by ICE through the Artisan IPC). Missing entry = use the configuration.</summary>
    public Dictionary<(ConsumableSlot Slot, uint RecipeId), ConsumableSetting> Overrides { get; } = new();

    public ConsumableSetting Setting(ConsumableSlot slot, uint recipeId)
    {
        lock (Overrides)
        {
            if (Overrides.TryGetValue((slot, recipeId), out var o))
                return o;
        }
        return slot switch
        {
            ConsumableSlot.Food => config.Food,
            ConsumableSlot.Potion => config.Potion,
            ConsumableSlot.Manual => config.Manual,
            _ => config.SquadronManual,
        };
    }

    public void SetOverride(ConsumableSlot slot, uint recipeId, uint itemId, bool hq)
    {
        lock (Overrides)
            Overrides[(slot, recipeId)] = new ConsumableSetting { ItemId = itemId, Hq = hq };
    }

    public void ClearOverride(ConsumableSlot slot, uint recipeId)
    {
        lock (Overrides)
            Overrides.Remove((slot, recipeId));
    }

    /// <summary>The consumables that must be used now, in order.</summary>
    public List<ConsumableNeed> Needed(uint recipeId)
    {
        var result = new List<ConsumableNeed>();
        foreach (var slot in Enum.GetValues<ConsumableSlot>())
        {
            var setting = Setting(slot, recipeId);
            if (!setting.IsSet || IsActive(slot, setting))
                continue;
            var count = GameUi.ItemCount(setting.ItemId, setting.Hq);
            result.Add(new ConsumableNeed(slot, setting.ItemId, setting.Hq, GameData.ItemName(setting.ItemId) + (setting.Hq ? " (HQ)" : ""), count > 0));
        }
        return result;
    }

    /// <summary>
    /// True while the configured consumable's buff is active with more than the refresh threshold left
    /// (<paramref name="ignoreThreshold"/>: with any time left, i.e. its bonus is already in the current stats).
    /// </summary>
    public bool IsActive(ConsumableSlot slot, ConsumableSetting setting, bool ignoreThreshold = false)
    {
        var player = Svc.Objects.LocalPlayer;
        if (player == null)
            return true;
        var threshold = ignoreThreshold ? 0 : Math.Max(0, config.RefreshThresholdSeconds);
        switch (slot)
        {
            case ConsumableSlot.Food:
            case ConsumableSlot.Potion:
            {
                var statusId = slot == ConsumableSlot.Food ? GameData.StatusWellFed : GameData.StatusMedicated;
                var expectedParam = GameData.ExpectedStatusParam(setting.ItemId, setting.Hq);
                foreach (var s in player.StatusList)
                {
                    if (s.StatusId != statusId)
                        continue;
                    // a different food/potion is active: replace it with the configured one
                    if (expectedParam != 0 && s.Param != expectedParam)
                        return false;
                    return s.RemainingTime > threshold;
                }
                return false;
            }
            case ConsumableSlot.Manual:
                return HasStatus(player, GameData.ManualStatuses, threshold);
            default:
                return HasStatus(player, GameData.SquadronManualStatuses, threshold);
        }
    }

    private static bool HasStatus(Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter player, uint[] ids, int threshold)
    {
        foreach (var s in player.StatusList)
            if (ids.Contains(s.StatusId))
                return s.RemainingTime <= 0 || s.RemainingTime > threshold; // manuals without a timer never expire
        return false;
    }

    /// <summary>Remaining buff time in seconds: null = not active, 0 = active without a timer.</summary>
    public float? RemainingSeconds(ConsumableSlot slot)
    {
        var player = Svc.Objects.LocalPlayer;
        if (player == null)
            return null;
        uint[] ids = slot switch
        {
            ConsumableSlot.Food => [GameData.StatusWellFed],
            ConsumableSlot.Potion => [GameData.StatusMedicated],
            ConsumableSlot.Manual => GameData.ManualStatuses,
            _ => GameData.SquadronManualStatuses,
        };
        foreach (var s in player.StatusList)
            if (ids.Contains(s.StatusId))
                return Math.Max(0, s.RemainingTime);
        return null;
    }

    /// <summary>Text for the UI: remaining time of a configured consumable.</summary>
    public string StatusText(ConsumableSlot slot)
    {
        var player = Svc.Objects.LocalPlayer;
        if (player == null)
            return "";
        uint[] ids = slot switch
        {
            ConsumableSlot.Food => [GameData.StatusWellFed],
            ConsumableSlot.Potion => [GameData.StatusMedicated],
            ConsumableSlot.Manual => GameData.ManualStatuses,
            _ => GameData.SquadronManualStatuses,
        };
        foreach (var s in player.StatusList)
            if (ids.Contains(s.StatusId))
                return s.RemainingTime > 0 ? string.Format(Loc.ActiveLeft, TimeSpan.FromSeconds(s.RemainingTime)) : Loc.Active;
        return Loc.Inactive;
    }
}
