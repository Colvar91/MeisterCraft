using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using MeisterCraft.Crafting;
using MeisterCraft.Game;

namespace MeisterCraft.Windows;

/// <summary>
/// "Exit the game when all crafts are done". Armed by a switch (not saved: it applies to the current orders only).
/// When the last order is finished, a 30 s countdown with "Cancel" starts and the crafting log is closed right away;
/// after the countdown the game's own "Exit Game" command is used, including its confirmation dialog. Nothing happens when the run stops
/// early (error, stop, pause) or when ICE is driving the crafts.
/// </summary>
public sealed class ShutdownWindow : Window, IDisposable
{
    private const int CountdownSeconds = 30;

    private enum Phase { Idle, Countdown, LeavingCraft, Exiting }

    private readonly CraftExecutor _executor;
    private Theme.Pushed _theme;
    private Phase _phase = Phase.Idle;
    private bool _armed;
    private bool _sawRun;
    private bool _iceInRun;
    private DateTime _phaseStarted;
    private DateTime _lastTry;
    private DateTime _exitRequestedAt;
    private int _exitTries;

    public ShutdownWindow(CraftExecutor executor)
        : base("MeisterCraft – Spiel beenden###MeisterCraftShutdown",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.AlwaysAutoResize |
            ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoMove)
    {
        _executor = executor;
        RespectCloseHotkey = false;
        ShowCloseButton = false;
        AllowPinning = false;
        AllowClickthrough = false;
        IsOpen = true;
        Svc.Framework.Update += OnUpdate;
    }

    public void Dispose() => Svc.Framework.Update -= OnUpdate;

    /// <summary>Exit the game after all current orders are done.</summary>
    public bool Armed
    {
        get => _armed;
        set
        {
            if (_armed == value)
                return;
            _armed = value;
            if (!value)
                Cancel(false);
            else
            {
                _sawRun = _executor.Running;
                _iceInRun = false;
                Chat("Das Spiel wird beendet, sobald alle Crafts abgeschlossen sind.");
            }
        }
    }

    /// <summary>True while the countdown runs or the game is being closed.</summary>
    public bool Busy => _phase != Phase.Idle;

    /// <summary>Stops the countdown / exit and disarms.</summary>
    public void Cancel(bool announce = true)
    {
        var wasBusy = Busy;
        _phase = Phase.Idle;
        _armed = false;
        if (announce && wasBusy)
            Chat("Beenden des Spiels abgebrochen.");
    }

    // ------------------------------------------------------------------ logic (runs every frame, also with hidden UI)

    private void OnUpdate(Dalamud.Plugin.Services.IFramework framework)
    {
        // new orders during the countdown: stay armed and exit after those instead
        if (_phase != Phase.Idle && _executor.Running)
        {
            _phase = Phase.Idle;
            _sawRun = true;
            _iceInRun = false;
            Chat("Neue Aufträge: Countdown abgebrochen. Das Spiel wird beendet, wenn auch diese fertig sind.");
        }
        switch (_phase)
        {
            case Phase.Idle:
                WatchRun();
                break;
            case Phase.Countdown:
                // close the crafting log right away, not only when the countdown has run out
                InCraftingStance(closeLog: true);
                if ((DateTime.Now - _phaseStarted).TotalSeconds >= CountdownSeconds)
                    Begin(Phase.LeavingCraft);
                break;
            case Phase.LeavingCraft:
                LeaveCrafting();
                break;
            case Phase.Exiting:
                Exit();
                break;
        }
    }

    private void WatchRun()
    {
        if (!_armed)
            return;
        if (_executor.Running)
        {
            _sawRun = true;
            if (_executor.Queue.Any(j => j.Origin == JobOrigin.Ice))
                _iceInRun = true;
            return;
        }
        if (!_sawRun)
            return;

        // the run is over: only a complete run closes the game
        _sawRun = false;
        if (_executor.CurrentJob == null && _executor.Run.Skipped > 0)
        {
            Chat("Nicht alle Aufträge wurden erledigt (übersprungen), das Spiel wird nicht beendet.");
            return;
        }
        if (_executor.CurrentJob != null || _executor.Run.FinishedAt == null || _executor.LastError != null)
        {
            Chat("Auftrag angehalten, das Spiel wird nicht beendet. Geht es weiter und wird alles fertig, wird es danach beendet.");
            return;
        }
        if (_iceInRun)
        {
            _armed = false;
            Chat("ICE steuert das Craften: Das Spiel wird nicht beendet.");
            return;
        }
        Anim.Set("bar.shutdown", 1f);
        Begin(Phase.Countdown);
        Chat($"Alle Crafts abgeschlossen. Das Spiel wird in {CountdownSeconds} s beendet. Abbrechen: Knopf im Fenster oder /mcraft stop");
    }

