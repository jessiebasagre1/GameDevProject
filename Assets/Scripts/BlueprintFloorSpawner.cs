using System.Collections.Generic;
using UnityEngine;

// Spawns the blueprints so that BOTH floors always get some.
//   total = 4  ->  2 on floor 1 + 2 on floor 2   (positions inside each floor are random every run)
// Replace your old blueprint RandomPickupSpawner with this (disable or delete the old one).
// Put it on an empty object in the GAME scene.
public class BlueprintFloorSpawner : MonoBehaviour
{
    [Header("What to spawn")]
    [Tooltip("Blueprint pickup PREFABS (each needs a Collider and a WorldPickup, Kind = Blueprint). They are shuffled between the floors.")]
    public GameObject[] prefabs;
    [Tooltip("How many blueprints in total. 0 = use PlayerInventory > Blueprints Needed.")]
    public int totalCount = 0;

    [Header("How they are divided")]
    [Range(0f, 1f)]
    [Tooltip("0.5 = half upstairs. With 4 blueprints: 2 + 2. With 5: 3 upstairs (rounded up) + 2 downstairs.")]
    public float floor2Share = 0.5f;
    [Tooltip("Always put at least this many upstairs, so the player must use the elevator")]
    public int minOnFloor2 = 1;

    [Header("Floor 1: empty objects placed around the first floor")]
    public Transform[] floor1Points;

    [Header("Floor 2")]
    [Tooltip("Drag the Floor2 object here: every child named Marker_Blueprint... becomes a spawn point automatically")]
    public Transform floor2Root;
    [Tooltip("Extra floor 2 points you placed yourself (optional)")]
    public Transform[] floor2Points;

    [Header("Options")]
    public bool randomYaw = true;
    [Tooltip("Make each blueprint a child of its point (for points inside drawers)")]
    public bool parentToSpawnPoint = false;
    [Tooltip("Same positions every time, handy while testing")]
    public bool useFixedSeed = false;
    public int seed = 1;

    readonly List<GameObject> spawned = new List<GameObject>();
    readonly List<GameObject> spawned1 = new List<GameObject>();
    readonly List<GameObject> spawned2 = new List<GameObject>();

    // how many blueprints are still lying around on each floor (the objectives list reads these)
    public int Floor1Remaining { get { return CountLeft(spawned1); } }
    public int Floor2Remaining { get { return CountLeft(spawned2); } }
    public int Floor1Spawned { get { return spawned1.Count; } }
    public int Floor2Spawned { get { return spawned2.Count; } }

    static int CountLeft(List<GameObject> list)
    {
        int n = 0;
        foreach (GameObject go in list)
        {
            if (go == null) continue;
            Collider c = go.GetComponentInChildren<Collider>();
            if (c != null && c.enabled) n++;          // a collected pickup has its colliders switched off straight away
        }
        return n;
    }

    void Awake()
    {
        Spawn();
    }

    void Spawn()
    {
        if (prefabs == null || prefabs.Length == 0)
        {
            Debug.LogWarning("BlueprintFloorSpawner: no prefabs assigned.", this);
            return;
        }

        int total = totalCount > 0 ? totalCount : BlueprintsNeeded();
        List<Transform> p1 = Valid(floor1Points);
        List<Transform> p2 = Floor2Points();
        if (p1.Count + p2.Count == 0)
        {
            Debug.LogWarning("BlueprintFloorSpawner: no spawn points assigned.", this);
            return;
        }

        System.Random rng = useFixedSeed ? new System.Random(seed) : new System.Random();
        Shuffle(p1, rng);
        Shuffle(p2, rng);

        // how many on each floor
        int on2 = Mathf.CeilToInt(total * floor2Share - 0.0001f);
        on2 = Mathf.Max(on2, Mathf.Min(minOnFloor2, total));
        on2 = Mathf.Min(on2, total);
        int on1 = total - on2;

        // a floor with too few points hands its extras to the other floor
        if (on2 > p2.Count) { on1 += on2 - p2.Count; on2 = p2.Count; }
        if (on1 > p1.Count) { on2 += on1 - p1.Count; on1 = p1.Count; }
        if (on2 > p2.Count) on2 = p2.Count;

        if (on1 + on2 < total)
            Debug.LogWarning("BlueprintFloorSpawner: wanted " + total + " blueprints but there are only " + (on1 + on2) +
                             " spawn points (floor 1: " + p1.Count + ", floor 2: " + p2.Count + "). Add more points.", this);
        if (p1.Count == 0 || p2.Count == 0)
            Debug.LogWarning("BlueprintFloorSpawner: one floor has no spawn points, so all blueprints go to the other floor.", this);

        // prefabs are used in turn, in random order, so each floor gets a random mix
        List<GameObject> list = new List<GameObject>();
        for (int i = 0; i < on1 + on2; i++) list.Add(prefabs[i % prefabs.Length]);
        Shuffle(list, rng);

        int n = 0;
        for (int i = 0; i < on1; i++) spawned1.Add(Place(list[n++], p1[i], rng));
        for (int i = 0; i < on2; i++) spawned2.Add(Place(list[n++], p2[i], rng));

        Debug.Log("BlueprintFloorSpawner: " + on1 + " blueprint(s) on floor 1 and " + on2 + " on floor 2.", this);
        WarnIfBlueprintsAreMissing();
    }

