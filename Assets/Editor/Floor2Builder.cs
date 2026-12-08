#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Put this file in  Assets/Environment/Floor2/Editor/
//   Tools > Horror Floor 2 > 1 - Build Materials and Fix Model Imports
//   Tools > Horror Floor 2 > 2 - Build Prefabs
//   Tools > Horror Floor 2 > 3 - Place Floor 2 above selected Elevator
public static class Floor2Builder
{
    const string Root = "Assets/Environment/Floor2";

    [System.Serializable]
    public class MatItem
    {
        public string name;
        public int tex, nonorm, alpha;
        public float[] color;
        public float smooth, metal;
        public float[] emis;
        public float emisS;
    }

    [System.Serializable]
    public class MatList
    {
        public MatItem[] items;
    }

    static readonly string[] Models =
    {
        "Elevator", "Generator", "Pickup_Fuse", "Pickup_FuelCan",
        "Floor2_Shell", "Floor2_Props", "Floor2_Doors", "Floor2_Decals"
    };

    // ------------------------------------------------------------------ 1: materials + model import settings

    [MenuItem("Tools/Horror Floor 2/1 - Build Materials and Fix Model Imports")]
    public static void BuildMaterials()
    {
        string jsonPath = Root + "/Editor/Floor2_Materials.json";
        if (!File.Exists(jsonPath)) { Debug.LogError("Floor2: missing " + jsonPath); return; }
        MatList list = JsonUtility.FromJson<MatList>(File.ReadAllText(jsonPath));

        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");

        foreach (MatItem m in list.items)
        {
            if (m.tex != 1) continue;
            FixTexture(Root + "/Textures/" + m.name + "_BaseColor.png", false, m.alpha == 1);
            if (m.nonorm == 0) FixTexture(Root + "/Textures/" + m.name + "_Normal.png", true, false);
        }

        bool urp;
        Shader shader = FindLitShader(out urp);
        Dictionary<string, Material> mats = new Dictionary<string, Material>();
        foreach (MatItem m in list.items)
        {
            string path = Root + "/Materials/" + m.name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = shader;
            Configure(mat, m, urp);
            EditorUtility.SetDirty(mat);
            mats[m.name] = mat;
        }
        AssetDatabase.SaveAssets();

        foreach (string n in Models)
        {
            bool collider = !(n == "Floor2_Decals" || n == "Pickup_Fuse" || n == "Pickup_FuelCan");
            FixModel(Root + "/Models/" + n + ".fbx", mats, collider);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Floor2: " + mats.Count + " materials built (" + (urp ? "URP Lit" : "Standard") + ") and " + Models.Length + " models fixed. Next: Tools > Horror Floor 2 > 2 - Build Prefabs");
    }

    static Shader FindLitShader(out bool urp)
    {
        urp = GraphicsSettings.currentRenderPipeline != null;
        Shader s = urp ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
        if (s == null) { s = Shader.Find("Standard"); urp = false; }
        return s;
    }

    static void FixTexture(string path, bool normal, bool alpha)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogWarning("Floor2: texture not found: " + path); return; }
        bool changed = false;
        if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
        if (alpha && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
        if (alpha && ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
        if (changed) ti.SaveAndReimport();
    }

    static void Configure(Material mat, MatItem m, bool urp)
    {
        string colorProp = urp ? "_BaseColor" : "_Color";
        string texProp = urp ? "_BaseMap" : "_MainTex";

        Color c = Color.white;
        if (m.tex == 0 && m.color != null && m.color.Length >= 3) c = new Color(m.color[0], m.color[1], m.color[2], 1f);
        mat.SetColor(colorProp, c);

        if (m.tex == 1)
        {
            mat.SetTexture(texProp, AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + m.name + "_BaseColor.png"));
            if (m.nonorm == 0)
            {
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + m.name + "_Normal.png"));
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
        }

        mat.SetFloat(urp ? "_Smoothness" : "_Glossiness", m.smooth);
        mat.SetFloat("_Metallic", m.metal);

