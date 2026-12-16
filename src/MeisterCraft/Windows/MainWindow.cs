using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using MeisterCraft.Crafting;
using MeisterCraft.Data;
using MeisterCraft.Game;
using MeisterCraft.Ipc;
using MeisterCraft.Solver.Simulation;
using MeisterCraft.Solver.Solver;

namespace MeisterCraft.Windows;

/// <summary>Main window: animated banner, page navigation, solver, queue, Cosmic Exploration, food/pots and settings.</summary>
public sealed class MainWindow : Window, IDisposable
{
    private static readonly (FontAwesomeIcon Icon, string Name)[] Pages =
    [
        (FontAwesomeIcon.Hammer, "Solver"),
        (FontAwesomeIcon.ListOl, "Warteschlange"),
        (FontAwesomeIcon.Rocket, "Cosmic"),
        (FontAwesomeIcon.Utensils, "Food & Pots"),
        (FontAwesomeIcon.Cog, "Einstellungen"),
    ];

    private readonly Configuration _config;
    private readonly SolverService _solver;
    private readonly CraftExecutor _executor;
    private readonly ConsumableManager _consumables;
    private readonly ArtisanIpcBridge _ipc;
    private readonly ConsumablesPanel _consumablesPanel;
    private readonly SettingsPanel _settingsPanel;
    private readonly Action _openProgress;
    private readonly Banner _banner = new();
    private Theme.Pushed _theme;
    private int _page;

    // solver page
    private string _recipeFilter = "";
    private List<RecipeInfo> _recipeResults = new();
    private string _lastFilter = "\0";
    private readonly List<RecipeInfo> _recent = new();
    private RecipeInfo? _selected;
    private bool _withConsumables = true;
    private bool _manualStats;
    private int _manualLevel = 100, _manualCraftsmanship = 5000, _manualControl = 5000, _manualCp = 600;
    private bool _manualSpecialist, _manualSplendorous;
    private int _manualSsh;
    private Task<CraftPlan>? _solveTask;
    private DateTime _solveStarted;
    private CraftPlan? _result;
    private string? _solveError;
    private RecipeInfo? _resultRecipe;
    private List<string> _macros = new();
    private bool _showMacroText;

    // cosmic page
    private sealed record MissionMacro(string Title, RecipeInfo Recipe, CraftPlan Plan, List<string> Macros, int ChargesUsed);
    private Task<List<MissionMacro>>? _missionMacroTask;
    private uint _missionMacroId;
    private List<MissionMacro>? _missionMacros;
    private string? _missionMacroError;
    private string _missionMacroNote = "";
    private int _zoneIndex;
    private bool _onlyCurrentJob = true;
    private string _missionFilter = "";
    private readonly HashSet<uint> _expandedMissions = new();

    // bulk order
    private int _orderAmount = 1;
    private MaterialPlan? _orderPlan;
    private DateTime _orderPlanAt;
    private (uint Recipe, int Crafts, bool Intermediates) _orderPlanKey;
    private TimeSpan? _orderTime;
    private bool _showMaterials;

    public MainWindow(Configuration config, SolverService solver, CraftExecutor executor, ConsumableManager consumables, ArtisanIpcBridge ipc,
        ConsumablesPanel consumablesPanel, SettingsPanel settingsPanel, Action openProgress)
        : base("MeisterCraft###MeisterCraftMain", ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        _config = config;
        _solver = solver;
        _executor = executor;
        _consumables = consumables;
        _ipc = ipc;
        _consumablesPanel = consumablesPanel;
        _settingsPanel = settingsPanel;
        _openProgress = openProgress;
        _page = Math.Clamp(config.MainPage, 0, Pages.Length - 1);
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(640, 520), MaximumSize = new Vector2(4000, 4000) };
        Size = new Vector2(940, 720);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public void Dispose() => _banner.Dispose();

    public override void PreDraw() => _theme = Theme.Push();

    public override void PostDraw() => Theme.Pop(_theme);

    public override void Draw()
    {
        var stats = PlayerStats.Current(_config);
        var compact = _config.BannerCompact;
        if (_banner.Draw(BannerState(stats), ref compact))
            _openProgress();
        if (compact != _config.BannerCompact)
        {
            _config.BannerCompact = compact;
            _config.Save();
        }
        ImGui.Dummy(new Vector2(0, Ui.S(2)));
        DrawNav();
        ImGui.Dummy(new Vector2(0, Ui.S(2)));

        var footer = ImGui.GetFrameHeight() + Ui.S(8);
        var ownScrolling = _page is 0 or 4; // these pages scroll in their own panes
        var flags = ownScrolling ? ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse : ImGuiWindowFlags.None;
        if (ImGui.BeginChild("##page", new Vector2(-1, -footer), false, flags))
        {
            Ui.BeginPage($"main.{_page}");
            switch (_page)
            {
                case 0: DrawSolverPage(); break;
                case 1: DrawQueuePage(); break;
                case 2: DrawCosmicPage(stats); break;
                case 3: DrawFoodPage(); break;
                default: _settingsPanel.Draw(); break;
            }
            Ui.EndPage();
        }
        ImGui.EndChild();
        DrawFooter();
    }

    // ------------------------------------------------------------------ banner, navigation, footer

    private (string Text, Vector4 Color, bool Busy) RunState()
    {
        if (_executor.Running)
            return _executor.PauseRequested ? ("Pausiert nach diesem Craft", Ui.Warn, true) : (_executor.Status.Length > 0 ? _executor.Status : "Läuft", Ui.Good, true);
        if (_executor.LastError != null)
            return ("Angehalten", Ui.Bad, false);
        if (_executor.CurrentJob != null)
            return ("Pausiert", Ui.Warn, false);
        return ("Bereit", Ui.Accent, false);
    }

    private BannerInfo BannerState(CrafterStats? stats)
    {
        var (done, total) = _executor.QueueProgress();
        var calc = _solver.Activity.Where(a => a.Elapsed.TotalSeconds > 0.3).Select(a => $"{a.Text} · {a.Elapsed.TotalSeconds:F1} s").FirstOrDefault();
        var (text, color, busy) = RunState();
        var statsText = stats == null ? "Nicht eingeloggt" : stats.IsCrafter ? stats.ToString() : $"{GameData.JobAbbreviation(stats.JobId)} – kein Handwerker";
        return new BannerInfo(text, color, busy, total > 0 ? (float)done / total : 0, _executor.Running && total > 0, statsText, calc, _executor.Run.Crafts);
    }

