using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Windowing;
using MeisterCraft.Crafting;
using MeisterCraft.Data;
using MeisterCraft.Game;
using MeisterCraft.Solver.Simulation;

namespace MeisterCraft.Windows;

/// <summary>
/// Progress panel standing on its own (drag it anywhere, the place is remembered): order progress, the running craft, a
/// countdown for the whole order worked out from the rotation, the next actions, buffs and gear, with pause/stop.
/// Its width follows the content (between a minimum and a maximum), long texts wrap.
/// </summary>
public sealed class ProgressWindow : Window, IDisposable
{
    private readonly Configuration _config;
    private readonly CraftExecutor _executor;
    private readonly SolverService _solver;
    private readonly ConsumableManager _consumables;
    private readonly Action _openMain;
    private readonly ShutdownWindow _shutdown;
    private Theme.Pushed _theme;
    private int _lastCrafts = -1;
    private bool _closeWhenDone;  // set while an order runs: close when it ends (done, stopped, paused or halted)
    private DateTime? _endedAt;    // when the run stopped running (for the short delay after an error)
    private CraftJob? _lastJob;    // shown full after the last craft until the panel closes
    private float _width;          // panel width the content asked for (applied animated in PreDraw)
    private float _needed;         // widest row of this frame
    private DateTime _shrinkSince = DateTime.MaxValue;
    private DateTime _shownEnd;    // end of the countdown as shown (glides towards new estimates instead of jumping)
    private CraftJob? _countdownOrder;
    private readonly IFontHandle _clockFont; // sharp larger digits for the countdown (scaling the normal font blurs them)

    public ProgressWindow(Configuration config, CraftExecutor executor, SolverService solver, ConsumableManager consumables, Action openMain,
        ShutdownWindow shutdown)
        : base(Loc.ProgressTitle,
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
            ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoCollapse)
    {
        _config = config;
        _executor = executor;
        _solver = solver;
        _consumables = consumables;
        _openMain = openMain;
        _shutdown = shutdown;
        _clockFont = Svc.PluginInterface.UiBuilder.FontAtlas.NewGameFontHandle(new GameFontStyle(GameFontFamily.Axis, 24f));
        DisableWindowSounds = true;
        ShowCloseButton = false;
        AllowPinning = false;
        AllowClickthrough = false;
    }

    private static float MinWidth => Ui.S(320);
    private static float MaxWidth => Math.Max(MinWidth, Math.Min(Ui.S(520), ImGui.GetMainViewport().Size.X * 0.45f));

    public override void PreDraw()
    {
        WindowName = Loc.ProgressTitle;
        _theme = Theme.Push();
        var viewport = ImGui.GetMainViewport();
        if (_width <= 0)
            _width = MinWidth;
        var width = MathF.Round(Anim.To("progress.width", _width, 10f));
        // stands on its own: first time on the right side of the screen, afterwards where it was dragged to
        ImGui.SetNextWindowPos(viewport.Pos + new Vector2(viewport.Size.X - width - Ui.S(40), viewport.Size.Y * 0.25f), ImGuiCond.FirstUseEver, Vector2.Zero);
        ImGui.SetNextWindowSizeConstraints(new Vector2(width, 0), new Vector2(width, viewport.Size.Y));
    }

    public override void PostDraw() => Theme.Pop(_theme);

    public void Dispose() => _clockFont.Dispose();

    public override void Update()
    {
        if (_executor.Running)
        {
            _closeWhenDone = true;
            _endedAt = null;
            return;
        }
        if (!_closeWhenDone)
            return; // opened by hand while nothing runs: stays until closed
        _endedAt ??= DateTime.Now;
        var finished = _executor.CurrentJob == null && _executor.Run.FinishedAt != null;
        var close = finished
            // all orders done: together with the game's synthesis window (the summary is in the chat)
            ? !GameUi.IsReady(GameUi.SynthesisAddon)
            // halted by an error: the reason stays readable for a moment (it is in the chat as well)
            : _executor.LastError != null
            ? DateTime.Now - _endedAt.Value > TimeSpan.FromSeconds(6)
            // stopped, paused or queue cleared: at once (a synthesis left open does not keep the panel)
            : true;
        if (close)
        {
            _closeWhenDone = false;
            IsOpen = false;
        }
    }

