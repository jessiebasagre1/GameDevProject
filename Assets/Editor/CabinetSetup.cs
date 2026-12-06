// Put this file in a folder named "Editor" (Assets/Editor/CabinetSetup.cs).
//
// Select a cabinet in the Hierarchy (the Cabinet model dragged into your scene), then choose
//     Tools > Horror Game > Set Up Selected Cabinet
// It adds the colliders and the InteractiveDrawer script to every drawer, so the player can open them.
// Do this once on one cabinet, drag that cabinet into the Project window to make a prefab, then place copies of the prefab.

using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CabinetSetup
{
    [MenuItem("Tools/Horror Game/Set Up Selected Cabinet")]
    public static void SetUpSelected()
    {
        GameObject[] selected = Selection.gameObjects;
        if (selected.Length == 0)
        {
            EditorUtility.DisplayDialog("Select a cabinet first",
                "Drag the Cabinet model into your scene, select it in the Hierarchy, then run this again.", "OK");
            return;
        }

        int cabinets = 0, drawers = 0, slots = 0;
        foreach (GameObject go in selected)
        {
            if (PrefabUtility.IsPartOfPrefabAsset(go))
            {
                EditorUtility.DisplayDialog("Use a copy in the scene",
                    "\"" + go.name + "\" is an asset in the Project window.\n\nDrag it into the scene, set that copy up, then drag the result back into the Project window to make your own prefab.", "OK");
                continue;
            }

            int d, s;
            if (SetUp(go, out d, out s))
            {
                cabinets++;
                drawers += d;
                slots += s;
            }
        }

        if (cabinets == 0)
        {
            EditorUtility.DisplayDialog("Nothing found",
                "I looked for a \"Cabinet_Body\" and objects named \"Drawer_1\", \"Drawer_2\"... inside the selected object and found none.\n\nSelect the root of the Cabinet model.", "OK");
            return;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Cabinet ready",
            cabinets + " cabinet(s) set up: " + drawers + " drawers and " + slots + " key slots.\n\n" +
            "Now drag the cabinet into the Project window to make a prefab, then place copies of it around the level.", "OK");
    }

    static bool SetUp(GameObject root, out int drawerCount, out int slotCount)
    {
        drawerCount = 0;
        slotCount = 0;

        Transform body = null;
        System.Collections.Generic.List<Transform> drawers = new System.Collections.Generic.List<Transform>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Cabinet_Body") body = t;
            else if (Regex.IsMatch(t.name, @"^Drawer_\d+$")) drawers.Add(t);
            else if (t.name.StartsWith("KeySlot")) slotCount++;
        }
        if (body == null && drawers.Count == 0) return false;

        // which way is the front? From the body toward the drawers.
        Vector3 outward = Vector3.zero;
        if (body != null)
        {
            foreach (Transform d in drawers)
                outward += Vector3.ProjectOnPlane(d.position - body.position, Vector3.up);
            if (outward.sqrMagnitude > 0.0001f) outward.Normalize();
        }

        // the body: a solid box, pulled back a little at the front so the drawer fronts are what the player hits first
        if (body != null) AddBox(body.gameObject, outward, 0.03f);

        foreach (Transform drawer in drawers)
        {
            if (drawer.GetComponent<InteractiveDrawer>() == null)
                Undo.AddComponent<InteractiveDrawer>(drawer.gameObject);

            // only the FRONT gets a collider, so the player can see and pick up things lying inside the open tray
            Transform front = drawer.Find(drawer.name + "_Front");
            if (front != null) AddBox(front.gameObject, Vector3.zero, 0f);
            drawerCount++;
        }
        return true;
    }

    // a BoxCollider that fits the mesh; "inset" shortens it along the horizontal axis that points to the front
    static void AddBox(GameObject go, Vector3 outward, float inset)
    {
        MeshFilter filter = go.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return;

        BoxCollider box = go.GetComponent<BoxCollider>();
        if (box == null) box = Undo.AddComponent<BoxCollider>(go);

        Bounds b = filter.sharedMesh.bounds;
        Vector3 center = b.center;
        Vector3 size = b.size;

        if (inset > 0f && outward != Vector3.zero)
        {
            Vector3 local = go.transform.InverseTransformDirection(outward);
            int axis = Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : 2;
            float sign = Mathf.Sign(local[axis]);
            size[axis] = Mathf.Max(0.01f, size[axis] - inset);
            center[axis] -= sign * inset / 2f;
        }

        box.center = center;
        box.size = size;
        EditorUtility.SetDirty(box);
    }
}
