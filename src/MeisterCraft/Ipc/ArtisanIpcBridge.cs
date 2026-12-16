using Dalamud.Plugin.Ipc;
using MeisterCraft.Crafting;
using MeisterCraft.Game;

namespace MeisterCraft.Ipc;

/// <summary>
/// Ice's Cosmic Exploration (ICE) crafts through Artisan's IPC ("Artisan.CraftItem", "Artisan.IsBusy", ...).
/// When Artisan itself is not loaded, MeisterCraft offers the same IPC so ICE uses MeisterCraft's solver instead.
/// Only names and signatures are shared; the behaviour is MeisterCraft's own.
/// </summary>
public sealed class ArtisanIpcBridge : IDisposable
{
    private readonly CraftExecutor _executor;
    private readonly ConsumableManager _consumables;
    private readonly SolverService _solver;
    private readonly List<Action> _unregister = new();

    public ArtisanIpcBridge(CraftExecutor executor, ConsumableManager consumables, SolverService solver)
    {
        _executor = executor;
        _consumables = consumables;
        _solver = solver;
    }

    public bool Active { get; private set; }
    private Func<string> _status = () => Loc.InactiveArtisanIpcBridge;
    public string StatusText => _status();
    public DateTime LastCall { get; private set; }
    public string LastCallText { get; private set; } = "";

    /// <summary>When ICE last ordered a craft.</summary>
    public DateTime LastCraftItem { get; private set; }

    /// <summary>When ICE last asked whether MeisterCraft is busy (it asks all the time while it runs).</summary>
    public DateTime LastBusyQuery { get; private set; }

    private bool? _lastBusy;

    public static bool IsArtisanLoaded =>
        Svc.PluginInterface.InstalledPlugins.Any(p => p.InternalName == "Artisan" && p.IsLoaded);

    public static bool IsIceLoaded =>
        Svc.PluginInterface.InstalledPlugins.Any(p => p.InternalName is "ICE" or "IceCosmicExploration" && p.IsLoaded) ||
        Svc.PluginInterface.InstalledPlugins.Any(p => p.Name.Contains("Cosmic Exploration", StringComparison.OrdinalIgnoreCase) && p.IsLoaded);

    private bool _failed;

    /// <summary>Registers the IPC if allowed. Safe to call repeatedly; after a failure only <paramref name="force"/> retries.</summary>
    public void Refresh(bool enabled, bool force = false)
    {
        if (force)
            _failed = false;
        if (!enabled)
        {
            Unregister();
            _status = () => Loc.Off;
            return;
        }
        if (IsArtisanLoaded)
        {
            Unregister();
            _status = () => Loc.ArtisanActive;
            return;
        }
        if (Active || _failed)
            return;
        try
        {
            Register();
            Active = true;
            _status = () => Loc.IceConnectedStatus;
        }
        catch (Exception e)
        {
            Unregister();
            _failed = true;
            var detail = e.Message;
            _status = () => string.Format(Loc.ErrorDetail, detail);
            Svc.Log.Warning(e, Loc.CouldNotRegisterArtisanIPC);
        }
    }

    private void Note(string text, bool important = false)
    {
        LastCall = DateTime.Now;
        LastCallText = text;
        if (important)
            Svc.Log.Info($"[IPC] {text}");
        else
            Svc.Log.Debug($"[IPC] {text}");
    }

    private void Func<TRet>(string name, Func<TRet> func)
    {
        var p = Svc.PluginInterface.GetIpcProvider<TRet>("Artisan." + name);
        p.RegisterFunc(func);
        _unregister.Add(p.UnregisterFunc);
    }

    private void Act(string name, Action action)
    {
        var p = Svc.PluginInterface.GetIpcProvider<object>("Artisan." + name);
        p.RegisterAction(action);
        _unregister.Add(p.UnregisterAction);
    }

    private void Act<T1>(string name, Action<T1> action)
    {
        var p = Svc.PluginInterface.GetIpcProvider<T1, object>("Artisan." + name);
        p.RegisterAction(action);
        _unregister.Add(p.UnregisterAction);
    }

    private void Act<T1, T2>(string name, Action<T1, T2> action)
    {
        var p = Svc.PluginInterface.GetIpcProvider<T1, T2, object>("Artisan." + name);
        p.RegisterAction(action);
        _unregister.Add(p.UnregisterAction);
    }

    private void Act<T1, T2, T3>(string name, Action<T1, T2, T3> action)
    {
        var p = Svc.PluginInterface.GetIpcProvider<T1, T2, T3, object>("Artisan." + name);
        p.RegisterAction(action);
        _unregister.Add(p.UnregisterAction);
    }

    private void Act<T1, T2, T3, T4>(string name, Action<T1, T2, T3, T4> action)
    {
        var p = Svc.PluginInterface.GetIpcProvider<T1, T2, T3, T4, object>("Artisan." + name);
        p.RegisterAction(action);
        _unregister.Add(p.UnregisterAction);
    }

    private void Act<T1, T2, T3, T4, T5>(string name, Action<T1, T2, T3, T4, T5> action)
    {
        var p = Svc.PluginInterface.GetIpcProvider<T1, T2, T3, T4, T5, object>("Artisan." + name);
        p.RegisterAction(action);
        _unregister.Add(p.UnregisterAction);
    }

