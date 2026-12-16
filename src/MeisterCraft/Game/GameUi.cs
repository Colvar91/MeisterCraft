using System.Runtime.CompilerServices;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;
using MeisterCraft.Solver.Simulation;

namespace MeisterCraft.Game;

/// <summary>Values the Synthesis window shows for the current step.</summary>
public readonly record struct SynthesisStep(
    int Step,
    int Progress,
    int MaxProgress,
    int Quality,
    int MaxQuality,
    int Durability,
    int MaxDurability,
    Condition Condition);

/// <summary>One material slot of the selected recipe: assigned and available NQ/HQ items.</summary>
public readonly record struct MaterialSlot(uint ItemId, int Amount, int AssignedNq, int AssignedHq, int AvailableNq, int AvailableHq)
{
    public int Assigned => AssignedNq + AssignedHq;
    public int Available => AvailableNq + AvailableHq;
}

/// <summary>Low-level access to game windows, actions, items and gearsets.</summary>
public static unsafe class GameUi
{
    public const string RecipeNoteAddon = "RecipeNote";
    public const string CosmicNoteAddon = "WKSRecipeNotebook";
    public const string SynthesisAddon = "Synthesis";
    private const ulong NoTarget = 0xE0000000;

    // ------------------------------------------------------------------ addons

    public static AtkUnitBase* Addon(string name)
    {
        var ptr = Svc.GameGui.GetAddonByName(name, 1);
        return ptr.IsNull ? null : (AtkUnitBase*)ptr.Address;
    }

    public static bool IsReady(string name)
    {
        var a = Addon(name);
        return a != null && a->IsVisible && a->IsReady;
    }

    /// <summary>Sends a callback to an addon, like a click on one of its buttons.</summary>
    public static bool Callback(AtkUnitBase* addon, bool close, params int[] values)
    {
        if (addon == null)
            return false;
        var atkValues = stackalloc AtkValue[values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            atkValues[i].Type = AtkValueType.Int;
            atkValues[i].Int = values[i];
        }
        return addon->FireCallback((uint)values.Length, atkValues, close);
    }

    // ------------------------------------------------------------------ crafting state

    public static bool IsCraftingStance => Svc.Condition[ConditionFlag.Crafting] || Svc.Condition[ConditionFlag.PreparingToCraft];
    public static bool IsExecutingAction => Svc.Condition[ConditionFlag.ExecutingCraftingAction];

    public static bool IsBusyElsewhere =>
        Svc.Condition[ConditionFlag.InCombat] || Svc.Condition[ConditionFlag.BetweenAreas] || Svc.Condition[ConditionFlag.BetweenAreas51] ||
        Svc.Condition[ConditionFlag.Mounted] || Svc.Condition[ConditionFlag.OccupiedInCutSceneEvent] || Svc.Condition[ConditionFlag.WatchingCutscene] ||
        Svc.Condition[ConditionFlag.Casting] || Svc.Condition[ConditionFlag.Occupied39];

    /// <summary>Reads the Synthesis window. Null when no synthesis is running.</summary>
    public static SynthesisStep? ReadSynthesis()
    {
        var addon = Addon(SynthesisAddon);
        if (addon == null || !addon->IsVisible || addon->AtkValuesCount < 26)
            return null;
        var v = addon->AtkValuesSpan;
        var cond = v[12].Int;
        return new SynthesisStep(
            v[15].Int,
            v[5].Int,
            v[6].Int,
            v[9].Int,
            v[17].Int,
            v[7].Int,
            v[8].Int,
            cond is >= 0 and <= 10 ? (Condition)cond : Condition.Normal);
    }

    public static int CurrentCp => (int)(Svc.Objects.LocalPlayer?.CurrentCp ?? 0);

    /// <summary>The recipe currently selected in the crafting log (normal or Cosmic), 0 if none.</summary>
    public static uint SelectedRecipeId
    {
        get
        {
            var note = RecipeNote.Instance();
            if (note == null || note->RecipeList == null)
                return 0;
            var list = note->RecipeList;
            if (list->Recipes == null || list->SelectedIndex >= list->RecipeCount)
                return 0;
            return list->Recipes[list->SelectedIndex].RecipeId;
        }
    }

    public static int RecipeListCount
    {
        get
        {
            var note = RecipeNote.Instance();
            return note == null || note->RecipeList == null ? 0 : note->RecipeList->RecipeCount;
        }
    }

    // Cosmic notebook: buttons that fill the material slots with NQ resp. HQ items
    private const uint CosmicNqButton = 39;
    private const uint CosmicHqButton = 40;

    private static RecipeNote.RecipeEntry* SelectedEntry()
    {
        var note = RecipeNote.Instance();
        if (note == null || note->RecipeList == null)
            return null;
        var list = note->RecipeList;
        if (list->Recipes == null || list->SelectedIndex >= list->RecipeCount)
            return null;
        return list->Recipes + list->SelectedIndex;
    }

