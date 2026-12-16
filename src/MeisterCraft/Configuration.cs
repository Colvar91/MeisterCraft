using Dalamud.Configuration;

namespace MeisterCraft;

public enum AutoToggle
{
    Auto,
    On,
    Off,
}

/// <summary>One configured consumable (food, potion, manual, squadron manual).</summary>
[Serializable]
public sealed class ConsumableSetting
{
    public uint ItemId { get; set; }
    public bool Hq { get; set; }

    public bool IsSet => ItemId != 0;

    public ConsumableSetting Clone() => new() { ItemId = ItemId, Hq = Hq };
}

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public UiLanguage Language { get; set; } = UiLanguage.Auto;

    // ---------------- consumables
    public ConsumableSetting Food { get; set; } = new();
    public ConsumableSetting Potion { get; set; } = new();
    public ConsumableSetting Manual { get; set; } = new();
    public ConsumableSetting SquadronManual { get; set; } = new();

    /// <summary>Use a consumable again when its buff has less than this many seconds left (checked before every craft).</summary>
    public int RefreshThresholdSeconds { get; set; } = 60;

    /// <summary>Continue crafting when a configured consumable is not in the inventory (otherwise stop).</summary>
    public bool ContinueWithoutConsumables { get; set; } = true;

    // ---------------- solver
    /// <summary>0 = automatic (all logical processors minus one).</summary>
    public int SolverThreads { get; set; }

    /// <summary>Works out the next decision for every possible condition while an action's animation plays.</summary>
    public bool LookAhead { get; set; } = true;

    /// <summary>Solves the next queued job's rotation in the background while the current job crafts.</summary>
    public bool PrecomputeNextJob { get; set; } = true;

    public AutoToggle Specialist { get; set; } = AutoToggle.Auto;
    public AutoToggle SplendorousTool { get; set; } = AutoToggle.Auto;

    /// <summary>
    /// Measured in game per main-hand item: does "Good" give +75 % quality (true) or +50 % (false)? Wins over the guess
    /// from the item when <see cref="SplendorousTool"/> is automatic.
    /// </summary>
    public Dictionary<uint, bool> GoodBonusByTool { get; set; } = new();

    /// <summary>Allow Heart and Soul / Quick Innovation (specialist only).</summary>
    public bool UseSpecialistActions { get; set; } = true;

    /// <summary>Allow Trained Eye on low-level recipes.</summary>
    public bool UseTrainedEye { get; set; } = true;

    // ---------------- execution
    /// <summary>Craft missing intermediate materials (sub-recipes) automatically before the main craft.</summary>
    public bool CraftIntermediates { get; set; } = true;

    /// <summary>Additional delay after every crafting action (milliseconds).</summary>
    public int ActionDelayMs { get; set; } = 150;

    /// <summary>Switch to a gearset of the recipe's job automatically.</summary>
    public bool AutoSwitchGearset { get; set; } = true;

    /// <summary>Print progress messages to the chat.</summary>
    public bool ChatMessages { get; set; } = true;

    /// <summary>Provide Artisan's IPC (for ICE) when Artisan itself is not loaded.</summary>
    public bool ArtisanIpcBridge { get; set; } = true;

    /// <summary>Stop and start ICE again when it hangs in a step of its hub round (see IceWatchdog).</summary>
    public bool IceWatchdog { get; set; } = true;

    /// <summary>Minutes ICE may stay in such a step before it is started again.</summary>
    public int IceWatchdogMinutes { get; set; } = 4;

    // ---------------- big orders
    /// <summary>Repair the equipped gear with Dark Matter when an item drops to this condition (percent).</summary>
    public bool AutoRepair { get; set; } = true;
    public int RepairThresholdPercent { get; set; } = 10;

    /// <summary>Stop when the gear needs repair but cannot be repaired (no Dark Matter, level too low).</summary>
    public bool StopWhenRepairFails { get; set; } = true;

    /// <summary>Stop when the inventory has no free slot left.</summary>
    public bool StopWhenInventoryFull { get; set; } = true;

    /// <summary>Bulk order input counts items (true) or crafts (false).</summary>
    public bool OrderInItems { get; set; } = true;

    // ---------------- appearance
    /// <summary>Open the progress window automatically when crafting starts.</summary>
    public bool ShowProgressWindow { get; set; } = true;

    /// <summary>Animated UI elements (smooth bars, sliding switches, page transitions).</summary>
    public bool Animations { get; set; } = true;

    /// <summary>Accent colour of the UI (index into the preset list).</summary>
    public int AccentIndex { get; set; }

    /// <summary>Amount bar docked to the game's crafting log.</summary>
    public bool ShowRecipeLogBar { get; set; } = true;

    /// <summary>Main window: banner collapsed to a slim bar.</summary>
    public bool BannerCompact { get; set; }

    /// <summary>Main window: last opened page.</summary>
    public int MainPage { get; set; }

    // ---------------- macros
    public bool MacroEcho { get; set; } = true;
    public bool MacroLock { get; set; } = true;
    public int MacroWaitBuff { get; set; } = 2;
    public int MacroWaitAction { get; set; } = 3;

    public void Save() => Svc.PluginInterface.SavePluginConfig(this);
}
