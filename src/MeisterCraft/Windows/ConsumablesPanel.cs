using System.Numerics;
using Dalamud.Bindings.ImGui;
using MeisterCraft.Data;
using MeisterCraft.Game;

namespace MeisterCraft.Windows;

/// <summary>Food, potion and manual selection (used in the main window and in the settings).</summary>
public sealed class ConsumablesPanel(Configuration config, ConsumableManager consumables)
{
    private readonly Configuration _config = config;
    private readonly ConsumableManager _consumables = consumables;
    private string _consumableFilter = "";

    public void Draw()
    {
        ImGui.TextWrapped(Loc.BeforeEachCraftMeisterCraftChecksYour);
        ImGui.Spacing();
        ImGui.SetNextItemWidth(250);
        ImGui.InputTextWithHint("##consFilter", Loc.FilterList, ref _consumableFilter, 100);
        ImGui.Spacing();
        DrawConsumableSlot(Loc.Food, ConsumableSlot.Food, _config.Food, ConsumableKind.Food);
        DrawConsumableSlot(Loc.Medicine, ConsumableSlot.Potion, _config.Potion, ConsumableKind.Medicine);
        DrawConsumableSlot(Loc.ManualConsumablesPanel, ConsumableSlot.Manual, _config.Manual, ConsumableKind.Manual);
        DrawConsumableSlot(Loc.SquadronManual, ConsumableSlot.SquadronManual, _config.SquadronManual, ConsumableKind.SquadronManual);
        ImGui.Separator();
        var threshold = _config.RefreshThresholdSeconds;
        ImGui.SetNextItemWidth(150);
        if (ImGui.InputInt(Loc.RefreshBelowThisManySeconds, ref threshold, 10, 60, "%d", ImGuiInputTextFlags.None))
        {
            _config.RefreshThresholdSeconds = Math.Clamp(threshold, 0, 1800);
            _config.Save();
        }
        var cont = _config.ContinueWithoutConsumables;
        if (ImGui.Checkbox(Loc.ContinueIfAConsumableIsMissing, ref cont))
        {
            _config.ContinueWithoutConsumables = cont;
            _config.Save();
        }
        if (_consumables.Overrides.Count > 0)
            ImGui.TextColored(Ui.Muted, string.Format(Loc.ICEOverridesFoodAndMedicineFor, _consumables.Overrides.Count));
    }

    private void DrawConsumableSlot(string label, ConsumableSlot slot, ConsumableSetting setting, ConsumableKind kind)
    {
        ImGui.PushID(label);
        var current = setting.IsSet ? GameData.ItemName(setting.ItemId) + (setting.Hq ? " (HQ)" : "") : Loc.None;
        ImGui.SetNextItemWidth(320);
        if (ImGui.BeginCombo(label, current, ImGuiComboFlags.HeightLarge))
        {
            if (ImGui.Selectable(Loc.None, !setting.IsSet, ImGuiSelectableFlags.None, Vector2.Zero))
            {
                setting.ItemId = 0;
                setting.Hq = false;
                _config.Save();
            }
            var filter = _consumableFilter.Trim();
            foreach (var c in GameData.Consumables().Where(c => c.Kind == kind)
                         .Where(c => filter.Length == 0 || c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                         .OrderByDescending(c => GameUi.ItemCountAny(c.ItemId) > 0).ThenByDescending(c => c.ItemId))
            {
                var count = GameUi.ItemCount(c.ItemId, false);
                var countHq = c.CanBeHq ? GameUi.ItemCount(c.ItemId, true) : 0;
                if (c.CanBeHq && ImGui.Selectable(string.Format(Loc.HqStock, c.Name, c.BonusText, countHq, c.ItemId), setting.ItemId == c.ItemId && setting.Hq, ImGuiSelectableFlags.None, Vector2.Zero))
                {
                    setting.ItemId = c.ItemId;
                    setting.Hq = true;
                    _config.Save();
                }
                if (ImGui.Selectable(string.Format(Loc.ItemStock, c.Name, (c.CanBeHq ? "NQ – " : ""), c.BonusText, count, c.ItemId), setting.ItemId == c.ItemId && !setting.Hq, ImGuiSelectableFlags.None, Vector2.Zero))
                {
                    setting.ItemId = c.ItemId;
                    setting.Hq = false;
                    _config.Save();
                }
            }
            ImGui.EndCombo();
        }
        if (setting.IsSet)
        {
            ImGui.SameLine();
            var inv = GameUi.ItemCount(setting.ItemId, setting.Hq);
            ImGui.TextColored(inv > 0 ? Ui.Muted : Ui.Bad, string.Format(Loc.Inventory, inv, _consumables.StatusText(slot)));
        }
        ImGui.PopID();
    }

}