    /// <summary>
    /// Material slots of the selected recipe (null if none is selected). ClientStructs names the assigned counts
    /// (NQCount/HQCount at 0x08/0x09); the available counts are the unnamed ushorts at 0x04/0x06.
    /// </summary>
    public static List<MaterialSlot>? SelectedRecipeMaterials()
    {
        var entry = SelectedEntry();
        if (entry == null)
            return null;
        var result = new List<MaterialSlot>();
        foreach (ref var ing in entry->Ingredients)
        {
            if (ing.ItemId == 0 || ing.Amount == 0)
                continue;
            var p = (byte*)Unsafe.AsPointer(ref ing);
            result.Add(new MaterialSlot(ing.ItemId, ing.Amount, ing.NQCount, ing.HQCount, *(ushort*)(p + 4), *(ushort*)(p + 6)));
        }
        return result;
    }

    /// <summary>True when the selected recipe has all ingredients assigned (enough materials for one craft).</summary>
    public static bool SelectedRecipeHasMaterials() => SelectedRecipeMaterials() is { } m && m.All(s => s.Assigned >= s.Amount);

    /// <summary>
    /// Fills the material slots of the selected recipe. The game fills only NQ items on its own, so a slot whose
    /// material exists only in HQ (e.g. a freshly crafted Cosmic intermediate) stays empty. In the Cosmic notebook its
    /// NQ/HQ buttons are used first; <paramref name="direct"/> sets the counts directly (NQ first, the rest HQ).
    /// </summary>
    public static void AssignMaterials(bool direct)
    {
        var cosmic = Addon(CosmicNoteAddon);
        if (!direct && cosmic != null && cosmic->IsVisible)
        {
            ClickButton(cosmic, CosmicNqButton);
            ClickButton(cosmic, CosmicHqButton);
            return;
        }
        var entry = SelectedEntry();
        if (entry == null)
            return;
        foreach (ref var ing in entry->Ingredients)
        {
            if (ing.ItemId == 0 || ing.Amount == 0)
                continue;
            var p = (byte*)Unsafe.AsPointer(ref ing);
            int availableNq = *(ushort*)(p + 4), availableHq = *(ushort*)(p + 6);
            if (ing.NQCount + ing.HQCount >= ing.Amount || availableNq + availableHq < ing.Amount)
                continue;
            var nq = Math.Min(ing.Amount, availableNq);
            ing.NQCount = (byte)nq;
            ing.HQCount = (byte)Math.Min(availableHq, ing.Amount - nq);
        }
        var note = Addon(RecipeNoteAddon);
        if (note != null && note->IsVisible)
            Callback(note, true, 6); // refreshes the material display
    }

    /// <summary>Clicks a button of an addon the way a mouse click does (sends its registered event to the addon).</summary>
    private static bool ClickButton(AtkUnitBase* addon, uint nodeId)
    {
        var node = addon->GetNodeById(nodeId);
        if (node == null || !node->IsVisible())
            return false;
        var button = node->GetAsAtkComponentButton();
        if (button == null || !button->IsEnabled || button->OwnerNode == null)
            return false;
        var evt = button->OwnerNode->AtkResNode.AtkEventManager.Event;
        if (evt == null)
            return false;
        var data = new AtkEventData();
        addon->ReceiveEvent(evt->State.EventType, (int)evt->Param, evt, &data);
        return true;
    }

    public static void OpenRecipe(uint recipeId)
    {
        var agent = AgentRecipeNote.Instance();
        if (agent != null)
            agent->OpenRecipeByRecipeId(recipeId);
    }

    /// <summary>Selects entry <paramref name="index"/> in the Cosmic Exploration recipe notebook.</summary>
    public static bool SelectCosmicRecipe(int index) => Callback(Addon(CosmicNoteAddon), false, 0, index);

    /// <summary>Clicks "Synthesize" in the open crafting log.</summary>
    public static bool StartSynthesis()
    {
        var cosmic = Addon(CosmicNoteAddon);
        if (cosmic != null && cosmic->IsVisible)
            return Callback(cosmic, true, 6);
        var note = Addon(RecipeNoteAddon);
        if (note != null && note->IsVisible)
            return Callback(note, true, 8);
        return false;
    }

    /// <summary>Closes the crafting log (leaves the crafting stance).</summary>
    public static bool CloseCraftingLog()
    {
        var cosmic = Addon(CosmicNoteAddon);
        if (cosmic != null && cosmic->IsVisible)
            return Callback(cosmic, true, -1);
        var note = Addon(RecipeNoteAddon);
        if (note != null && note->IsVisible)
            return Callback(note, true, -1);
        return false;
    }

