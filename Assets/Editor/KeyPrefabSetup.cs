// Put this file in a folder named "Editor" (Assets/Editor/KeyPrefabSetup.cs).
//
// Drag Key.fbx into your scene, select it, then choose
//     Tools > Horror Game > Set Up Selected Key
// It makes the key bigger and easy to pick up, gives it a brass material that is visible in the dark,
// adds the WorldPickup (Kind = Key) and the glow, and switches off the old glow cards.
// Then drag the key into the Project window to make a prefab and delete it from the scene.

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class KeyPrefabSetup
{
    const float KeyScale = 1.5f;     // the real key is tiny, so make it a bit bigger

    [MenuItem("Tools/Horror Game/Set Up Selected Key")]
    public static void SetUp()
    {
        GameObject go = Selection.activeGameObject;
        if (go == null)
        {
            EditorUtility.DisplayDialog("Select the key first", "Drag Key.fbx into your scene, select it in the Hierarchy, then run this again.", "OK");
            return;
        }
        if (PrefabUtility.IsPartOfPrefabAsset(go))
        {
            EditorUtility.DisplayDialog("Use a copy in the scene",
                "Drag the key into the scene first, set that copy up, then drag it back into the Project window to make your prefab.", "OK");
            return;
        }

        MeshFilter filter = go.GetComponent<MeshFilter>();
        if (filter == null) filter = go.GetComponentInChildren<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
        {
            EditorUtility.DisplayDialog("No key mesh found", "Select the root of the Key model (the object that has the key mesh).", "OK");
            return;
        }
        GameObject meshObject = filter.gameObject;

        // 1. bigger
        Undo.RecordObject(go.transform, "Set Up Key");
        if (Mathf.Approximately(go.transform.localScale.x, 1f)) go.transform.localScale = Vector3.one * KeyScale;

        // 2. the old glow cards from the model are replaced by PickupHighlight
        Transform oldGlow = go.transform.Find("Key_Glow");
        if (oldGlow != null) oldGlow.gameObject.SetActive(false);

        // 3. a generous collider so it is easy to aim at (not a trigger)
        BoxCollider box = meshObject.GetComponent<BoxCollider>();
        if (box == null) box = Undo.AddComponent<BoxCollider>(meshObject);
        Bounds b = filter.sharedMesh.bounds;
        box.isTrigger = false;
        box.center = b.center + Vector3.up * 0.0f;
        box.size = b.size + new Vector3(0.05f, 0.05f, 0.05f);        // a little larger than the key on every side

        // 4. the pickup
        WorldPickup pickup = go.GetComponent<WorldPickup>();
        if (pickup == null)
        {
            pickup = Undo.AddComponent<WorldPickup>(go);
            pickup.kind = WorldPickup.Kind.Key;
            pickup.keyId = "StorageKey";
            pickup.itemName = "Storage Room Key";
        }
        pickup.spinAndBob = false;                                    // it lies still in the drawer

        // 5. glow + light
        if (go.GetComponent<PickupHighlight>() == null) Undo.AddComponent<PickupHighlight>(go);

        // 6. a brass material that is visible even in the dark
        Material brass = MakeBrass();
        foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>())
        {
            if (oldGlow != null && r.transform.IsChildOf(oldGlow)) continue;
            Undo.RecordObject(r, "Set Up Key");
            r.sharedMaterial = brass;
        }

        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Key ready",
            "The key is set up:\n\n" +
            "- bigger, with an easy-to-hit collider\n- a brass material with a warm shine\n- WorldPickup (Kind = Key, Key Id \"StorageKey\")\n- a soft glow and light\n\n" +
            "Check the Key Id matches your door's Required Key Id, then drag the key into the Project window to make a prefab and delete it from the scene.", "OK");
    }

    static Material MakeBrass()
    {
        const string folder = "Assets/GeneratedUI";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "GeneratedUI");
        string path = folder + "/Key_Brass.mat";

        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        Shader shader = null;
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material m = new Material(shader);
        Color brass = new Color(0.85f, 0.62f, 0.22f, 1f);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", brass);
        if (m.HasProperty("_Color")) m.SetColor("_Color", brass);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.55f);       // fully metallic looks black in a dark room
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.6f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.6f);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(0.30f, 0.20f, 0.04f));

        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
