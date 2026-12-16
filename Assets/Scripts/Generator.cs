using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// The generator puzzle. The player must bring a FUSE and a FUEL CAN (both are normal WorldPickup keys),
// install them (press E at the generator) and start it. Starting is LOUD: the monster hears it.
// When it runs it powers the elevator(s), unlocks doors and switches lights on.
// The builder tool (Tools > Horror Floor 2 > 2 - Build Prefabs) puts this on the Generator prefab for you.
public class Generator : MonoBehaviour, IHoldInteractable
{
    [Header("Items the player must find (Key Id = the Key Id on each item's WorldPickup)")]
    public string fuseKeyId = "Fuse";
    public string fuseName = "Fuse";
    public string fuelKeyId = "FuelCan";
    public string fuelName = "Fuel Can";

    [Header("Starting")]
    [Tooltip("Seconds of cranking before the engine catches")]
    public float crankTime = 3f;
    [Tooltip("Seconds the lights sputter before the power stays on")]
    public float sputterTime = 1.2f;

    [Header("Pouring the fuel (hold the key)")]
    [Tooltip("Seconds the player must hold E to empty the can. If they stop, the progress is kept.")]
    public float pourTime = 4f;

    [Header("Noise (the monster hears it)")]
    public bool makeNoise = true;
    [Tooltip("One big bang when the engine starts")]
    public float startNoiseRadius = 45f;
    [Tooltip("Repeated noise while it runs")]
    public float runningNoiseRadius = 28f;
    public float noiseInterval = 3f;
    [Tooltip("The monster keeps hearing it for this many seconds after the start. 0 = for ever.")]
    public float loudSeconds = 40f;

    [Header("When the power comes on")]
    [Tooltip("Elevators that get power")]
    public Elevator[] elevators;
    [Tooltip("Doors that unlock (electronic doors)")]
    public InteractiveDoor[] doorsToUnlock;
    [Tooltip("Objects that are switched ON (lamps, signs...). They are hidden until the power is on.")]
    public GameObject[] enableOnPower;
    [Tooltip("Objects that are switched OFF (e.g. a 'NO POWER' sign)")]
    public GameObject[] disableOnPower;
    public UnityEvent onPowerOn;

    [Header("Look (the builder fills these in)")]
    public GameObject fuseVisual;
    public GameObject fuelVisual;
    public Renderer statusLamp;
    [Tooltip("The body shakes while the engine runs")]
    public Transform vibrate;
    public float vibrateAmount = 0.004f;
    public Color lampOffColor = new Color(0.9f, 0.05f, 0.04f);
    public Color lampOnColor = new Color(0.1f, 1f, 0.2f);

    [Header("Sounds (optional)")]
    public AudioClip insertSound;
    [Tooltip("Looped while the fuel is being poured")]
    public AudioClip pourLoop;
    [Tooltip("Played once when the can is empty")]
    public AudioClip fuelSound;
    public AudioClip failSound;
    public AudioClip crankSound;
    public AudioClip startSound;
    public AudioClip runLoop;
    [Range(0f, 1f)] public float soundVolume = 1f;

    public bool HasFuse { get; private set; }
    public bool HasFuel { get; private set; }
    public bool IsStarting { get; private set; }
    public bool IsRunning { get; private set; }

    AudioSource sfx, loop, pourSrc;
    float pourProgress, lastTick;
    bool pouring;
    Vector3 vibrateBase;
    float vibeScale;
    MaterialPropertyBlock block;

    void Awake()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false; sfx.spatialBlend = 1f; sfx.minDistance = 2f; sfx.maxDistance = 25f;
        loop = gameObject.AddComponent<AudioSource>();
        loop.playOnAwake = false; loop.loop = true; loop.spatialBlend = 1f; loop.minDistance = 2f; loop.maxDistance = 30f;

        pourSrc = gameObject.AddComponent<AudioSource>();
        pourSrc.playOnAwake = false; pourSrc.loop = true; pourSrc.spatialBlend = 1f; pourSrc.minDistance = 2f; pourSrc.maxDistance = 15f;

