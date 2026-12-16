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
        ImGui.TextWrapped("Vor jedem Craft wird geprüft, ob die Buffs noch aktiv sind. Läuft ein Buff aus (oder hat er weniger Restzeit als eingestellt), " +
                          "wird das Rezeptbuch kurz geschlossen und das Food/der Pot automatisch erneut benutzt.");
        ImGui.Spacing();
        ImGui.SetNextItemWidth(250);
        ImGui.InputTextWithHint("##consFilter", "Liste filtern", ref _consumableFilter, 100);
        ImGui.Spacing();
        DrawConsumableSlot("Buff Food", ConsumableSlot.Food, _config.Food, ConsumableKind.Food);
        DrawConsumableSlot("Trank (Pot)", ConsumableSlot.Potion, _config.Potion, ConsumableKind.Medicine);
        DrawConsumableSlot("Handbuch", ConsumableSlot.Manual, _config.Manual, ConsumableKind.Manual);
        DrawConsumableSlot("Staffel-Handbuch", ConsumableSlot.SquadronManual, _config.SquadronManual, ConsumableKind.SquadronManual);
        ImGui.Separator();
        var threshold = _config.RefreshThresholdSeconds;
        ImGui.SetNextItemWidth(150);
        if (ImGui.InputInt("Erneuern, wenn Restzeit unter (Sekunden)", ref threshold, 10, 60, "%d", ImGuiInputTextFlags.None))
        {
            _config.RefreshThresholdSeconds = Math.Clamp(threshold, 0, 1800);
            _config.Save();
        }
        var cont = _config.ContinueWithoutConsumables;
        if (ImGui.Checkbox("Weiter craften, wenn ein Verbrauchsgut fehlt", ref cont))
        {
            _config.ContinueWithoutConsumables = cont;
            _config.Save();
        }
        if (_consumables.Overrides.Count > 0)
            ImGui.TextColored(Ui.Muted, $"ICE hat für {_consumables.Overrides.Count} Rezept(e) eigene Food/Pot-Einstellungen gesetzt (haben Vorrang).");
    }

    private void DrawConsumableSlot(string label, ConsumableSlot slot, ConsumableSetting setting, ConsumableKind kind)
    {
        ImGui.PushID(label);
        var current = setting.IsSet ? GameData.ItemName(setting.ItemId) + (setting.Hq ? " (HQ)" : "") : "– keins –";
        ImGui.SetNextItemWidth(320);
        if (ImGui.BeginCombo(label, current, ImGuiComboFlags.HeightLarge))
        {
            if (ImGui.Selectable("– keins –", !setting.IsSet, ImGuiSelectableFlags.None, Vector2.Zero))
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
                if (c.CanBeHq && ImGui.Selectable($"{c.Name} (HQ) – {c.BonusText} – Inventar: {countHq}##{c.ItemId}hq", setting.ItemId == c.ItemId && setting.Hq, ImGuiSelectableFlags.None, Vector2.Zero))
                {
                    setting.ItemId = c.ItemId;
                    setting.Hq = true;
                    _config.Save();
                }
                if (ImGui.Selectable($"{c.Name} – {(c.CanBeHq ? "NQ – " : "")}{c.BonusText} – Inventar: {count}##{c.ItemId}", setting.ItemId == c.ItemId && !setting.Hq, ImGuiSelectableFlags.None, Vector2.Zero))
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
            ImGui.TextColored(inv > 0 ? Ui.Muted : Ui.Bad, $"Inventar: {inv} · {_consumables.StatusText(slot)}");
        }
        ImGui.PopID();
    }

}
