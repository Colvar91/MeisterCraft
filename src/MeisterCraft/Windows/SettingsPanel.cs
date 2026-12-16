using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;
using MeisterCraft.Crafting;
using MeisterCraft.Data;
using MeisterCraft.Game;
using MeisterCraft.Ipc;
using MeisterCraft.Solver.Simulation;

namespace MeisterCraft.Windows;

/// <summary>Animated settings: sidebar with sliding selection, cards, switches and page transitions.</summary>
public sealed class SettingsPanel
{
    private static readonly (FontAwesomeIcon Icon, Func<string> Name)[] Pages =
    [
        (FontAwesomeIcon.Brain, () => Loc.Solver),
        (FontAwesomeIcon.Play, () => Loc.Execution),
        (FontAwesomeIcon.Boxes, () => Loc.BulkOrders),
        (FontAwesomeIcon.Scroll, () => Loc.MacrosSettingsPanel),
        (FontAwesomeIcon.Satellite, () => "ICE"),
        (FontAwesomeIcon.Palette, () => Loc.Appearance),
        (FontAwesomeIcon.InfoCircle, () => Loc.AboutSettingsPanel),
    ];

    private readonly Configuration _config;
    private readonly SolverService _solver;
    private readonly ArtisanIpcBridge _ipc;
    private readonly IceWatchdog _iceWatchdog;
    private readonly RotationBatch _batch;
    private readonly string _id;
    private int _page;
    private bool _changed;

    // "rotations for all recipes": chosen scope and the confirmation step
    private int _batchScope = 1; // 0 = current job, 1 = all jobs
    private bool _batchConfirm;
    private string _batchConfirmText = "";

    public SettingsPanel(string id, Configuration config, SolverService solver, ArtisanIpcBridge ipc, IceWatchdog iceWatchdog, RotationBatch batch)
    {
        _id = id;
        _config = config;
        _solver = solver;
        _ipc = ipc;
        _iceWatchdog = iceWatchdog;
        _batch = batch;
    }

    public void Draw()
    {
        _changed = false;
        var sidebarW = Math.Max(Ui.S(170), Pages.Max(page => ImGui.CalcTextSize(page.Name()).X) + Ui.S(50));
        DrawSidebar(sidebarW);
        ImGui.SameLine(0, Ui.S(10));
        if (ImGui.BeginChild($"##settingsPage{_id}", new Vector2(-1, -1), false, ImGuiWindowFlags.None))
        {
            Ui.BeginPage($"{_id}.{_page}");
            switch (_page)
            {
                case 0: DrawSolver(); break;
                case 1: DrawExecution(); break;
                case 2: DrawBigOrders(); break;
                case 3: DrawMacros(); break;
                case 4: DrawIce(); break;
                case 5: DrawAppearance(); break;
                case 6: DrawAbout(); break;
            }
            Ui.EndPage();
        }
        ImGui.EndChild();
        if (_changed)
            _config.Save();
    }

    private void DrawSidebar(float width)
    {
        if (!ImGui.BeginChild($"##settingsSidebar{_id}", new Vector2(width, -1), false, ImGuiWindowFlags.NoScrollbar))
        {
            ImGui.EndChild();
            return;
        }
        var dl = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var rowH = ImGui.GetFrameHeight() + Ui.S(10);
        var y = Anim.To($"sidebar.{_id}", _page * rowH, 14f);
        // sliding highlight
        var hlMin = start + new Vector2(0, y);
        dl.AddRectFilled(hlMin, hlMin + new Vector2(width, rowH), Ui.Col(Ui.Accent, 0.18f), Ui.S(8));
        dl.AddRectFilled(hlMin + new Vector2(0, Ui.S(6)), hlMin + new Vector2(Ui.S(3), rowH - Ui.S(6)), Ui.Col(Ui.Accent), Ui.S(2));
        for (var i = 0; i < Pages.Length; i++)
        {
            var pos = start + new Vector2(0, i * rowH);
            ImGui.SetCursorScreenPos(pos);
            if (ImGui.InvisibleButton($"##page{_id}{i}", new Vector2(width, rowH), ImGuiButtonFlags.None) && _page != i)
            {
                _page = i;
                Ui.ResetPage($"{_id}.{i}");
            }
            var hv = Anim.To($"sidebarh.{_id}.{i}", ImGui.IsItemHovered() && _page != i ? 1f : 0f, 12f);
            if (hv > 0.01f)
                dl.AddRectFilled(pos, pos + new Vector2(width, rowH), Ui.Col(new Vector4(1, 1, 1, 0.05f * hv)), Ui.S(8));
            var selected = _page == i;
            var color = selected ? Ui.Accent : Ui.Lerp(Ui.Muted, new Vector4(1, 1, 1, 1), hv);
            var textY = pos.Y + (rowH - ImGui.GetTextLineHeight()) / 2;
            Ui.DrawIcon(dl, new Vector2(pos.X + Ui.S(12) + hv * Ui.S(3), textY), Pages[i].Icon, Ui.Col(color));
            dl.AddText(new Vector2(pos.X + Ui.S(38) + hv * Ui.S(3), textY), Ui.Col(selected ? new Vector4(1, 1, 1, 1) : color), Pages[i].Name());
        }
        ImGui.EndChild();
    }

