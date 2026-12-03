// Corpse_Character import helper.  Place under Assets/Characters/Corpse/Editor/
// 1) Sets the FBX to Humanoid, imports blend shapes, cleans clip names, sets loop / root-motion flags.
// 2) Menu: Tools > Corpse Character > Build Materials & Animator  (creates materials from the PBR textures,
//    remaps them onto the FBX and builds an Animator Controller with one state per clip).
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

public class CorpseCharacterImporter : AssetPostprocessor
{
    const string FbxName = "Corpse_Character.fbx";
    static readonly HashSet<string> LoopClips = new HashSet<string> { "Dead_Idle", "Corpse_Crawl", "Corpse_Twitch" };
    static readonly HashSet<string> RootMotionXZ = new HashSet<string> { "Jumpscare_Attack" };

    static string Clean(string n) { int i = n.LastIndexOf('|'); return i >= 0 ? n.Substring(i + 1) : n; }

    void OnPreprocessModel()
    {
        if (!assetPath.EndsWith(FbxName)) return;
        var mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importBlendShapes = true;
        mi.importCameras = false; mi.importLights = false;
        mi.optimizeGameObjects = false;
        mi.isReadable = false;
        mi.meshCompression = ModelImporterMeshCompression.Off;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;   // we build our own materials
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.CalculateMikk;
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.EndsWith(FbxName)) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            c.name = Clean(c.name);
            c.loopTime = LoopClips.Contains(c.name);
            c.loopPose = c.loopTime;
            // keep authored body orientation / height (lying, prone and sitting clips depend on it)
            c.lockRootRotation = true;  c.keepOriginalOrientation = true;
            c.lockRootHeightY  = true;  c.keepOriginalPositionY   = true;
            bool xz = !RootMotionXZ.Contains(c.name);
            c.lockRootPositionXZ = xz;  c.keepOriginalPositionXZ  = true;
        }
        mi.clipAnimations = clips;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("/Corpse/Textures/")) return;
        var ti = (TextureImporter)assetImporter;
        string f = Path.GetFileNameWithoutExtension(assetPath);
        if (f.EndsWith("_Normal") || f.EndsWith("_NormalGeo")) { ti.textureType = TextureImporterType.NormalMap; }
        else if (f.EndsWith("_Roughness") || f.EndsWith("_Metallic") || f.EndsWith("_MetallicSmoothness")) { ti.sRGBTexture = false; }
        if (f.EndsWith("_BaseColor") && f.Contains("Hair")) ti.alphaIsTransparency = true;
        ti.maxTextureSize = 2048;
    }
}

public static class CorpseCharacterBuilder
{
    const string Root = "Assets/Characters/Corpse";

    [MenuItem("Tools/Corpse Character/Build Materials & Animator")]
    public static void Build()
    {
        Directory.CreateDirectory(Root + "/Materials");
        bool urp = GraphicsSettings.currentRenderPipeline != null &&
                   GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("Universal");
        string[] parts = { "Skin", "Gown", "Eye", "Teeth", "Hair" };
        var matByName = new Dictionary<string, Material>();
        foreach (var p in parts)
        {
            var shader = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
            var m = new Material(shader) { name = $"Corpse_{p}_Mat" };
            var baseC = Load($"Corpse_{p}_BaseColor");
            var nrm   = Load($"Corpse_{p}_Normal");
            var ms    = Load($"Corpse_{p}_MetallicSmoothness");
            if (urp)
            {
                m.SetTexture("_BaseMap", baseC); m.SetTexture("_BumpMap", nrm); m.SetTexture("_MetallicGlossMap", ms);
                m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", 1f);
                if (p == "Hair" || p == "Gown") m.SetFloat("_Cull", 0f);   // double sided
                if (p == "Hair") { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.45f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; }
            }
            else
            {
                m.SetTexture("_MainTex", baseC); m.SetTexture("_BumpMap", nrm); m.SetTexture("_MetallicGlossMap", ms);
                m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetFloat("_GlossMapScale", 1f);
                if (p == "Hair") { m.SetFloat("_Mode", 1f); m.SetFloat("_Cutoff", 0.45f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; }
            }
            AssetDatabase.CreateAsset(m, $"{Root}/Materials/{m.name}.mat");
            matByName[m.name] = m;
        }
        // remap onto the FBX
        string fbx = Root + "/Models/Corpse_Character.fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
        foreach (var kv in matByName)
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        mi.SaveAndReimport();
        BuildAnimator(fbx);
        AssetDatabase.SaveAssets();
        Debug.Log("Corpse character: materials + animator built.");
    }

    static Texture2D Load(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{n}.png");

    static void BuildAnimator(string fbx)
    {
        var clips = new Dictionary<string, AnimationClip>();
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
            if (o is AnimationClip c && !c.name.StartsWith("__preview__")) clips[c.name] = c;
        string path = Root + "/Animations/Corpse_Animator.controller";
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        foreach (var t in new[] { "Twitch", "HeadTurn", "Sit", "Attack", "Die" }) ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Crawl", AnimatorControllerParameterType.Bool);
        var sm = ctrl.layers[0].stateMachine;
        var st = new Dictionary<string, AnimatorState>();
        foreach (var kv in clips) { var s = sm.AddState(kv.Key); s.motion = kv.Value; st[kv.Key] = s; }
        if (st.ContainsKey("Dead_Idle")) sm.defaultState = st["Dead_Idle"];
        void Any(string clip, string trig, bool exitToIdle)
        {
            if (!st.ContainsKey(clip)) return;
            var t = sm.AddAnyStateTransition(st[clip]); t.AddCondition(AnimatorConditionMode.If, 0, trig);
            t.hasExitTime = false; t.duration = 0.04f; t.canTransitionToSelf = false;
            if (exitToIdle && st.ContainsKey("Dead_Idle")) { var b = st[clip].AddTransition(st["Dead_Idle"]); b.hasExitTime = true; b.exitTime = 0.98f; b.duration = 0.15f; }
        }
        Any("Corpse_Twitch", "Twitch", true); Any("Head_Turn", "HeadTurn", false); Any("Sudden_Sit", "Sit", false);
        Any("Jumpscare_Attack", "Attack", false); Any("Death_Fall", "Die", false);
        if (st.ContainsKey("Corpse_Crawl"))
        {
            var t = sm.AddAnyStateTransition(st["Corpse_Crawl"]); t.AddCondition(AnimatorConditionMode.If, 0, "Crawl"); t.hasExitTime = false; t.duration = 0.1f; t.canTransitionToSelf = false;
            if (st.ContainsKey("Dead_Idle")) { var b = st["Corpse_Crawl"].AddTransition(st["Dead_Idle"]); b.AddCondition(AnimatorConditionMode.IfNot, 0, "Crawl"); b.hasExitTime = false; b.duration = 0.1f; }
        }
    }
}
