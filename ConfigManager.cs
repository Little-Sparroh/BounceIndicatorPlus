using System;
using System.ComponentModel;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

public enum BounceIndicatorColor
{
    [Description("Standard orange color (highest priority, default)")]
    Orange,
    [Description("Clean white color")] White,
    [Description("Bright green color")] Green,
    [Description("Deep blue color")] Blue,
    [Description("Vibrant red color")] Red,
    [Description("Sunny yellow color")] Yellow,
    [Description("Royal purple color")] Purple,
    [Description("Aqua cyan color")] Cyan,

    [Description("Use a custom color specified by hex code")]
    Custom
}

public static class ConfigManager
{
    private const float DebounceSeconds = 0.25f;

    private static ConfigFile config;
    private static ManualLogSource logger;
    private static FileSystemWatcher configWatcher;
    private static volatile bool reloadPending;
    private static float lastReloadTime;
    public static ConfigEntry<bool> EnableAllBounceIndicators { get; private set; }
    public static ConfigEntry<BounceIndicatorColor> LineColor { get; private set; }
    public static ConfigEntry<string> LineCustomColor { get; private set; }

    public static void Initialize(ConfigFile configFile, ManualLogSource log)
    {
        config = configFile;
        logger = log;

        EnableAllBounceIndicators = config.Bind(
            "Bounce Indicators",
            "Enable Bounce Lines",
            true,
            "Show bounce/ricochet prediction lines for all weapons with bounces >= 1.");

        LineColor = config.Bind(
            "Bounce Indicators",
            "Line Color",
            BounceIndicatorColor.Orange,
            "Select the color for bounce/ricochet prediction lines");

        LineCustomColor = config.Bind(
            "Bounce Indicators",
            "Line Custom Color",
            "#FF8000",
            "Hex color code when 'Custom' is selected (format: #RRGGBB or RRGGBB)");

        EnableAllBounceIndicators.SettingChanged += OnEnableChanged;
        LineColor.SettingChanged += OnColorChanged;
        LineCustomColor.SettingChanged += OnCustomColorChanged;

        try
        {
            SetupFileWatcher();
        }
        catch (Exception ex)
        {
            logger.LogError($"Error setting up config file watcher: {ex.Message}");
        }
    }


    public static void Tick()
    {
        if (!reloadPending)
            return;

        if (Time.unscaledTime - lastReloadTime < DebounceSeconds)
            return;

        reloadPending = false;
        lastReloadTime = Time.unscaledTime;

        try
        {
            config.Reload();
            logger.LogInfo("Config reloaded from disk.");
        }
        catch (Exception ex)
        {
            logger.LogError($"Error reloading config: {ex.Message}");
        }
    }

    public static void Dispose()
    {
        if (EnableAllBounceIndicators != null)
            EnableAllBounceIndicators.SettingChanged -= OnEnableChanged;
        if (LineColor != null)
            LineColor.SettingChanged -= OnColorChanged;
        if (LineCustomColor != null)
            LineCustomColor.SettingChanged -= OnCustomColorChanged;

        if (configWatcher != null)
        {
            configWatcher.EnableRaisingEvents = false;
            configWatcher.Changed -= OnConfigFileChanged;
            configWatcher.Created -= OnConfigFileChanged;
            configWatcher.Renamed -= OnConfigFileChanged;
            configWatcher.Dispose();
            configWatcher = null;
        }
    }

    public static Color GetSelectedColor()
    {
        switch (LineColor.Value)
        {
            case BounceIndicatorColor.Orange: return new Color(1f, 0.5f, 0f);
            case BounceIndicatorColor.White: return new Color(1f, 1f, 1f);
            case BounceIndicatorColor.Green: return new Color(0f, 1f, 0f);
            case BounceIndicatorColor.Blue: return new Color(0f, 0f, 1f);
            case BounceIndicatorColor.Red: return new Color(1f, 0f, 0f);
            case BounceIndicatorColor.Yellow: return new Color(1f, 1f, 0f);
            case BounceIndicatorColor.Purple: return new Color(0.6f, 0.2f, 0.85f);

            case BounceIndicatorColor.Cyan: return new Color(0f, 1f, 1f);
            case BounceIndicatorColor.Custom:
                var hexCode = LineCustomColor.Value;
                if (!hexCode.StartsWith("#"))
                    hexCode = "#" + hexCode;
                if (ColorUtility.TryParseHtmlString(hexCode, out var customColor))
                    return customColor;
                return new Color(1f, 0f, 0f);
            default:
                return new Color(1f, 0f, 0f);
        }
    }

    private static void SetupFileWatcher()
    {
        configWatcher = new FileSystemWatcher(Paths.ConfigPath, $"{BounceIndicatorPlusPlugin.PluginGUID}.cfg");
        configWatcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName;
        configWatcher.Changed += OnConfigFileChanged;
        configWatcher.Created += OnConfigFileChanged;
        configWatcher.Renamed += OnConfigFileChanged;
        configWatcher.EnableRaisingEvents = true;
    }

    private static void OnConfigFileChanged(object sender, FileSystemEventArgs e)
    {
        reloadPending = true;
    }

    private static void OnEnableChanged(object sender, EventArgs e)
    {
        if (!EnableAllBounceIndicators.Value)
            AllBounceIndicators.HideAll();
    }

    private static void OnColorChanged(object sender, EventArgs e)
    {
        AllBounceIndicators.ApplyColor(GetSelectedColor());
    }

    private static void OnCustomColorChanged(object sender, EventArgs e)
    {
        if (LineColor.Value == BounceIndicatorColor.Custom)
            AllBounceIndicators.ApplyColor(GetSelectedColor());
    }
}