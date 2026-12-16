using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// A clear objectives list in the top-left corner, plus a big "NEW OBJECTIVE" banner:
//
//   OBJECTIVES
//   [ ] Find the shotgun blueprints (2/4)      <- the current step is bright, with hints underneath
//   [ ] Fix the generator
//   [ ] Build the shotgun at the workbench
//   [ ] Kill the monsters
//
// It builds its own Canvas, so there is nothing to wire up. Put this on an empty object in the GAME scene.
// It reads the game state, so the steps tick off by themselves in whatever order the player does them.
public class ObjectiveTracker : MonoBehaviour
{
    [Header("Optional (found automatically when left empty)")]
    [Tooltip("Lets the list say how many blueprints are left on each floor")]
    public BlueprintFloorSpawner blueprintSpawner;

    [Header("Wording")]
    public string blueprintsText = "Find the shotgun blueprints";
    public string generatorText = "Fix the generator";
    public string shotgunText = "Build the shotgun at the workbench";
    public string monstersText = "Kill the monsters";
    public bool showFloorHints = true;

    [Header("Look")]
    public Vector2 panelOffset = new Vector2(30f, -30f);      // distance from the top-left corner
    public float panelWidth = 680f;
    public float fontSize = 26f;
    public Color titleColor = new Color(0.85f, 0.85f, 0.85f);
    public Color currentColor = new Color(1f, 0.92f, 0.45f);
    public Color idleColor = new Color(0.72f, 0.72f, 0.72f);
    public Color doneColor = new Color(0.45f, 0.85f, 0.45f);
    public Color hintColor = new Color(0.8f, 0.8f, 0.8f);

    [Header("Banner")]
    public float bannerTime = 3.5f;
    public AudioClip newObjectiveSound;
    public AudioClip completeSound;
    [Range(0f, 1f)] public float soundVolume = 0.8f;

    [Header("When everything is done")]
    public UnityEvent onAllComplete;

    const int Blueprints = 0, GeneratorStep = 1, Shotgun = 2, Monsters = 3;

    PlayerInventory inv;
    PlayerHealth health;
    Generator[] generators;
    MonsterHealth[] monsters;
    float refreshTimer, textTimer;

    bool[] visible = new bool[4], done = new bool[4], prevDone = new bool[4];
    int cur = -1, prevCur = -2;
    bool allDoneFired, firstEval = true;
    string lastText;