    public override void OnClose() => _closeWhenDone = false;

    public override void Draw()
    {
        _needed = MinWidth;
        DrawContent();
        AdjustWidth();
        KeepOnScreen();
    }

    /// <summary>A panel that grew or was dragged past the screen edge comes back fully into view.</summary>
    private static void KeepOnScreen()
    {
        var viewport = ImGui.GetMainViewport();
        var pos = ImGui.GetWindowPos();
        var max = Vector2.Max(viewport.Pos, viewport.Pos + viewport.Size - ImGui.GetWindowSize());
        var clamped = Vector2.Clamp(pos, viewport.Pos, max);
        if (clamped != pos)
            ImGui.SetWindowPos(clamped);
    }

    /// <summary>The widest row decides the width: wider at once, narrower only after a few seconds (no jumping back and forth).</summary>
    private void AdjustWidth()
    {
        var target = Math.Clamp(_needed, MinWidth, MaxWidth);
        if (target > _width + 0.5f)
        {
            _width = target;
            _shrinkSince = DateTime.MaxValue;
        }
        else if (target < _width - Ui.S(8))
        {
            if (_shrinkSince == DateTime.MaxValue)
                _shrinkSince = DateTime.Now;
            else if ((DateTime.Now - _shrinkSince).TotalSeconds > 3)
            {
                _width = target;
                _shrinkSince = DateTime.MaxValue;
            }
        }
        else
        {
            _shrinkSince = DateTime.MaxValue;
        }
    }

    /// <summary>Notes the natural width of a row (content only, the window padding is added here).</summary>
    private void Need(float contentWidth) => _needed = Math.Max(_needed, contentWidth + ImGui.GetStyle().WindowPadding.X * 2);

    private void DrawContent()
    {
        var run = _executor.Run;
        if (run.Crafts != _lastCrafts)
        {
            if (_lastCrafts >= 0 && run.Crafts > _lastCrafts)
                Anim.Trigger("progress.flash");
            _lastCrafts = run.Crafts;
        }

        if (!IsOpen)
            return;
        var job = _executor.CurrentJob;
        if (job != null)
            _lastJob = job;
        else if (_closeWhenDone && _lastJob != null)
            job = _lastJob; // the last craft is done: keep showing the full bars until the panel closes
        if (job == null)
        {
            DrawSummary(run);
            return;
        }
        DrawHeader(job);
        DrawBars(job);
        DrawCraft();
        DrawCountdown(job);
        DrawStatus();
        DrawNextActions(job);
        DrawInfo(run);
        if (_executor.CurrentJob != null)
        {
            ImGui.Spacing();
            RecipeLogOverlay.ShutdownSwitch(_shutdown);
        }
    }

    // ------------------------------------------------------------------ parts

