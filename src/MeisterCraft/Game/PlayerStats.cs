using PlayerAttribute = Dalamud.Game.Player.PlayerAttribute;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using MeisterCraft.Data;
using SolverAction = MeisterCraft.Solver.Simulation.CraftAction;

namespace MeisterCraft.Game;

/// <summary>Crafter values of the current character (including active food/potion buffs).</summary>
public sealed record CrafterStats(
    uint JobId,
    int Level,
    int Craftsmanship,
    int Control,
    int Cp,
    bool Specialist,
    bool SplendorousTool,
    bool ManipulationUnlocked)
{
    public bool IsCrafter => JobId is >= 8 and <= 15;

    public override string ToString() =>
        $"{GameData.JobAbbreviation(JobId)} Lv{Level} · Kunstfertigkeit {Craftsmanship} · Kontrolle {Control} · CP {Cp}" +
        (Specialist ? " · Spezialist" : "") + (SplendorousTool ? " · Prunk-/Kosmo-Werkzeug" : "");
}

public static unsafe class PlayerStats
{
    /// <summary>Reads the stats of the current job. Null when not logged in.</summary>
    public static CrafterStats? Current(Configuration config)
    {
        var player = Svc.Objects.LocalPlayer;
        if (player == null || !Svc.PlayerState.IsLoaded)
            return null;
        var jobId = player.ClassJob.RowId;
        var level = (int)player.Level;
        var craftsmanship = Svc.PlayerState.GetAttribute(PlayerAttribute.Craftsmanship);
        var control = Svc.PlayerState.GetAttribute(PlayerAttribute.Control);
        var cp = (int)player.MaxCp;
        if (cp == 0)
            cp = Svc.PlayerState.GetAttribute(PlayerAttribute.CraftingPoints);

        var inventory = InventoryManager.Instance();
        var specialist = false;
        var splendorous = false;
        if (inventory != null)
        {
            var crystal = inventory->GetInventorySlot(InventoryType.EquippedItems, 13);
            specialist = crystal != null && crystal->ItemId != 0;
            var mainHandId = MainHandItemId();
            if (mainHandId != 0 && config.GoodBonusByTool.TryGetValue(mainHandId, out var measured))
                splendorous = measured; // what the game showed under "Good" beats the guess
            else if (mainHandId != 0 && Svc.Data.GetExcelSheet<Item>().TryGetRow(mainHandId, out var item))
                splendorous = item.LevelEquip is 90 or 100 && item.Rarity >= 4;
        }
        specialist = config.Specialist switch { AutoToggle.On => true, AutoToggle.Off => false, _ => specialist };
        splendorous = config.SplendorousTool switch { AutoToggle.On => true, AutoToggle.Off => false, _ => splendorous };

        return new CrafterStats(jobId, level, craftsmanship, control, cp, specialist, splendorous, IsManipulationUnlocked(jobId));
    }

    /// <summary>Item id of the equipped main-hand tool (0 if none).</summary>
    public static uint MainHandItemId()
    {
        var inventory = InventoryManager.Instance();
        if (inventory == null)
            return 0;
        var mainHand = inventory->GetInventorySlot(InventoryType.EquippedItems, 0);
        return mainHand == null ? 0 : mainHand->ItemId;
    }

    /// <summary>
    /// Remembers for the equipped tool whether "Good" gives +75 % quality. A manual setting that contradicts what the
    /// game did goes back to automatic. Returns true if it did.
    /// </summary>
    public static bool LearnGoodBonus(Configuration config, bool hasBonus)
    {
        var id = MainHandItemId();
        if (id != 0)
            config.GoodBonusByTool[id] = hasBonus;
        var manualWasWrong = config.SplendorousTool == (hasBonus ? AutoToggle.Off : AutoToggle.On);
        if (manualWasWrong)
            config.SplendorousTool = AutoToggle.Auto;
        config.Save();
        return manualWasWrong;
    }

    public static bool IsManipulationUnlocked(uint jobId)
    {
        if (jobId is < 8 or > 15)
            return false;
        var actionId = GameData.ActionId(SolverAction.Manipulation, jobId);
        var link = GameData.ActionUnlockLink(actionId);
        if (link == 0)
            return true;
        var ui = UIState.Instance();
        return ui != null && ui->IsUnlockLinkUnlockedOrQuestCompleted(link, 0, true);
    }

    /// <summary>Level of another crafter job (for queue planning).</summary>
    public static int JobLevel(uint jobId)
    {
        if (!GameData.Sheet<ClassJob>().TryGetRow(jobId, out var job))
            return 0;
        return Svc.PlayerState is { } ps ? ps.GetClassJobLevel(job) : 100; // offline (tests): assume max level
    }
}
