using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Ipc;
using MeisterCraft.Crafting;
using MeisterCraft.Game;

namespace MeisterCraft.Ipc;

/// <summary>
/// ICE waits without a time limit in the steps of its hub round ("HubReturn": back to the hub, buying drones or shop
/// items, relic turn-in, repair, walking back to the crafting spot) and sometimes stays there for good. When ICE stays
/// in such a state for minutes while MeisterCraft has nothing to do, it is stopped and started again through ICE's own
/// IPC (what one would do by hand): stopping drops the stuck steps, starting checks everything afresh. At most a few
/// times in a row; a mission crafted in between counts as progress.
/// </summary>
public sealed class IceWatchdog
{
    /// <summary>ICE states that never take minutes when all goes well (crafting, gathering and waiting for missions can).</summary>
    private static readonly HashSet<string> WatchedStates =
        ["HubReturn", "RelicTurnin", "Repair", "Shopping", "Gambling", "ArtifactSearch", "Spiritbond", "TurninMission", "ScoreCheck", "Start", "GrabMission"];

    public const int MaxRestarts = 3;

    private readonly Configuration _config;
    private readonly CraftExecutor _executor;
    private readonly ArtisanIpcBridge _bridge;
    private readonly ICallGateSubscriber<bool> _isRunning;
    private readonly ICallGateSubscriber<string> _currentState;
    private readonly ICallGateSubscriber<object> _enable;
    private readonly ICallGateSubscriber<object> _disable;
    private DateTime _nextCheck;
    private DateTime _since = DateTime.Now;
    private DateTime? _enableAt;
    private DateTime _lastRestart;
    private bool _gaveUp;

    public IceWatchdog(Configuration config, CraftExecutor executor, ArtisanIpcBridge bridge)
    {
        _config = config;
        _executor = executor;
        _bridge = bridge;
        _isRunning = Svc.PluginInterface.GetIpcSubscriber<bool>("ICE.IsRunning");
        _currentState = Svc.PluginInterface.GetIpcSubscriber<string>("ICE.CurrentState");
        _enable = Svc.PluginInterface.GetIpcSubscriber<object>("ICE.Enable");
        _disable = Svc.PluginInterface.GetIpcSubscriber<object>("ICE.Disable");
    }

    /// <summary>ICE's state as ICE reports it (null if ICE or its IPC is not there).</summary>
    public string? State { get; private set; }

    public bool IceRunning { get; private set; }

    /// <summary>How long ICE has been in <see cref="State"/>.</summary>
    public TimeSpan StateFor => DateTime.Now - _since;

    /// <summary>Restarts in a row without a crafted mission in between.</summary>
    public int Restarts { get; private set; }

    public bool IsWatched => State != null && WatchedStates.Contains(State);

    /// <summary>Call on every framework update; checks once a second.</summary>
    public void Update()
    {
        var now = DateTime.Now;
        if (now < _nextCheck)
            return;
        _nextCheck = now.AddSeconds(1);

        // second half of a restart: start ICE again a few seconds after stopping it
        if (_enableAt is { } at)
        {
            if (now >= at)
            {
                _enableAt = null;
                Invoke(_enable, "Enable");
            }
            return;
        }

        string state;
        try
        {
            IceRunning = _isRunning.InvokeFunc();
            state = _currentState.InvokeFunc();
        }
        catch (Exception)
        {
            State = null; // ICE not loaded (or an ICE without this IPC)
            IceRunning = false;
            return;
        }

        // a mission crafted since the last restart: ICE moves on, the count starts again
        if (_bridge.LastCraftItem > _lastRestart)
            Restarts = 0;
        if (state != State || !IceRunning || _executor.IsBusy)
        {
            if (state != State)
                _gaveUp = false;
            State = state;
            _since = now;
            if (!IceRunning)
                Restarts = 0;
            return;
        }
        if (!_config.IceWatchdog || !_bridge.Active || !WatchedStates.Contains(state))
            return;
        if (now - _since < TimeSpan.FromMinutes(Math.Clamp(_config.IceWatchdogMinutes, 1, 60)))
            return;

        if (Restarts >= MaxRestarts)
        {
            if (!_gaveUp)
            {
                _gaveUp = true;
                Svc.Log.Warning($"[ICE-Wächter] ICE hängt weiterhin in „{state}“ – {MaxRestarts} Neustarts haben nicht geholfen.");
                Svc.Chat.PrintError($"[MeisterCraft] ICE hängt weiterhin in „{state}“, auch nach {MaxRestarts} Neustarts. Bitte in ICE nachsehen.");
            }
            return;
        }
        // ICE takes the job worn at its start as the crafting job, and a restart during a teleport or a fight helps nobody
        var stats = PlayerStats.Current(_config);
        if (stats == null || !stats.IsCrafter || Svc.Condition[ConditionFlag.BetweenAreas] || Svc.Condition[ConditionFlag.BetweenAreas51] ||
            Svc.Condition[ConditionFlag.Casting] || Svc.Condition[ConditionFlag.InCombat] || Svc.Condition[ConditionFlag.OccupiedInCutSceneEvent])
            return;

        Restarts++;
        _lastRestart = now;
        var stuck = now - _since;
        _since = now;
        Svc.Log.Info($"[ICE-Wächter] ICE hing {stuck.TotalMinutes:F1} min in „{state}“ – Neustart {Restarts}/{MaxRestarts}.");
        if (_config.ChatMessages)
            Svc.Chat.Print($"[MeisterCraft] ICE hing {(int)stuck.TotalMinutes} min in „{state}“ – wird neu gestartet ({Restarts}/{MaxRestarts}).");
        if (Invoke(_disable, "Disable"))
            _enableAt = now.AddSeconds(3);
    }

    private static bool Invoke(ICallGateSubscriber<object> action, string name)
    {
        try
        {
            action.InvokeAction();
            return true;
        }
        catch (Exception e)
        {
            Svc.Log.Warning($"[ICE-Wächter] ICE.{name} ging nicht: {e.Message}");
            return false;
        }
    }
}
