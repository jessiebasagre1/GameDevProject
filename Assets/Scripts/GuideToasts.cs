using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Story / guide messages ("toasts") that fade in at the bottom of the screen, one at a time, each only once:
//   1. when the game starts
//   2. when the blueprints of the 1st floor are found (tells the player to start the generator and go upstairs)
//   3. when the generator starts running
//   4. when all blueprints are found (go to the workbench)
//   5. when the shotgun is built
// Put this on an empty object in the GAME scene. Every text can be edited in the Inspector.
// It builds its own Canvas, so there is nothing to wire up.
public class GuideToasts : MonoBehaviour
{
    [Header("1. When the game starts")]
    public float startDelay = 2f;
    [TextArea(2, 4)]
    public string[] startLines =
    {
        "There are so many monsters here! I need to find a weapon to kill them.",
        "But before that, I need to find the blueprints."
    };

    [Header("2. Blueprints of the 1st floor are found (generator not running yet)")]
    [TextArea(2, 4)]
    public string[] halfwayNoPowerLines =
    {
        "I found half of the blueprints. The rest must be on the 2nd floor.",
        "The elevator has no power. I need to find a fuel can and a fuse to start the generator, then go to the 2nd floor."
    };

    [Header("2b. Same moment, but the generator is already running")]
    [TextArea(2, 4)]
    public string[] halfwayPoweredLines =
    {
        "I found half of the blueprints. The elevator works now.",
        "The rest of the blueprints must be on the 2nd floor."
    };

    [Header("3. The generator starts running")]
    [TextArea(2, 4)]
    public string[] generatorStartedLines =
    {
        "The generator is running! The elevator should have power now."
    };

    [Header("4. All blueprints found")]
    [TextArea(2, 4)]
    public string[] allBlueprintsLines =
    {
        "I have all the blueprints!",
        "Now I need to go to the workbench and craft the shotgun."
    };

    [Header("5. The shotgun is built")]
    [TextArea(2, 4)]
    public string[] shotgunBuiltLines =
    {
        "I have a weapon now. Time to kill these monsters."
    };

    [Header("Look")]
    public float bottomOffset = 230f;
    public float width = 1100f;
    public float fontSize = 34f;
    public Color textColor = new Color(0.95f, 0.95f, 0.9f);
    public bool italic = true;
    [Tooltip("How long a message stays: at least Min Time, or this many seconds per character")]
    public float secondsPerCharacter = 0.05f;
    public float minTime = 3.5f;
    public float fadeTime = 0.6f;
    public AudioClip toastSound;
    [Range(0f, 1f)] public float soundVolume = 0.6f;

    PlayerInventory inv;
    PlayerHealth health;
    BlueprintFloorSpawner spawner;
    Generator[] generators;

    bool startShown, halfwayShown, generatorShown, allShown, shotgunShown;
    float checkTimer, refreshTimer, startTimer;
    readonly Queue<string> queue = new Queue<string>();
    bool running;

    GameObject canvasRoot;
    TMP_Text label;
    CanvasGroup group;
    AudioSource src;

    void Awake()
    {
        BuildUI();
        src = gameObject.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.playOnAwake = false;
    }

    void Start()
    {
        inv = FindFirstObjectByType<PlayerInventory>();
        health = FindFirstObjectByType<PlayerHealth>();
        spawner = FindFirstObjectByType<BlueprintFloorSpawner>();
        generators = FindObjectsByType<Generator>(FindObjectsSortMode.None);
    }

    void Update()
    {
        bool hide = (health != null && health.isDead) || Time.timeScale == 0f;
        if (canvasRoot.activeSelf == hide) canvasRoot.SetActive(!hide);
        if (inv == null || Time.timeScale == 0f) return;

        // 1. start of the game
        if (!startShown)
        {
            startTimer += Time.deltaTime;
            if (startTimer >= startDelay) { startShown = true; Show(startLines); }
        }

        refreshTimer -= Time.deltaTime;
        if (refreshTimer <= 0f) { refreshTimer = 2f; generators = FindObjectsByType<Generator>(FindObjectsSortMode.None); }

        checkTimer -= Time.deltaTime;
        if (checkTimer > 0f) return;
        checkTimer = 0.3f;
        Check();
    }

