using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class AllBounceIndicators
{
    private const string SourceMaterialName = "BounceIndicatorPlus_Source";

    private static readonly FieldInfo BounceLinePrefabField =
        AccessTools.Field(typeof(BounceShotgun), "bounceLinePrefab");

    private static readonly string[] FallbackShaderNames =
    {
        "Sprites/Default",
        "Universal Render Pipeline/Unlit",
        "Unlit/Color",
        "UI/Default",
        "Legacy Shaders/Particles/Alpha Blended Premultiply"
    };

    internal static readonly Dictionary<Gun, List<LineRenderer>> BounceLines = new();
    internal static LineRenderer BounceLinePrefab;

    private static Material _sourceMaterial;
    private static bool _loggedMissingMaterial;
    private static bool _loggedMissingShader;

    internal static LineRenderer CreateBounceLinePrefab()
    {
        EnsureSourceMaterial();

        var lineObj = new GameObject("BounceIndicatorPrefab");
        Object.DontDestroyOnLoad(lineObj);

        var lineRenderer = lineObj.AddComponent<LineRenderer>();
        lineRenderer.positionCount = 2;
        lineRenderer.useWorldSpace = true;
        lineRenderer.startWidth = 0.01f;
        lineRenderer.endWidth = 0.01f;


        lineRenderer.sharedMaterial = CreateLineMaterial();
        ApplyColorToLine(lineRenderer, ConfigManager.GetSelectedColor());

        lineObj.SetActive(false);
        return lineRenderer;
    }

    internal static void HideAll()
    {
        foreach (var kvp in BounceLines)
        {
            var bounceLines = kvp.Value;
            for (var i = 0; i < bounceLines.Count; i++)
                if (bounceLines[i] != null && bounceLines[i].gameObject != null && bounceLines[i].gameObject.activeSelf)
                    bounceLines[i].gameObject.SetActive(false);
        }
    }

    internal static void ApplyColor(Color color)
    {
        foreach (var kvp in BounceLines)
        {
            var bounceLines = kvp.Value;
            for (var i = 0; i < bounceLines.Count; i++)
                if (bounceLines[i] != null)
                    ApplyColorToLine(bounceLines[i], color);
        }


        if (BounceLinePrefab != null)
        {
            Object.Destroy(BounceLinePrefab.gameObject);
            BounceLinePrefab = null;
        }
    }

    internal static void ApplyColorToLine(LineRenderer line, Color color)
    {
        if (line == null)
            return;

        EnsureLineHasValidMaterial(line);

        line.startColor = color;
        line.endColor = color;

        var mat = line.sharedMaterial;
        if (mat == null)
            return;


        if (mat.HasProperty(Global._BaseColor))
            mat.SetColor(Global._BaseColor, color);
        if (mat.HasProperty(Global._Color))
            mat.SetColor(Global._Color, color);
        if (mat.HasProperty(Global._MainColor))
            mat.SetColor(Global._MainColor, color);
        if (mat.HasProperty("_TintColor"))
            mat.SetColor("_TintColor", color);


        if (mat.HasProperty(Global._Color) || mat.HasProperty("_Color"))
            mat.color = color;

        if (mat.HasProperty("_EmissionColor"))

        {
            var emissionColor = color * 0.5f;
            emissionColor.a = 1f;
            mat.SetColor("_EmissionColor", emissionColor);
        }
    }

    internal static void CleanupGun(Gun gun)
    {
        if (!BounceLines.TryGetValue(gun, out var bounceLines))
            return;

        for (var i = 0; i < bounceLines.Count; i++)
            if (bounceLines[i] != null)
                Object.Destroy(bounceLines[i].gameObject);

        BounceLines.Remove(gun);
    }

    internal static void HideGun(Gun gun)
    {
        if (!BounceLines.TryGetValue(gun, out var bounceLines))
            return;

        for (var i = 0; i < bounceLines.Count; i++)
            if (bounceLines[i] != null && bounceLines[i].gameObject.activeSelf)
                bounceLines[i].gameObject.SetActive(false);
    }


    internal static void TryCaptureMaterialFromGun(Gun gun)
    {
        if (_sourceMaterial != null || gun == null)
            return;

        if (gun is not BounceShotgun bounceShotgun)
            return;

        if (BounceLinePrefabField == null)
            return;

        var prefab = BounceLinePrefabField.GetValue(bounceShotgun) as LineRenderer;
        if (prefab == null)
            return;

        var mat = prefab.sharedMaterial;
        if (mat == null || mat.shader == null || IsErrorShader(mat.shader))
            return;


        _sourceMaterial = new Material(mat)
        {
            name = SourceMaterialName
        };
        Object.DontDestroyOnLoad(_sourceMaterial);

        BounceIndicatorPlusPlugin.Logger.LogInfo(
            $"Captured bounce line material from BounceShotgun (shader: {mat.shader.name}).");


        ApplyColor(ConfigManager.GetSelectedColor());
    }


    internal static Material CreateUniqueLineMaterial()
    {
        return CreateLineMaterial();
    }

    private static void EnsureSourceMaterial()
    {
        if (_sourceMaterial != null)
            return;


        var shotguns = Object.FindObjectsOfType<BounceShotgun>(true);
        for (var i = 0; i < shotguns.Length; i++)
        {
            TryCaptureMaterialFromGun(shotguns[i]);
            if (_sourceMaterial != null)
                return;
        }
    }

    private static Material CreateLineMaterial()
    {
        if (_sourceMaterial != null)
            return new Material(_sourceMaterial)
            {
                name = SourceMaterialName
            };

        var shader = FindFallbackShader();
        if (shader != null)
            return new Material(shader)
            {
                name = "BounceIndicatorPlus_Fallback"
            };

        if (!_loggedMissingMaterial)
        {
            _loggedMissingMaterial = true;
            BounceIndicatorPlusPlugin.Logger.LogError(
                "Could not resolve a bounce line material/shader. Lines may render magenta.");
        }


        var lastResort = Shader.Find("Hidden/InternalErrorShader");
        return lastResort != null
            ? new Material(lastResort) { name = "BounceIndicatorPlus_Error" }
            : null;
    }

    private static void EnsureLineHasValidMaterial(LineRenderer line)
    {
        var mat = line.sharedMaterial;
        var broken = mat == null || mat.shader == null || IsErrorShader(mat.shader);


        var shouldUpgradeToSource = _sourceMaterial != null
                                    && !IsFromSource(mat)
                                    && (broken || IsLikelyFallback(mat));

        if (!broken && !shouldUpgradeToSource)
            return;

        line.sharedMaterial = CreateLineMaterial();
    }

    private static bool IsFromSource(Material mat)
    {
        if (mat == null || mat.name == null)
            return false;


        return mat.name.StartsWith(SourceMaterialName);
    }

    private static bool IsLikelyFallback(Material mat)
    {
        if (mat == null || mat.shader == null)
            return true;

        var name = mat.shader.name;
        for (var i = 0; i < FallbackShaderNames.Length; i++)
            if (name == FallbackShaderNames[i])
                return true;


        if (mat.name != null &&
            (mat.name.StartsWith("BounceIndicatorPlus_Fallback") ||
             mat.name.StartsWith("BounceIndicatorPlus_Error")))
            return true;

        return false;
    }

    private static bool IsErrorShader(Shader shader)
    {
        if (shader == null)
            return true;

        var name = shader.name;
        return name == "Hidden/InternalErrorShader" || name.Contains("InternalError");
    }

    private static Shader FindFallbackShader()
    {
        for (var i = 0; i < FallbackShaderNames.Length; i++)
        {
            var shader = Shader.Find(FallbackShaderNames[i]);
            if (shader != null)
                return shader;
        }

        if (!_loggedMissingShader)
        {
            _loggedMissingShader = true;
            BounceIndicatorPlusPlugin.Logger.LogWarning(
                "No fallback line shader found via Shader.Find. Waiting for BounceShotgun material.");
        }

        return null;
    }
}