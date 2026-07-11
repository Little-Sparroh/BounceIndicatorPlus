using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using System;
using System.ComponentModel;
using System.IO;
using UnityEngine;

public enum BounceIndicatorColor
{
    [Description("Standard orange color (highest priority, default)")]
    Orange,
    [Description("Clean white color")]
    White,
    [Description("Bright green color")]
    Green,
    [Description("Deep blue color")]
    Blue,
    [Description("Vibrant red color")]
    Red,
    [Description("Sunny yellow color")]
    Yellow,
    [Description("Royal purple color")]
    Purple,
    [Description("Aqua cyan color")]
    Cyan,
    [Description("Use a custom color specified by hex code")]
    Custom
}

[BepInPlugin(PluginGUID, PluginName, PluginVersion)]
[MycoMod(null, ModFlags.IsClientSide)]
public class SparrohPlugin : BaseUnityPlugin
{
    public const string PluginGUID = "sparroh.universalbounceindicator";
    public const string PluginName = "UniversalBounceIndicator";
    public const string PluginVersion = "1.0.1";

    internal static new ManualLogSource Logger;

    internal static ConfigEntry<bool> enableAllBounceIndicators;
    internal static ConfigEntry<BounceIndicatorColor> bounceIndicatorColor;
    internal static ConfigEntry<string> bounceIndicatorCustomColor;

    internal static SparrohPlugin Instance { get; set; }

    private FileSystemWatcher _configWatcher;
    private float _configReloadTimer = -1f;
    private const float ConfigReloadDebounceSeconds = 0.25f;

    private void Awake()
    {
        Instance = this;
        Logger = base.Logger;

        enableAllBounceIndicators = Config.Bind("Bounce Indicators", "All Bounce Indicators", true, "Show bounce/ricochet prediction lines for all weapons with bounces >= 1.");
        bounceIndicatorColor = Config.Bind("Bounce Indicators", "Bounce Indicator Color", BounceIndicatorColor.Orange, "Select the color for bounce/ricochet prediction lines");
        bounceIndicatorCustomColor = Config.Bind("Bounce Indicators", "Bounce Indicator Custom Color", "#FF8000", "Hex color code when 'Custom' is selected (format: #RRGGBB or RRGGBB)");

        enableAllBounceIndicators.SettingChanged += OnEnableAllBounceIndicatorsChanged;
        bounceIndicatorColor.SettingChanged += OnBounceIndicatorColorChanged;
        bounceIndicatorCustomColor.SettingChanged += OnBounceIndicatorCustomColorChanged;

        SetupConfigWatcher();

        try
        {
            var harmony = new Harmony(PluginGUID);
            harmony.PatchAll(typeof(GunBouncePatches));
        }
        catch (Exception ex)
        {
            Logger.LogError($"Error applying patches: {ex.Message}");
        }

        Logger.LogInfo($"{PluginName} loaded successfully.");
    }

    private void Update()
    {
        if (_configReloadTimer < 0f)
            return;

        _configReloadTimer -= Time.unscaledDeltaTime;
        if (_configReloadTimer > 0f)
            return;

        _configReloadTimer = -1f;
        try
        {
            Config.Reload();
            Logger.LogInfo("Config reloaded from disk.");
        }
        catch (Exception ex)
        {
            Logger.LogError($"Failed to reload config: {ex.Message}");
        }
    }

    private void OnDestroy()
    {
        if (_configWatcher != null)
        {
            _configWatcher.EnableRaisingEvents = false;
            _configWatcher.Changed -= OnConfigFileChanged;
            _configWatcher.Created -= OnConfigFileChanged;
            _configWatcher.Renamed -= OnConfigFileRenamed;
            _configWatcher.Dispose();
            _configWatcher = null;
        }

        enableAllBounceIndicators.SettingChanged -= OnEnableAllBounceIndicatorsChanged;
        bounceIndicatorColor.SettingChanged -= OnBounceIndicatorColorChanged;
        bounceIndicatorCustomColor.SettingChanged -= OnBounceIndicatorCustomColorChanged;
    }