    /// <summary>True while the character is still in the crafting stance; closes the crafting log (once a second) if asked.</summary>
    private bool InCraftingStance(bool closeLog)
    {
        if (!Svc.Condition[ConditionFlag.Crafting] && !Svc.Condition[ConditionFlag.PreparingToCraft] && !Svc.Condition[ConditionFlag.ExecutingCraftingAction])
            return false;
        if (closeLog && (DateTime.Now - _lastTry).TotalSeconds >= 1)
        {
            _lastTry = DateTime.Now;
            GameUi.CloseCraftingLog();
        }
        return true;
    }

    private void LeaveCrafting()
    {
        // leave the crafting stance first (normally already done during the countdown)
        if (InCraftingStance(closeLog: true))
        {
            if ((DateTime.Now - _phaseStarted).TotalSeconds > 20)
            {
                Chat("Das Rezeptbuch ließ sich nicht schließen: Das Spiel wird nicht beendet.", true);
                Cancel(false);
            }
            return;
        }
        Begin(Phase.Exiting);
        _exitTries = 0;
        _exitRequestedAt = DateTime.MinValue;
    }

    private void Exit()
    {
        // the game asks "exit the game?": confirm only shortly after our own request
        if ((DateTime.Now - _exitRequestedAt).TotalSeconds < 5 && GameUi.IsReady("SelectYesno"))
        {
            GameUi.ConfirmYesNo();
            Chat("Spiel wird beendet");
            _phase = Phase.Idle;
            _armed = false;
            return;
        }
        if ((DateTime.Now - _exitRequestedAt).TotalSeconds < 5)
            return;
        // another question is open: its "Yes" must not be mistaken for the exit confirmation
        if (GameUi.IsReady("SelectYesno"))
            return;
        if (++_exitTries > 3)
        {
            Chat("Das Spiel hat das Beenden nicht bestätigt. Bitte von Hand beenden.", true);
            Cancel(false);
            return;
        }
        GameUi.RequestExitGame();
        _exitRequestedAt = DateTime.Now;
    }

    private void Begin(Phase phase)
    {
        _phase = phase;
        _phaseStarted = DateTime.Now;
        _lastTry = DateTime.MinValue;
    }

    private static void Chat(string text, bool error = false)
    {
        if (error)
            Svc.Chat.PrintError("[MeisterCraft] " + text);
        else
            Svc.Chat.Print("[MeisterCraft] " + text);
    }

    // ------------------------------------------------------------------ countdown window

    public override bool DrawConditions() => _phase != Phase.Idle;

    public override void PreDraw()
    {
        _theme = Theme.Push();
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.Pos + new Vector2(viewport.Size.X / 2, viewport.Size.Y * 0.22f), ImGuiCond.Always, new Vector2(0.5f, 0));
        ImGui.SetNextWindowSizeConstraints(new Vector2(Ui.S(340), 0), new Vector2(Ui.S(340), viewport.Size.Y));
    }

    public override void PostDraw() => Theme.Pop(_theme);

    public override void Draw()
    {
        var full = ImGui.GetContentRegionAvail().X;
        Ui.Icon(FontAwesomeIcon.PowerOff, Ui.Warn);
        ImGui.SameLine();
        ImGui.TextColored(Ui.Warn, "Alle Crafts abgeschlossen");
        ImGui.Spacing();
        if (_phase == Phase.Countdown)
        {
            var left = Math.Max(0, CountdownSeconds - (DateTime.Now - _phaseStarted).TotalSeconds);
            ImGui.TextUnformatted($"Das Spiel wird in {Math.Ceiling(left):F0} s beendet.");
            Ui.Bar("shutdown", (float)(left / CountdownSeconds), new Vector2(full, Ui.S(10)), Ui.Warn, "");
        }
        else
        {
            Ui.Spinner(ImGui.GetTextLineHeight() / 2, Ui.Warn);
            ImGui.SameLine();
            ImGui.TextUnformatted(_phase == Phase.LeavingCraft ? "Schließe das Rezeptbuch" : "Beende das Spiel");
        }
        ImGui.Spacing();
        var half = (full - Ui.S(8)) / 2;
        if (Ui.Button("Abbrechen##cancel", Ui.Good, _phase == Phase.Countdown ? half : full, FontAwesomeIcon.Times))
            Cancel();
        if (_phase == Phase.Countdown)
        {
            ImGui.SameLine(0, Ui.S(8));
            if (Ui.Button("Jetzt beenden##now", Ui.Bad, half, FontAwesomeIcon.PowerOff))
                Begin(Phase.LeavingCraft);
        }
    }
}