    // ------------------------------------------------------------------ pages

    private void DrawAbout()
    {
        const string koFiUrl = "https://ko-fi.com/colvar";
        Ui.BeginCard($"{_id}.about", FontAwesomeIcon.InfoCircle,
            $"MeisterCraft {typeof(Plugin).Assembly.GetName().Version}",
            Loc.IfMeisterCraftHelpsYouYouCan);
        if (Ui.Button(string.Format(Loc.SupportColvarOnKoFi, _id), icon: FontAwesomeIcon.Heart))
            Util.OpenLink(koFiUrl);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(koFiUrl);
        Ui.EndCard();
    }

    private void DrawSolver()
    {
        Ui.BeginCard($"{_id}.threads", FontAwesomeIcon.Microchip, Loc.CPUUsage, Loc.MoreThreadsSpeedUpCalculationsBut);
        var threads = _config.SolverThreads;
        if (Ui.Slider("##threads", ref threads, 0, Environment.ProcessorCount, threads == 0 ? string.Format(Loc.Auto, _solver.Threads) : Loc.DThreads))
        {
            _config.SolverThreads = threads;
            _changed = true;
        }
        var look = _config.LookAhead;
        if (Ui.Switch(Loc.ThinkAheadDuringAnimations, ref look,
                Loc.PlanForEachPossibleConditionDuring))
        {
            _config.LookAhead = look;
            _changed = true;
        }
        var next = _config.PrecomputeNextJob;
        if (Ui.Switch(Loc.PrecomputeTheNextOrder, ref next,
                Loc.SolveTheNextRecipeWhileCrafting))
        {
            _config.PrecomputeNextJob = next;
            _changed = true;
        }
        Ui.EndCard();

        Ui.BeginCard($"{_id}.gear", FontAwesomeIcon.UserCog, Loc.Gear,
            Loc.AutoDetectsYourSoulCrystalAnd);
        AutoSegment(Loc.SpecialistSoulCrystal, _config.Specialist, v => _config.Specialist = v);
        AutoSegment(Loc.SplendorousCosmicToolSettingsPanel, _config.SplendorousTool, v => _config.SplendorousTool = v);
        Ui.EndCard();

        Ui.BeginCard($"{_id}.actions", FontAwesomeIcon.Magic, Loc.Actions);
        var b = _config.UseSpecialistActions;
        if (Ui.Switch($"{GameData.ActionName(CraftAction.HeartAndSoul)} / {GameData.ActionName(CraftAction.QuickInnovation)}##spec", ref b, Loc.SpecialistsOnlyAtMostOncePer))
        {
            _config.UseSpecialistActions = b;
            _changed = true;
        }
        b = _config.UseTrainedEye;
        if (Ui.Switch(string.Format(Loc.ForLowLevelRecipes, GameData.ActionName(CraftAction.TrainedEye)), ref b, Loc.StartAtFullQualityWhenAt))
        {
            _config.UseTrainedEye = b;
            _changed = true;
        }
        Ui.EndCard();

        DrawBatch();
    }

    // ------------------------------------------------------------------ rotations for all recipes

    private void DrawBatch()
    {
        Ui.BeginCard($"{_id}.batch", FontAwesomeIcon.Cubes, Loc.SolveAllRecipes,
            Loc.SaveRotationsForEveryRecipeWithin);
        if (_batch.Running)
            DrawBatchProgress();
        else if (_batchConfirm)
            DrawBatchConfirm();
        else
            DrawBatchStart();
        Ui.EndCard();
    }