    // ------------------------------------------------------------------ exit

    /// <summary>MainCommand row "Exit Game" (log out and close the game), as in the system menu.</summary>
    private const uint ExitGameMainCommand = 24;

    /// <summary>Asks the game to exit, like "Exit Game" in the system menu. The game then shows its confirmation dialog.</summary>
    public static bool RequestExitGame()
    {
        var ui = FFXIVClientStructs.FFXIV.Client.UI.UIModule.Instance();
        if (ui == null)
            return false;
        ui->ExecuteMainCommand(ExitGameMainCommand);
        return true;
    }

    // ------------------------------------------------------------------ actions

    public static ActionType CraftActionType(uint actionId) => actionId >= 100000 ? ActionType.CraftAction : ActionType.Action;

    public static bool CanUseAction(ActionType type, uint id)
    {
        var am = ActionManager.Instance();
        return am != null && am->GetActionStatus(type, id, NoTarget, true, true, null) == 0;
    }

    public static bool UseAction(ActionType type, uint id, uint extraParam = 0)
    {
        var am = ActionManager.Instance();
        return am != null && am->UseAction(type, id, NoTarget, extraParam, ActionManager.UseActionMode.None, 0, null);
    }

    public static float AnimationLock
    {
        get
        {
            var am = ActionManager.Instance();
            return am == null ? 0 : am->AnimationLock;
        }
    }

    // ------------------------------------------------------------------ items

    public static int ItemCount(uint itemId, bool hq) =>
        InventoryManager.Instance() is var im && im != null ? im->GetInventoryItemCount(itemId, hq, false, false, 0) : 0;

    public static int ItemCountAny(uint itemId) => ItemCount(itemId, false) + ItemCount(itemId, true);

    /// <summary>Lowest condition of the equipped gear in percent (100 if nothing is equipped).</summary>
    public static int MinGearCondition()
    {
        var im = InventoryManager.Instance();
        if (im == null)
            return 100;
        var equipped = im->GetInventoryContainer(InventoryType.EquippedItems);
        if (equipped == null)
            return 100;
        var min = int.MaxValue;
        for (var i = 0; i < equipped->Size; i++)
        {
            var item = equipped->GetInventorySlot(i);
            if (item == null || item->ItemId == 0)
                continue;
            min = Math.Min(min, item->Condition);
        }
        return min == int.MaxValue ? 100 : min / 300;
    }

    /// <summary>Free slots in the four inventory bags.</summary>
    public static int FreeBagSlots => InventoryManager.Instance() is var im && im != null ? (int)im->GetEmptySlotsInBag() : 0;

    /// <summary>Dark Matter of any grade in the inventory.</summary>
    public static int DarkMatterCount => Data.GameData.DarkMatterItems.Sum(id => ItemCount(id, false));

    /// <summary>Opens the self-repair window (general action "Repair").</summary>
    public static bool OpenRepairWindow()
    {
        var am = ActionManager.Instance();
        return am != null && am->UseAction(ActionType.GeneralAction, 6, NoTarget, 0, ActionManager.UseActionMode.None, 0, null);
    }

    /// <summary>Repair window: "Repair All" (equipped gear). Then the game asks for confirmation.</summary>
    public static bool ClickRepairAll() => IsReady("Repair") && Callback(Addon("Repair"), true, 0);

    /// <summary>Confirms a Yes/No dialog with "Yes".</summary>
    public static bool ConfirmYesNo() => IsReady("SelectYesno") && Callback(Addon("SelectYesno"), true, 0);

    public static void CloseAddon(string name)
    {
        var a = Addon(name);
        if (a != null && a->IsVisible)
            a->Close(true);
    }

    /// <summary>Uses an item from the inventory (food, potion, manual).</summary>
    public static bool UseItem(uint itemId, bool hq)
    {
        var id = itemId + (hq ? 1_000_000u : 0u);
        if (!CanUseAction(ActionType.Item, id))
            return false;
        return UseAction(ActionType.Item, id, 65535);
    }

    // ------------------------------------------------------------------ gearsets

    /// <summary>Gearset index for a job, -1 if none exists.</summary>
    public static int FindGearset(uint jobId)
    {
        var module = RaptureGearsetModule.Instance();
        if (module == null)
            return -1;
        var entries = module->Entries;
        for (var i = 0; i < entries.Length; i++)
        {
            ref var gs = ref entries[i];
            if (gs.Flags.HasFlag(RaptureGearsetModule.GearsetFlag.Exists) && gs.ClassJob == jobId)
                return i;
        }
        return -1;
    }

    public static bool EquipGearset(int index)
    {
        var module = RaptureGearsetModule.Instance();
        return module != null && module->IsValidGearset(index) && module->EquipGearset(index, 0) == 0;
    }
}