    GameObject Place(GameObject prefab, Transform point, System.Random rng)
    {
        if (prefab == null) return null;
        Quaternion rot = point.rotation;
        if (randomYaw) rot *= Quaternion.Euler(0f, rng.Next(360), 0f);
        GameObject go = Instantiate(prefab, point.position, rot, parentToSpawnPoint ? point : transform);
        spawned.Add(go);
        return go;
    }

    int BlueprintsNeeded()
    {
        PlayerInventory inv = FindFirstObjectByType<PlayerInventory>();
        return inv != null ? inv.blueprintsNeeded : prefabs.Length;
    }

    List<Transform> Valid(Transform[] source)
    {
        List<Transform> list = new List<Transform>();
        if (source != null)
            foreach (Transform t in source)
                if (t != null && !list.Contains(t)) list.Add(t);
        return list;
    }

    List<Transform> Floor2Points()
    {
        List<Transform> list = Valid(floor2Points);
        if (floor2Root != null)
            foreach (Transform t in floor2Root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Marker_Blueprint") && !list.Contains(t)) list.Add(t);
        return list;
    }

    static void Shuffle<T>(List<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            T tmp = list[i]; list[i] = list[j]; list[j] = tmp;
        }
    }

    void WarnIfBlueprintsAreMissing()
    {
        int blueprints = 0;
        foreach (GameObject go in spawned)
        {
            WorldPickup wp = go.GetComponentInChildren<WorldPickup>();
            if (wp != null && wp.kind == WorldPickup.Kind.Blueprint) blueprints += wp.amount;
        }
        if (blueprints == 0) return;
        PlayerInventory inv = FindFirstObjectByType<PlayerInventory>();
        if (inv != null && blueprints < inv.blueprintsNeeded)
            Debug.LogWarning("BlueprintFloorSpawner: only " + blueprints + " blueprint(s) spawned but PlayerInventory needs " +
                             inv.blueprintsNeeded + ". The shotgun could never be built.", this);
    }

    // ---------------------------------------------------------------- editor helpers (three-dot menu on this component)

#if UNITY_EDITOR
    [ContextMenu("Add a Floor 1 Spawn Point at the Scene View Center")]
    void AddFloor1Point() { AddPoint(true); }

    [ContextMenu("Add a Floor 2 Spawn Point at the Scene View Center")]
    void AddFloor2Point() { AddPoint(false); }

    void AddPoint(bool floor1)
    {
        UnityEditor.SceneView view = UnityEditor.SceneView.lastActiveSceneView;
        Vector3 position = view != null ? view.pivot : transform.position;

        List<Transform> list = new List<Transform>();
        Transform[] current = floor1 ? floor1Points : floor2Points;
        if (current != null) list.AddRange(current);

        GameObject go = new GameObject((floor1 ? "F1_Point_" : "F2_Point_") + (list.Count + 1));
        UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Add Spawn Point");
        go.transform.SetParent(transform, true);
        go.transform.position = position;

        UnityEditor.Undo.RecordObject(this, "Add Spawn Point");
        list.Add(go.transform);
        if (floor1) floor1Points = list.ToArray(); else floor2Points = list.ToArray();
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.Selection.activeGameObject = go;
    }
#endif

    void OnDrawGizmos()
    {
        Draw(floor1Points, new Color(0.2f, 0.8f, 1f, 0.9f), "F1");
        Draw(Floor2Points().ToArray(), new Color(1f, 0.55f, 0.1f, 0.9f), "F2");
    }

    void Draw(Transform[] points, Color color, string label)
    {
        if (points == null) return;
        for (int i = 0; i < points.Length; i++)
        {
            Transform p = points[i];
            if (p == null) continue;
            Gizmos.color = color;
            Gizmos.DrawWireSphere(p.position, 0.2f);
#if UNITY_EDITOR
            UnityEditor.Handles.Label(p.position + Vector3.up * 0.3f, label + " blueprint " + (i + 1));
#endif
        }
    }
}