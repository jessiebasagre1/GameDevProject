using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A two-floor elevator. It does nothing until it has POWER (the Generator calls SetPower(true)).
// The cabin carries the player up and down; the doors slide open on the floor it is parked at.
// The builder tool (Tools > Horror Floor 2 > 2 - Build Prefabs) puts this on the Elevator prefab and fills every slot.
public class Elevator : MonoBehaviour
{
    [System.Serializable]
    public class DoorPair
    {
        public Transform left;
        public Transform right;
    }

    class Leaf
    {
        public Transform t;
        public Vector3 closedLocal;
        public float sign;
    }

    [Header("Parts")]
    [Tooltip("The moving part: floor, walls, inner doors, buttons")]
    public Transform cabin;
    public DoorPair cabinDoors;
    [Tooltip("Element 0 = lower floor doors, element 1 = upper floor doors")]
    public DoorPair[] landingDoors = new DoorPair[2];
    public Light[] cabinLights;

    [Header("Floors")]
    [Tooltip("Height between the two floors, in metres. Floor 2 must sit exactly this far above floor 1.")]
    public float travelHeight = 4f;
    [Tooltip("0 = the cabin starts on the lower floor, 1 = on the upper floor")]
    public int startFloor = 0;
    public float travelTime = 6f;

    [Header("Doors")]
    public float doorSlideDistance = 0.6f;
    public float doorTime = 1.4f;

    [Header("Riding (the player is carried when standing inside this box)")]
    public Vector3 ridingCenter = new Vector3(0f, 1.2f, 0f);
    public Vector3 ridingSize = new Vector3(2f, 2.6f, 2f);

    [Header("Noise (the monster hears the motor)")]
    public bool makeNoise = true;
    public float noiseRadius = 22f;
    public float noiseInterval = 2.5f;

    [Header("Power")]
    [Tooltip("Tick for testing without the generator")]
    public bool startPowered = false;

    [Header("Sounds (optional)")]
    public AudioClip poweredSound;
    public AudioClip doorSound;
    public AudioClip moveLoop;
    public AudioClip dingSound;
    [Range(0f, 1f)] public float soundVolume = 1f;

    public event System.Action<bool> PowerChanged;

    public bool Powered { get { return powered; } }
    public bool IsMoving { get { return moving; } }
    public int CurrentFloor { get { return currentFloor; } }
    public bool DoorsOpen { get { return doorAmount > 0.5f; } }

    bool powered, moving;
    int currentFloor, dockedFloor;
    float doorAmount;
    Vector3 cabinBase, axis;
    Leaf[] cabinLeaves;
    Leaf[][] landingLeaves;
    CharacterController rider;
    AudioSource sfx, loop;

    void Awake()
    {
        if (cabin == null)
        {
            Debug.LogError("Elevator: the Cabin slot is empty.", this);
            enabled = false;
            return;
        }

        axis = transform.right;
        currentFloor = startFloor;
        dockedFloor = startFloor;
        cabinBase = cabin.position - Vector3.up * travelHeight * startFloor;

        cabinLeaves = MakeLeaves(cabinDoors);
        int n = landingDoors != null ? landingDoors.Length : 0;
        landingLeaves = new Leaf[n][];
        for (int i = 0; i < n; i++) landingLeaves[i] = MakeLeaves(landingDoors[i]);

        sfx = cabin.gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false; sfx.spatialBlend = 1f; sfx.minDistance = 2f; sfx.maxDistance = 25f;
        loop = cabin.gameObject.AddComponent<AudioSource>();
        loop.playOnAwake = false; loop.loop = true; loop.spatialBlend = 1f; loop.minDistance = 2f; loop.maxDistance = 25f;

        SetLights(false);
        doorAmount = 0f;
        ApplyDoors();
    }

    void Start()
    {
        FPSPlayer p = FindFirstObjectByType<FPSPlayer>();
        if (p != null) rider = p.GetComponent<CharacterController>();
        if (startPowered) SetPower(true);
    }

    // ---------- public ----------

    public void SetPower(bool on)
    {
        if (powered == on) return;
        powered = on;
        if (PowerChanged != null) PowerChanged(on);
        if (on)
        {
            Play(poweredSound);
            StartCoroutine(PowerOnRoutine());
        }
        else
        {
            SetLights(false);
        }
    }

    // returns false if it can't move right now (no power / already moving)
    public bool GoToFloor(int floor)
    {
        if (!powered || moving) return false;
        int max = landingDoors != null ? landingDoors.Length - 1 : 1;
        floor = Mathf.Clamp(floor, 0, Mathf.Max(0, max));
        if (floor == currentFloor)
        {
            if (!DoorsOpen) StartCoroutine(OpenHere());
            return true;
        }
        StartCoroutine(Travel(floor));
        return true;
    }

    // ---------- routines ----------

    IEnumerator PowerOnRoutine()
    {
        for (int i = 0; i < 6; i++)
        {
            SetLights(i % 2 == 1);
            yield return new WaitForSeconds(Random.Range(0.05f, 0.15f));
        }
        SetLights(true);
        yield return new WaitForSeconds(0.8f);
        if (!moving) yield return StartCoroutine(OpenHere());
    }

