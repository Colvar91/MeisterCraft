using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using FFXIVClientStructs.FFXIV.Component.GUI;
using MeisterCraft.Crafting;
using MeisterCraft.Data;
using MeisterCraft.Game;

namespace MeisterCraft.Windows;

/// <summary>
/// Narrow panel docked to the right edge of the game's crafting log (normal and Cosmic): choose how many to craft,
/// "Max" from the inventory, then craft or queue. While MeisterCraft runs it shows the progress with pause and stop.
/// </summary>
public sealed unsafe class RecipeLogOverlay : Window
{
    private readonly Configuration _config;
    private readonly CraftExecutor _executor;
    private readonly Action _openMain;
    private readonly Action _openProgress;
    private readonly Func<bool> _progressShown;
    private readonly ShutdownWindow _shutdown;
    private Theme.Pushed _theme;
    private int _amount = 1;
    private Vector2 _lastSize;
    private uint _recipeId;

    // inventory figures, refreshed every second
    private uint _infoRecipe;
    private int _infoCrafts;
    private bool _infoIntermediates;
    private DateTime _infoAt;
    private MaterialPlan? _plan;
    private TimeSpan? _infoTime;
    private int _maxCrafts;

    public RecipeLogOverlay(Configuration config, CraftExecutor executor, Action openMain, Action openProgress, Func<bool> progressShown,
        ShutdownWindow shutdown)
        : base("MeisterCraft Menge###MeisterCraftRecipeLog",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
            ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing |
            ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoMove)
    {
        _config = config;
        _executor = executor;
        _openMain = openMain;
        _openProgress = openProgress;
        _progressShown = progressShown;
        _shutdown = shutdown;
        IsOpen = true;
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        ShowCloseButton = false;
        AllowPinning = false;
        AllowClickthrough = false;
    }

    /// <summary>The visible crafting log (Cosmic notebook first), or null.</summary>
    private static AtkUnitBase* LogAddon()
    {
        foreach (var name in new[] { GameUi.CosmicNoteAddon, GameUi.RecipeNoteAddon })
        {
            var a = GameUi.Addon(name);
            if (a != null && a->IsVisible && a->RootNode != null)
                return a;
        }
        return null;
    }

    public override bool DrawConditions()
    {
        if (!_config.ShowRecipeLogBar || GameUi.IsReady(GameUi.SynthesisAddon) || LogAddon() == null)
            return false;
        // while crafting, the progress panel shows everything; no second panel next to the log
        if (_executor.Running && _progressShown())
            return false;
        _recipeId = GameUi.SelectedRecipeId;
        return _recipeId != 0 && GameData.GetRecipe(_recipeId) != null;
    }

    /// <summary>Fixed panel width: the panel never grows sideways, only in height.</summary>
    private static float PanelWidth => Ui.S(236);

    public override void PreDraw()
    {
        _theme = Theme.Push();
        var addon = LogAddon();
        if (addon == null)
            return;
        // dock to the right edge of the log, top-aligned; on the left when there is no room on the right
        var scale = addon->Scale;
        var pos = new Vector2(addon->X, addon->Y);
        var size = new Vector2(addon->RootNode->Width, addon->RootNode->Height) * scale;
        var viewport = ImGui.GetMainViewport();
        var width = PanelWidth;
        var gap = Ui.S(6);
        var target = new Vector2(pos.X + size.X + gap, pos.Y + Ui.S(8));
        if (target.X + width > viewport.Size.X)
            target.X = pos.X - width - gap;
        if (target.X < 0)
            target.X = Math.Max(0, viewport.Size.X - width);
        if (_lastSize.Y > 0 && target.Y + _lastSize.Y > viewport.Size.Y)
            target.Y = Math.Max(0, viewport.Size.Y - _lastSize.Y);
        ImGui.SetNextWindowPos(viewport.Pos + target, ImGuiCond.Always, Vector2.Zero);
        ImGui.SetNextWindowSizeConstraints(new Vector2(width, 0), new Vector2(width, viewport.Size.Y));
    }

    public override void PostDraw() => Theme.Pop(_theme);

    public override void Draw()
    {
        _lastSize = ImGui.GetWindowSize();
        if (GameData.GetRecipe(_recipeId) is not { } recipe)
            return;

        DrawHeader();
        if (_executor.Running && _executor.CurrentJob is { } job)
            DrawRunning(job);
        else
            DrawChooser(recipe);
    }

