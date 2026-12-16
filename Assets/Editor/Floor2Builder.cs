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
//   Tools > Horror Floor 2 > 4 - Build Blood Prefabs
//   Tools > Horror Floor 2 > 5 - Let Monsters Path Through Doors (selected object)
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

    // blueprint spots on floor 2 (surfaces: desks, shelves, beds...). Positions are in the Blender model's
    // coordinates; Unity = (-x, z, -y).
    static readonly Vector3[] SpotPos =
    {
        new Vector3(-6.5f, -14.2f, 0.80f), new Vector3(-6.78f, -12.9f, 0.73f), new Vector3(-6.78f, -10.2f, 0.66f),
        new Vector3(-5.9f, -16.6f, 1.32f), new Vector3(6.0f, -8.8f, 0.62f),   new Vector3(5.9f, -14.0f, 0.88f),
        new Vector3(6.75f, -22.0f, 0.73f), new Vector3(-3.55f, -3.4f, 0.56f), new Vector3(3.6f, -3.2f, 0.50f),
        new Vector3(2.4f, -12.4f, 0.86f),  new Vector3(6.3f, -18.2f, 0.41f),  new Vector3(-5.5f, -22.3f, 0.60f)
    };
    static readonly string[] SpotName =
    {
        "Desk", "NurseShelf", "WardBedside", "FilingCabinet", "WardBed", "OpTrolley",
        "ClosetShelf", "LobbyCouch", "LobbyBench", "OpSink", "Crate", "BathTub"
    };

    // beds that can be hidden under: name, x, y (Blender coordinates, Unity = (-x, z, -y)) and the bed's rotation in degrees.
    // Every bed has its head against a wall; the player slides in and out at the foot end.
    static readonly string[] BedName = { "Bed_W1a", "Bed_W1b", "Bed_W1c", "Bed_E1a", "Bed_E1b" };
    static readonly Vector2[] BedPos = { new Vector2(-6.0f, -7.7f), new Vector2(-6.0f, -9.4f), new Vector2(-5.9f, -11.0f), new Vector2(6.0f, -7.0f), new Vector2(6.0f, -8.8f) };
    static readonly float[] BedRz = { 90f, 90f, 112f, -90f, -90f };

    // health kit spots on floor 2 (floor level). Blender coordinates, Unity = (-x, z, -y).
    static readonly Vector3[] HealthPos =
    {
        new Vector3(3.4f, -4.6f, 0f),  new Vector3(-1.0f, -22.4f, 0f), new Vector3(1.1f, -17.6f, 0f),
        new Vector3(-3.0f, -8.9f, 0f), new Vector3(-4.3f, -15.7f, 0f), new Vector3(-3.6f, -18.4f, 0f),
        new Vector3(3.0f, -10.6f, 0f), new Vector3(6.3f, -16.6f, 0f),  new Vector3(3.5f, -20.4f, 0f)
    };
    static readonly string[] HealthName = { "Lobby", "CorridorEnd", "Corridor", "WardA", "NurseOffice", "Bathroom", "WardB", "OpRoom", "Closet" };

    static readonly string[] Models =
    {
        "Elevator", "Generator", "Pickup_Fuse", "Pickup_FuelCan",
        "Floor2_Shell", "Floor2_Props", "Floor2_Doors", "Floor2_Decals",
        "Floor2_Decals_Separate", "Blood_Library", "Pickup_HealthKit"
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
            if (n == "Pickup_HealthKit" && !File.Exists(Root + "/Models/Pickup_HealthKit.fbx")) continue;     // optional model
            bool collider = !(n.StartsWith("Floor2_Decals") || n == "Blood_Library" || n.StartsWith("Pickup_"));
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
        BuildHealthKit();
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

    // ------------------------------------------------------------------ health kit

    static void BuildHealthKit()
    {
        GameObject root = new GameObject("Pickup_HealthKit");
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/Pickup_HealthKit.fbx");
        if (fbx != null)
        {
            GameObject model = Object.Instantiate(fbx);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
        }
        else MakePrimitiveKit(root.transform);          // no model yet: a simple white case with a red cross

        Renderer[] rs = root.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.center = b.center;
        bc.size = new Vector3(Mathf.Max(b.size.x * 1.2f, 0.2f), Mathf.Max(b.size.y * 1.1f, 0.2f), Mathf.Max(b.size.z * 1.2f, 0.2f));

        // a faint green glow so the kit can be found in the dark (delete the "Glow" child if you don't want it)
        GameObject glow = new GameObject("Glow");
        glow.transform.SetParent(root.transform, false);
        glow.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        Light l = glow.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(0.55f, 1f, 0.6f); l.intensity = 0.6f; l.range = 2.4f; l.shadows = LightShadows.None;

        root.AddComponent<HealthKit>();
        Save(root, "Pickup_HealthKit");
    }

    static void MakePrimitiveKit(Transform parent)
    {
        Material white = FlatMaterial("HK_Case", new Color(0.86f, 0.86f, 0.82f), 0.4f);
        Material red = FlatMaterial("HK_Red", new Color(0.8f, 0.05f, 0.04f), 0.35f);
        Material dark = FlatMaterial("HK_Dark", new Color(0.12f, 0.12f, 0.12f), 0.2f);
        Material brass = FlatMaterial("HK_Brass", new Color(0.62f, 0.46f, 0.14f), 0.5f);

        Part(parent, "Case", new Vector3(0f, 0.12f, 0f), new Vector3(0.34f, 0.24f, 0.12f), white);
        Part(parent, "Seam", new Vector3(0f, 0.149f, 0f), new Vector3(0.346f, 0.01f, 0.126f), dark);
        foreach (float z in new float[] { 0.062f, -0.062f })                 // red cross on both big sides
        {
            Part(parent, "CrossH", new Vector3(0f, 0.08f, z), new Vector3(0.13f, 0.042f, 0.006f), red);
            Part(parent, "CrossV", new Vector3(0f, 0.08f, z), new Vector3(0.042f, 0.13f, 0.006f), red);
        }
        foreach (float x in new float[] { -0.115f, 0.115f })
            Part(parent, "Latch", new Vector3(x, 0.149f, 0.065f), new Vector3(0.035f, 0.055f, 0.012f), brass);
        foreach (float x in new float[] { -0.07f, 0.07f })
            Part(parent, "HandlePost", new Vector3(x, 0.26f, 0f), new Vector3(0.022f, 0.04f, 0.022f), dark);
        Part(parent, "HandleBar", new Vector3(0f, 0.285f, 0f), new Vector3(0.164f, 0.022f, 0.026f), dark);
    }

    static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = size;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static Material FlatMaterial(string name, Color c, float smooth)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        bool urp;
        Shader shader = FindLitShader(out urp);
        string path = Root + "/Materials/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else m.shader = shader;
        MatItem item = new MatItem();
        item.name = name; item.tex = 0; item.nonorm = 1; item.alpha = 0;
        item.color = new float[] { c.r, c.g, c.b };
        item.smooth = smooth; item.metal = 0f; item.emis = null; item.emisS = 0f;
        Configure(m, item, urp);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void BuildFloor2()
    {
        GameObject root = new GameObject("Floor2");
        // use the separate (one object per blood stain) decals if that model exists, otherwise the merged one
        bool separate = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/Floor2_Decals_Separate.fbx") != null;
        string[] parts = { "Floor2_Shell", "Floor2_Props", "Floor2_Doors", separate ? "Floor2_Decals_Separate" : "Floor2_Decals" };
        StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;

        foreach (string n in parts)
        {
            GameObject m = Model(n);
            if (m == null) continue;
            m.name = n;
            m.transform.SetParent(root.transform, false);

            if (n != "Floor2_Doors" && n != "Floor2_Decals_Separate")
                foreach (Transform t in m.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);

            if (n.StartsWith("Floor2_Decals"))
                foreach (Renderer r in m.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
        }

        // hiding spots: every bed gets a HidingSpot with its hide point under the bed and its exit point at the foot end
        for (int i = 0; i < BedName.Length; i++)
        {
            Transform bed = Find(root.transform, BedName[i]);
            if (bed == null) continue;
            float rz = BedRz[i] * Mathf.Deg2Rad;
            Vector3 centre = new Vector3(-BedPos[i].x, 0f, -BedPos[i].y);
            Vector3 foot = new Vector3(-Mathf.Sin(rz), 0f, Mathf.Cos(rz));       // away from the headboard
            Quaternion look = Quaternion.LookRotation(foot);

            Transform hide = new GameObject("HidePoint").transform;
            hide.SetParent(bed, true);
            hide.position = centre; hide.rotation = look;                      // you look out toward the foot end
            Transform exit = new GameObject("ExitPoint").transform;
            exit.SetParent(bed, true);
            exit.position = centre + foot * 1.7f; exit.rotation = look;

            HidingSpot spot = bed.gameObject.AddComponent<HidingSpot>();
            spot.hidePoint = hide;
            spot.exitPoint = exit;
            spot.cameraHeightAboveFloor = 0.25f;
        }

        // spawn points for the BlueprintFloorSpawner
        Transform spots = new GameObject("BlueprintSpots").transform;
        spots.SetParent(root.transform, false);
        for (int i = 0; i < SpotPos.Length; i++)
        {
            GameObject g = new GameObject("Marker_Blueprint_" + (i + 1).ToString("00") + "_" + SpotName[i]);
            g.transform.SetParent(spots, false);
            g.transform.localPosition = new Vector3(-SpotPos[i].x, SpotPos[i].z, -SpotPos[i].y);
        }

        // spawn points for the FloorPickupSpawner (health kits)
        Transform health = new GameObject("HealthSpots").transform;
        health.SetParent(root.transform, false);
        for (int i = 0; i < HealthPos.Length; i++)
        {
            GameObject g = new GameObject("Marker_Health_" + (i + 1).ToString("00") + "_" + HealthName[i]);
            g.transform.SetParent(health, false);
            g.transform.localPosition = new Vector3(-HealthPos[i].x, HealthPos[i].z, -HealthPos[i].y);
        }

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Door_"))
            {
                InteractiveDoor d = t.gameObject.AddComponent<InteractiveDoor>();
                SetNavIgnore(t.gameObject);          // a closed door must not cut the NavMesh, or the monster can't path through the doorway
                if (t.name == "Door_Exit")
                {
                    d.locked = true;                 // sealed: no key opens it, the player must kill the monsters instead
                    d.requiredKeyId = "";
                    d.requiredKeyName = "";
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
        Transform keyMarker = Find(root.transform, "Marker_StairKey");      // there is no master key any more
        if (keyMarker != null) Object.DestroyImmediate(keyMarker.gameObject);
        Save(root, "Floor2");
    }

    // ------------------------------------------------------------------ 4: blood library prefabs

    [MenuItem("Tools/Horror Floor 2/4 - Build Blood Prefabs")]
    public static void BuildBloodPrefabs()
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/Blood_Library.fbx");
        if (fbx == null)
        {
            EditorUtility.DisplayDialog("Blood", "Blood_Library.fbx not found. Run step 1 first.", "OK");
            return;
        }
        if (!AssetDatabase.IsValidFolder(Root + "/Prefabs")) AssetDatabase.CreateFolder(Root, "Prefabs");
        string folder = Root + "/Prefabs/Blood";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Root + "/Prefabs", "Blood");

        GameObject temp = Object.Instantiate(fbx);
        List<Transform> kids = new List<Transform>();
        foreach (Transform t in temp.transform) kids.Add(t);

        int count = 0;
        foreach (Transform k in kids)
        {
            GameObject root = new GameObject(k.name);
            k.SetParent(root.transform, false);
            k.localPosition = Vector3.zero;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            PrefabUtility.SaveAsPrefabAsset(root, folder + "/" + root.name + ".prefab");
            Object.DestroyImmediate(root);
            count++;
        }
        Object.DestroyImmediate(temp);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Floor2: " + count + " blood prefabs created in " + folder);
    }

    // ------------------------------------------------------------------ 5: let monsters path through doors

    // Adds a NavMeshModifier set to "Remove Object" (called "Ignore From Build" in older packages) so the closed
    // door does not cut the doorway out of the NavMesh. Uses reflection so this file still compiles even if the
    // AI Navigation package is missing or a different version.
    static bool SetNavIgnore(GameObject go)
    {
        System.Type t = System.Type.GetType("Unity.AI.Navigation.NavMeshModifier, Unity.AI.Navigation");
        if (t == null) return false;
        Component c = go.GetComponent(t);
        if (c == null) c = Undo.AddComponent(go, t);
        Undo.RecordObject(c, "NavMesh Modifier");

        bool ok = false;
        System.Reflection.PropertyInfo mode = t.GetProperty("mode");                  // AI Navigation 2.x: Mode = Remove Object
        if (mode != null && mode.PropertyType.IsEnum)
        {
            foreach (string name in System.Enum.GetNames(mode.PropertyType))
                if (name.ToLower().Contains("remove"))
                {
                    mode.SetValue(c, System.Enum.Parse(mode.PropertyType, name));
                    ok = true;
                    break;
                }
        }
        if (!ok)
        {
            System.Reflection.PropertyInfo ignore = t.GetProperty("ignoreFromBuild");  // older packages: Ignore From Build
            if (ignore != null) { ignore.SetValue(c, true); ok = true; }
        }
        EditorUtility.SetDirty(c);
        return ok;
    }

    [MenuItem("Tools/Horror Floor 2/5 - Let Monsters Path Through Doors (selected object)")]
    public static void FixDoorsUnderSelection()
    {
        if (Selection.activeGameObject == null)
        {
            EditorUtility.DisplayDialog("Doors", "Select the Floor2 object (or any parent of the doors) in the Hierarchy first.", "OK");
            return;
        }
        int n = 0;
        foreach (InteractiveDoor d in Selection.activeGameObject.GetComponentsInChildren<InteractiveDoor>(true))
            if (SetNavIgnore(d.gameObject)) n++;
        if (n == 0)
            EditorUtility.DisplayDialog("Doors", "No doors were changed. Either there are no InteractiveDoor objects under the selection, or the AI Navigation package (NavMeshModifier) is not installed.", "OK");
        else
            Debug.Log("Floor2: " + n + " door(s) now ignored by the NavMesh bake. Bake the NavMesh again.");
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