    private void DrawBatchStart()
    {
        Ui.Segmented($"{_id}.batchScope", [Loc.CurrentJob, Loc.AllJobs], ref _batchScope, Ui.S(240));
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - Ui.S(12));
        ImGui.TextColored(Ui.Muted, _batchScope == 0
            ? Loc.UseYourCurrentJobAndStats
            : Loc.CycleThroughCrafterGearSetsSolve);
        ImGui.PopTextWrapPos();

        var stats = PlayerStats.Current(_config);
        var reason = stats == null ? Loc.NotLoggedInMainWindow
            : _batch.Stopping ? Loc.FinishingThePreviousSearch
            : _batchScope == 0 && !stats.IsCrafter ? Loc.SwitchToACrafterFirst
            : null;
        ImGui.BeginDisabled(reason != null);
        if (Ui.Button(Loc.SolveAllRotations, null, Ui.S(260), FontAwesomeIcon.Calculator) && stats != null)
        {
            _batchConfirmText = ConfirmText(stats, _batchScope == 1);
            _batchConfirm = true;
        }
        ImGui.EndDisabled();
        if (reason != null)
        {
            ImGui.SameLine();
            ImGui.TextColored(Ui.Warn, reason);
        }

        ImGui.TextColored(Ui.Muted, string.Format(Loc.SavedRotations, _solver.CachedPlanCount));
        if (_batch.LastSummary is { } summary)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - Ui.S(12));
            ImGui.TextColored(!_batch.WasStopped ? Ui.Good : Ui.Warn, summary);
            foreach (var note in _batch.Notes)
                ImGui.TextColored(Ui.Warn, note);
            ImGui.PopTextWrapPos();
        }
    }

    private string ConfirmText(CrafterStats stats, bool allJobs)
    {
        if (!allJobs)
        {
            var effective = _batch.WithConsumables(stats, out var food);
            var count = RotationBatch.RecipesFor(stats.JobId, stats.Level, stats.Specialist).Count;
            return string.Format(Loc.RecipesFor, count, effective) + (food ? Loc.WithConfiguredFoodAndMedicine : "") + ".";
        }
        var jobs = RotationBatch.UnlockedCrafters(stats.JobId);
        var total = jobs.Sum(j => RotationBatch.RecipesFor(j, PlayerStats.JobLevel(j), true).Count);
        var missing = jobs.Where(j => GameUi.FindGearset(j) < 0).Select(GameData.JobAbbreviation).ToList();
        return string.Format(Loc.AboutRecipesAcrossJobsEquipsEach, total, jobs.Count, string.Join(", ", jobs.Select(GameData.JobAbbreviation))) +
               (missing.Count > 0 ? string.Format(Loc.NoGearSetSkipping, string.Join(", ", missing)) : "");
    }

    private void DrawBatchConfirm()
    {
        var wrap = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - Ui.S(12);
        Ui.Icon(FontAwesomeIcon.ExclamationTriangle, Ui.Warn);
        ImGui.SameLine();
        ImGui.TextColored(Ui.Warn, Loc.SolveAllRotationsSettingsPanel);
        ImGui.PushTextWrapPos(wrap);
        ImGui.TextUnformatted(_batchConfirmText);
        ImGui.TextColored(Ui.Muted,
            (_batchScope == 1 ? Loc.AllowMinutesPerJobAndPotentially : Loc.AllowAboutMinutes) +
            Loc.HeavyCPUUsagePausesWhileCrafting);
        ImGui.PopTextWrapPos();
        ImGui.Spacing();
        if (Ui.Button(Loc.StartBatchyes, Ui.Good, Ui.S(150), FontAwesomeIcon.Play))
        {
            _batchConfirm = false;
            if (!_batch.Start(_batchScope == 1))
                Svc.Chat.PrintError(Loc.MeisterCraftLogInAndUnlockA);
        }
        ImGui.SameLine(0, Ui.S(8));
        if (Ui.Button(Loc.Cancel, Ui.Muted, Ui.S(130), FontAwesomeIcon.Times))
            _batchConfirm = false;
    }

    private void DrawBatchProgress()
    {
        var (index, count, jobId) = _batch.Job;
        var (done, total) = _batch.JobProgress;
        var (solved, cached, failed) = _batch.Counts;
        var width = Math.Max(Ui.S(200), ImGui.GetContentRegionAvail().X - Ui.S(12));

        if (_batch.AllJobs)
        {
            Ui.Bar($"{_id}.batchAll", _batch.Fraction, new Vector2(width, Ui.S(18)), Ui.Accent,
                string.Format(Loc.Job, index, count) + (jobId != 0 ? $" · {GameData.JobAbbreviation(jobId)}" : ""), !_batch.Paused);
            ImGui.Spacing();
        }
        Ui.Bar($"{_id}.batchJob", total > 0 ? (float)done / total : 0, new Vector2(width, Ui.S(14)), Ui.ProgressBlue,
            total > 0 ? string.Format(Loc.RecipesSettingsPanel, done, total) : Loc.Preparing, !_batch.Paused);

        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
        if (_batch.Status.Length > 0)
            ImGui.TextColored(_batch.Paused ? Ui.Warn : Ui.Muted, _batch.Status);
        var (name, elapsed) = _batch.Current;
        if (name.Length > 0 && !_batch.Paused)
        {
            Ui.Spinner(ImGui.GetTextLineHeight() / 2, Ui.Accent);
            ImGui.SameLine();
            ImGui.TextUnformatted($"{name} · {elapsed.TotalSeconds:F1} s");
        }
        ImGui.TextColored(Ui.Muted, string.Format(Loc.NewCachedImpossible, solved, cached, failed) +
                                    string.Format(Loc.ElapsedSettingsPanel, Ui.Duration(DateTime.Now - _batch.Started)));
        ImGui.PopTextWrapPos();
        ImGui.Spacing();
        if (Ui.Button(Loc.StopBatchstop, Ui.Bad, Ui.S(130), FontAwesomeIcon.Stop))
            _batch.Stop();
    }

    private void DrawExecution()
    {
        Ui.BeginCard($"{_id}.flow", FontAwesomeIcon.Route, Loc.Workflow);
        var b = _config.CraftIntermediates;
        if (Ui.Switch(Loc.CraftMissingComponentsFirst, ref b))
        {
            _config.CraftIntermediates = b;
            _changed = true;
        }
        b = _config.AutoSwitchGearset;
        if (Ui.Switch(Loc.SwitchGearSetsAutomatically, ref b))
        {
            _config.AutoSwitchGearset = b;
            _changed = true;
        }
        b = _config.ChatMessages;
        if (Ui.Switch(Loc.ReportProgressInChat, ref b))
        {
            _config.ChatMessages = b;
            _changed = true;
        }
        Ui.EndCard();

        Ui.BeginCard($"{_id}.timing", FontAwesomeIcon.Stopwatch, Loc.Timing, Loc.ExtraDelayAfterEachActionIncrease);
        var delay = _config.ActionDelayMs;
        if (Ui.Slider("##delay", ref delay, 0, 1000, "%d ms"))
        {
            _config.ActionDelayMs = delay;
            _changed = true;
        }
        Ui.EndCard();
    }

    private void DrawBigOrders()
    {
        Ui.BeginCard($"{_id}.repair", FontAwesomeIcon.Wrench, Loc.SelfRepair, Loc.CheckGearBeforeEachCraftAnd);
        var b = _config.AutoRepair;
        if (Ui.Switch(Loc.RepairAutomatically, ref b))
        {
            _config.AutoRepair = b;
            _changed = true;
        }
        ImGui.BeginDisabled(!_config.AutoRepair);
        var t = _config.RepairThresholdPercent;
        if (Ui.Slider(Loc.RepairAt, ref t, 1, 99, "%d %%"))
        {
            _config.RepairThresholdPercent = t;
            _changed = true;
        }
        b = _config.StopWhenRepairFails;
        if (Ui.Switch(Loc.StopIfRepairFails, ref b, Loc.ForExampleWhenOutOfDark))
        {
            _config.StopWhenRepairFails = b;
            _changed = true;
        }
        ImGui.EndDisabled();
        Ui.EndCard();

        Ui.BeginCard($"{_id}.inv", FontAwesomeIcon.Box, Loc.InventoryAndQuantities);
        b = _config.StopWhenInventoryFull;
        if (Ui.Switch(Loc.StopWhenInventoryIsFull, ref b))
        {
            _config.StopWhenInventoryFull = b;
            _changed = true;
        }
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(Loc.EnterOrdersIn);
        ImGui.SameLine(0, Ui.S(12));
        var mode = _config.OrderInItems ? 0 : 1;
        if (Ui.Segmented($"{_id}.orderMode", [Loc.Items, Loc.Crafts], ref mode, Ui.S(180)))
        {
            _config.OrderInItems = mode == 0;
            _changed = true;
        }
        Ui.EndCard();
    }

    private void DrawMacros()
    {
        Ui.BeginCard($"{_id}.macro", FontAwesomeIcon.Scroll, Loc.MacroFormat);
        var b = _config.MacroLock;
        if (Ui.Switch(Loc.StartWithMlock, ref b))
        {
            _config.MacroLock = b;
            _changed = true;
        }
        b = _config.MacroEcho;
        if (Ui.Switch(Loc.EndWithEchoAndASound, ref b))
        {
            _config.MacroEcho = b;
            _changed = true;
        }
        var w = _config.MacroWaitBuff;
        if (Ui.Slider(Loc.WaitForBuffs, ref w, 1, 5, "%d s"))
        {
            _config.MacroWaitBuff = w;
            _changed = true;
        }
        w = _config.MacroWaitAction;
        if (Ui.Slider(Loc.WaitForSynthesisAndTouch, ref w, 1, 5, "%d s"))
        {
            _config.MacroWaitAction = w;
            _changed = true;
        }
        Ui.EndCard();
    }

    private void DrawIce()
    {
        Ui.BeginCard($"{_id}.ice", FontAwesomeIcon.Satellite, "Ice's Cosmic Exploration",
            Loc.WithArtisanDisabledMeisterCraftProvidesIts);
        var b = _config.ArtisanIpcBridge;
        if (Ui.Switch(Loc.ProvideArtisanInterfaceForICE, ref b))
        {
            _config.ArtisanIpcBridge = b;
            _changed = true;
            _ipc.Refresh(b, force: true);
        }
        Ui.Dot(_ipc.Active ? Ui.Good : Ui.Warn, _ipc.Active);
        ImGui.SameLine();
        ImGui.TextColored(_ipc.Active ? Ui.Good : Ui.Warn, _ipc.StatusText);
        if (_ipc.LastCallText.Length > 0)
            ImGui.TextColored(Ui.Muted, string.Format(Loc.LastICECall, _ipc.LastCallText, _ipc.LastCall));
        if (_ipc.LastBusyQuery != default)
        {
            var ago = DateTime.Now - _ipc.LastBusyQuery;
            ImGui.TextColored(ago.TotalSeconds < 10 ? Ui.Good : Ui.Muted,
                ago.TotalSeconds < 10 ? Loc.ICEIsPollingStatus : string.Format(Loc.LastICEQueryAgo, Ui.Duration(ago)));
        }
        if (Ui.Button(Loc.Reconnect, null, 0, FontAwesomeIcon.Sync))
            _ipc.Refresh(_config.ArtisanIpcBridge, force: true);
        Ui.EndCard();

        Ui.BeginCard($"{_id}.iceWatch", FontAwesomeIcon.ShieldAlt, Loc.ICEWatchdog,
            Loc.IceWatchHelp +
            string.Format(Loc.IceWatchLimit, IceWatchdog.MaxRestarts));
        b = _config.IceWatchdog;
        if (Ui.Switch(Loc.RestartICEIfStuck, ref b))
        {
            _config.IceWatchdog = b;
            _changed = true;
        }
        ImGui.BeginDisabled(!_config.IceWatchdog);
        var minutes = _config.IceWatchdogMinutes;
        if (Ui.Slider(Loc.RestartAfter, ref minutes, 2, 15, "%d min"))
        {
            _config.IceWatchdogMinutes = minutes;
            _changed = true;
        }
        ImGui.EndDisabled();
        if (_iceWatchdog.State is { } state)
        {
            var limit = TimeSpan.FromMinutes(_config.IceWatchdogMinutes);
            var long_ = _iceWatchdog.IceRunning && _iceWatchdog.IsWatched && _iceWatchdog.StateFor > limit / 2;
            Ui.Dot(!_iceWatchdog.IceRunning ? Ui.Muted : long_ ? Ui.Warn : Ui.Good, _iceWatchdog.IceRunning);
            ImGui.SameLine();
            ImGui.TextColored(long_ ? Ui.Warn : Ui.Muted, _iceWatchdog.IceRunning
                ? string.Format(Loc.ICEFor, state, Ui.Duration(_iceWatchdog.StateFor)) + (_iceWatchdog.Restarts > 0 ? string.Format(Loc.Restarts, _iceWatchdog.Restarts) : "")
                : Loc.IceIdle);
        }
        else
        {
            ImGui.TextColored(Ui.Muted, Loc.IceUnavailable);
        }
        Ui.EndCard();
    }

    private void DrawAppearance()
    {
        Ui.BeginCard($"{_id}.language", FontAwesomeIcon.Globe, Localization.LanguageLabel);
        ImGui.SetNextItemWidth(Math.Min(Ui.S(260), ImGui.GetContentRegionAvail().X));
        if (ImGui.BeginCombo("##language", Localization.Label(_config.Language)))
        {
            foreach (var language in Enum.GetValues<UiLanguage>())
            {
                if (!ImGui.Selectable(Localization.Label(language), _config.Language == language))
                    continue;
                _config.Language = language;
                Localization.Apply(language);
                _changed = true;
            }
            ImGui.EndCombo();
        }
        ImGui.TextWrapped(Localization.GameNamesHint);
        Ui.EndCard();

        Ui.BeginCard($"{_id}.look", FontAwesomeIcon.Palette, Loc.AccentColour);
        var dl = ImGui.GetWindowDrawList();
        var r = Ui.S(13);
        for (var i = 0; i < Ui.Accents.Length; i++)
        {
            if (i > 0)
                ImGui.SameLine(0, Ui.S(10));
            var pos = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton($"##accent{_id}{i}", new Vector2(r * 2, r * 2), ImGuiButtonFlags.None))
            {
                _config.AccentIndex = i;
                Ui.Accent = Ui.Accents[i].Color;
                _changed = true;
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(Ui.Accents[i].Name());
            var sel = Anim.To($"accent.{_id}.{i}", _config.AccentIndex == i ? 1f : 0f, 12f);
            var c = pos + new Vector2(r, r);
            dl.AddCircleFilled(c, r * (0.75f + 0.1f * sel), Ui.Col(Ui.Accents[i].Color));
            if (sel > 0.01f)
                dl.AddCircle(c, r, Ui.Col(new Vector4(1, 1, 1, sel)), 32, Ui.S(2));
        }
        ImGui.Spacing();
        Ui.Bar($"{_id}.preview", 0.35f + 0.3f * Anim.Pulse(4f), new Vector2(Ui.S(260), Ui.S(18)), Ui.Accent, Loc.Preview, true);
        Ui.EndCard();

        Ui.BeginCard($"{_id}.windows", FontAwesomeIcon.WindowRestore, Loc.WindowsAndAnimations);
        var b = _config.ShowProgressWindow;
        if (Ui.Switch(Loc.OpenProgressWindowOnStart, ref b))
        {
            _config.ShowProgressWindow = b;
            _changed = true;
        }
        b = _config.ShowRecipeLogBar;
        if (Ui.Switch(Loc.QuantityPanelByCraftingLog, ref b, Loc.SetQuantitiesChooseMaxCraftOr))
        {
            _config.ShowRecipeLogBar = b;
            _changed = true;
        }
        b = _config.Animations;
        if (Ui.Switch(Loc.Animations, ref b, Loc.SmoothBarsSwitchesAndPageTransitions))
        {
            _config.Animations = b;
            Anim.Enabled = b;
            _changed = true;
        }
        Ui.EndCard();
    }

    // ------------------------------------------------------------------ helpers

    private void AutoSegment(string label, AutoToggle value, Action<AutoToggle> set)
    {
        var index = value switch { AutoToggle.On => 1, AutoToggle.Off => 2, _ => 0 };
        if (Ui.Segmented($"{_id}.{label}", [Loc.AutoSettingsPanel, Loc.Yes, Loc.No], ref index, Ui.S(240)))
        {
            set(index switch { 1 => AutoToggle.On, 2 => AutoToggle.Off, _ => AutoToggle.Auto });
            _changed = true;
        }
        ImGui.SameLine(0, Ui.S(12));
        ImGui.AlignTextToFramePadding(); // centred on the control, not at its top
        ImGui.TextUnformatted(label);
    }
}

/// <summary>Stand-alone settings window (Dalamud's settings button and "/mcraft settings").</summary>
public sealed class SettingsWindow : Window
{
    private readonly SettingsPanel _panel;

    public SettingsWindow(SettingsPanel panel) : base(Loc.SettingsTitle, ImGuiWindowFlags.NoCollapse)
    {
        _panel = panel;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(620, 420), MaximumSize = new Vector2(2000, 2000) };
        Size = new Vector2(760, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    private Theme.Pushed _theme;

    public override void PreDraw()
    {
        WindowName = Loc.SettingsTitle;
        _theme = Theme.Push();
    }

    public override void PostDraw() => Theme.Pop(_theme);

    public override void Draw() => _panel.Draw();
}