        if (vibrate != null) vibrateBase = vibrate.localPosition;
        if (fuseVisual != null) fuseVisual.SetActive(false);
        if (fuelVisual != null) fuelVisual.SetActive(false);
        SetPowerObjects(false);
        SetLamp(false);
    }

    void Update()
    {
        if (pouring && Time.time - lastTick > 0.25f) StopPour();      // safety: the key was released without HoldEnd
        if (vibrate != null && vibeScale > 0f)
            vibrate.localPosition = vibrateBase + Random.insideUnitSphere * (vibrateAmount * vibeScale);
    }

    // ---------- IInteractable / IHoldInteractable ----------

    public string GetPrompt(PlayerInventory inv, KeyCode key)
    {
        if (IsStarting || IsRunning) return null;
        if (inv != null)
        {
            if (!HasFuse && inv.HasKey(fuseKeyId)) return "Press " + key + " to install the " + fuseName;
            if (HasFuse && !HasFuel && inv.HasKey(fuelKeyId))
            {
                int pct = Mathf.RoundToInt(HoldProgress01 * 100f);
                if (pouring) return "Pouring fuel... " + pct + "%";
                return pourProgress > 0f ? "Hold " + key + " to keep pouring (" + pct + "%)" : "Hold " + key + " to pour in the " + fuelName;
            }
        }
        if (HasFuse && HasFuel) return "Press " + key + " to start the generator";
        return MissingText();
    }

    // true while the player should HOLD the key (pouring the fuel)
    public bool WantsHold(PlayerInventory inv)
    {
        return inv != null && !IsStarting && !IsRunning && HasFuse && !HasFuel && inv.HasKey(fuelKeyId);
    }

    public float HoldProgress01
    {
        get { return HasFuel ? 1f : (pourTime > 0f ? Mathf.Clamp01(pourProgress / pourTime) : 0f); }
    }

    public void HoldTick(PlayerInventory inv, float dt)
    {
        if (!WantsHold(inv)) { StopPour(); return; }
        lastTick = Time.time;
        if (!pouring)
        {
            pouring = true;
            if (fuelVisual != null) fuelVisual.SetActive(true);        // the can tips over beside the generator
            if (pourLoop != null) { pourSrc.clip = pourLoop; pourSrc.volume = soundVolume; pourSrc.Play(); }
        }
        pourProgress += dt;
        if (pourProgress >= pourTime)
        {
            inv.UseKey(fuelKeyId);
            HasFuel = true;
            StopPour();
            Play(fuelSound);
            inv.ShowMessage("The generator is full.");
        }
    }

    // the player let go, looked away or walked off: the progress stays, they can continue later
    public void HoldEnd() { StopPour(); }

    void StopPour()
    {
        pouring = false;
        if (pourSrc != null && pourSrc.isPlaying) pourSrc.Stop();
        if (!HasFuel && fuelVisual != null) fuelVisual.SetActive(false);   // the can is still in the player's hands
    }

    public void Interact(PlayerInventory inv)
    {
        if (inv == null || IsStarting || IsRunning) return;

        if (!HasFuse && inv.HasKey(fuseKeyId))
        {
            inv.UseKey(fuseKeyId);
            HasFuse = true;
            if (fuseVisual != null) fuseVisual.SetActive(true);
            Play(insertSound);
            inv.ShowMessage(fuseName + " installed.");
            return;
        }
        if (HasFuse && HasFuel)
        {
            StartCoroutine(StartUp(inv));
            return;
        }
        if (HasFuse && !HasFuel && inv.HasKey(fuelKeyId)) return;          // the fuel is poured by HOLDING the key
        Play(failSound);
        inv.ShowMessage(MissingText());
    }

    string MissingText()
    {
        if (!HasFuse) return "The generator needs a " + fuseName.ToLower() + ".";
        return "The generator is out of fuel.";
    }

    // ---------- start sequence ----------

    IEnumerator StartUp(PlayerInventory inv)
    {
        IsStarting = true;
        Play(crankSound);
        vibeScale = 0.4f;
        yield return new WaitForSeconds(crankTime);

        if (makeNoise) MonsterAI.BroadcastNoise(transform.position, startNoiseRadius);
        Play(startSound);
        vibeScale = 1f;

        // sputter: lamp and lights flicker, then stay on
        float t = 0f; bool on = false;
        while (t < sputterTime)
        {
            on = !on;
            SetLamp(on);
            SetPowerObjects(on);
            float wait = Random.Range(0.06f, 0.16f);
            yield return new WaitForSeconds(wait);
            t += wait;
        }

        IsStarting = false;
        IsRunning = true;
        SetLamp(true);
        SetPowerObjects(true);
        if (inv != null) inv.ShowMessage("The generator roars to life.");

        if (elevators != null)
            foreach (Elevator e in elevators) if (e != null) e.SetPower(true);
        if (doorsToUnlock != null)
            foreach (InteractiveDoor d in doorsToUnlock) if (d != null) d.Unlock();
        if (onPowerOn != null) onPowerOn.Invoke();

        if (runLoop != null)
        {
            loop.clip = runLoop; loop.volume = soundVolume; loop.Play();
        }
        if (makeNoise) StartCoroutine(NoiseLoop());
    }

    IEnumerator NoiseLoop()
    {
        float elapsed = 0f;
        while (loudSeconds <= 0f || elapsed < loudSeconds)
        {
            yield return new WaitForSeconds(noiseInterval);
            elapsed += noiseInterval;
            MonsterAI.BroadcastNoise(transform.position, runningNoiseRadius);
        }
    }

    // ---------- helpers ----------

    void SetPowerObjects(bool on)
    {
        if (enableOnPower != null)
            foreach (GameObject g in enableOnPower) if (g != null) g.SetActive(on);
        if (disableOnPower != null && IsRunning)
            foreach (GameObject g in disableOnPower) if (g != null) g.SetActive(false);
    }

    void SetLamp(bool on)
    {
        if (statusLamp == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        Color c = on ? lampOnColor : lampOffColor;
        statusLamp.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c);
        block.SetColor("_Color", c);
        block.SetColor("_EmissionColor", c * 1.5f);
        statusLamp.SetPropertyBlock(block);
    }

    void Play(AudioClip clip)
    {
        if (clip != null) sfx.PlayOneShot(clip, soundVolume);
    }
}