    private void DrawHeader()
    {
        var h = ImGui.GetFrameHeight();
        ImGui.AlignTextToFramePadding();
        Ui.Icon(FontAwesomeIcon.Hammer, Ui.Accent);
        ImGui.SameLine();
        ImGui.TextColored(Ui.Accent, "MeisterCraft");
        ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - h);
        if (Ui.IconButton("openMain", FontAwesomeIcon.ExternalLinkAlt, "MeisterCraft-Hauptfenster öffnen", Ui.Muted, h))
            _openMain();
        ImGui.Spacing();
    }

    // ------------------------------------------------------------------ choose an amount

    private void DrawChooser(RecipeInfo recipe)
    {
        var inItems = _config.OrderInItems && recipe.AmountResult > 1;
        var crafts = inItems ? (_amount + recipe.AmountResult - 1) / recipe.AmountResult : _amount;
        RefreshInfo(recipe, crafts);
        var h = ImGui.GetFrameHeight();
        var full = ImGui.GetContentRegionAvail().X;
        var gap = Ui.S(6);

        // [-] [amount] [+]
        var step = ImGui.GetIO().KeyCtrl ? 10 : 1;
        if (Ui.IconButton("minus", FontAwesomeIcon.Minus, $"-{step} (mit Strg: 10)", Ui.Accent, h))
            _amount -= step;
        ImGui.SameLine(0, gap);
        ImGui.SetNextItemWidth(full - 2 * (h + gap));
        ImGui.InputInt("##amount", ref _amount, 0, 0, "%d", ImGuiInputTextFlags.CharsDecimal | ImGuiInputTextFlags.AutoSelectAll);
        if (ImGui.IsItemHovered())
        {
            var wheel = ImGui.GetIO().MouseWheel;
            if (wheel != 0)
                _amount += (int)MathF.Round(wheel) * step;
            ImGui.SetTooltip(inItems ? "Anzahl Stück. Mausrad: ±1, mit Strg ±10" : "Anzahl Crafts. Mausrad: ±1, mit Strg ±10");
        }
        ImGui.SameLine(0, gap);
        if (Ui.IconButton("plus", FontAwesomeIcon.Plus, $"+{step} (mit Strg: 10)", Ui.Accent, h))
            _amount += step;
        _amount = Math.Clamp(_amount, 1, 99999);

        if (recipe.AmountResult > 1)
        {
            var mode = _config.OrderInItems ? 0 : 1;
            if (Ui.Segmented("mode", ["Stück", "Crafts"], ref mode, full))
            {
                // keep the same number of crafts when switching the unit
                _amount = mode == 0 ? crafts * recipe.AmountResult : crafts;
                _config.OrderInItems = mode == 0;
                _config.Save();
                inItems = _config.OrderInItems;
            }
        }

        if (Ui.Button($"Max ({_maxCrafts} Crafts)##max", Ui.Muted, full, FontAwesomeIcon.ArrowUp))
            _amount = Math.Max(1, inItems ? _maxCrafts * recipe.AmountResult : _maxCrafts);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(_maxCrafts > 0
                ? "So viel, wie das Material im Inventar hergibt" + (_config.CraftIntermediates ? " (fehlende Vorprodukte mitgerechnet)." : ".")
                : "Für keinen einzigen Craft genug Material.");

        ImGui.Spacing();
        if (Ui.Button($"{crafts}× craften##go", null, full, FontAwesomeIcon.Play))
            Start(recipe, crafts, true);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Job, Food/Pots, Reparatur, Vorprodukte und Rotation werden automatisch erledigt.");
        if (Ui.Button("Nur einreihen##queue", Ui.Muted, full, FontAwesomeIcon.ListUl))
            Start(recipe, crafts, false);
        ShutdownSwitch(_shutdown);

        // info
        ImGui.Spacing();
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + full);
        if (recipe.AmountResult > 1)
            ImGui.TextColored(Ui.Muted, $"{crafts} Crafts, ergibt {crafts * recipe.AmountResult} Stück");
        if (_plan != null)
        {
            var missing = _plan.Raw.Where(r => r.Missing > 0).ToList();
            if (missing.Count == 0)
                InfoLine(FontAwesomeIcon.CheckCircle, Ui.Good, "Material vollständig");
            else
                InfoLine(FontAwesomeIcon.ExclamationTriangle, _maxCrafts > 0 ? Ui.Warn : Ui.Bad,
                    _maxCrafts > 0 ? $"Material reicht für {_maxCrafts} Crafts" : "Material fehlt",
                    string.Join("\n", missing.Take(12).Select(r => $"{r.Name}: fehlt {r.Missing}")));
            if (_plan.Intermediates.Count > 0)
                InfoLine(FontAwesomeIcon.Cubes, Ui.Accent, $"+{_plan.Intermediates.Sum(i => i.Crafts)} Vorprodukt-Crafts",
                    string.Join("\n", _plan.Intermediates.Select(i => $"{i.Crafts}× {i.Name}")));
        }
        if (_infoTime is { } time)
            InfoLine(FontAwesomeIcon.HourglassHalf, Ui.Accent, $"Dauer ca. {Ui.Duration(time)}",
                "Geschätzt aus der gespeicherten Rotation (Vorprodukte eingerechnet).\nIm Fortschrittsfenster läuft sie rückwärts.");
        var have = GameUi.ItemCountAny(recipe.ItemId);
        if (have > 0)
            InfoLine(FontAwesomeIcon.Box, Ui.Muted, $"Im Inventar: {have}");
        var queued = _executor.Queue.Sum(j => j.Remaining);
        if (queued > 0 && InfoLine(FontAwesomeIcon.ListOl, Ui.Accent, $"Warteschlange: {queued} offen", "Klick: Warteschlange starten"))
            _executor.Start();
        ImGui.PopTextWrapPos();
    }

    /// <summary>Icon + text line with an optional tooltip. Returns true when clicked.</summary>
    private static bool InfoLine(FontAwesomeIcon icon, Vector4 color, string text, string? tooltip = null)
    {
        ImGui.BeginGroup();
        Ui.Icon(icon, color);
        ImGui.SameLine();
        ImGui.TextColored(color, text);
        ImGui.EndGroup();
        var hovered = ImGui.IsItemHovered();
        if (hovered && !string.IsNullOrEmpty(tooltip))
            ImGui.SetTooltip(tooltip);
        return hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left);
    }

    private void Start(RecipeInfo recipe, int crafts, bool start)
    {
        _executor.Enqueue(recipe.RowId, crafts, JobOrigin.Manual, start);
        if (start && _config.ShowProgressWindow)
            _openProgress();
    }

    private void RefreshInfo(RecipeInfo recipe, int crafts)
    {
        if (_plan != null && _infoRecipe == recipe.RowId && _infoCrafts == crafts && _infoIntermediates == _config.CraftIntermediates &&
            (DateTime.Now - _infoAt).TotalSeconds < 1)
            return;
        if (_infoRecipe != recipe.RowId || (DateTime.Now - _infoAt).TotalSeconds >= 1 || _infoIntermediates != _config.CraftIntermediates)
            _maxCrafts = MaterialPlanner.MaxCrafts(recipe, _config.CraftIntermediates);
        _plan = MaterialPlanner.Plan(recipe, crafts, _config.CraftIntermediates);
        _infoTime = _executor.OrderEstimate(recipe, crafts, _plan);
        _infoRecipe = recipe.RowId;
        _infoCrafts = crafts;
        _infoIntermediates = _config.CraftIntermediates;
        _infoAt = DateTime.Now;
    }

    // ------------------------------------------------------------------ while crafting

    private void DrawRunning(CraftJob job)
    {
        var h = ImGui.GetFrameHeight();
        var full = ImGui.GetContentRegionAvail().X;
        var y = ImGui.GetCursorPosY();
        Ui.ItemIcon(job.Recipe.ItemId, h);
        ImGui.SameLine();
        ImGui.SetCursorPosY(y + (h - ImGui.GetTextLineHeight()) / 2);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + full - h - Ui.S(8));
        ImGui.TextUnformatted(job.Recipe.ItemName);
        ImGui.PopTextWrapPos();

        var done = _executor.DisplayDone(job);
        var f = job.Total > 0 ? (float)done / job.Total : 0;
        Ui.Bar("run", f, new Vector2(full, h), Ui.Accent, $"{done} / {job.Total}", true);
        var (queueDone, queueTotal) = _executor.QueueProgress();
        if (queueTotal > job.Total)
            ImGui.TextColored(Ui.Muted, $"Gesamt: {queueDone} / {queueTotal}");

        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + full);
        Ui.Dot(_executor.PauseRequested ? Ui.Warn : Ui.Good, true);
        ImGui.SameLine();
        var status = _executor.PauseRequested ? "Pausiert nach diesem Craft" : _executor.Status.Length > 0 ? _executor.Status : "Läuft";
        ImGui.TextColored(Ui.Muted, status);
        ImGui.PopTextWrapPos();

        ImGui.Spacing();
        var half = (full - Ui.S(6)) / 2;
        ImGui.BeginDisabled(_executor.PauseRequested);
        if (Ui.Button("Pause##pause", Ui.Warn, half, FontAwesomeIcon.Pause))
            _executor.PauseAfterCurrentCraft();
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Nach diesem Craft pausieren");
        ImGui.SameLine(0, Ui.S(6));
        if (Ui.Button("Stopp##stop", Ui.Bad, half, FontAwesomeIcon.Stop))
            _executor.Stop();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Sofort anhalten");
        if (Ui.Button("Fortschrittsfenster##progress", Ui.Muted, full, FontAwesomeIcon.ChartLine))
            _openProgress();
        ShutdownSwitch(_shutdown);
    }

    /// <summary>Switch "exit the game afterwards" (shared with the progress panel).</summary>
    internal static void ShutdownSwitch(ShutdownWindow shutdown)
    {
        var armed = shutdown.Armed;
        if (Ui.Switch("Danach Spiel beenden##shutdown", ref armed,
                "Sind alle Crafts dieses Auftrags (und der Warteschlange) fertig, startet ein 30-s-Countdown mit Abbrechen-Knopf. Danach wird das Rezeptbuch geschlossen und das Spiel über „Spiel beenden“ verlassen. Bei einem Halt oder Fehler passiert nichts. Gilt nur für die aktuellen Aufträge."))
            shutdown.Armed = armed;
    }
}
