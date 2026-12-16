using System.Collections.Generic;
using UnityEngine;

// Scatters pickups (health kits, shells...) around BOTH floors: a set number on floor 1 and a set number on floor 2,
// at random spots every run. Put it on an empty object in the GAME scene.
//   Floor 1: place empty objects around the first floor (three-dot menu: "Add a Floor 1 Spawn Point at the Scene View Center")
//   Floor 2: drag the Floor2 object into "Floor 2 Root". Every child whose name starts with "Marker_Health" is a spawn point.
public class FloorPickupSpawner : MonoBehaviour
{
    [Header("What to spawn (prefabs with a Collider)")]
    public GameObject[] prefabs;

    [Header("How many")]
    public int floor1Count = 3;
    public int floor2Count = 3;

    [Header("Floor 1 spawn points")]
    public Transform[] floor1Points;

    [Header("Floor 2")]
    [Tooltip("Drag the Floor2 object here. Children named like the prefix below become spawn points.")]
    public Transform floor2Root;
    public string floor2MarkerPrefix = "Marker_Health";
    [Tooltip("Extra floor 2 points you placed yourself (optional)")]
    public Transform[] floor2Points;

    [Header("Options")]
    public bool randomYaw = true;
    public bool parentToSpawnPoint = false;
    public bool useFixedSeed = false;
    public int seed = 1;
    public Color gizmoColor = new Color(0.3f, 1f, 0.4f, 0.9f);

    void Awake()
    {
        Spawn();
    }

    void Spawn()
    {
        if (prefabs == null || prefabs.Length == 0)
        {
            Debug.LogWarning("FloorPickupSpawner: no prefabs assigned.", this);
            return;
        }
        System.Random rng = useFixedSeed ? new System.Random(seed) : new System.Random();
        int a = SpawnOn(Valid(floor1Points), floor1Count, "floor 1", rng);
        int b = SpawnOn(Floor2Points(), floor2Count, "floor 2", rng);
        Debug.Log("FloorPickupSpawner (" + name + "): " + a + " on floor 1 and " + b + " on floor 2.", this);
    }

    int SpawnOn(List<Transform> points, int wanted, string floor, System.Random rng)
    {
        if (wanted <= 0) return 0;
        if (points.Count == 0)
        {
            Debug.LogWarning("FloorPickupSpawner: no spawn points on " + floor + ".", this);
            return 0;
        }
        if (wanted > points.Count)
        {
            Debug.LogWarning("FloorPickupSpawner: wanted " + wanted + " on " + floor + " but there are only " + points.Count + " spawn points.", this);
            wanted = points.Count;
        }
        Shuffle(points, rng);
        for (int i = 0; i < wanted; i++)
        {
            GameObject prefab = prefabs[rng.Next(prefabs.Length)];
            if (prefab == null) continue;
            Transform p = points[i];
            Quaternion rot = p.rotation;
            if (randomYaw) rot *= Quaternion.Euler(0f, rng.Next(360), 0f);
            Instantiate(prefab, p.position, rot, parentToSpawnPoint ? p : transform);
        }
        return wanted;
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
                if (t.name.StartsWith(floor2MarkerPrefix) && !list.Contains(t)) list.Add(t);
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

#if UNITY_EDITOR
    [ContextMenu("Add a Floor 1 Spawn Point at the Scene View Center")]
    void AddFloor1Point()
    {
        UnityEditor.SceneView view = UnityEditor.SceneView.lastActiveSceneView;
        Vector3 position = view != null ? view.pivot : transform.position;
        List<Transform> list = new List<Transform>();
        if (floor1Points != null) list.AddRange(floor1Points);

        GameObject go = new GameObject("F1_Point_" + (list.Count + 1));
        UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Add Spawn Point");
        go.transform.SetParent(transform, true);
        go.transform.position = position;

        UnityEditor.Undo.RecordObject(this, "Add Spawn Point");
        list.Add(go.transform);
        floor1Points = list.ToArray();
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    void OnDrawGizmos()
    {
        Gizmos.color = gizmoColor;
        if (floor1Points != null)
            foreach (Transform t in floor1Points) if (t != null) Gizmos.DrawWireSphere(t.position, 0.2f);
        foreach (Transform t in Floor2Points()) Gizmos.DrawWireSphere(t.position, 0.2f);
    }
}