    GameObject canvasRoot;
    TMP_Text panelText, bannerText;
    AudioSource src;
    readonly Queue<string> bannerQueue = new Queue<string>();
    bool bannerRunning;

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
        if (blueprintSpawner == null) blueprintSpawner = FindFirstObjectByType<BlueprintFloorSpawner>();
        Refresh();
    }

    void Update()
    {
        bool hide = (health != null && health.isDead) || Time.timeScale == 0f;
        if (canvasRoot.activeSelf == hide) canvasRoot.SetActive(!hide);
        if (hide || inv == null) return;

        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f) { refreshTimer = 1f; Refresh(); }

        textTimer -= Time.unscaledDeltaTime;
        if (textTimer <= 0f) { textTimer = 0.2f; Evaluate(); }
    }

    void Refresh()
    {
        generators = FindObjectsByType<Generator>(FindObjectsSortMode.None);
        monsters = FindObjectsByType<MonsterHealth>(FindObjectsSortMode.None);
    }

    // ------------------------------------------------------------------ state

    bool GeneratorRunning()
    {
        foreach (Generator g in generators) if (g != null && g.IsRunning) return true;
        return false;
    }

    int MonstersAlive()
    {
        int n = 0;
        foreach (MonsterHealth m in monsters) if (m != null && !m.IsDead) n++;
        return n;
    }

    void Evaluate()
    {
        bool hasGen = generators != null && generators.Length > 0;
        bool hasMon = monsters != null && monsters.Length > 0;
        bool genRunning = hasGen && GeneratorRunning();
        int alive = hasMon ? MonstersAlive() : 0;

        visible[Blueprints] = true;
        visible[GeneratorStep] = hasGen;
        visible[Shotgun] = true;
        visible[Monsters] = hasMon;

        done[Blueprints] = inv.HasAllBlueprints || inv.HasShotgun;
        done[GeneratorStep] = genRunning;
        done[Shotgun] = inv.HasShotgun;
        done[Monsters] = hasMon && inv.HasShotgun && alive == 0;

        // the current step = the first one not finished
        cur = -1;
        for (int i = 0; i < 4; i++)
            if (visible[i] && !done[i]) { cur = i; break; }

        // blueprints still lie upstairs but the elevator has no power: the generator comes first
        bool f1 = blueprintSpawner != null && blueprintSpawner.Floor1Remaining == 0;
        bool f2 = blueprintSpawner != null && blueprintSpawner.Floor2Remaining > 0;
        if (cur == Blueprints && hasGen && !genRunning && f1 && f2) cur = GeneratorStep;

        Announce();
        BuildText(genRunning, alive);
    }

    // ------------------------------------------------------------------ text

    string Name(int i)
    {
        switch (i)
        {
            case Blueprints: return blueprintsText;
            case GeneratorStep: return generatorText;
            case Shotgun: return shotgunText;
            default: return monstersText;
        }
    }

    static string Col(Color c, string s) { return "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">" + s + "</color>"; }

    void BuildText(bool genRunning, int alive)
    {
        StringBuilder sb = new StringBuilder();
        bool all = cur == -1;
        sb.Append(Col(titleColor, "<b>OBJECTIVES</b>")).Append('\n');

        for (int i = 0; i < 4; i++)
        {
            if (!visible[i]) continue;
            string label = Name(i);
            if (i == Blueprints) label += " (" + inv.Blueprints + "/" + inv.blueprintsNeeded + ")";
            if (i == Monsters && alive > 0) label += " (" + alive + " left)";

            if (done[i]) sb.Append(Col(doneColor, "[x] <s>" + label + "</s>"));
            else if (i == cur) sb.Append(Col(currentColor, "<b>[ ] " + label + "</b>"));
            else sb.Append(Col(idleColor, "[ ] " + label));
            sb.Append('\n');

            if (i == cur)
                foreach (string hint in Hints(i, genRunning))
                    sb.Append("<size=80%><indent=2.2em>").Append(Col(hintColor, hint)).Append("</indent></size>\n");
        }
        if (all) sb.Append(Col(doneColor, "<b>All objectives complete</b>"));

        string text = sb.ToString().TrimEnd('\n');
        if (text != lastText) { lastText = text; panelText.text = text; }
    }

    List<string> Hints(int step, bool genRunning)
    {
        List<string> h = new List<string>();
        switch (step)
        {
            case Blueprints:
                if (blueprintSpawner != null && showFloorHints)
                {
                    int a = blueprintSpawner.Floor1Remaining, b = blueprintSpawner.Floor2Remaining;
                    h.Add("1st floor: " + (a > 0 ? a + " left" : "all found") + "   |   2nd floor: " + (b > 0 ? b + " left" : "all found"));
                    if (a == 0 && b > 0 && genRunning) h.Add("The elevator works now. Go to the 2nd floor.");
                }
                else h.Add("Search the rooms, shelves and drawers.");
                break;

            case GeneratorStep:
                Generator g = null;
                foreach (Generator x in generators) if (x != null) { g = x; break; }
                if (g == null) break;
                bool fuseCarried = inv.HasKey(g.fuseKeyId), fuelCarried = inv.HasKey(g.fuelKeyId);
                h.Add(g.HasFuse ? "[x] " + g.fuseName + " installed"
                    : fuseCarried ? "[ ] " + g.fuseName + " found. Install it at the generator."
                    : "[ ] Find a " + g.fuseName.ToLower());
                h.Add(g.HasFuel ? "[x] " + g.fuelName + " poured in"
                    : fuelCarried ? "[ ] " + g.fuelName + " found. Hold E at the generator to pour it in" + (g.HoldProgress01 > 0f ? " (" + Mathf.RoundToInt(g.HoldProgress01 * 100f) + "%)" : "") + "."
                    : "[ ] Find a " + g.fuelName.ToLower());
                if (g.HasFuse && g.HasFuel) h.Add("Start the generator. It is loud, so the monster will hear it.");
                else if (blueprintSpawner != null && blueprintSpawner.Floor2Remaining > 0) h.Add("The elevator to the 2nd floor needs power.");
                break;

            case Shotgun:
                h.Add("Hold E at the workbench. The noise will attract the monster. Your progress is saved if you stop.");
                break;

            case Monsters:
                h.Add("Shoot them with the shotgun. Shells: " + inv.Shells);
                break;
        }
        return h;
    }

    // ------------------------------------------------------------------ banner + events

    void Announce()
    {
        if (firstEval)
        {
            firstEval = false;
            System.Array.Copy(done, prevDone, 4);
            prevCur = cur;
            if (cur >= 0) Banner("NEW OBJECTIVE\n" + Name(cur), newObjectiveSound);
            return;
        }

        for (int i = 0; i < 4; i++)
            if (visible[i] && done[i] && !prevDone[i])
                Banner("OBJECTIVE COMPLETE\n" + Name(i), completeSound);

        if (cur != prevCur && cur >= 0)
            Banner("NEW OBJECTIVE\n" + Name(cur), newObjectiveSound);

        if (cur == -1 && !allDoneFired)
        {
            allDoneFired = true;
            if (onAllComplete != null) onAllComplete.Invoke();
        }

        System.Array.Copy(done, prevDone, 4);
        prevCur = cur;
    }

    void Banner(string message, AudioClip clip)
    {
        if (clip != null) src.PlayOneShot(clip, soundVolume);
        bannerQueue.Enqueue(message);
        if (!bannerRunning) StartCoroutine(BannerRoutine());
    }

    IEnumerator BannerRoutine()
    {
        bannerRunning = true;
        while (bannerQueue.Count > 0)
        {
            string m = bannerQueue.Dequeue();
            int split = m.IndexOf('\n');
            bannerText.text = Col(currentColor, "<size=70%>" + m.Substring(0, split) + "</size>") + "\n<b>" + m.Substring(split + 1) + "</b>";
            yield return Fade(0f, 1f, 0.4f);
            yield return new WaitForSecondsRealtime(bannerTime);
            yield return Fade(1f, 0f, 0.7f);
        }
        bannerRunning = false;
    }

    IEnumerator Fade(float from, float to, float time)
    {
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            bannerText.alpha = Mathf.Lerp(from, to, t / time);
            yield return null;
        }
        bannerText.alpha = to;
    }

    // ------------------------------------------------------------------ UI (built in code, nothing to set up)

    void BuildUI()
    {
        canvasRoot = new GameObject("ObjectivesCanvas");
        canvasRoot.transform.SetParent(transform, false);
        Canvas canvas = canvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = canvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // dark panel that grows with the text
        GameObject panel = new GameObject("Panel", typeof(RectTransform));
        panel.transform.SetParent(canvasRoot.transform, false);
        RectTransform pr = panel.GetComponent<RectTransform>();
        pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0f, 1f);
        pr.anchoredPosition = panelOffset;
        pr.sizeDelta = new Vector2(panelWidth, 100f);
        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.45f);
        bg.raycastTarget = false;
        VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(22, 22, 16, 16);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = panel.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        panelText = MakeText("ObjectiveText", panel.transform, TextAlignmentOptions.TopLeft, fontSize);

        bannerText = MakeText("Banner", canvasRoot.transform, TextAlignmentOptions.Center, fontSize * 1.9f);
        RectTransform br = bannerText.rectTransform;
        br.anchorMin = br.anchorMax = br.pivot = new Vector2(0.5f, 1f);
        br.anchoredPosition = new Vector2(0f, -150f);
        br.sizeDelta = new Vector2(1300f, 200f);
        bannerText.alpha = 0f;
    }

    TMP_Text MakeText(string name, Transform parent, TextAlignmentOptions align, float size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.alignment = align;
        t.fontSize = size;
        t.richText = true;
        t.raycastTarget = false;
        t.color = Color.white;
        t.outlineWidth = 0.2f;
        t.outlineColor = new Color32(0, 0, 0, 255);
        return t;
    }
}