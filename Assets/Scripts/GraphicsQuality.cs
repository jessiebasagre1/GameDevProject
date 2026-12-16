using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

public enum GraphicsLevel { Low = 0, Medium = 1, High = 2 }

// Graphics choice: Low / Medium / High.  NO Project Settings setup is needed: the three presets are written here.
//  - The choice is saved (PlayerPrefs) and applied automatically every time a scene starts, so the choice made in the
//    main menu is used in the game.
//  - Works with URP (render scale, anti-aliasing, shadows, extra lights) and also sets the basic Unity quality values.
//  - In the Unity Editor the original settings are put back when you leave Play mode, so your project assets are not changed.
// Use it from code or from buttons:  GraphicsQuality.Set(GraphicsLevel.Low);
public static class GraphicsQuality
{
    const string Key = "GraphicsLevel";

    public static event Action<GraphicsLevel> Changed;

    struct Preset
    {
        public float renderScale;          // URP: 1 = full resolution
        public int msaa;                   // URP: 1 = off, 2, 4
        public float shadowDistance;       // metres
        public int shadowResolution;       // URP main light shadow map size
        public int cascades;               // URP shadow cascades
        public bool softShadows;
        public int extraLights;            // URP: extra lights (lamps) per object
        public float lodBias;
        public AnisotropicFiltering aniso;
        public int mipLimit;               // 0 = full size textures, 1 = half size
        public int pixelLights;            // Built-in pipeline only
    }

    // ---- change the numbers here if you want different Low / Medium / High ----
    static readonly Preset[] Presets =
    {
        new Preset { renderScale = 0.75f, msaa = 1, shadowDistance = 15f, shadowResolution = 512,  cascades = 1, softShadows = false, extraLights = 2, lodBias = 0.7f, aniso = AnisotropicFiltering.Disable,     mipLimit = 1, pixelLights = 2 },
        new Preset { renderScale = 0.9f,  msaa = 2, shadowDistance = 25f, shadowResolution = 1024, cascades = 2, softShadows = true,  extraLights = 4, lodBias = 1.0f, aniso = AnisotropicFiltering.Enable,      mipLimit = 0, pixelLights = 4 },
        new Preset { renderScale = 1.0f,  msaa = 4, shadowDistance = 40f, shadowResolution = 2048, cascades = 3, softShadows = true,  extraLights = 6, lodBias = 1.5f, aniso = AnisotropicFiltering.ForceEnable, mipLimit = 0, pixelLights = 6 }
    };

    // what the project had before we changed anything (so the Editor can put it back)
    static readonly Dictionary<string, object> assetOriginals = new Dictionary<string, object>();
    static RenderPipelineAsset assetRef;
    static bool qualitySaved;
    static float oLod, oShadowDistance;
    static AnisotropicFiltering oAniso;
    static int oMip, oAA, oPixel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplySavedChoice()
    {
        if (PlayerPrefs.HasKey(Key)) Apply(Saved());
    }

    public static GraphicsLevel Current
    {
        get { return PlayerPrefs.HasKey(Key) ? Saved() : GraphicsLevel.High; }
    }

    public static void Set(GraphicsLevel level)
    {
        PlayerPrefs.SetInt(Key, (int)level);
        PlayerPrefs.Save();
        Apply(level);
        if (Changed != null) Changed(level);
    }

    static GraphicsLevel Saved()
    {
        return (GraphicsLevel)Mathf.Clamp(PlayerPrefs.GetInt(Key, (int)GraphicsLevel.High), 0, 2);
    }

    static void Apply(GraphicsLevel level)
    {
        Preset p = Presets[(int)level];
        RememberOriginals();

        // basic Unity quality values
        QualitySettings.lodBias = p.lodBias;
        QualitySettings.anisotropicFiltering = p.aniso;
        QualitySettings.globalTextureMipmapLimit = p.mipLimit;
        QualitySettings.shadowDistance = p.shadowDistance;
        QualitySettings.antiAliasing = p.msaa <= 1 ? 0 : p.msaa;
        QualitySettings.pixelLightCount = p.pixelLights;

        // URP settings live on the render pipeline asset
        RenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline;
        if (asset != null)
        {
            assetRef = asset;
            SetProp(asset, "renderScale", p.renderScale);
            SetProp(asset, "msaaSampleCount", p.msaa);
            SetProp(asset, "shadowDistance", p.shadowDistance);
            SetProp(asset, "mainLightShadowmapResolution", p.shadowResolution);
            SetProp(asset, "shadowCascadeCount", p.cascades);
            SetProp(asset, "supportsSoftShadows", p.softShadows);
            SetProp(asset, "maxAdditionalLightsCount", p.extraLights);
        }

        Debug.Log("Graphics: " + level + "  (render scale " + p.renderScale + ", MSAA " + p.msaa + "x, shadows " + p.shadowDistance + " m, " +
                  p.extraLights + " lights per object" + (asset == null ? ", built-in pipeline" : ", URP") + ")");
    }

    // ---------------------------------------------------------------- helpers

    static void RememberOriginals()
    {
        if (qualitySaved) return;
        qualitySaved = true;
        oLod = QualitySettings.lodBias;
        oAniso = QualitySettings.anisotropicFiltering;
        oMip = QualitySettings.globalTextureMipmapLimit;
        oShadowDistance = QualitySettings.shadowDistance;
        oAA = QualitySettings.antiAliasing;
        oPixel = QualitySettings.pixelLightCount;
#if UNITY_EDITOR
        Application.quitting += RestoreOriginals;       // in the Editor this also runs when you leave Play mode
#endif
    }

    // sets a property of the render pipeline asset by name; silently skips anything this version doesn't have
    static void SetProp(object target, string name, object value)
    {
        PropertyInfo prop = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        if (prop == null || !prop.CanWrite) return;
        try
        {
            if (!assetOriginals.ContainsKey(name)) assetOriginals[name] = prop.GetValue(target, null);
            prop.SetValue(target, Convert.ChangeType(value, prop.PropertyType), null);
        }
        catch (Exception) { }
    }

#if UNITY_EDITOR
    static void RestoreOriginals()
    {
        Application.quitting -= RestoreOriginals;
        if (assetRef != null)
        {
            foreach (KeyValuePair<string, object> kv in assetOriginals)
            {
                PropertyInfo prop = assetRef.GetType().GetProperty(kv.Key, BindingFlags.Public | BindingFlags.Instance);
                if (prop == null || !prop.CanWrite) continue;
                try { prop.SetValue(assetRef, kv.Value, null); } catch (Exception) { }
            }
        }
        assetOriginals.Clear();
        assetRef = null;
        if (qualitySaved)
        {
            QualitySettings.lodBias = oLod;
            QualitySettings.anisotropicFiltering = oAniso;
            QualitySettings.globalTextureMipmapLimit = oMip;
            QualitySettings.shadowDistance = oShadowDistance;
            QualitySettings.antiAliasing = oAA;
            QualitySettings.pixelLightCount = oPixel;
        }
        qualitySaved = false;
    }
#endif
}
