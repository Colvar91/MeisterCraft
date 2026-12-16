using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using MeisterCraft.Crafting;
using MeisterCraft.Data;
using MeisterCraft.Game;
using MeisterCraft.Ipc;
using MeisterCraft.Windows;

namespace MeisterCraft;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/meistercraft";
    private const string CommandShort = "/mcraft";

    private readonly Configuration _config;
    private readonly SolverService _solver;
    private readonly ConsumableManager _consumables;
    private readonly CraftExecutor _executor;
    private readonly ArtisanIpcBridge _ipc;
    private readonly RotationBatch _batch;
    private readonly IceWatchdog _iceWatchdog;
    private readonly WindowSystem _windows = new("MeisterCraft");
    private readonly MainWindow _mainWindow;
    private readonly ProgressWindow _progressWindow;
    private readonly SettingsWindow _settingsWindow;
    private readonly RecipeLogOverlay _recipeLogOverlay;
    private readonly ShutdownWindow _shutdown;
    private DateTime _nextIpcCheck;
    private bool _wasRunning;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Svc>();
        _config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        _solver = new SolverService(_config);
        _solver.UsePlanFile(Path.Combine(pluginInterface.GetPluginConfigDirectory(), "rotations.json"));
        _consumables = new ConsumableManager(_config);
        _executor = new CraftExecutor(_config, _solver, _consumables);
        _ipc = new ArtisanIpcBridge(_executor, _consumables, _solver);
        _batch = new RotationBatch(_config, _solver, _executor, _consumables);
        _iceWatchdog = new IceWatchdog(_config, _executor, _ipc);
        Anim.Enabled = _config.Animations;
        Ui.Accent = Ui.Accents[Math.Clamp(_config.AccentIndex, 0, Ui.Accents.Length - 1)].Color;
        _shutdown = new ShutdownWindow(_executor);
        _progressWindow = new ProgressWindow(_config, _executor, _solver, _consumables, () => _mainWindow!.IsOpen = true, _shutdown);
        _settingsWindow = new SettingsWindow(new SettingsPanel("window", _config, _solver, _ipc, _iceWatchdog, _batch));
        _mainWindow = new MainWindow(_config, _solver, _executor, _consumables, _ipc, new ConsumablesPanel(_config, _consumables),
            new SettingsPanel("main", _config, _solver, _ipc, _iceWatchdog, _batch), () => _progressWindow.IsOpen = true);
        _windows.AddWindow(_mainWindow);
        _windows.AddWindow(_progressWindow);
        _windows.AddWindow(_settingsWindow);
        _recipeLogOverlay = new RecipeLogOverlay(_config, _executor, () => _mainWindow!.IsOpen = true, () => _progressWindow.IsOpen = true,
            () => _progressWindow.IsOpen, _shutdown);
        _windows.AddWindow(_recipeLogOverlay);
        _windows.AddWindow(_shutdown);

        var help = new CommandInfo(OnCommand)
        {
            HelpMessage = "Öffnet MeisterCraft. Unterbefehle: stop (anhalten), pause (nach diesem Craft pausieren), start (fortsetzen), clear (Warteschlange leeren), " +
                          "craft <Anzahl> (gewähltes Rezept aus dem Rezeptbuch craften), mission (aktive Cosmic-Mission abarbeiten), " +
                          "progress (Fortschrittsfenster), settings (Einstellungen).",
        };
        Svc.Commands.AddHandler(Command, help);
        Svc.Commands.AddHandler(CommandShort, new CommandInfo(OnCommand) { HelpMessage = $"Kurzform von {Command}." });

        pluginInterface.UiBuilder.Draw += _windows.Draw;
        pluginInterface.UiBuilder.OpenMainUi += ToggleMain;
        pluginInterface.UiBuilder.OpenConfigUi += ToggleSettings;
        Svc.Framework.Update += OnFrameworkUpdate;
        _ipc.Refresh(_config.ArtisanIpcBridge);

        // load the big lists (recipes, Cosmic missions, consumables) in the background
        Task.Run(() =>
        {
            try
            {
                GameData.AllRecipes();
                GameData.Consumables();
                CosmicData.Missions();
            }
            catch (Exception e)
            {
                Svc.Log.Warning(e, "Vorladen der Spieldaten fehlgeschlagen");
            }
        });
    }

    private void ToggleMain() => _mainWindow.Toggle();

    private void ToggleSettings() => _settingsWindow.Toggle();

    private void OnFrameworkUpdate(Dalamud.Plugin.Services.IFramework framework)
    {
        // open the progress window when a run starts (also when ICE starts crafting)
        if (_executor.Running && !_wasRunning && _config.ShowProgressWindow)
            _progressWindow.IsOpen = true;
        _wasRunning = _executor.Running;
        _batch.Update();
        _iceWatchdog.Update();

        // Artisan may be enabled/disabled at any time: keep the IPC bridge in step
        if (DateTime.Now < _nextIpcCheck)
            return;
        _nextIpcCheck = DateTime.Now.AddSeconds(5);
        if (_config.ArtisanIpcBridge && (_ipc.Active == ArtisanIpcBridge.IsArtisanLoaded))
            _ipc.Refresh(true);
    }

    private void OnCommand(string command, string args)
    {
        var parts = args.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var sub = parts.Length > 0 ? parts[0].ToLowerInvariant() : "";
        switch (sub)
        {
            case "":
                ToggleMain();
                break;
            case "stop":
                _shutdown.Cancel();
                _executor.Stop();
                break;
            case "start":
                _executor.Start();
                break;
            case "pause":
                _executor.PauseAfterCurrentCraft();
                break;
            case "progress":
                _progressWindow.Toggle();
                break;
            case "settings":
            case "config":
                ToggleSettings();
                break;
            case "clear":
                _executor.Stop(true);
                break;
            case "craft":
            {
                var count = parts.Length > 1 && int.TryParse(parts[1], out var n) ? Math.Max(1, n) : 1;
                var recipeId = GameUi.SelectedRecipeId;
                if (recipeId == 0)
                {
                    Svc.Chat.PrintError("[MeisterCraft] Kein Rezept im Rezeptbuch ausgewählt.");
                    break;
                }
                _executor.Enqueue(recipeId, count, JobOrigin.Manual);
                break;
            }
            case "mission":
            {
                var mission = CosmicData.GetMission(CosmicData.CurrentMissionId);
                if (mission == null)
                {
                    Svc.Chat.PrintError("[MeisterCraft] Keine Cosmic-Mission aktiv.");
                    break;
                }
                foreach (var c in mission.Crafts.Where(c => c.IsMain))
                {
                    var r = GameData.GetRecipe(c.RecipeId);
                    if (r == null)
                        continue;
                    var missing = c.Quantity - GameUi.ItemCountAny(r.ItemId);
                    if (missing > 0)
                        _executor.Enqueue(c.RecipeId, (missing + r.AmountResult - 1) / r.AmountResult, JobOrigin.Mission, start: false);
                }
                _executor.Start();
                break;
            }
            default:
                Svc.Chat.PrintError($"[MeisterCraft] Unbekannter Befehl „{sub}“. Möglich: stop, pause, start, clear, craft <Anzahl>, mission, progress, settings.");
                break;
        }
    }

    public void Dispose()
    {
        Svc.Framework.Update -= OnFrameworkUpdate;
        Svc.PluginInterface.UiBuilder.Draw -= _windows.Draw;
        Svc.PluginInterface.UiBuilder.OpenMainUi -= ToggleMain;
        Svc.PluginInterface.UiBuilder.OpenConfigUi -= ToggleSettings;
        Svc.Commands.RemoveHandler(Command);
        Svc.Commands.RemoveHandler(CommandShort);
        _windows.RemoveAllWindows();
        _mainWindow.Dispose();
        _progressWindow.Dispose();
        _shutdown.Dispose();
        _executor.Stop();
        _batch.Dispose();
        _ipc.Dispose();
        _executor.Dispose();
        _solver.Dispose();
    }
}
