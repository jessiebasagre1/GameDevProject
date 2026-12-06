using System.Collections.Generic;
using UnityEngine;

// Put this on an empty object in the GAME scene (call it "BlueprintSpawner").
// Every time the scene loads, it picks random spawn points from the array and creates the pickups there,
// so the blueprints are in different places each run.
// You can add a second one for shotgun shells (different prefab, different count, different spawn points).
public class RandomPickupSpawner : MonoBehaviour
{
    [Header("What to spawn")]
    [Tooltip("Pickup PREFABS (each needs a Collider and a WorldPickup). With 4 prefabs and Count 4, you get one of each.")]
    public GameObject[] prefabs;
    [Tooltip("How many to spawn in total. If you have fewer prefabs than this, they are used again in order.")]
    public int count = 4;

    [Header("Where: empty objects placed around the level")]
    public Transform[] spawnPoints;
    [Tooltip("Also turn each pickup by a random angle (they face the point's direction otherwise)")]
    public bool randomYaw = false;
    [Tooltip("Make each pickup a child of its spawn point. Tick this for keys placed in drawers, so the key slides out with the drawer.")]
    public bool parentToSpawnPoint = false;

    [Header("Testing")]
    [Tooltip("Tick to get the SAME positions every time, handy while testing")]
    public bool useFixedSeed = false;
    public int seed = 1;

    readonly List<GameObject> spawned = new List<GameObject>();

    void Awake()
    {
        Spawn();
    }

    void Spawn()
    {
        if (prefabs == null || prefabs.Length == 0)
        {
            Debug.LogWarning("RandomPickupSpawner: no prefabs assigned.", this);
            return;
        }

        // only the spawn points that are really assigned
        List<Transform> points = new List<Transform>();
        if (spawnPoints != null)
            foreach (Transform p in spawnPoints)
                if (p != null) points.Add(p);

        if (points.Count == 0)
        {
            Debug.LogWarning("RandomPickupSpawner: no spawn points assigned.", this);
            return;
        }

        System.Random rng = useFixedSeed ? new System.Random(seed) : new System.Random();

        // shuffle the points, then use the first ones: every pickup gets its own, different spot
        for (int i = points.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            Transform tmp = points[i];
            points[i] = points[j];
            points[j] = tmp;
        }

        int n = Mathf.Min(count, points.Count);
        for (int i = 0; i < n; i++)
        {
            GameObject prefab = prefabs[i % prefabs.Length];
            if (prefab == null) continue;

            Quaternion rotation = points[i].rotation;
            if (randomYaw) rotation *= Quaternion.Euler(0f, rng.Next(360), 0f);

            Transform parent = parentToSpawnPoint ? points[i] : transform;
            spawned.Add(Instantiate(prefab, points[i].position, rotation, parent));
        }

        if (count > points.Count)
        {
            Debug.LogWarning("RandomPickupSpawner: Count is " + count + " but there are only " + points.Count +
                             " spawn points, so only " + n + " were spawned. Add more spawn points.", this);
        }

        WarnIfBlueprintsAreMissing();
    }

    // the shotgun can't be built if fewer blueprints exist than PlayerInventory asks for
    void WarnIfBlueprintsAreMissing()
    {
        int blueprints = 0;
        foreach (GameObject go in spawned)
        {
            WorldPickup wp = go.GetComponentInChildren<WorldPickup>();
            if (wp != null && wp.kind == WorldPickup.Kind.Blueprint) blueprints += wp.amount;
        }
        if (blueprints == 0) return;

        PlayerInventory inventory = FindFirstObjectByType<PlayerInventory>();
        if (inventory != null && blueprints < inventory.blueprintsNeeded)
        {
            Debug.LogWarning("RandomPickupSpawner: only " + blueprints + " blueprint(s) were spawned, but PlayerInventory needs " +
                             inventory.blueprintsNeeded + ". The shotgun could never be built.", this);
        }
    }

    // ---------------------------------------------------------------- editor helpers (the three-dot menu on this component)

    // fills the array with every object in the scene named "KeySlot..." (one in each cabinet drawer)
    [ContextMenu("Find All Key Slots in the Scene")]
    void FindKeySlots()
    {
        List<Transform> list = new List<Transform>();
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name.StartsWith("KeySlot")) list.Add(t);
        spawnPoints = list.ToArray();
        Debug.Log("RandomPickupSpawner: found " + spawnPoints.Length + " key slot(s).", this);
    }

    [ContextMenu("Use All Child Objects as Spawn Points")]
    void UseChildrenAsSpawnPoints()
    {
        List<Transform> list = new List<Transform>();
        foreach (Transform child in transform) list.Add(child);
        spawnPoints = list.ToArray();
    }

#if UNITY_EDITOR
    [ContextMenu("Add a Spawn Point at the Scene View Center")]
    void AddSpawnPointAtSceneView()
    {
        UnityEditor.SceneView view = UnityEditor.SceneView.lastActiveSceneView;
        Vector3 position = view != null ? view.pivot : transform.position;     // the spot you are looking at

        List<Transform> list = new List<Transform>();
        if (spawnPoints != null) list.AddRange(spawnPoints);

        GameObject go = new GameObject("SpawnPoint_" + (list.Count + 1));
        UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Add Spawn Point");
        go.transform.SetParent(transform, true);
        go.transform.position = position;

        UnityEditor.Undo.RecordObject(this, "Add Spawn Point");
        list.Add(go.transform);
        spawnPoints = list.ToArray();
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.Selection.activeGameObject = go;
    }
#endif

    // shows every spawn point in the Scene view
    void OnDrawGizmos()
    {
        if (spawnPoints == null) return;

        for (int i = 0; i < spawnPoints.Length; i++)
        {
            Transform p = spawnPoints[i];
            if (p == null) continue;

            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.9f);
            Gizmos.DrawWireSphere(p.position, 0.25f);
            Gizmos.DrawRay(p.position, p.forward * 0.5f);
#if UNITY_EDITOR
            UnityEditor.Handles.Label(p.position + Vector3.up * 0.35f, "Spawn " + (i + 1));
#endif
        }
    }
}