    IEnumerator OpenHere()
    {
        moving = true;
        Play(dingSound);
        yield return StartCoroutine(SetDoorsOpen(true));
        moving = false;
    }

    IEnumerator Travel(int target)
    {
        moving = true;
        yield return StartCoroutine(SetDoorsOpen(false));
        dockedFloor = -1;
        ApplyDoors();

        if (moveLoop != null) { loop.clip = moveLoop; loop.volume = soundVolume; loop.Play(); }
        if (makeNoise) MonsterAI.BroadcastNoise(cabin.position, noiseRadius);

        Vector3 a = FloorPos(currentFloor), b = FloorPos(target);
        float t = 0f, noiseTimer = 0f;
        while (t < travelTime)
        {
            t += Time.deltaTime;
            MoveCabin(Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t / travelTime)));
            noiseTimer += Time.deltaTime;
            if (makeNoise && noiseTimer >= noiseInterval)
            {
                noiseTimer = 0f;
                MonsterAI.BroadcastNoise(cabin.position, noiseRadius);
            }
            yield return null;
        }
        MoveCabin(b);
        currentFloor = target;
        dockedFloor = target;
        loop.Stop();
        Play(dingSound);
        yield return new WaitForSeconds(0.4f);
        yield return StartCoroutine(SetDoorsOpen(true));
        moving = false;
    }

    IEnumerator SetDoorsOpen(bool open)
    {
        float from = doorAmount, to = open ? 1f : 0f;
        if (Mathf.Approximately(from, to)) yield break;
        float duration = doorTime * Mathf.Abs(to - from), t = 0f;
        Play(doorSound);
        while (t < duration)
        {
            t += Time.deltaTime;
            doorAmount = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
            ApplyDoors();
            yield return null;
        }
        doorAmount = to;
        ApplyDoors();
    }

    // ---------- movement ----------

    Vector3 FloorPos(int floor)
    {
        return cabinBase + Vector3.up * travelHeight * floor;
    }

    void MoveCabin(Vector3 p)
    {
        Vector3 delta = p - cabin.position;
        bool carry = rider != null && IsRiding();

        if (carry && delta.y > 0f) rider.Move(delta);      // going up: lift the player first
        cabin.position = p;
        Physics.SyncTransforms();
        if (carry && delta.y <= 0f) rider.Move(delta);     // going down: the floor moves first, then the player
    }

    bool IsRiding()
    {
        Vector3 world = rider.transform.TransformPoint(rider.center);
        Vector3 l = cabin.InverseTransformPoint(world) - ridingCenter;
        return Mathf.Abs(l.x) <= ridingSize.x * 0.5f && Mathf.Abs(l.y) <= ridingSize.y * 0.5f && Mathf.Abs(l.z) <= ridingSize.z * 0.5f;
    }

    // ---------- doors ----------

    Leaf[] MakeLeaves(DoorPair p)
    {
        List<Leaf> list = new List<Leaf>();
        if (p == null) return list.ToArray();
        bool both = p.left != null && p.right != null;
        Vector3 mid = both ? (p.left.position + p.right.position) * 0.5f : Vector3.zero;
        AddLeaf(list, p.left, mid, both);
        AddLeaf(list, p.right, mid, both);
        return list.ToArray();
    }

    void AddLeaf(List<Leaf> list, Transform t, Vector3 mid, bool both)
    {
        if (t == null) return;
        float s = 1f;
        if (both) s = Vector3.Dot(t.position - mid, axis) >= 0f ? 1f : -1f;   // each leaf slides away from the centre
        list.Add(new Leaf { t = t, closedLocal = t.localPosition, sign = s });
    }

    void ApplyDoors()
    {
        Slide(cabinLeaves, doorAmount);
        for (int i = 0; i < landingLeaves.Length; i++)
            Slide(landingLeaves[i], i == dockedFloor ? doorAmount : 0f);
    }

    void Slide(Leaf[] leaves, float amount)
    {
        if (leaves == null) return;
        foreach (Leaf l in leaves)
        {
            Vector3 world = axis * (l.sign * doorSlideDistance * amount);
            Vector3 local = l.t.parent != null ? l.t.parent.InverseTransformVector(world) : world;
            l.t.localPosition = l.closedLocal + local;
        }
    }

    // ---------- misc ----------

    void SetLights(bool on)
    {
        if (cabinLights == null) return;
        foreach (Light l in cabinLights) if (l != null) l.enabled = on;
    }

    void Play(AudioClip clip)
    {
        if (clip != null && sfx != null) sfx.PlayOneShot(clip, soundVolume);
    }

    void OnDrawGizmosSelected()
    {
        if (cabin == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.matrix = cabin.localToWorldMatrix;
        Gizmos.DrawWireCube(ridingCenter, ridingSize);
        Gizmos.matrix = Matrix4x4.identity;
        Gizmos.color = Color.yellow;
        Vector3 b = Application.isPlaying ? cabinBase : cabin.position - Vector3.up * travelHeight * startFloor;
        for (int i = 0; i < 2; i++)
            Gizmos.DrawWireSphere(b + Vector3.up * (travelHeight * i + 0.1f), 0.2f);
    }
}