    private void DrawHeader(CraftJob job)
    {
        var icon = Ui.S(30);
        var btn = ImGui.GetFrameHeight();
        const int buttons = 3;
        var y = ImGui.GetCursorPosY();
        Ui.ItemIcon(job.Recipe.ItemId, icon);
        ImGui.SameLine();
        var finished = _executor.CurrentJob == null;
        var (text, color, pulse) = finished
            ? _executor.Run.FinishedAt != null ? (Loc.DoneRotationBatch, Ui.Good, false) : (Loc.Stopped, Ui.Warn, false)
            : _executor.Running
            ? (_executor.PauseRequested ? Loc.PausingAfterThisCraft : Loc.Running, _executor.PauseRequested ? Ui.Warn : Ui.Good, true)
            : _executor.LastError != null ? (Loc.Halted, Ui.Bad, false)
            : (Loc.PausedCraftExecutor, Ui.Warn, false);
        var statusText = job.Parent != null ? string.Format(Loc.ComponentProgressWindow, text) : $"{text} · {job.Recipe.JobAbbreviation}";
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var gripWidth = Ui.IconSize(FontAwesomeIcon.ArrowsAlt).X + Ui.S(8);
        var buttonsWidth = gripWidth + Ui.S(4) + buttons * btn + (buttons - 1) * Ui.S(4);
        var nameWidth = ImGui.CalcTextSize(job.Recipe.ItemName, false, -1f).X;
        var statusWidth = ImGui.GetTextLineHeight() + spacing + ImGui.CalcTextSize(statusText, false, -1f).X;
        Need(icon + spacing + Math.Max(nameWidth, statusWidth) + Ui.S(12) + buttonsWidth);

        ImGui.BeginGroup();
        var textWidth = ImGui.GetContentRegionAvail().X - buttonsWidth - Ui.S(12);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + textWidth); // a name that does not fit even at full width wraps
        ImGui.TextUnformatted(job.Recipe.ItemName);
        ImGui.PopTextWrapPos();
        if (ImGui.IsItemHovered() && job.Parent != null)
            ImGui.SetTooltip(string.Format(Loc.ComponentFor, job.Parent.Recipe.ItemName));
        Ui.Dot(color, pulse);
        ImGui.SameLine();
        ImGui.TextColored(color, statusText);
        ImGui.EndGroup();