    private void DrawNav()
    {
        var dl = ImGui.GetWindowDrawList();
        var pos = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var h = ImGui.GetFrameHeight() + Ui.S(10);
        dl.AddRectFilled(pos, pos + new Vector2(width, h), Ui.Col(Theme.SurfaceRaised, 0.9f), h / 2);
        dl.AddRect(pos, pos + new Vector2(width, h), Ui.Col(new Vector4(1, 1, 1, 0.05f)), h / 2, ImDrawFlags.None, Ui.S(1));

        var queueCount = _executor.Queue.Sum(j => j.Remaining);
        var labelWidths = Pages.Select(p => Ui.IconSize(p.Icon).X + Ui.S(8) + ImGui.CalcTextSize(p.Name, false, -1f).X + Ui.S(30)).ToArray();
        var showLabels = labelWidths.Sum() <= width - Ui.S(8);
        var widths = showLabels ? labelWidths : Pages.Select(p => Ui.IconSize(p.Icon).X + Ui.S(30)).ToArray();
        // spread the items evenly over the bar
        var extra = Math.Max(0, (width - Ui.S(8) - widths.Sum()) / Pages.Length);
        var xs = new float[Pages.Length];
        var x = Ui.S(4);
        for (var i = 0; i < Pages.Length; i++)
        {
            widths[i] += extra;
            xs[i] = x;
            x += widths[i];
        }

        var px = Anim.To("nav.x", xs[_page], 14f);
        var pw = Anim.To("nav.w", widths[_page], 14f);
        var pillMin = pos + new Vector2(px, Ui.S(4));
        var pillMax = pos + new Vector2(px + pw, h - Ui.S(4));
        var pillR = (pillMax.Y - pillMin.Y) / 2;
        dl.AddRectFilled(pillMin - new Vector2(Ui.S(2), Ui.S(2)), pillMax + new Vector2(Ui.S(2), Ui.S(2)), Ui.Col(Ui.Accent, 0.18f), pillR + Ui.S(2));
        dl.AddRectFilled(pillMin, pillMax, Ui.Col(Ui.Accent), pillR);
        // soft gloss on the upper half
        dl.AddRectFilled(pillMin + new Vector2(pillR * 0.6f, Ui.S(1)), new Vector2(pillMax.X - pillR * 0.6f, pillMin.Y + pillR), Ui.Col(new Vector4(1, 1, 1, 0.16f)), pillR * 0.8f, ImDrawFlags.RoundCornersTop);

        for (var i = 0; i < Pages.Length; i++)
        {
            ImGui.SetCursorScreenPos(pos + new Vector2(xs[i], 0));
            if (ImGui.InvisibleButton($"##nav{i}", new Vector2(widths[i], h), ImGuiButtonFlags.None) && _page != i)
            {
                _page = i;
                Ui.ResetPage($"main.{i}");
                _config.MainPage = i;
                _config.Save();
            }
            var hovered = ImGui.IsItemHovered();
            if (hovered && !showLabels)
                ImGui.SetTooltip(Pages[i].Name);
            var hv = Anim.To($"nav.h.{i}", hovered ? 1f : 0f, 12f);
            var onPill = MathF.Abs(px - xs[i]) < widths[i] / 2;
            var color = onPill ? new Vector4(0.07f, 0.07f, 0.1f, 1f) : Ui.Lerp(Ui.Muted, new Vector4(1, 1, 1, 1), hv);
            var iconSize = Ui.IconSize(Pages[i].Icon);
            var contentW = showLabels ? iconSize.X + Ui.S(8) + ImGui.CalcTextSize(Pages[i].Name, false, -1f).X : iconSize.X;
            var cx = pos.X + xs[i] + (widths[i] - contentW) / 2;
            var lift = hv * Ui.S(1);
            Ui.DrawIcon(dl, new Vector2(cx, pos.Y + (h - iconSize.Y) / 2 - lift), Pages[i].Icon, Ui.Col(color));
            if (showLabels)
                dl.AddText(new Vector2(cx + iconSize.X + Ui.S(8), pos.Y + (h - ImGui.GetTextLineHeight()) / 2 - lift), Ui.Col(color), Pages[i].Name);
            if (i == 1 && queueCount > 0)
                Ui.Badge(dl, pos + new Vector2(xs[i] + widths[i] - Ui.S(14), Ui.S(9)), queueCount > 999 ? "999+" : queueCount.ToString(), onPill ? new Vector4(1, 1, 1, 0.95f) : Ui.Accent);
        }
        ImGui.SetCursorScreenPos(pos);
        ImGui.Dummy(new Vector2(width, h));
    }

