using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Timers;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.NET.Common;
using HarmonyLib;

namespace SaS2VanitySlots;

[BepInPlugin(PluginInfo.PluginGuid, PluginInfo.PluginName, PluginInfo.PluginVersion)]
// Depends on SaS2ModOptions for RegisterConfig/RegisterKeybind + the in-game options menu.
[BepInDependency("amione.SaS2ModOptions", BepInDependency.DependencyFlags.SoftDependency)]
// ReSharper disable once ClassNeverInstantiated.Global
public class SaS2VanitySlotsPlugin : BasePlugin
{
    internal static SaS2VanitySlotsPlugin Instance;

    private Harmony _harmony;
    private FileSystemWatcher _configWatcher;
    private Timer _debounceTimer;

    // Config entries
    private static ConfigEntry<bool> _showAllItemsEntry;
    private static ConfigEntry<string> _nakedKeybindEntry;
    private static ConfigEntry<bool> _wrapDownEntry;
    private static ConfigEntry<bool> _wrapUpEntry;
    private static ConfigEntry<float> _menuWidthEntry;
    private static ConfigEntry<float> _menuHeightEntry;
    internal static Keybind NakedKeybind;

    public override void Load()
    {
        Instance = this;

        // -- config + Mod Options registration --
        // Show All Items: when true the vanity picker lists every item of the matching type;
        // when false (default) only items the player has discovered (owns or can craft) appear.
        // Toggling it off restores discovered-only filtering without persisting any discovery.
        _showAllItemsEntry = Config.Bind(
            "Vanity - General", "ShowAllItems", false,
            new ConfigDescription(
                "Show all items in the vanity picker (not just discovered/craftable). " +
                "Does not save discovery state; turning it off returns to discovered-only."));

        // Naked toggle keybind: default N on keyboard, Y on gamepad.
        _nakedKeybindEntry = Config.Bind(
            "Vanity - Keybinds", "NakedToggleKeybind",
            $"{Keybind.KeyName(Common.Keys.None)}|N|0|{Keybind.PadY}|1",
            new ConfigDescription("Hold this combo while a slot is selected in the Vanity menu to toggle naked mode for that slot."));
        NakedKeybind = new Keybind(_nakedKeybindEntry);

        // Wrap Down / Wrap Up: when on (default) the selection wraps around at the ends of the
        // slot list and the item picker, matching the Mod Options and Dev Tools menus.
        _wrapDownEntry = Config.Bind(
            "Vanity - General", "WrapDown", true,
            new ConfigDescription(
                "When on, pressing down on the last option wraps around to the top of the menu. " +
                "Applies to both the slot list and the item picker."));

        _wrapUpEntry = Config.Bind(
            "Vanity - General", "WrapUp", true,
            new ConfigDescription(
                "When on, pressing up on the first option wraps around to the bottom of the menu. " +
                "Applies to both the slot list and the item picker."));

        _menuWidthEntry = Config.Bind("Vanity - General", "MenuWidth", 1.0f,
            new ConfigDescription("Width of the Vanity menu, from 0.5 to 2. 1 is the default width.",
                new AcceptableValueRange<float>(LevelVanity.MinMenuSize, LevelVanity.MaxMenuWidth)));
        _menuHeightEntry = Config.Bind("Vanity - General", "MenuHeight", 1.0f,
            new ConfigDescription("Height of the Vanity menu, from 0.5 to 1.2. 1 is the default height.",
                new AcceptableValueRange<float>(LevelVanity.MinMenuSize, LevelVanity.MaxMenuHeight)));

        VanityStore.Init(Config);
        StartConfigWatcher();

        // Register with SaS2ModOptions so they appear in the in-game Mod Options menu.
        var modOptionsType = Type.GetType("SaS2ModOptions.SaS2ModOptions, amione.SaS2ModOptions");
        if (modOptionsType != null)
        {
            TryRegisterModOptions();
            Log.LogInfo("Registered configs with SaS2ModOptions.");
        }
        else
        {
            Log.LogWarning("SaS2ModOptions not present; settings are still editable in the BepInEx config file but not in-game.");
        }

        _harmony = new Harmony(PluginInfo.PluginGuid);
        _harmony.PatchAll();
        Log.LogInfo($"{PluginInfo.PluginName} v{PluginInfo.PluginVersion} loaded.");
    }

    private void StartConfigWatcher()
    {
        var configDirectory = Path.GetDirectoryName(Config.ConfigFilePath);
        var configFileName = Path.GetFileName(Config.ConfigFilePath);
        if (string.IsNullOrEmpty(configDirectory) || string.IsNullOrEmpty(configFileName))
            return;

        _configWatcher = new FileSystemWatcher(configDirectory, configFileName)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
            EnableRaisingEvents = true
        };
        _configWatcher.Changed += OnConfigFileChanged;

        _debounceTimer = new Timer(1000.0) { AutoReset = false };
        _debounceTimer.Elapsed += OnConfigReload;
    }

    private void OnConfigFileChanged(object sender, FileSystemEventArgs e)
    {
        if (_debounceTimer == null)
            return;

        _debounceTimer.Stop();
        _debounceTimer.Start();
    }

    private void OnConfigReload(object sender, ElapsedEventArgs e)
    {
        try
        {
            Config.Reload();
            Log.LogInfo("Configuration reloaded.");
        }
        catch (Exception ex)
        {
            Log.LogError("Configuration reload failed: " + ex);
        }
    }

    public override bool Unload()
    {
        if (_configWatcher != null)
        {
            _configWatcher.Dispose();
            _configWatcher = null;
        }

        if (_debounceTimer != null)
        {
            _debounceTimer.Dispose();
            _debounceTimer = null;
        }

        _harmony?.UnpatchSelf();
        return base.Unload();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TryRegisterModOptions()
    {
        SaS2ModOptions.SaS2ModOptions.RegisterConfig(_showAllItemsEntry, "Vanity Slots", "Show All Items", 1);
        SaS2ModOptions.SaS2ModOptions.RegisterKeybind(_nakedKeybindEntry, "Vanity Slots", "Naked Toggle", 2);
        SaS2ModOptions.SaS2ModOptions.RegisterConfig(_wrapDownEntry, "Vanity Slots", "Wrap Around When Going Down", 3);
        SaS2ModOptions.SaS2ModOptions.RegisterConfig(_wrapUpEntry, "Vanity Slots", "Wrap Around When Going Up", 4);
        SaS2ModOptions.SaS2ModOptions.RegisterConfig(_menuWidthEntry, "Vanity Slots", "Menu Width", 5);
        SaS2ModOptions.SaS2ModOptions.RegisterConfig(_menuHeightEntry, "Vanity Slots", "Menu Height", 6);
    }

    /// Live-read of the ShowAllItems toggle (consumed by VanityStore when building picker lists).
    internal static bool ShowAllItems => _showAllItemsEntry != null && _showAllItemsEntry.Value;

    /// Live-read of the Wrap Down toggle. When true the selection wraps from the last row to the first.
    internal static bool WrapDown => _wrapDownEntry == null || _wrapDownEntry.Value;

    /// Live-read of the Wrap Up toggle. When true the selection wraps from the first row to the last.
    internal static bool WrapUp => _wrapUpEntry == null || _wrapUpEntry.Value;

    /// Live-read of the menu size. Only the box changes, the text keeps its size.
    internal static float MenuWidth => _menuWidthEntry != null ? _menuWidthEntry.Value : 1f;
    internal static float MenuHeight => _menuHeightEntry != null ? _menuHeightEntry.Value : 1f;
}