        // grip and buttons, right-aligned
        var x = ImGui.GetWindowContentRegionMax().X - buttonsWidth;
        ImGui.SameLine(x);
        ImGui.SetCursorPosY(y + (icon - btn) / 2);
        DrawGrip(gripWidth, btn);
        ImGui.SameLine(0, Ui.S(4));
        if (finished)
        {
            ImGui.Dummy(new Vector2(btn * 2 + Ui.S(4), btn));
        }
        else if (_executor.Running)
        {
            ImGui.BeginDisabled(_executor.PauseRequested);
            if (Ui.IconButton("pause", FontAwesomeIcon.Pause, Loc.PauseAfterThisCraftProgressWindow, Ui.Warn, btn))
                _executor.PauseAfterCurrentCraft();
            ImGui.EndDisabled();
            ImGui.SameLine(0, Ui.S(4));
            if (Ui.IconButton("stop", FontAwesomeIcon.Stop, Loc.StopNow, Ui.Bad, btn))
                _executor.Stop();
        }
        else
        {
            if (Ui.IconButton("resume", FontAwesomeIcon.Play, Loc.Resume, Ui.Good, btn))
                _executor.Start();
            ImGui.SameLine(0, Ui.S(4));
            if (Ui.IconButton("clear", FontAwesomeIcon.Trash, Loc.ClearQueue, Ui.Bad, btn))
                _executor.Stop(true);
        }
        ImGui.SameLine(0, Ui.S(4));
        if (Ui.IconButton("main", FontAwesomeIcon.ExternalLinkAlt, Loc.OpenMeisterCraft, Ui.Muted, btn))
            _openMain();
        ImGui.SetCursorPosY(Math.Max(ImGui.GetCursorPosY(), y + icon + Ui.S(4)));
    }

    private void DrawBars(CraftJob job)
    {
        var width = ImGui.GetContentRegionAvail().X;
        // a finished craft counts as soon as its progress is full, not only after the game closed the window
        var done = _executor.DisplayDone(job);
        var pct = job.Total > 0 ? 100 * done / job.Total : 0;
        Ui.Bar("job", job.Total > 0 ? (float)done / job.Total : 0, new Vector2(width, Ui.S(20)), Ui.Accent,
            string.Format(Loc.CraftsProgressWindow, done, job.Total, pct), _executor.Running, Anim.Flash("progress.flash"));
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip((job.Recipe.AmountResult > 1 ? string.Format(Loc.ItemsCrafted, job.Done * job.Recipe.AmountResult) : "") +
                             string.Format(Loc.AtTargetQuality, job.AtTarget) + (job.Failed > 0 ? string.Format(Loc.FailedProgressWindow, job.Failed) : ""));

        var queue = _executor.Queue;
        if (queue.Count > 1)
        {
            var (queueDone, total) = _executor.QueueProgress();
            var f = Anim.To("progress.total", total > 0 ? (float)queueDone / total : 0, 6f, 0f);
            var dl = ImGui.GetWindowDrawList();
            var p = ImGui.GetCursorScreenPos();
            var h = Ui.S(5);
            dl.AddRectFilled(p, p + new Vector2(width, h), Ui.Col(new Vector4(1, 1, 1, 0.08f)), h / 2);
            if (f > 0.001f)
                dl.AddRectFilled(p, p + new Vector2(Math.Max(h, width * f), h), Ui.Col(Ui.Brighten(Ui.Accent, -0.2f)), h / 2);
            ImGui.Dummy(new Vector2(width, h));
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(string.Format(Loc.TotalCraftsOrdersLeft, queueDone, total, queue.Count(j => j.Remaining > 0)));
        }
    }

    /// <summary>Progress and quality of the current craft (between crafts: the last one), plus condition, durability and CP.</summary>
    private void DrawCraft()
    {
        if (_executor.CurrentSettings is not { } settings)
            return;
        var state = _executor.CurrentState;
        var width = ImGui.GetContentRegionAvail().X;
        var h = Ui.S(18);
        ImGui.Spacing();
        var maxP = Math.Max(1, (int)settings.MaxProgress);
        Ui.Bar("craft.progress", Math.Min(1f, (float)state.Progress / maxP), new Vector2(width, h), Ui.ProgressBlue,
            string.Format(Loc.ProgressProgressWindow, state.Progress, settings.MaxProgress), _executor.InSynthesis);
        if (settings.MaxQuality > 0)
        {
            var q = Math.Min((int)state.Quality, (int)settings.MaxQuality);
            var pct = 100 * q / Math.Max(1, (int)settings.MaxQuality);
            Ui.Bar("craft.quality", (float)q / settings.MaxQuality, new Vector2(width, h), Ui.QualityGold,
                string.Format(Loc.QualityProgressWindow, q, settings.MaxQuality, pct), _executor.InSynthesis);
        }
        var cond = _executor.CurrentCondition;
        var condText = ConditionText(cond);
        var durText = string.Format(Loc.DurabilityProgressWindow, state.Durability, settings.MaxDurability);
        var cpText = string.Format(Loc.CPProgressWindow, state.Cp, settings.MaxCp);
        var gap = Ui.S(14);
        var natural = ImGui.GetTextLineHeight() + ImGui.GetStyle().ItemSpacing.X + ImGui.CalcTextSize(condText, false, -1f).X + gap +
                      ImGui.CalcTextSize(durText, false, -1f).X + gap + ImGui.CalcTextSize(cpText, false, -1f).X;
        Need(natural);
        Ui.Dot(ConditionColor(cond), cond != Condition.Normal && _executor.InSynthesis);
        ImGui.SameLine();
        ImGui.TextColored(ConditionColor(cond) with { W = 1 }, condText);
        ImGui.SameLine(0, gap);
        ImGui.TextColored(state.Durability <= 10 ? Ui.Bad : Ui.Muted, durText);
        if (natural <= width)
            ImGui.SameLine(0, gap); // otherwise CP goes to the next line
        ImGui.TextColored(Ui.Muted, cpText);
    }

    /// <summary>Handle to drag the panel (the empty parts of the panel can be dragged as well).</summary>
    private static void DrawGrip(float width, float height)
    {
        var pos = ImGui.GetCursorScreenPos();
        ImGui.InvisibleButton("##grip", new Vector2(width, height), ImGuiButtonFlags.None);
        var hovered = ImGui.IsItemHovered();
        if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 0f))
            ImGui.SetWindowPos(ImGui.GetWindowPos() + ImGui.GetIO().MouseDelta);
        if (hovered || ImGui.IsItemActive())
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);
        if (hovered)
            ImGui.SetTooltip(Loc.DragToMove);
        var size = Ui.IconSize(FontAwesomeIcon.ArrowsAlt);
        Ui.DrawIcon(ImGui.GetWindowDrawList(), pos + (new Vector2(width, height) - size) / 2, FontAwesomeIcon.ArrowsAlt,
            Ui.Col(hovered || ImGui.IsItemActive() ? Theme.Ink : Ui.Muted));
    }

    /// <summary>
    /// Countdown for the whole order (every craft, intermediate materials included): worked out from the rotation,
    /// corrected with every finished craft, ticking down in real time while MeisterCraft crafts.
    /// </summary>
    private void DrawCountdown(CraftJob job)
    {
        if (_executor.OrderTime(job) is not { } time)
            return;
        var now = DateTime.Now;
        var running = _executor.Running;
        var target = now + time.Left;
        var root = job.Root;
        if (root != _countdownOrder || !running || _shownEnd == default || Math.Abs((target - _shownEnd).TotalSeconds) > 20)
        {
            _shownEnd = target;
            _countdownOrder = root;
        }
        else
        {
            // a new estimate (after a craft) is taken over within a few seconds instead of jumping
            _shownEnd += TimeSpan.FromSeconds((target - _shownEnd).TotalSeconds * Math.Min(1f, ImGui.GetIO().DeltaTime * 0.6f));
        }
        var left = running ? _shownEnd - now : time.Left;
        if (left < TimeSpan.Zero)
            left = TimeSpan.Zero;
        var total = time.Taken + left;
        var perCraft = _executor.CraftSeconds(job);

        ImGui.Spacing();
        var width = ImGui.GetContentRegionAvail().X;
        var caption = running ? Loc.TimeLeft : Loc.TimeLeftPaused;
        var end = running ? string.Format(Loc.FinishAround, now + left) : "";
        var clock = Countdown(left);
        var dl = ImGui.GetWindowDrawList();

        // measure: the clock in its own (larger, sharp) font, everything else in the normal font and the icon font
        Vector2 clockSize;
        float clockAscent;
        using (_clockFont.Available ? _clockFont.Push() : null)
        {
            clockSize = ImGui.CalcTextSize(clock, false, -1f);
            clockAscent = ImGui.GetFont().Ascent;
        }
        var textAscent = ImGui.GetFont().Ascent;
        Vector2 iconSize;
        float iconAscent;
        using (Svc.PluginInterface.UiBuilder.IconFontHandle.Push())
        {
            iconSize = ImGui.CalcTextSize(FontAwesomeIcon.HourglassHalf.ToIconString(), false, -1f);
            iconAscent = ImGui.GetFont().Ascent;
        }
        var captionW = ImGui.CalcTextSize(caption, false, -1f).X;
        var endW = end.Length > 0 ? ImGui.CalcTextSize(end, false, -1f).X : 0;
        var gap = Ui.S(8);
        Need(iconSize.X + gap + captionW + gap + clockSize.X + (endW > 0 ? Ui.S(16) + endW : 0));

        // one row, everything on the baseline of the clock: icon, caption, clock, and the expected end on the right
        var origin = ImGui.GetCursorScreenPos();
        var rowH = Math.Max(clockSize.Y, ImGui.GetTextLineHeight());
        var baseline = origin.Y + Math.Max(clockAscent, textAscent);
        var x = origin.X;
        Ui.DrawIcon(dl, new Vector2(x, baseline - iconAscent), FontAwesomeIcon.HourglassHalf, Ui.Col(running ? Ui.Accent : Ui.Muted));
        x += iconSize.X + gap;
        dl.AddText(new Vector2(x, baseline - textAscent), Ui.Col(Ui.Muted), caption);
        x += captionW + gap;
        using (_clockFont.Available ? _clockFont.Push() : null)
            dl.AddText(new Vector2(x, baseline - clockAscent), Ui.Col(running ? Theme.Ink : Ui.Muted), clock);
        if (endW > 0)
            dl.AddText(new Vector2(origin.X + width - endW, baseline - textAscent), Ui.Col(Ui.Muted), end);
        ImGui.Dummy(new Vector2(width, rowH));
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(string.Format(Loc.AllCraftsIncludingComponents, time.Crafts) +
                             string.Format(Loc.AboutPerCraftBasedOnThe, Countdown(TimeSpan.FromSeconds(perCraft))));

        // how much of the order is behind us
        var f = total.TotalSeconds > 0 ? (float)(time.Taken.TotalSeconds / total.TotalSeconds) : 0f;
        var p = ImGui.GetCursorScreenPos();
        var h = Ui.S(4);
        var shown = Anim.To("progress.countdown", f, 4f, 0f);
        dl.AddRectFilled(p, p + new Vector2(width, h), Ui.Col(new Vector4(1, 1, 1, 0.08f)), h / 2);
        dl.AddRectFilled(p, p + new Vector2(Math.Max(h, width * shown), h), Ui.Col(Ui.Accent, 0.8f), h / 2);
        ImGui.Dummy(new Vector2(width, h));
        var detail = string.Format(Loc.CraftsEach, time.Crafts, Countdown(TimeSpan.FromSeconds(perCraft))) +
                     (time.Taken > TimeSpan.Zero ? string.Format(Loc.Elapsed, Countdown(time.Taken)) : "");
        Need(ImGui.CalcTextSize(detail, false, -1f).X);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
        ImGui.TextColored(Ui.Muted, detail);
        ImGui.PopTextWrapPos();
    }

    /// <summary>m:ss, or h:mm:ss from one hour.</summary>
    private static string Countdown(TimeSpan t)
    {
        if (t < TimeSpan.Zero)
            t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{(int)t.TotalMinutes}:{t.Seconds:00}";
    }

    /// <summary>m:ss,t (or h:mm:ss); without tenths for averages.</summary>
    private static string Clock(TimeSpan t, bool tenths = true)
    {
        if (t < TimeSpan.Zero)
            t = TimeSpan.Zero;
        if (t.TotalHours >= 1)
            return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
        return tenths ? $"{(int)t.TotalMinutes}:{t.Seconds:00},{t.Milliseconds / 100}" : $"{(int)t.TotalMinutes}:{t.Seconds:00}";
    }

    private void DrawStatus()
    {
        var width = ImGui.GetContentRegionAvail().X;
        if (_executor.LastError != null)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            ImGui.TextColored(Ui.Bad, _executor.LastError);
            ImGui.PopTextWrapPos();
            return;
        }
        var calc = _solver.Activity.Where(a => a.Elapsed.TotalSeconds > 0.3).Select(a => $"{a.Text} · {a.Elapsed.TotalSeconds:F1} s").FirstOrDefault();
        if (calc != null)
        {
            Ui.Spinner(ImGui.GetTextLineHeight() / 2, Ui.Accent);
            ImGui.SameLine();
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X);
            ImGui.TextColored(Ui.Accent, calc);
            ImGui.PopTextWrapPos();
            return;
        }
        if (_executor.Status.Length > 0)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            ImGui.TextColored(Ui.Muted, _executor.Status);
            ImGui.PopTextWrapPos();
        }
    }

    private void DrawNextActions(CraftJob job)
    {
        var size = Ui.S(26);
        var gap = Ui.S(4);
        var width = ImGui.GetContentRegionAvail().X;
        var count = Math.Max(1, (int)((width + gap) / (size + gap)));
        var next = _executor.InSynthesis && _executor.CurrentPlan is { } plan
            ? plan.Actions.Skip(_executor.CurrentPlanIndex).Take(count).ToList()
            : new List<CraftAction>();
        if (next.Count == 0)
        {
            // keep the panel's height steady between two crafts
            ImGui.Dummy(new Vector2(width, size));
            return;
        }
        var dl = ImGui.GetWindowDrawList();
        for (var i = 0; i < next.Count; i++)
        {
            if (i > 0)
                ImGui.SameLine(0, gap);
            var pos = ImGui.GetCursorScreenPos();
            Ui.GameIcon(GameData.ActionIcon(next[i], job.Recipe.JobId), size, i == 0 ? Ui.Accent : new Vector4(1, 1, 1, 0.1f));
            if (i == 0 && Anim.Enabled)
                dl.AddRect(pos - new Vector2(Ui.S(2), Ui.S(2)), pos + new Vector2(size + Ui.S(2), size + Ui.S(2)),
                    Ui.Col(Ui.Accent, 0.3f + 0.4f * Anim.Pulse(1.2f)), size * 0.22f, ImDrawFlags.None, Ui.S(2));
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip((i == 0 ? Loc.UpNext : $"+{i}: ") + GameData.ActionName(next[i], job.Recipe.JobId));
        }
    }

    private void DrawInfo(RunStats run)
    {
        ImGui.Spacing();
        var items = new List<(FontAwesomeIcon Icon, string Text, Vector4 Color, string Tooltip)>();
        AddBuff(items, ConsumableSlot.Food, _config.Food, FontAwesomeIcon.Utensils, Loc.FoodProgressWindow);
        AddBuff(items, ConsumableSlot.Potion, _config.Potion, FontAwesomeIcon.Flask, Loc.MedicineProgressWindow);
        var gear = GameUi.MinGearCondition();
        items.Add((FontAwesomeIcon.Wrench, $"{gear}%", gear <= _config.RepairThresholdPercent ? Ui.Bad : gear < 40 ? Ui.Warn : Ui.Muted,
            string.Format(Loc.LowestGearConditionDarkMatterFree, GameUi.DarkMatterCount, GameUi.FreeBagSlots)));
        if (run.QualityCount > 0)
            items.Add((FontAwesomeIcon.Star, $"{run.QualitySum / (float)run.QualityCount / 10f:F0}%", Ui.QualityGold, string.Format(Loc.AvgQualityAtTarget, run.AtTarget)));

        // natural widths; spread over the full width when they fit, otherwise wrap into a second line
        var gap = Ui.S(16);
        var widths = items.Select(it => Ui.IconSize(it.Icon).X + Ui.S(4) + ImGui.CalcTextSize(it.Text, false, -1f).X).ToList();
        var natural = widths.Sum() + gap * (items.Count - 1);
        Need(natural);
        var width = ImGui.GetContentRegionAvail().X;
        var start = ImGui.GetCursorPosX();
        var spread = natural <= width && items.Count > 1 ? (width - natural) / (items.Count - 1) : 0;
        var x = 0f;
        for (var i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                if (x + widths[i] > width + 0.5f)
                    x = 0; // next line
                else
                    ImGui.SameLine(start + x);
            }
            x += widths[i] + gap + spread;
            var (icon, text, color, tooltip) = items[i];
            ImGui.BeginGroup();
            Ui.Icon(icon, color);
            ImGui.SameLine(0, Ui.S(4));
            ImGui.TextColored(color == Ui.Muted ? Theme.Ink : color, text);
            ImGui.EndGroup();
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(tooltip);
        }
    }

    private void AddBuff(List<(FontAwesomeIcon, string, Vector4, string)> items, ConsumableSlot slot, ConsumableSetting setting, FontAwesomeIcon icon, string name)
    {
        var remaining = _consumables.RemainingSeconds(slot);
        if (!setting.IsSet && remaining == null)
            return;
        if (remaining == null)
        {
            items.Add((icon, "0:00", Ui.Bad, string.Format(Loc.InactiveWillUseBeforeTheNext, name)));
            return;
        }
        var r = remaining.Value;
        var text = r <= 0 ? Loc.Active : $"{(int)r / 60}:{(int)r % 60:00}";
        items.Add((icon, text, r <= _config.RefreshThresholdSeconds ? Ui.Warn : Ui.Good, string.Format(Loc.Left, name, text)));
    }

    private void DrawSummary(RunStats run)
    {
        var btn = ImGui.GetFrameHeight();
        var y = ImGui.GetCursorPosY();
        Ui.Icon(FontAwesomeIcon.Trophy, Ui.QualityGold);
        ImGui.SameLine();
        var nothing = run.Crafts == 0 && run.Failed == 0 && run.Skipped == 0;
        ImGui.TextColored(Ui.QualityGold, nothing ? Loc.NoOrders : run.FinishedAt != null ? Loc.DoneProgressWindow : Loc.Halted);
        ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - btn);
        ImGui.SetCursorPosY(y - (btn - ImGui.GetTextLineHeight()) / 2);
        if (Ui.IconButton("close", FontAwesomeIcon.Times, Loc.Close, Ui.Muted, btn))
            IsOpen = false;
        if (nothing)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X);
            ImGui.TextColored(Ui.Muted, Loc.StartAnOrderFromTheCrafting);
            ImGui.PopTextWrapPos();
            return;
        }
        var end = run.FinishedAt ?? DateTime.Now;
        ImGui.TextUnformatted(string.Format(Loc.CraftsIn, run.Crafts, Ui.Duration(end - run.StartedAt)));
        if (run.AverageCraftSeconds > 0)
            ImGui.TextColored(Ui.Muted, string.Format(Loc.AvgPerCraft, Clock(TimeSpan.FromSeconds(run.AverageCraftSeconds))));
        var quality = run.QualityCount > 0 ? run.QualitySum / (float)run.QualityCount / 10f : 0;
        ImGui.TextColored(Ui.Good, string.Format(Loc.AtTargetQuality, run.AtTarget) + (run.QualityCount > 0 ? string.Format(Loc.Avg, quality) : ""));
        if (run.Failed > 0)
            ImGui.TextColored(Ui.Bad, string.Format(Loc.FailedProgressWindowLabel, run.Failed));
        if (run.LastSkip != null)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X);
            ImGui.TextColored(Ui.Warn, string.Format(Loc.SkippedLast, run.Skipped, run.LastSkip));
            ImGui.PopTextWrapPos();
        }
        if (_executor.LastError != null)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X);
            ImGui.TextColored(Ui.Bad, _executor.LastError);
            ImGui.PopTextWrapPos();
        }
    }

    // ------------------------------------------------------------------ helpers

    public static string ConditionText(Condition c) => c switch
    {
        Condition.Normal => Loc.Normal,
        Condition.Good => Loc.Good,
        Condition.Excellent => Loc.Excellent,
        Condition.Poor => Loc.Poor,
        Condition.Centered => Loc.Centered,
        Condition.Sturdy => Loc.Sturdy,
        Condition.Pliant => Loc.Pliant,
        Condition.Malleable => Loc.Malleable,
        Condition.Primed => Loc.Primed,
        Condition.GoodOmen => Loc.GoodOmen,
        Condition.Robust => Loc.Robust,
        _ => c.ToString(),
    };

    public static Vector4 ConditionColor(Condition c) => c switch
    {
        Condition.Good => new Vector4(1f, 0.45f, 0.45f, 1f),
        Condition.Excellent => Ui.Lerp(new Vector4(1f, 0.5f, 0.9f, 1f), new Vector4(0.5f, 0.9f, 1f, 1f), Anim.Pulse(1.2f)),
        Condition.Poor => new Vector4(0.45f, 0.45f, 0.5f, 1f),
        Condition.Centered => new Vector4(1f, 0.9f, 0.35f, 1f),
        Condition.Sturdy => new Vector4(0.4f, 0.6f, 1f, 1f),
        Condition.Pliant => new Vector4(0.45f, 0.9f, 0.5f, 1f),
        Condition.Malleable => new Vector4(0.3f, 0.45f, 0.9f, 1f),
        Condition.Primed => new Vector4(0.75f, 0.5f, 1f, 1f),
        Condition.GoodOmen => new Vector4(1f, 0.65f, 0.3f, 1f),
        Condition.Robust => new Vector4(0.5f, 0.8f, 0.8f, 1f),
        _ => Ui.Muted,
    };
}