    private void DrawFooter()
    {
        var (text, color, busy) = RunState();
        ImGui.Dummy(new Vector2(0, Ui.S(1)));
        var y = ImGui.GetCursorPosY();
        Ui.Dot(color, busy);
        ImGui.SameLine();
        var status = _executor.LastError ?? _executor.Status;
        if (status.Length == 0)
            status = text;
        var right = Ui.S(160);
        var maxW = ImGui.GetContentRegionAvail().X - right;
        while (status.Length > 4 && ImGui.CalcTextSize(status, false, -1f).X > maxW)
            status = status[..^1];
        ImGui.TextColored(_executor.LastError != null ? Ui.Bad : Ui.Muted, status);

        ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - right + Ui.S(8));
        ImGui.SetCursorPosY(y);
        Ui.Chip(_ipc.Active ? "ICE verbunden" : "ICE –", _ipc.Active ? Ui.Good : Ui.Muted);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(_ipc.StatusText);
        ImGui.SameLine();
        ImGui.SetCursorPosY(y - Ui.S(2));
        if (Ui.IconButton("footerProgress", FontAwesomeIcon.ChartLine, "Fortschrittsfenster", null, ImGui.GetFrameHeight() - Ui.S(2)))
            _openProgress();
    }

    private static void EmptyState(FontAwesomeIcon icon, string title, string text)
    {
        var avail = ImGui.GetContentRegionAvail();
        var start = ImGui.GetCursorPos();
        ImGui.SetCursorPos(start + new Vector2(0, Math.Max(Ui.S(30), avail.Y * 0.18f)));
        var bob = MathF.Sin(Anim.Time * 1.5f) * Ui.S(3) * (Anim.Enabled ? 1 : 0);
        var isz = Ui.IconSize(icon);
        var dl = ImGui.GetWindowDrawList();
        var c = ImGui.GetCursorScreenPos() + new Vector2(avail.X / 2, Ui.S(26) + bob);
        dl.AddCircleFilled(c, Ui.S(30), Ui.Col(Ui.Accent, 0.12f), 48);
        dl.AddCircle(c, Ui.S(30), Ui.Col(Ui.Accent, 0.3f), 48, Ui.S(1.5f));
        Ui.DrawIcon(dl, c - isz / 2, icon, Ui.Col(Ui.Accent));
        ImGui.Dummy(new Vector2(avail.X, Ui.S(66)));
        var ts = ImGui.CalcTextSize(title, false, -1f);
        ImGui.SetCursorPosX(start.X + (avail.X - ts.X) / 2);
        ImGui.TextUnformatted(title);
        var wrap = Math.Min(avail.X - Ui.S(40), Ui.S(420));
        var lines = ImGui.CalcTextSize(text, false, wrap);
        ImGui.SetCursorPosX(start.X + (avail.X - Math.Min(lines.X, wrap)) / 2);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + wrap);
        ImGui.TextColored(Ui.Muted, text);
        ImGui.PopTextWrapPos();
    }

    private static void DrawItemIcon(ImDrawListPtr dl, uint itemId, Vector2 pos, float size)
    {
        var icon = GameData.ItemIcon(itemId);
        if (icon == 0)
            return;
        var wrap = Svc.Textures.GetFromGameIcon(new GameIconLookup(icon, false, true, null)).GetWrapOrEmpty();
        dl.AddImageRounded(wrap.Handle, pos, pos + new Vector2(size, size), Vector2.Zero, Vector2.One, Ui.Col(new Vector4(1, 1, 1, 1)), size * 0.2f);
    }

    /// <summary>Item icon followed by vertically centred text.</summary>
    private static void IconLine(uint itemId, float size, string text, Vector4? color = null)
    {
        var y = ImGui.GetCursorPosY();
        Ui.ItemIcon(itemId, size);
        ImGui.SameLine();
        ImGui.SetCursorPosY(y + (size - ImGui.GetTextLineHeight()) / 2);
        if (color is { } c)
            ImGui.TextColored(c, text);
        else
            ImGui.TextUnformatted(text);
    }

    // ------------------------------------------------------------------ stats

    private CrafterStats? EffectiveStats(RecipeInfo recipe, out int ssh, out string note) => EffectiveStats(recipe, out ssh, out _, out note);

    /// <param name="itemsSharing">How many scored items share the Stellar Steady Hand charges (see CosmicData.ItemsSharingCharges).</param>
    private CrafterStats? EffectiveStats(RecipeInfo recipe, out int ssh, out int itemsSharing, out string note)
    {
        note = "";
        ssh = 0;
        itemsSharing = 1;
        CrafterStats? stats;
        if (_manualStats)
        {
            stats = new CrafterStats(recipe.JobId, _manualLevel, _manualCraftsmanship, _manualControl, _manualCp, _manualSpecialist, _manualSplendorous, true);
            ssh = recipe.IsCosmic ? _manualSsh : 0;
            return stats;
        }
        stats = PlayerStats.Current(_config);
        if (stats == null)
            return null;
        if (stats.JobId != recipe.JobId)
            note = $"Du bist {GameData.JobAbbreviation(stats.JobId)} – die Werte gelten für deinen aktuellen Job, nicht für {recipe.JobAbbreviation}. Wechsle den Job oder trage die Werte manuell ein.";
        if (_withConsumables)
        {
            int dCraft = 0, dControl = 0, dCp = 0;
            foreach (var slot in new[] { ConsumableSlot.Food, ConsumableSlot.Potion })
            {
                var setting = _consumables.Setting(slot, recipe.RowId);
                if (!setting.IsSet || _consumables.IsActive(slot, setting))
                    continue;
                var (c, k, p) = GameData.ConsumableBonus(setting.ItemId, setting.Hq, stats.Craftsmanship, stats.Control, stats.Cp);
                dCraft += c;
                dControl += k;
                dCp += p;
            }
            if (dCraft + dControl + dCp > 0)
            {
                stats = stats with { Craftsmanship = stats.Craftsmanship + dCraft, Control = stats.Control + dControl, Cp = stats.Cp + dCp };
                note += (note.Length > 0 ? "\n" : "") + $"Mit Food/Pot gerechnet: +{dCraft} Kunstfertigkeit, +{dControl} Kontrolle, +{dCp} CP.";
            }
        }
        if (recipe.IsCosmic)
        {
            var active = CosmicData.GetMission(CosmicData.CurrentMissionId);
            var mission = active?.Crafts.Any(c => c.RecipeId == recipe.RowId) == true ? active : CosmicData.MissionForRecipe(recipe.RowId);
            ssh = mission == null ? 0 : mission == active ? CosmicData.StellarSteadyHandCharges() : mission.StellarSteadyHandCharges;
            itemsSharing = CosmicData.ItemsSharingCharges(recipe.RowId, mission);
        }
        return stats;
    }

    // ------------------------------------------------------------------ solver page

    private void DrawSolverPage()
    {
        var avail = ImGui.GetContentRegionAvail();
        var wide = avail.X >= Ui.S(720);
        var leftW = wide ? Math.Clamp(avail.X * 0.37f, Ui.S(290), Ui.S(420)) : avail.X;
        if (ImGui.BeginChild("##solverLeft", new Vector2(leftW, wide ? -1 : Math.Max(Ui.S(220), avail.Y * 0.42f)), false, ImGuiWindowFlags.None))
            DrawRecipePicker();
        ImGui.EndChild();
        if (wide)
            ImGui.SameLine(0, Ui.S(14));
        if (ImGui.BeginChild("##solverRight", new Vector2(-1, -1), false, ImGuiWindowFlags.None))
            DrawRecipeDetails();
        ImGui.EndChild();
    }

    private void DrawRecipePicker()
    {
        var w = ImGui.GetContentRegionAvail().X;
        var buttonSize = ImGui.GetFrameHeight() + Ui.S(4);
        Ui.Search("recipeSearch", "Rezept suchen", ref _recipeFilter, w - buttonSize - Ui.S(8));
        ImGui.SameLine(0, Ui.S(8));
        if (Ui.IconButton("fromBook", FontAwesomeIcon.BookOpen, "Im Rezeptbuch (auch Cosmic) gewähltes Rezept übernehmen", null, buttonSize))
        {
            var id = GameUi.SelectedRecipeId;
            if (id != 0 && GameData.GetRecipe(id) is { } r)
                Select(r);
        }

        Ui.Switch("Food/Pot einrechnen##withCons", ref _withConsumables, "Konfiguriertes Food und Pot werden in die Werte eingerechnet, solange der Buff nicht aktiv ist.");
        Ui.Switch("Werte manuell eintragen##manual", ref _manualStats);
        if (_manualStats)
        {
            var fieldW = (ImGui.GetContentRegionAvail().X - Ui.S(8)) / 2;
            void Field(string label, ref int v, int step, int min, int max)
            {
                ImGui.BeginGroup();
                ImGui.TextColored(Ui.Muted, label.Split("##")[0]);
                ImGui.SetNextItemWidth(fieldW);
                ImGui.InputInt($"##{label}", ref v, step, step * 10, "%d", ImGuiInputTextFlags.None);
                v = Math.Clamp(v, min, max);
                ImGui.EndGroup();
            }
            Field("Stufe", ref _manualLevel, 1, 1, 100);
            ImGui.SameLine(0, Ui.S(8));
            Field("CP", ref _manualCp, 1, 0, 2000);
            Field("Kunstfertigkeit", ref _manualCraftsmanship, 10, 0, 10000);
            ImGui.SameLine(0, Ui.S(8));
            Field("Kontrolle", ref _manualControl, 10, 0, 10000);
            Field($"{GameData.ActionName(CraftAction.StellarSteadyHand)}##ssh", ref _manualSsh, 1, 0, 10);
            Ui.Switch("Spezialist##mspec", ref _manualSpecialist);
            Ui.Switch("Prunk-/Kosmo-Werkzeug##mtool", ref _manualSplendorous);
        }

        if (_recipeFilter != _lastFilter)
        {
            _lastFilter = _recipeFilter;
            _recipeResults = _recipeFilter.Trim().Length < 2
                ? new List<RecipeInfo>()
                : GameData.AllRecipes().Where(r => r.ItemName.Contains(_recipeFilter.Trim(), StringComparison.OrdinalIgnoreCase)).Take(80).ToList();
        }
        var searching = _recipeFilter.Trim().Length >= 2;
        var list = searching ? _recipeResults : _recent;
        if (searching)
            Ui.Section(_recipeResults.Count == 0 ? "Nichts gefunden" : $"{_recipeResults.Count}{(_recipeResults.Count == 80 ? "+" : "")} Treffer");
        else if (_recent.Count > 0)
            Ui.Section("Zuletzt gewählt");
        else
        {
            Ui.Section("Rezepte");
            ImGui.PushTextWrapPos();
            ImGui.TextColored(Ui.Muted, "Tippe mindestens zwei Buchstaben eines Gegenstands, z. B. „Tincture“ oder „Fruitcake“, oder übernimm das Rezept aus dem Rezeptbuch.");
            ImGui.PopTextWrapPos();
        }
        foreach (var r in list)
            DrawRecipeRow(r);
    }

    private void DrawRecipeRow(RecipeInfo r)
    {
        var h = Ui.S(44);
        if (Ui.Row($"r{r.RowId}", h, _selected?.RowId == r.RowId, out var min, out var max))
            Select(r);
        var dl = ImGui.GetWindowDrawList();
        var iconSize = Ui.S(32);
        DrawItemIcon(dl, r.ItemId, min + new Vector2(Ui.S(8), (h - iconSize) / 2), iconSize);
        dl.PushClipRect(min, max, true);
        var tx = min.X + Ui.S(50);
        var line = ImGui.GetTextLineHeight();
        dl.AddText(new Vector2(tx, min.Y + h / 2 - line - Ui.S(1)), ImGui.GetColorU32(ImGuiCol.Text), r.ItemName);
        var sub = new Vector2(tx, min.Y + h / 2 + Ui.S(1));
        void Tag(string text, Vector4 color)
        {
            dl.AddText(sub, Ui.Col(color), text);
            sub.X += ImGui.CalcTextSize(text, false, -1f).X + Ui.S(8);
        }
        Tag($"{r.JobAbbreviation} · Stufe {r.ClassJobLevel}", Ui.Muted);
        if (r.IsCosmic)
            Tag("Cosmic", Ui.ProgressBlue);
        if (r.IsExpert)
            Tag("Experte", Ui.Bad);
        if (r.IsCollectable)
            Tag("Sammelobjekt", Ui.QualityGold);
        if (r.AmountResult > 1)
            Tag($"×{r.AmountResult}", Ui.Muted);
        dl.PopClipRect();
    }

    private void Select(RecipeInfo r)
    {
        _selected = r;
        _result = null;
        _solveError = null;
        _recent.RemoveAll(x => x.RowId == r.RowId);
        _recent.Insert(0, r);
        if (_recent.Count > 8)
            _recent.RemoveAt(_recent.Count - 1);
        Ui.ResetPage("recipe");
    }

    private void DrawRecipeDetails()
    {
        if (_selected == null)
        {
            EmptyState(FontAwesomeIcon.Hammer, "Wähle links ein Rezept", "MeisterCraft berechnet die Rotation mit der höchsten Qualität, erzeugt Makros und craftet auf Wunsch beliebig viele Stück automatisch.");
            return;
        }
        var recipe = _selected;
        Ui.BeginPage("recipe");

        // header: icon, name, tags
        var y = ImGui.GetCursorPosY();
        Ui.ItemIcon(recipe.ItemId, Ui.S(52));
        ImGui.SameLine(0, Ui.S(12));
        ImGui.SetCursorPosY(y + Ui.S(3));
        ImGui.BeginGroup();
        ImGui.TextUnformatted(recipe.ItemName);
        Ui.Chip(recipe.JobAbbreviation, Ui.Accent);
        ImGui.SameLine();
        Ui.Chip($"Stufe {recipe.ClassJobLevel}", Ui.Muted);
        if (recipe.IsCosmic)
        {
            ImGui.SameLine();
            Ui.Chip("Cosmic", Ui.ProgressBlue);
        }
        if (recipe.IsExpert)
        {
            ImGui.SameLine();
            Ui.Chip("Experte", Ui.Bad);
        }
        if (recipe.IsCollectable)
        {
            ImGui.SameLine();
            Ui.Chip("Sammelobjekt", Ui.QualityGold);
        }
        if (recipe.AmountResult > 1)
        {
            ImGui.SameLine();
            Ui.Chip($"{recipe.AmountResult} pro Craft", Ui.Muted);
        }
        ImGui.EndGroup();
        ImGui.Spacing();

        var stats = EffectiveStats(recipe, out var ssh, out var itemsSharing, out var note);
        if (note.Length > 0)
        {
            Ui.Icon(FontAwesomeIcon.ExclamationTriangle, Ui.Warn);
            ImGui.SameLine();
            ImGui.PushTextWrapPos();
            ImGui.TextColored(Ui.Warn, note);
            ImGui.PopTextWrapPos();
        }
        if (stats == null)
        {
            ImGui.TextColored(Ui.Muted, "Nicht eingeloggt – trage die Werte links manuell ein.");
            Ui.EndPage();
            return;
        }
        if (_manualStats)
            itemsSharing = 1; // manual charges: all of them for this craft
        var settings = _solver.BuildSettings(recipe, stats, ssh);
        var values = GameData.GetRecipeValues(recipe.RowId, stats.Level, stats.Craftsmanship, stats.Control);

        // recipe values as tiles
        var tiles = new List<(FontAwesomeIcon Icon, string Value, string Caption, Vector4 Color)>
        {
            (FontAwesomeIcon.Tasks, settings.MaxProgress.ToString(), "Fortschritt", Ui.ProgressBlue),
            (FontAwesomeIcon.Star, settings.MaxQuality == 0 ? "–" : values.MaxQuality.ToString(), settings.MaxQuality == 0 ? "nur Fertigstellung" : "Qualität", Ui.QualityGold),
            (FontAwesomeIcon.ShieldAlt, settings.MaxDurability.ToString(), "Haltbarkeit", Ui.Good),
            (FontAwesomeIcon.Bolt, settings.MaxCp.ToString(), "CP", Ui.Accent),
        };
        if (ssh > 0)
            tiles.Add((FontAwesomeIcon.Magic, $"×{ssh}", "Ruhige Hand", new Vector4(0.7f, 0.55f, 1f, 1f)));
        DrawTiles("recipeTiles", tiles);

        // solve
        var solving = _solveTask is { IsCompleted: false };
        ImGui.Spacing();
        ImGui.BeginDisabled(solving);
        if (Ui.Button(solving ? "Berechne##solve" : "Rotation berechnen##solve", null, Ui.S(210), FontAwesomeIcon.Calculator))
        {
            _solveError = null;
            _result = null;
            _resultRecipe = recipe;
            _solveStarted = DateTime.Now;
            _solveTask = recipe.IsCosmic ? _solver.SolveCosmicAsync(recipe, stats, ssh, itemsSharing) : _solver.SolveAsync(settings, null, $"Rotation für {recipe.ItemName}");
        }
        ImGui.EndDisabled();
        if (solving)
        {
            ImGui.SameLine();
            Ui.Spinner(ImGui.GetFrameHeight() / 2, Ui.Accent);
            ImGui.SameLine();
            ImGui.TextColored(Ui.Muted, $"{(DateTime.Now - _solveStarted).TotalSeconds:F1} s");
        }
        if (recipe.IsCosmic && ssh > 0)
        {
            ImGui.PushTextWrapPos();
            ImGui.TextColored(Ui.Muted, itemsSharing == 0
                ? "Vorprodukt: zählt nicht für die Punkte, daher ohne Ladungen der Stellaren Ruhigen Hand (sie bleiben für die Hauptstücke)."
                : itemsSharing > 1 ? $"Die {ssh} Ladungen gelten für die ganze Mission ({itemsSharing} Stück): Es werden nur so viele genutzt, wie für 100 % nötig sind." : "");
            ImGui.PopTextWrapPos();
        }

        if (_solveTask is { IsCompleted: true } task)
        {
            _solveTask = null;
            if (task.IsFaulted)
                _solveError = task.Exception?.InnerException?.Message ?? "Fehler";
            else if (!task.IsCanceled)
            {
                _result = task.Result;
                _macros = MacroGenerator.Generate(_result.Actions, _resultRecipe?.JobId ?? 8, _config);
                Anim.Trigger("result.flash");
            }
        }
        if (_solveError != null)
            ImGui.TextColored(Ui.Bad, _solveError);
        ImGui.Spacing();
        if (_result != null && _resultRecipe?.RowId == recipe.RowId)
            DrawResult(_result, recipe);
        DrawOrder(recipe);
        Ui.EndPage();
    }

    private static void DrawTiles(string id, IReadOnlyList<(FontAwesomeIcon Icon, string Value, string Caption, Vector4 Color)> tiles)
    {
        var spacing = Ui.S(8);
        var avail = ImGui.GetContentRegionAvail().X;
        var perRow = Math.Max(1, Math.Min(tiles.Count, (int)((avail + spacing) / (Ui.S(110) + spacing))));
        var w = (avail - (perRow - 1) * spacing) / perRow;
        for (var i = 0; i < tiles.Count; i++)
        {
            if (i % perRow != 0)
                ImGui.SameLine(0, spacing);
            var t = tiles[i];
            Ui.Tile($"{id}{i}", t.Icon, t.Value, t.Caption, t.Color, w);
        }
    }

    private void DrawResult(CraftPlan plan, RecipeInfo recipe)
    {
        var r = plan.Result;
        var max = plan.Settings.MaxQuality;
        var flash = Anim.Flash("result.flash", 1.2f);
        Ui.BeginCard("result", FontAwesomeIcon.Magic, "Rotation");
        var w = ImGui.GetContentRegionAvail().X - Ui.S(12);
        if (max > 0)
        {
            var q = Math.Min((int)r.Quality, max);
            Ui.Bar("result.q", (float)q / max, new Vector2(w, Ui.S(24)), r.ReachesTargetQuality ? Ui.QualityGold : Ui.Warn,
                $"Qualität {q} / {max} · {Math.Floor(100.0 * q / max):F0} %", false, flash);
            if (GameData.CosmicScoreText(recipe.RowId, q, max) is { } score)
                Ui.Chip($"Cosmic: {score}", r.ReachesTargetQuality ? Ui.Good : Ui.Warn);
        }
        else
        {
            Ui.Bar("result.q", 1f, new Vector2(w, Ui.S(24)), Ui.ProgressBlue, $"Fertigstellung · Fortschritt {r.FinalState.Progress}/{plan.Settings.MaxProgress}", false, flash);
        }
        ImGui.Spacing();
        var ssh = r.Actions.Count(a => a == CraftAction.StellarSteadyHand);
        var tiles = new List<(FontAwesomeIcon, string, string, Vector4)>
        {
            (FontAwesomeIcon.ShoePrints, r.Steps.ToString(), "Schritte", Ui.Accent),
            (FontAwesomeIcon.Clock, $"~{r.Duration} s", "Dauer", Ui.ProgressBlue),
            (FontAwesomeIcon.Bolt, r.FinalState.Cp.ToString(), "CP übrig", Ui.Good),
            (FontAwesomeIcon.ShieldAlt, r.FinalState.Durability.ToString(), "Haltbarkeit übrig", Ui.Muted),
        };
        if (ssh > 0)
            tiles.Add((FontAwesomeIcon.Magic, $"{ssh}×", "Ruhige Hand", new Vector4(0.7f, 0.55f, 1f, 1f)));
        DrawTilesInCard("resultTiles", tiles, w);
        ImGui.TextColored(Ui.Muted, r.Elapsed.TotalSeconds > 0 ? $"berechnet in {r.Elapsed.TotalSeconds:F1} s" : "aus dem Speicher");

        // the rotation as action icons
        Ui.Section("Aktionen");
        var size = Ui.S(36);
        var spacing = Ui.S(6);
        var perRow = Math.Max(1, (int)((w + spacing) / (size + spacing)));
        var dl = ImGui.GetWindowDrawList();
        for (var i = 0; i < r.Actions.Count; i++)
        {
            if (i % perRow != 0)
                ImGui.SameLine(0, spacing);
            var a = r.Actions[i];
            var pos = ImGui.GetCursorScreenPos();
            Ui.GameIcon(GameData.ActionIcon(a, recipe.JobId), size, new Vector4(1, 1, 1, 0.12f));
            if (ImGui.IsItemHovered())
            {
                dl.AddRect(pos - new Vector2(Ui.S(1), Ui.S(1)), pos + new Vector2(size + Ui.S(1), size + Ui.S(1)), Ui.Col(Ui.Accent), size * 0.2f, ImDrawFlags.None, Ui.S(2));
                ImGui.SetTooltip($"{i + 1}. {GameData.ActionName(a, recipe.JobId)}");
            }
            var num = (i + 1).ToString();
            var ns = ImGui.CalcTextSize(num, false, -1f) * 0.8f;
            var np = pos + new Vector2(size - ns.X - Ui.S(2), size - ns.Y - Ui.S(1));
            dl.AddRectFilled(np - new Vector2(Ui.S(2), 0), np + ns + new Vector2(Ui.S(2), 0), Ui.Col(new Vector4(0, 0, 0, 0.65f)), Ui.S(3));
            dl.AddText(ImGui.GetFont(), ImGui.GetFontSize() * 0.8f, np, Ui.Col(new Vector4(1, 1, 1, 0.9f)), num, 0);
        }

        // macros
        Ui.Section($"Makros ({_macros.Count})");
        for (var i = 0; i < _macros.Count; i++)
        {
            if (i > 0)
                ImGui.SameLine();
            if (Ui.Button($"Makro {i + 1} kopieren##macro{i}", null, 0, FontAwesomeIcon.Copy))
            {
                ImGui.SetClipboardText(_macros[i]);
                Anim.Trigger($"copied{i}");
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"{_macros[i].Split('\n').Length} Zeilen");
        }
        for (var i = 0; i < _macros.Count; i++)
        {
            var f = Anim.Flash($"copied{i}", 1.6f);
            if (f > 0)
            {
                ImGui.SameLine();
                ImGui.TextColored(Ui.Good with { W = Math.Min(1, f * 2) }, $"Makro {i + 1} kopiert!");
            }
        }
        if (_macros.Count > 0)
        {
            Ui.Switch("Makrotext anzeigen##showMacro", ref _showMacroText);
            if (_showMacroText)
                foreach (var m in _macros)
                {
                    ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.8f, 0.82f, 0.9f, 1f));
                    ImGui.TextUnformatted(m);
                    ImGui.PopStyleColor();
                    ImGui.Separator();
                }
        }
        Ui.EndCard();
    }

    private static void DrawTilesInCard(string id, IReadOnlyList<(FontAwesomeIcon Icon, string Value, string Caption, Vector4 Color)> tiles, float avail)
    {
        var spacing = Ui.S(8);
        var perRow = Math.Max(1, Math.Min(tiles.Count, (int)((avail + spacing) / (Ui.S(100) + spacing))));
        var w = (avail - (perRow - 1) * spacing) / perRow;
        for (var i = 0; i < tiles.Count; i++)
        {
            if (i % perRow != 0)
                ImGui.SameLine(0, spacing);
            var t = tiles[i];
            Ui.Tile($"{id}{i}", t.Icon, t.Value, t.Caption, t.Color, w);
        }
    }

    private void DrawOrder(RecipeInfo recipe)
    {
        Ui.BeginCard("order", FontAwesomeIcon.Boxes, "Auftrag", "Job, Food/Pots, Reparatur, Vorprodukte und Rotation werden automatisch erledigt – auch für große Mengen.");
        var mode = _config.OrderInItems ? 0 : 1;
        if (Ui.Segmented("orderMode", ["Stück", "Crafts"], ref mode, Ui.S(150)))
        {
            _config.OrderInItems = mode == 0;
            _config.Save();
        }
        ImGui.SameLine();
        ImGui.SetNextItemWidth(Ui.S(120));
        ImGui.InputInt("##orderAmount", ref _orderAmount, 1, 10, "%d", ImGuiInputTextFlags.None);
        _orderAmount = Math.Clamp(_orderAmount, 1, 99999);
        ImGui.SameLine();
        if (Ui.Button("Max##orderMax", Ui.Muted, 0, FontAwesomeIcon.ArrowUp))
        {
            var max = MaterialPlanner.MaxCrafts(recipe, _config.CraftIntermediates);
            _orderAmount = Math.Max(1, _config.OrderInItems ? max * recipe.AmountResult : max);
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("So viel, wie das Material im Inventar hergibt (fehlende Vorprodukte werden mitgerechnet).");

        var crafts = _config.OrderInItems ? (_orderAmount + recipe.AmountResult - 1) / recipe.AmountResult : _orderAmount;
        var items = crafts * recipe.AmountResult;
        ImGui.TextColored(Ui.Muted, (recipe.AmountResult > 1 ? $"= {crafts} Crafts, ergibt {items} Stück ({recipe.AmountResult} pro Craft)" : $"= {crafts} Crafts") +
                                    $" · im Inventar: {GameUi.ItemCountAny(recipe.ItemId)}");

        // material list (inventory is read again every second)
        var key = (recipe.RowId, crafts, _config.CraftIntermediates);
        if (_orderPlan == null || key != _orderPlanKey || (DateTime.Now - _orderPlanAt).TotalSeconds > 1)
        {
            _orderPlan = MaterialPlanner.Plan(recipe, crafts, _config.CraftIntermediates);
            _orderPlanKey = key;
            _orderPlanAt = DateTime.Now;
            _orderTime = _executor.OrderEstimate(recipe, crafts, _orderPlan, _resultRecipe == recipe ? _result : null);
        }
        var plan = _orderPlan;
        Ui.Icon(FontAwesomeIcon.HourglassHalf, _orderTime != null ? Ui.Accent : Ui.Muted);
        ImGui.SameLine(0, Ui.S(6));
        var intermediateCrafts = plan.Intermediates.Sum(i => i.Crafts);
        ImGui.TextColored(_orderTime != null ? Theme.Ink : Ui.Muted, _orderTime is { } orderTime
            ? $"Dauer ca. {Ui.Duration(orderTime)} für {crafts + intermediateCrafts} Crafts" + (intermediateCrafts > 0 ? " (mit Vorprodukten)" : "")
            : "Dauer: erscheint, sobald die Rotation berechnet ist");
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Geschätzt aus der Rotation (Aktionen und ihre Dauer im Spiel). Während des Craftens zählt das\n" +
                             "Fortschrittsfenster diese Zeit rückwärts und gleicht sie mit jedem Craft an die echte Dauer an.");
        var missing = plan.Raw.Count(r => r.Missing > 0);
        if (missing == 0)
            Ui.Chip("Material vollständig", Ui.Good);
        else
            Ui.Chip($"{missing} Material{(missing == 1 ? "" : "ien")} fehlen", Ui.Bad, true);
        if (plan.Intermediates.Count > 0)
        {
            ImGui.SameLine();
            Ui.Chip($"{plan.Intermediates.Sum(i => i.Crafts)} Vorprodukt-Crafts", Ui.Accent);
        }
        Ui.Switch("Materialliste anzeigen##showMat", ref _showMaterials);
        if (_showMaterials)
            DrawMaterialTable(plan);

        ImGui.Spacing();
        if (Ui.Button($"{crafts}× craften##orderGo", null, 0, FontAwesomeIcon.Play))
        {
            _executor.Enqueue(recipe.RowId, crafts, JobOrigin.Manual);
            if (_config.ShowProgressWindow)
                _openProgress();
        }
        ImGui.SameLine();
        if (Ui.Button("Nur einreihen##orderQueue", Ui.Muted, 0, FontAwesomeIcon.ListUl))
            _executor.Enqueue(recipe.RowId, crafts, JobOrigin.Manual, start: false);
        if (missing > 0)
            ImGui.TextColored(Ui.Warn, "Es fehlen Materialien: Gecraftet wird, solange sie reichen.");
        Ui.EndCard();
    }

    private static void DrawMaterialTable(MaterialPlan plan)
    {
        if (!ImGui.BeginTable("##materials", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.BordersInnerH, Vector2.Zero, 0))
            return;
        ImGui.TableSetupColumn("Material", ImGuiTableColumnFlags.WidthStretch, 3, 0);
        ImGui.TableSetupColumn("Benötigt", ImGuiTableColumnFlags.WidthFixed, Ui.S(70), 0);
        ImGui.TableSetupColumn("Vorhanden", ImGuiTableColumnFlags.WidthFixed, Ui.S(80), 0);
        ImGui.TableSetupColumn("Status", ImGuiTableColumnFlags.WidthFixed, Ui.S(160), 0);
        ImGui.TableHeadersRow();
        foreach (var line in plan.Intermediates.Concat(plan.Raw))
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            IconLine(line.ItemId, ImGui.GetTextLineHeight() + Ui.S(4), line.Name);
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(line.Needed.ToString());
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(line.Have.ToString());
            ImGui.TableNextColumn();
            if (line.IsCrafted)
                ImGui.TextColored(Ui.Accent, $"wird gecraftet ({line.Crafts}×)");
            else if (line.Missing > 0)
                ImGui.TextColored(Ui.Bad, $"fehlt {line.Missing}");
            else
                ImGui.TextColored(Ui.Good, "ok");
        }
        ImGui.EndTable();
    }

    // ------------------------------------------------------------------ queue page

    private void DrawQueuePage()
    {
        var queue = _executor.Queue;
        if (_executor.Running)
        {
            if (Ui.Button("Anhalten##qstop", Ui.Bad, 0, FontAwesomeIcon.Stop))
                _executor.Stop();
            ImGui.SameLine();
            ImGui.BeginDisabled(_executor.PauseRequested);
            if (Ui.Button("Nach diesem Craft pausieren##qpause", Ui.Warn, 0, FontAwesomeIcon.Pause))
                _executor.PauseAfterCurrentCraft();
            ImGui.EndDisabled();
        }
        else
        {
            ImGui.BeginDisabled(queue.Count == 0);
            if (Ui.Button("Starten##qstart", Ui.Good, 0, FontAwesomeIcon.Play))
                _executor.Start();
            ImGui.EndDisabled();
        }
        ImGui.SameLine();
        ImGui.BeginDisabled(queue.Count == 0);
        if (Ui.Button("Leeren##qclear", Ui.Muted, 0, FontAwesomeIcon.Trash))
            _executor.Stop(true);
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (Ui.Button("Fortschrittsfenster##qprog", Ui.Muted, 0, FontAwesomeIcon.ChartLine))
            _openProgress();

        var plan = _executor.CurrentPlan;
        var current = _executor.CurrentJob;
        if (plan != null && current != null && _executor.Phase is not ExecutorPhase.Idle)
        {
            ImGui.Spacing();
            Ui.BeginCard("currentCraft", FontAwesomeIcon.Hammer, $"Aktueller Craft: {current.Recipe.ItemName}");
            var cond = _executor.CurrentCondition;
            Ui.Chip(ProgressWindow.ConditionText(cond), ProgressWindow.ConditionColor(cond), cond != Condition.Normal);
            ImGui.SameLine();
            ImGui.TextColored(Ui.Muted, "Nächste Schritte:");
            var size = Ui.S(30);
            var next = plan.Actions.Skip(_executor.CurrentPlanIndex).Take(12).ToList();
            for (var i = 0; i < next.Count; i++)
            {
                if (i > 0)
                    ImGui.SameLine(0, Ui.S(5));
                var pos = ImGui.GetCursorScreenPos();
                Ui.GameIcon(GameData.ActionIcon(next[i], current.Recipe.JobId), size, i == 0 ? Ui.Accent : new Vector4(1, 1, 1, 0.1f));
                if (i == 0 && Anim.Enabled)
                    ImGui.GetWindowDrawList().AddRect(pos - new Vector2(Ui.S(2), Ui.S(2)), pos + new Vector2(size + Ui.S(2), size + Ui.S(2)),
                        Ui.Col(Ui.Accent, 0.3f + 0.4f * Anim.Pulse(1.2f)), size * 0.22f, ImDrawFlags.None, Ui.S(2));
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(GameData.ActionName(next[i], current.Recipe.JobId));
            }
            Ui.EndCard();
        }

        Ui.Section(queue.Count == 0 ? "Aufträge" : $"Aufträge · {queue.Sum(j => j.Remaining)} Crafts offen");
        if (queue.Count == 0)
        {
            EmptyState(FontAwesomeIcon.ListOl, "Die Warteschlange ist leer", "Rezepte im Solver oder Missionen unter „Cosmic“ hinzufügen. ICE kann Aufträge auch selbst einreihen.");
            return;
        }
        var dl = ImGui.GetWindowDrawList();
        foreach (var job in queue)
        {
            var h = Ui.S(48);
            var min = ImGui.GetCursorScreenPos();
            var width = ImGui.GetContentRegionAvail().X;
            var max = min + new Vector2(width, h);
            var isCurrent = job == current;
            var key = job.GetHashCode();
            var hv = Anim.To($"qrow.{key}", ImGui.IsMouseHoveringRect(min, max) ? 1f : 0f, 12f);
            var cur = Anim.To($"qcur.{key}", isCurrent ? 1f : 0f, 8f);
            dl.AddRectFilled(min, max, Ui.Col(Theme.SurfaceRaised, 0.55f + 0.3f * hv), Ui.S(10));
            if (cur > 0.01f)
            {
                dl.AddRect(min, max, Ui.Col(Ui.Accent, 0.6f * cur), Ui.S(10), ImDrawFlags.None, Ui.S(1.5f));
                dl.AddRectFilled(min + new Vector2(0, Ui.S(8)), new Vector2(min.X + Ui.S(3), max.Y - Ui.S(8)), Ui.Col(Ui.Accent, cur), Ui.S(2));
            }
            var indent = job.Depth * Ui.S(18);
            var iconSize = Ui.S(32);
            if (job.Depth > 0)
                Ui.DrawIcon(dl, min + new Vector2(Ui.S(10) + indent - Ui.S(16), (h - ImGui.GetTextLineHeight()) / 2), FontAwesomeIcon.LevelUpAlt, Ui.Col(Ui.Muted));
            DrawItemIcon(dl, job.Recipe.ItemId, min + new Vector2(Ui.S(10) + indent, (h - iconSize) / 2), iconSize);
            var tx = min.X + Ui.S(52) + indent;
            var line = ImGui.GetTextLineHeight();
            var barW = Math.Min(Ui.S(170), width * 0.3f);
            var barX = max.X - barW - Ui.S(48);
            dl.PushClipRect(min, new Vector2(barX - Ui.S(8), max.Y), true);
            dl.AddText(new Vector2(tx, min.Y + h / 2 - line - Ui.S(1)), isCurrent ? Ui.Col(Ui.Brighten(Ui.Accent, 0.1f)) : ImGui.GetColorU32(ImGuiCol.Text), job.Recipe.ItemName);
            dl.AddText(new Vector2(tx, min.Y + h / 2 + Ui.S(1)), Ui.Col(Ui.Muted),
                $"{job.Recipe.JobAbbreviation} · {job.OriginText}" + (job.Failed > 0 ? $" · {job.Failed}× fehlgeschlagen" : ""));
            dl.PopClipRect();

            // progress
            var jobDone = _executor.DisplayDone(job);
            var f = Anim.To($"qbar.{key}", job.Total > 0 ? (float)jobDone / job.Total : 0, 6f, 0f);
            var barH = Ui.S(16);
            var bMin = new Vector2(barX, min.Y + (h - barH) / 2);
            var bMax = bMin + new Vector2(barW, barH);
            dl.AddRectFilled(bMin, bMax, Ui.Col(new Vector4(0.1f, 0.1f, 0.14f, 1f)), barH / 2);
            var barColor = isCurrent ? Ui.Accent : Ui.Brighten(Ui.Accent, -0.25f);
            var fillRight = f > 0.001f ? bMin.X + Math.Max(barH, barW * f) : bMin.X;
            if (f > 0.001f)
                dl.AddRectFilled(bMin, new Vector2(fillRight, bMax.Y), Ui.Col(barColor), barH / 2);
            Ui.BarText(dl, bMin, new Vector2(barW, barH), fillRight, barColor, $"{jobDone} / {job.Total}");

            ImGui.SetCursorScreenPos(new Vector2(max.X - Ui.S(38), min.Y + (h - Ui.S(28)) / 2));
            if (Ui.IconButton($"rm{key}", FontAwesomeIcon.Times, "Aus der Warteschlange entfernen", Ui.Bad, Ui.S(28)))
                _executor.Remove(job);
            ImGui.SetCursorScreenPos(min);
            ImGui.Dummy(new Vector2(width, h));
            ImGui.Dummy(new Vector2(0, Ui.S(1)));
        }
    }

    // ------------------------------------------------------------------ cosmic page

    private void DrawCosmicPage(CrafterStats? stats)
    {
        var currentId = CosmicData.CurrentMissionId;
        if (currentId != 0 && CosmicData.GetMission(currentId) is { } current)
        {
            Ui.BeginCard("activeMission", FontAwesomeIcon.Rocket, $"Aktive Mission: {current.Name.Trim()}");
            Ui.Chip(GameData.JobAbbreviation(current.JobId), Ui.Accent);
            if (current.IsCritical)
            {
                ImGui.SameLine();
                Ui.Chip("Kritisch", Ui.Bad, true);
            }
            var charges = CosmicData.StellarSteadyHandCharges();
            if (current.StellarSteadyHandCharges > 0)
            {
                ImGui.SameLine();
                Ui.Chip($"Ruhige Hand {charges}/{current.StellarSteadyHandCharges}", new Vector4(0.7f, 0.55f, 1f, 1f));
            }
            DrawMissionCrafts(current);
            ImGui.Spacing();
            if (Ui.Button("Mission abarbeiten##activeGo", null, 0, FontAwesomeIcon.Play))
                EnqueueMission(current);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Craftet alle Rezepte der Mission in der richtigen Reihenfolge (Vorprodukte zuerst) mit 100 % Qualität.");
            ImGui.SameLine();
            DrawMissionMacroButton(current);
            DrawMissionMacros(current);
            Ui.EndCard();
        }
        else
        {
            Ui.BeginCard("noMission", FontAwesomeIcon.Rocket, "Keine Mission aktiv", "Nimm eine Cosmic-Mission an (oder lass ICE das tun). Hier erscheint dann alles, was sie braucht.");
            Ui.EndCard();
        }
        Ui.Dot(_ipc.Active ? Ui.Good : Ui.Muted, _ipc.Active);
        ImGui.SameLine();
        ImGui.TextColored(_ipc.Active ? Ui.Good : Ui.Muted, _ipc.Active ? "ICE nutzt MeisterCraft zum Craften." : $"ICE: {_ipc.StatusText}");

        Ui.Section("Missionen");
        var zones = CosmicData.Zones;
        Ui.Segmented("zones", zones.Select(z => z.Name).ToArray(), ref _zoneIndex, ImGui.GetContentRegionAvail().X);
        ImGui.Spacing();
        Ui.Switch("Nur aktueller Job##onlyJob", ref _onlyCurrentJob);
        ImGui.SameLine(0, Ui.S(20));
        Ui.Search("missionSearch", "Mission oder Gegenstand suchen", ref _missionFilter, Math.Max(Ui.S(180), ImGui.GetContentRegionAvail().X));
        ImGui.Spacing();

        var zone = zones[_zoneIndex];
        var missions = CosmicData.Missions().Where(m => m.Zone == zone);
        if (_onlyCurrentJob && stats is { IsCrafter: true })
            missions = missions.Where(m => m.JobId == stats.JobId);
        var filter = _missionFilter.Trim();
        if (filter.Length > 0)
            missions = missions.Where(m => m.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                                           m.Crafts.Any(c => GameData.GetRecipe(c.RecipeId)?.ItemName.Contains(filter, StringComparison.OrdinalIgnoreCase) == true));
        var shown = 0;
        foreach (var m in missions)
        {
            shown++;
            DrawMissionRow(m, currentId);
        }
        if (shown == 0)
            ImGui.TextColored(Ui.Muted, "Keine Missionen für diese Auswahl.");
    }

    private void DrawMissionRow(CosmicMission m, uint currentId)
    {
        var expanded = _expandedMissions.Contains(m.MissionId);
        var h = Ui.S(44);
        if (Ui.Row($"m{m.MissionId}", h, expanded, out var min, out var max))
        {
            if (!_expandedMissions.Add(m.MissionId))
                _expandedMissions.Remove(m.MissionId);
        }
        var dl = ImGui.GetWindowDrawList();
        var rot = Anim.To($"chev.{m.MissionId}", expanded ? 1f : 0f, 12f);
        var chevron = rot > 0.5f ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight;
        Ui.DrawIcon(dl, min + new Vector2(Ui.S(10), (h - ImGui.GetTextLineHeight()) / 2), chevron, Ui.Col(Ui.Lerp(Ui.Muted, Ui.Accent, rot)));
        var main = m.Crafts.FirstOrDefault(c => c.IsMain);
        var mainRecipe = main != null ? GameData.GetRecipe(main.RecipeId) : null;
        var iconSize = Ui.S(30);
        if (mainRecipe != null)
            DrawItemIcon(dl, mainRecipe.ItemId, min + new Vector2(Ui.S(30), (h - iconSize) / 2), iconSize);
        var tx = min.X + Ui.S(70);
        var line = ImGui.GetTextLineHeight();
        dl.PushClipRect(min, max, true);
        dl.AddText(new Vector2(tx, min.Y + h / 2 - line - Ui.S(1)), ImGui.GetColorU32(ImGuiCol.Text), m.Name.Trim());
        var sub = new Vector2(tx, min.Y + h / 2 + Ui.S(1));
        void Tag(string text, Vector4 color)
        {
            dl.AddText(sub, Ui.Col(color), text);
            sub.X += ImGui.CalcTextSize(text, false, -1f).X + Ui.S(10);
        }
        Tag(GameData.JobAbbreviation(m.JobId), Ui.Muted);
        if (mainRecipe != null)
            Tag($"{main!.Quantity}× {mainRecipe.ItemName}", Ui.Muted);
        if (m.IsCritical)
            Tag("Kritisch", Ui.Bad);
        if (m.StellarSteadyHandCharges > 0)
            Tag($"Ruhige Hand ×{m.StellarSteadyHandCharges}", new Vector4(0.7f, 0.55f, 1f, 1f));
        if (m.MissionId == currentId)
            Tag("aktiv", Ui.Good);
        if (CosmicData.IsMissionCompleted(m.MissionId))
            Tag("erledigt", Ui.Good);
        dl.PopClipRect();

        if (!expanded)
            return;
        ImGui.Indent(Ui.S(30));
        ImGui.PushID($"m{m.MissionId}");
        DrawMissionCrafts(m);
        if (Ui.Button("Jetzt craften##go", null, 0, FontAwesomeIcon.Play))
            EnqueueMission(m);
        ImGui.SameLine();
        if (Ui.Button("Einreihen##queue", Ui.Muted, 0, FontAwesomeIcon.ListUl))
            EnqueueMission(m, start: false);
        ImGui.SameLine();
        if (Ui.Button("Im Solver##solver", Ui.Muted, 0, FontAwesomeIcon.Hammer) && mainRecipe != null)
        {
            Select(mainRecipe);
            _page = 0;
            Ui.ResetPage("main.0");
        }
        ImGui.SameLine();
        DrawMissionMacroButton(m);
        if (m.MissionId != currentId)
            DrawMissionMacros(m);
        ImGui.PopID();
        ImGui.Unindent(Ui.S(30));
        ImGui.Spacing();
    }

    private static void DrawMissionCrafts(CosmicMission m)
    {
        foreach (var c in m.Crafts)
        {
            var r = GameData.GetRecipe(c.RecipeId);
            if (r == null)
                continue;
            var have = GameUi.ItemCountAny(r.ItemId);
            var text = c.IsMain ? $"{c.Quantity}× {r.ItemName}" : $"Vorprodukt: {r.ItemName}";
            IconLine(r.ItemId, Ui.S(24), text);
            if (r.IsExpert)
            {
                ImGui.SameLine();
                Ui.Chip("Experte", Ui.Bad);
            }
            if (c.IsMain && GameData.CosmicScoreTiers(r.RowId) is { } t)
            {
                ImGui.SameLine();
                Ui.Chip($"Stufen {t.Low} / {t.Mid} / {t.High} %", Ui.QualityGold);
            }
            ImGui.SameLine();
            ImGui.TextColored(c.IsMain && have >= c.Quantity ? Ui.Good : Ui.Muted, $"im Inventar: {have}");
        }
    }

    private void DrawMissionMacroButton(CosmicMission m)
    {
        var busy = _missionMacroTask is { IsCompleted: false };
        var mine = busy && _missionMacroId == m.MissionId;
        ImGui.BeginDisabled(busy);
        if (Ui.Button(mine ? "Berechne Makros##mm" : "Makros erzeugen##mm", Ui.Muted, 0, FontAwesomeIcon.Scroll))
            StartMissionMacros(m);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Berechnet für jeden Craft der Mission (Vorprodukte und jedes Hauptstück) die Rotation mit deinen Werten\nund erzeugt die Ingame-Makros. Ladungen der Stellaren Ruhigen Hand werden auf die Stücke verteilt.");
        if (mine)
        {
            ImGui.SameLine();
            Ui.Spinner(ImGui.GetFrameHeight() / 2, Ui.Accent);
        }
    }

    private void StartMissionMacros(CosmicMission m)
    {
        _missionMacroId = m.MissionId;
        _missionMacros = null;
        _missionMacroError = null;
        _missionMacroNote = "";
        // read stats on the framework thread, solve in the background
        var crafts = new List<(CosmicMissionCraft Craft, RecipeInfo Recipe, CrafterStats Stats)>();
        foreach (var c in m.Crafts.OrderBy(c => c.IsMain))
        {
            if (GameData.GetRecipe(c.RecipeId) is not { } r)
                continue;
            var stats = EffectiveStats(r, out _, out _, out var note);
            if (stats == null)
            {
                _missionMacroError = "Nicht eingeloggt.";
                return;
            }
            if (note.Length > 0 && !_missionMacroNote.Contains(note))
                _missionMacroNote += (_missionMacroNote.Length > 0 ? "\n" : "") + note;
            crafts.Add((c, r, stats));
        }
        var charges = m.MissionId == CosmicData.CurrentMissionId ? CosmicData.StellarSteadyHandCharges() : m.StellarSteadyHandCharges;
        if (_manualStats)
            charges = _manualSsh;
        var missionName = m.Name.Trim();
        _missionMacroTask = Task.Run(() =>
        {
            using var _ = _solver.Track($"Makros für {missionName}");
            var list = new List<MissionMacro>();
            var mainTotal = crafts.Where(x => x.Craft.IsMain).Sum(x => Math.Max(1, x.Craft.Quantity));
            var mainDone = 0;
            foreach (var (craft, recipe, stats) in crafts)
            {
                var pieces = craft.IsMain ? Math.Max(1, craft.Quantity) : 1;
                for (var i = 0; i < pieces; i++)
                {
                    var plan = _solver.SolveCosmic(recipe, stats, charges, craft.IsMain ? mainTotal - mainDone : 0);
                    var used = plan.Actions.Count(a => a == CraftAction.StellarSteadyHand);
                    if (craft.IsMain)
                    {
                        charges -= used;
                        mainDone++;
                    }
                    var title = craft.IsMain ? $"{recipe.ItemName} – Stück {i + 1}" : $"Vorprodukt: {recipe.ItemName}";
                    var last = list.Count > 0 ? list[^1] : null;
                    if (last != null && last.Recipe.RowId == recipe.RowId && last.Plan.Actions.SequenceEqual(plan.Actions))
                    {
                        list[^1] = last with { Title = $"{recipe.ItemName} – Stück {last.Title.Split("Stück ")[^1].Split('–')[0]}–{i + 1}" };
                        continue;
                    }
                    list.Add(new MissionMacro(title, recipe, plan, MacroGenerator.Generate(plan.Actions, recipe.JobId, _config), used));
                }
            }
            return list;
        });
    }

    private void DrawMissionMacros(CosmicMission m)
    {
        if (_missionMacroId != m.MissionId)
            return;
        if (_missionMacroTask is { IsCompleted: true } task)
        {
            _missionMacroTask = null;
            if (task.IsFaulted)
                _missionMacroError = task.Exception?.InnerException?.Message ?? "Fehler";
            else if (!task.IsCanceled)
                _missionMacros = task.Result;
        }
        if (_missionMacroNote.Length > 0)
        {
            ImGui.PushTextWrapPos();
            ImGui.TextColored(Ui.Warn, _missionMacroNote);
            ImGui.PopTextWrapPos();
        }
        if (_missionMacroError != null)
            ImGui.TextColored(Ui.Bad, _missionMacroError);
        if (_missionMacros == null)
            return;
        foreach (var mm in _missionMacros)
        {
            ImGui.PushID(mm.Title);
            var r = mm.Plan.Result;
            var max = mm.Plan.Settings.MaxQuality;
            var q = Math.Min((int)r.Quality, max);
            ImGui.Spacing();
            IconLine(mm.Recipe.ItemId, Ui.S(22), mm.Title);
            var w = Math.Min(ImGui.GetContentRegionAvail().X - Ui.S(12), Ui.S(360));
            if (max > 0)
                Ui.Bar($"mm.{mm.Title}", (float)q / max, new Vector2(w, Ui.S(16)), r.ReachesTargetQuality ? Ui.QualityGold : Ui.Warn, $"{q} / {max} · {100 * q / Math.Max(1, (int)max)} %");
            var line = $"{r.Steps} Schritte" + (mm.ChargesUsed > 0 ? $" · {mm.ChargesUsed}× {GameData.ActionName(CraftAction.StellarSteadyHand)}" : "");
            if (max > 0 && GameData.CosmicScoreText(mm.Recipe.RowId, q, max) is { } score)
                line += $" · {score}";
            ImGui.TextColored(Ui.Muted, line);
            for (var i = 0; i < mm.Macros.Count; i++)
            {
                if (i > 0)
                    ImGui.SameLine();
                if (Ui.Button($"Makro {i + 1}/{mm.Macros.Count}##{i}", Ui.Muted, 0, FontAwesomeIcon.Copy))
                {
                    ImGui.SetClipboardText(mm.Macros[i]);
                    Anim.Trigger($"mmcopied.{mm.Title}");
                }
            }
            var f = Anim.Flash($"mmcopied.{mm.Title}", 1.6f);
            if (f > 0)
            {
                ImGui.SameLine();
                ImGui.TextColored(Ui.Good with { W = Math.Min(1, f * 2) }, "kopiert!");
            }
            ImGui.PopID();
        }
    }

    private void EnqueueMission(CosmicMission m, bool start = true)
    {
        // main crafts only: the pre-crafts are added automatically from the missing ingredients
        foreach (var c in m.Crafts.Where(c => c.IsMain))
        {
            var r = GameData.GetRecipe(c.RecipeId);
            if (r == null)
                continue;
            var missing = c.Quantity - GameUi.ItemCountAny(r.ItemId);
            if (missing <= 0)
                continue;
            _executor.Enqueue(c.RecipeId, (missing + r.AmountResult - 1) / r.AmountResult, JobOrigin.Mission, start: false);
        }
        if (start)
            _executor.Start();
    }

    // ------------------------------------------------------------------ food page

    private void DrawFoodPage()
    {
        Ui.BeginCard("food", FontAwesomeIcon.Utensils, "Food, Pots und Handbücher",
            "Vor jedem Craft wird geprüft, ob der Buff noch aktiv ist und genug Restzeit hat. Wenn nicht, wird er automatisch erneuert.");
        _consumablesPanel.Draw();
        Ui.EndCard();
    }
}