        if (m.emisS > 0f && m.emis != null && m.emis.Length >= 3)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(m.emis[0], m.emis[1], m.emis[2]) * m.emisS);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        if (m.alpha == 1) MakeTransparent(mat, urp);
    }

    static void MakeTransparent(Material mat, bool urp)
    {
        if (urp)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", 1f);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetShaderPassEnabled("ShadowCaster", false);
        }
        else
        {
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
        }
        mat.renderQueue = (int)RenderQueue.Transparent;
    }

    static void FixModel(string path, Dictionary<string, Material> mats, bool collider)
    {
        ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) { Debug.LogWarning("Floor2: model not found: " + path); return; }

        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        mi.materialName = ModelImporterMaterialName.BasedOnMaterialName;
        mi.materialSearch = ModelImporterMaterialSearch.Local;
        mi.addCollider = collider;
        mi.animationType = ModelImporterAnimationType.None;
        mi.importAnimation = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importBlendShapes = false;
        mi.meshCompression = ModelImporterMeshCompression.Off;
        mi.SaveAndReimport();                       // creates the embedded materials so they can be remapped

        foreach (KeyValuePair<string, Material> kv in mats)
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        mi.SaveAndReimport();
    }

    // ------------------------------------------------------------------ 2: prefabs

    [MenuItem("Tools/Horror Floor 2/2 - Build Prefabs")]
    public static void BuildPrefabs()
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Prefabs")) AssetDatabase.CreateFolder(Root, "Prefabs");
        BuildElevator();
        BuildGenerator();
        BuildPickup("Pickup_Fuse", "Fuse", "Fuse", 1.6f);
        BuildPickup("Pickup_FuelCan", "FuelCan", "Fuel Can", 1f);
        BuildFloor2();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Floor2: prefabs are in " + Root + "/Prefabs  (Elevator, Generator, Pickup_Fuse, Pickup_FuelCan, Floor2)");
    }

    static GameObject Model(string name)
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/" + name + ".fbx");
        if (fbx == null) { Debug.LogError("Floor2: model not found: " + name); return null; }
        return Object.Instantiate(fbx);             // a plain copy (not a prefab instance), so its children can be moved
    }

    static Transform Find(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static void Save(GameObject root, string name)
    {
        PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/" + name + ".prefab");
        Object.DestroyImmediate(root);
    }

    static void BuildElevator()
    {
        GameObject model = Model("Elevator");
        if (model == null) return;
        GameObject root = new GameObject("Elevator");
        model.name = "Model";
        model.transform.SetParent(root.transform, false);

        Transform cab = new GameObject("Cabin").transform;
        cab.SetParent(root.transform, false);
        string[] cabinParts = { "Cabin_Shell", "Cabin_DoorL", "Cabin_DoorR", "Cabin_Panel", "Btn_Floor1", "Btn_Floor2", "Cabin_LightPanel", "Cabin_Handrail", "Cabin_Cable" };
        foreach (string n in cabinParts)
        {
            Transform t = Find(model.transform, n);
            if (t != null) t.SetParent(cab, true);
        }

        Transform marker = Find(model.transform, "Marker_CabinLight");
        GameObject lg = new GameObject("CabinLight");
        lg.transform.SetParent(cab, false);
        lg.transform.position = marker != null ? marker.position : new Vector3(0f, 2.3f, 0f);
        Light light = lg.AddComponent<Light>();
        light.type = LightType.Point; light.range = 4.5f; light.intensity = 1.6f;
        light.color = new Color(1f, 0.88f, 0.65f); light.shadows = LightShadows.None; light.enabled = false;

        Elevator el = root.AddComponent<Elevator>();
        el.cabin = cab;
        el.cabinDoors = new Elevator.DoorPair { left = Find(cab, "Cabin_DoorL"), right = Find(cab, "Cabin_DoorR") };
        el.landingDoors = new Elevator.DoorPair[2];
        for (int i = 0; i < 2; i++)
            el.landingDoors[i] = new Elevator.DoorPair { left = Find(model.transform, "Landing_DoorL_" + i), right = Find(model.transform, "Landing_DoorR_" + i) };
        el.cabinLights = new Light[] { light };

        AddButton(Find(cab, "Btn_Floor1"), el, 0, false, "the ground floor");
        AddButton(Find(cab, "Btn_Floor2"), el, 1, false, "the second floor");
        AddButton(Find(model.transform, "Btn_Call_0"), el, 0, true, "");
        AddButton(Find(model.transform, "Btn_Call_1"), el, 1, true, "");
        Save(root, "Elevator");
    }

    static void AddButton(Transform t, Elevator el, int floor, bool call, string floorName)
    {
        if (t == null) return;
        ElevatorButton b = t.gameObject.AddComponent<ElevatorButton>();
        b.elevator = el; b.targetFloor = floor; b.isCallButton = call; b.floorName = floorName;
        b.lamp = t.GetComponent<Renderer>();
    }

    static void BuildGenerator()
    {
        GameObject model = Model("Generator");
        if (model == null) return;
        GameObject root = new GameObject("Generator");
        model.name = "Model";
        model.transform.SetParent(root.transform, false);

        Generator g = root.AddComponent<Generator>();
        Transform body = Find(model.transform, "Gen_Body");
        Transform fuse = Find(model.transform, "Gen_Fuse_Inserted");
        Transform fuel = Find(model.transform, "Gen_FuelCan_Visual");
        Transform lamp = Find(model.transform, "Gen_Lamp");
        foreach (Transform t in new Transform[] { fuse, fuel, lamp })
        {
            if (t == null) continue;
            Collider c = t.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);        // these are only visuals
        }
        g.fuseVisual = fuse != null ? fuse.gameObject : null;
        g.fuelVisual = fuel != null ? fuel.gameObject : null;
        g.statusLamp = lamp != null ? lamp.GetComponent<Renderer>() : null;
        g.vibrate = body;
        g.elevators = new Elevator[0];
        g.doorsToUnlock = new InteractiveDoor[0];
        g.enableOnPower = new GameObject[0];
        g.disableOnPower = new GameObject[0];
        Save(root, "Generator");
    }

    static void BuildPickup(string fbxName, string keyId, string itemName, float scale)
    {
        GameObject model = Model(fbxName);
        if (model == null) return;
        GameObject root = new GameObject(fbxName);
        model.name = "Model";
        model.transform.SetParent(root.transform, false);
        model.transform.localScale = Vector3.one * scale;

        Renderer[] rs = root.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.center = b.center;
        bc.size = new Vector3(Mathf.Max(b.size.x * 1.3f, 0.15f), Mathf.Max(b.size.y * 1.1f, 0.15f), Mathf.Max(b.size.z * 1.3f, 0.15f));

        WorldPickup wp = root.AddComponent<WorldPickup>();
        wp.kind = WorldPickup.Kind.Key;
        wp.keyId = keyId;
        wp.itemName = itemName;
        wp.spinAndBob = true;
        wp.bobHeight = 0.03f;
        Save(root, fbxName);
    }

    static void BuildFloor2()
    {
        GameObject root = new GameObject("Floor2");
        string[] parts = { "Floor2_Shell", "Floor2_Props", "Floor2_Doors", "Floor2_Decals" };
        StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;

        foreach (string n in parts)
        {
            GameObject m = Model(n);
            if (m == null) continue;
            m.name = n;
            m.transform.SetParent(root.transform, false);

            if (n != "Floor2_Doors")
                foreach (Transform t in m.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);

            if (n == "Floor2_Decals")
                foreach (Renderer r in m.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
        }

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Door_"))
            {
                InteractiveDoor d = t.gameObject.AddComponent<InteractiveDoor>();
                if (t.name == "Door_Exit")
                {
                    d.locked = true;
                    d.requiredKeyId = "StairKey";
                    d.requiredKeyName = "Stairwell Key";
                }
            }
            else if (t.name.StartsWith("Light_"))
            {
                Light l = t.gameObject.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.86f, 0.62f);
                l.range = 7.5f; l.intensity = 1.1f; l.shadows = LightShadows.None;
                if (t.name.StartsWith("Light_Flicker"))
                {
                    FlickeringLight f = t.gameObject.AddComponent<FlickeringLight>();
                    f.interval = 4f; f.randomness = 3f; f.randomStartOffset = true; f.blinks = 4;
                }
            }
        }
        Save(root, "Floor2");
    }

    // ------------------------------------------------------------------ 3: place floor 2 above an elevator

    [MenuItem("Tools/Horror Floor 2/3 - Place Floor 2 above selected Elevator")]
    public static void PlaceFloor2()
    {
        Elevator el = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<Elevator>() : null;
        if (el == null)
        {
            EditorUtility.DisplayDialog("Floor 2", "Select the Elevator in the Hierarchy first.", "OK");
            return;
        }
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Floor2.prefab");
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("Floor 2", "Run Tools > Horror Floor 2 > 2 - Build Prefabs first.", "OK");
            return;
        }
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(inst, "Place Floor 2");
        inst.transform.SetPositionAndRotation(el.transform.position + el.transform.up * el.travelHeight, el.transform.rotation);
        Selection.activeGameObject = inst;
    }
}
#endif