    private void SetupConfigWatcher()
    {
        try
        {
            string configPath = Config.ConfigFilePath;
            string configDirectory = Path.GetDirectoryName(configPath);
            string configFileName = Path.GetFileName(configPath);

            if (string.IsNullOrEmpty(configDirectory) || string.IsNullOrEmpty(configFileName))
            {
                Logger.LogWarning("Could not set up config file watcher: invalid config path.");
                return;
            }

            if (!Directory.Exists(configDirectory))
            {
                Directory.CreateDirectory(configDirectory);
            }

            _configWatcher = new FileSystemWatcher(configDirectory, configFileName)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
                IncludeSubdirectories = false
            };

            _configWatcher.Changed += OnConfigFileChanged;
            _configWatcher.Created += OnConfigFileChanged;
            _configWatcher.Renamed += OnConfigFileRenamed;
            _configWatcher.EnableRaisingEvents = true;

            Logger.LogInfo($"Watching config file for changes: {configPath}");
        }
        catch (Exception ex)
        {
            Logger.LogError($"Failed to set up config file watcher: {ex.Message}");
        }
    }

    private void OnConfigFileChanged(object sender, FileSystemEventArgs e)
    {
        // FileSystemWatcher callbacks run off the Unity main thread; debounce via Update.
        _configReloadTimer = ConfigReloadDebounceSeconds;
    }

    private void OnConfigFileRenamed(object sender, RenamedEventArgs e)
    {
        if (string.Equals(e.Name, Path.GetFileName(Config.ConfigFilePath), StringComparison.OrdinalIgnoreCase)
            || string.Equals(e.OldName, Path.GetFileName(Config.ConfigFilePath), StringComparison.OrdinalIgnoreCase))
        {
            _configReloadTimer = ConfigReloadDebounceSeconds;
        }
    }

    private void OnEnableAllBounceIndicatorsChanged(object sender, EventArgs e)
    {
        if (!enableAllBounceIndicators.Value)
        {
            HideAllBounceLines();
        }
    }

    private void OnBounceIndicatorColorChanged(object sender, EventArgs e)
    {
        UpdateBounceIndicatorColors();
    }

    private void OnBounceIndicatorCustomColorChanged(object sender, EventArgs e)
    {
        if (bounceIndicatorColor.Value == BounceIndicatorColor.Custom)
        {
            UpdateBounceIndicatorColors();
        }
    }

    private static void HideAllBounceLines()
    {
        if (AllBounceIndicators.BounceLines == null)
            return;

        foreach (var kvp in AllBounceIndicators.BounceLines)
        {
            var bounceLines = kvp.Value;
            for (int i = 0; i < bounceLines.Count; i++)
            {
                if (bounceLines[i] != null && bounceLines[i].gameObject != null && bounceLines[i].gameObject.activeSelf)
                {
                    bounceLines[i].gameObject.SetActive(false);
                }
            }
        }
    }

    private Color GetSelectedColor()
    {
        switch (bounceIndicatorColor.Value)
        {
            case BounceIndicatorColor.Orange: return new Color(1f, 0.5f, 0f);
            case BounceIndicatorColor.White: return new Color(1f, 1f, 1f);
            case BounceIndicatorColor.Green: return new Color(0f, 1f, 0f);
            case BounceIndicatorColor.Blue: return new Color(0f, 0f, 1f);
            case BounceIndicatorColor.Red: return new Color(1f, 0f, 0f);
            case BounceIndicatorColor.Yellow: return new Color(1f, 1f, 0f);
            case BounceIndicatorColor.Purple: return new Color(1f, 0f, 1f);
            case BounceIndicatorColor.Cyan: return new Color(0f, 1f, 1f);
            case BounceIndicatorColor.Custom:
                string hexCode = bounceIndicatorCustomColor.Value;
                if (!hexCode.StartsWith("#"))
                {
                    hexCode = "#" + hexCode;
                }
                Color customColor;
                if (ColorUtility.TryParseHtmlString(hexCode, out customColor))
                {
                    return customColor;
                }
                else
                {
                    return new Color(1f, 0f, 0f);
                }
            default: return new Color(1f, 0f, 0f);
        }
    }

    private void UpdateBounceIndicatorColors()
    {
        Color newColor = GetSelectedColor();
        if (AllBounceIndicators.BounceLines != null)
        {
            foreach (var kvp in AllBounceIndicators.BounceLines)
            {
                var bounceLines = kvp.Value;
                for (int i = 0; i < bounceLines.Count; i++)
                {
                    if (bounceLines[i] != null && bounceLines[i].material != null)
                    {
                        bounceLines[i].material.color = newColor;
                        Color emissionColor = newColor * 0.5f;
                        emissionColor.a = 1f;
                        bounceLines[i].material.SetColor("_EmissionColor", emissionColor);
                        bounceLines[i].startColor = newColor;
                        bounceLines[i].endColor = newColor;
                    }
                }
            }
        }
        AllBounceIndicators.BounceLinePrefab = null;
    }
}