    void Check()
    {
        if (!startShown) return;            // the opening message always comes first

        bool genRunning = false;
        foreach (Generator g in generators) if (g != null && g.IsRunning) { genRunning = true; break; }

        // 4. all blueprints
        if (!allShown && inv.HasAllBlueprints)
        {
            allShown = true;
            halfwayShown = true;            // never show the "half" message after this
            Show(allBlueprintsLines);
        }

        // 2. the blueprints of the 1st floor are found
        if (!halfwayShown && !inv.HasAllBlueprints && inv.Blueprints > 0 && FirstFloorDone())
        {
            halfwayShown = true;
            Show(genRunning ? halfwayPoweredLines : halfwayNoPowerLines);
        }

        // 3. the generator is running
        if (!generatorShown && genRunning)
        {
            generatorShown = true;
            Show(generatorStartedLines);
        }

        // 5. the shotgun is built
        if (!shotgunShown && inv.HasShotgun)
        {
            shotgunShown = true;
            Show(shotgunBuiltLines);
        }
    }

    // "half of the blueprints" = everything that lies on the 1st floor
    bool FirstFloorDone()
    {
        if (spawner != null && spawner.Floor1Spawned > 0)
            return spawner.Floor1Remaining == 0;
        return inv.Blueprints >= Mathf.Max(1, inv.blueprintsNeeded / 2);       // no spawner: simply half
    }

    // ------------------------------------------------------------------ toast queue

    public void Show(string[] lines)
    {
        if (lines == null) return;
        foreach (string l in lines)
            if (!string.IsNullOrEmpty(l)) queue.Enqueue(l);
        if (!running && queue.Count > 0) StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        running = true;
        while (queue.Count > 0)
        {
            string line = queue.Dequeue();
            label.text = line;
            if (toastSound != null) src.PlayOneShot(toastSound, soundVolume);
            yield return Fade(0f, 1f);
            yield return Wait(Mathf.Max(minTime, line.Length * secondsPerCharacter + 1f));
            yield return Fade(1f, 0f);
            yield return Wait(0.35f);
        }
        running = false;
    }

    IEnumerator Fade(float from, float to)
    {
        float t = 0f;
        while (t < fadeTime)
        {
            t += Time.deltaTime;
            group.alpha = Mathf.Lerp(from, to, t / fadeTime);
            yield return null;
        }
        group.alpha = to;
    }

    IEnumerator Wait(float seconds)
    {
        float t = 0f;
        while (t < seconds) { t += Time.deltaTime; yield return null; }      // stops while the game is paused
    }

    // ------------------------------------------------------------------ UI (built in code)

    void BuildUI()
    {
        canvasRoot = new GameObject("GuideToastCanvas");
        canvasRoot.transform.SetParent(transform, false);
        Canvas canvas = canvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;
        CanvasScaler scaler = canvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panel = new GameObject("Toast", typeof(RectTransform));
        panel.transform.SetParent(canvasRoot.transform, false);
        RectTransform pr = panel.GetComponent<RectTransform>();
        pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(0f, bottomOffset);
        pr.sizeDelta = new Vector2(width, 100f);
        group = panel.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.55f);
        bg.raycastTarget = false;
        VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(36, 36, 20, 20);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = panel.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(panel.transform, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.alignment = TextAlignmentOptions.Center;
        t.fontSize = fontSize;
        t.fontStyle = italic ? FontStyles.Italic : FontStyles.Normal;
        t.color = textColor;
        t.raycastTarget = false;
        t.outlineWidth = 0.2f;
        t.outlineColor = new Color32(0, 0, 0, 255);
        label = t;
    }
}