    private void Register()
    {
        // state
        Func("IsBusy", () =>
        {
            // ICE waits without a time limit while this is true: every change goes to the log, so a stalled run shows
            // whether MeisterCraft still reported "busy"
            var busy = _executor.IsBusy;
            LastBusyQuery = DateTime.Now;
            if (busy != _lastBusy)
            {
                _lastBusy = busy;
                Svc.Log.Info(string.Format(Loc.IPCIsBusyPhaseCraftsLeft, busy, _executor.Phase, _executor.RemainingCrafts));
            }
            return busy;
        });
        Func("GetEnduranceStatus", () => false);
        Act<bool>("SetEnduranceStatus", on => Note(string.Format(Loc.SetEnduranceStatusIgnored, on), true));
        Func("IsListRunning", () => false);
        Func("IsListPaused", () => false);
        Act<bool>("SetListPause", _ => { });
        Func("GetStopRequest", () => _executor.StopRequested);
        Act<bool>("SetStopRequest", stop =>
        {
            Note($"SetStopRequest({stop})", true);
            _executor.RequestStop(stop);
        });

        // crafting
        Act<ushort, int>("CraftItem", (recipeId, amount) =>
        {
            Note($"CraftItem({recipeId}, {amount})", true);
            LastCraftItem = DateTime.Now;
            _executor.EnqueueForIce(recipeId, amount);
        });
        Act<ushort, uint, uint, uint, uint>("AssignRecipie", (_, _, _, _, _) => { });

        // solver choice per recipe: "Progress Only" (ICE leveling) finishes without quality, everything else = MeisterCraft
        Act<uint, string, bool>("ChangeSolver", (recipeId, solverName, _) =>
        {
            Note($"ChangeSolver({recipeId}, {solverName})");
            lock (_solver.ProgressOnlyRecipes)
            {
                if (solverName.Contains("Progress Only", StringComparison.OrdinalIgnoreCase))
                    _solver.ProgressOnlyRecipes.Add(recipeId);
                else
                    _solver.ProgressOnlyRecipes.Remove(recipeId);
            }
        });
        Act<uint>("SetTempSolverBackToNormal", recipeId =>
        {
            lock (_solver.ProgressOnlyRecipes)
                _solver.ProgressOnlyRecipes.Remove(recipeId);
        });

        // consumables per recipe
        Act<uint, uint, bool, bool>("ChangeFood", (recipeId, itemId, hq, _) => _consumables.SetOverride(ConsumableSlot.Food, recipeId, itemId, hq));
        Act<uint, uint, bool, bool>("ChangePotion", (recipeId, itemId, hq, _) => _consumables.SetOverride(ConsumableSlot.Potion, recipeId, itemId, hq));
        Act<uint, uint, bool>("ChangeManual", (recipeId, itemId, _) => _consumables.SetOverride(ConsumableSlot.Manual, recipeId, itemId, false));
        Act<uint, uint, bool>("ChangeSquadronManual", (recipeId, itemId, _) => _consumables.SetOverride(ConsumableSlot.SquadronManual, recipeId, itemId, false));
        Act<uint>("SetTempFoodBackToNormal", recipeId => _consumables.ClearOverride(ConsumableSlot.Food, recipeId));
        Act<uint>("SetTempPotionBackToNormal", recipeId => _consumables.ClearOverride(ConsumableSlot.Potion, recipeId));
        Act<uint>("SetTempManualBackToNormal", recipeId => _consumables.ClearOverride(ConsumableSlot.Manual, recipeId));
        Act<uint>("SetTempSquadronManualBackToNormal", recipeId => _consumables.ClearOverride(ConsumableSlot.SquadronManual, recipeId));

        // expert/standard solver tuning of Artisan: not needed, MeisterCraft always solves exactly
        foreach (var name in new[] { "ChangeExpertProfileID", "ChangeExpertMaxSteadyUses", "ChangeExpertMaxMaterialMiracleUses", "ChangeExpertMinimumStepsBeforeMiracle" })
            Act<uint, uint, bool>(name, (_, _, _) => { });
        foreach (var name in new[] { "SetTempExpertProfileIDBackToNormal", "SetTempExpertMaxSteadyUsesBackToNormal", "SetTempExpertMaxMaterialMiracleUsesBackToNormal", "SetTempExpertMinimumStepsBeforeMiracleBackToNormal" })
            Act<uint>(name, _ => { });
        foreach (var name in new[] { "ChangeStandardMaxMaterialMiracleUses", "ChangeStandardMinimumStepsBeforeMiracle" })
            Act<uint, bool>(name, (_, _) => { });
        foreach (var name in new[] { "SetTempStandardMaxMaterialMiracleUsesBackToNormal", "SetTempStandardMinimumStepsBeforeMiracleBackToNormal" })
            Act(name, () => { });

        Func("ReturnMacroInfo", () => new List<(string, int)>());
    }

    private void Unregister()
    {
        // Dalamud keeps one handler per name, and unregistering empties it whoever registered last. Once Artisan is
        // loaded the names are Artisan's: only forget ours.
        if (!IsArtisanLoaded)
        {
            foreach (var u in _unregister)
            {
                try
                {
                    u();
                }
                catch
                {
                    // ignore
                }
            }
        }
        _unregister.Clear();
        Active = false;
    }

    public void Dispose() => Unregister();
}
