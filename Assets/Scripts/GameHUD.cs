using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Lives on the "GameHUDCanvas" object. Create it with  Tools > Horror Game > Build Game HUD  (it fills in all the fields).
// It reads the game state every frame and updates the Canvas elements.
// While it is active, the simple built-in on-screen text of the other scripts switches itself off.
public class GameHUD : MonoBehaviour
{
    // other scripts check this to know whether to draw their own simple text
    public static bool Active { get; private set; }

    [Header("Root (hidden while the game is paused or the player is dead)")]
    public GameObject hudRoot;

    [Header("Health")]
    public RectTransform healthFill;
    public Image healthFillImage;
    public TMP_Text healthText;
    public Color healthColor = new Color(0.75f, 0.10f, 0.08f, 1f);
    public Color healthLowColor = new Color(1f, 0.30f, 0.20f, 1f);
    [Range(0.05f, 0.9f)] public float lowHealthFraction = 0.35f;

    [Header("Hurt vignette (red edges when hit and when health is low)")]
    public Image hurtVignette;
    public float hurtFadeTime = 1.2f;

    [Header("Ammo (shown once the shotgun is built)")]
    public GameObject ammoPanel;
    public TMP_Text ammoText;
    public TMP_Text reloadText;

    [Header("Objective and blueprints")]
    public TMP_Text objectiveText;
    public GameObject blueprintPanel;
    public Image[] blueprintSlots;
    public TMP_Text keysText;           // optional: "KEYS: Storage Room Key"
    public Color slotEmptyColor = new Color(0.12f, 0.12f, 0.14f, 0.8f);
    public Color slotFullColor = new Color(0.25f, 0.55f, 0.95f, 1f);

    [Header("Interaction prompt")]
    public TMP_Text promptText;
    public GameObject buildBar;
    public RectTransform buildFill;

    [Header("Message popup (blueprint found, shells picked up...)")]
    public TMP_Text messageText;

    [Header("Canvas crosshair (OFF by default: the original crosshair from PlayerInventory is used instead)")]
    public bool useCanvasCrosshair = false;
    public Image crosshair;
    public Color crosshairColor = new Color(1f, 1f, 1f, 0.9f);

    [Header("Monster health bar (appears for a few seconds after you hit it)")]
    public GameObject monsterBar;
    public RectTransform monsterFill;
    public float monsterBarTime = 4f;

    PlayerHealth health;
    PlayerInventory inventory;
    PlayerInteract interact;
    PlayerHiding hiding;
    ShotgunWeapon shotgun;
    MonsterHealth[] monsters;

    float shownHealth;
    float hurtAlpha;
    MonsterHealth lastMonster;
    float monsterTimer;

    void Awake()
    {
        health = FindFirstObjectByType<PlayerHealth>();
        inventory = FindFirstObjectByType<PlayerInventory>();
        interact = FindFirstObjectByType<PlayerInteract>();
        hiding = FindFirstObjectByType<PlayerHiding>();
        if (inventory != null) shotgun = inventory.shotgun;
        monsters = FindObjectsByType<MonsterHealth>(FindObjectsSortMode.None);   // only monsters that are switched on
        if (health != null) shownHealth = health.CurrentHealth;
    }

    void OnEnable()
    {
        Active = true;
        if (health != null) health.OnDamaged += OnPlayerDamaged;
        MonsterHealth.Damaged += OnMonsterDamaged;
    }

    void OnDisable()
    {
        Active = false;
        if (health != null) health.OnDamaged -= OnPlayerDamaged;
        MonsterHealth.Damaged -= OnMonsterDamaged;
    }

    void Update()
    {
        bool hide = (health != null && health.isDead) || Time.timeScale == 0f;
        if (hudRoot != null && hudRoot.activeSelf == hide) hudRoot.SetActive(!hide);
        if (hide) return;

        UpdateHealth();
        UpdateVignette();
        UpdateAmmo();
        UpdateObjective();
        UpdateKeys();
        UpdatePrompt();
        UpdateMessage();
        UpdateCrosshair();
        UpdateMonsterBar();
    }

    // ------------------------------------------------------------------ events

    void OnPlayerDamaged(int amount)
    {
        float max = health != null ? Mathf.Max(1, health.maxHealth) : 100f;
        hurtAlpha = Mathf.Clamp(0.45f + amount / max, 0.45f, 0.95f);
    }

    void OnMonsterDamaged(MonsterHealth m)
    {
        lastMonster = m;
        monsterTimer = monsterBarTime;
    }

    // ------------------------------------------------------------------ health

    void UpdateHealth()
    {
        if (health == null) return;

        float max = Mathf.Max(1f, health.maxHealth);
        shownHealth = Mathf.MoveTowards(shownHealth, health.CurrentHealth, max * 1.2f * Time.deltaTime);   // the bar drains smoothly
        float f = Mathf.Clamp01(shownHealth / max);

        SetBar(healthFill, f);
        if (healthText != null) healthText.text = Mathf.Max(0, health.CurrentHealth).ToString();
        if (healthFillImage != null)
        {
            healthFillImage.color = f <= lowHealthFraction
                ? Color.Lerp(healthColor, healthLowColor, 0.5f + 0.5f * Mathf.Sin(Time.time * 6f))      // pulses when low
                : healthColor;
        }
    }

    void UpdateVignette()
    {
        if (hurtVignette == null) return;

        hurtAlpha = Mathf.MoveTowards(hurtAlpha, 0f, Time.deltaTime / Mathf.Max(0.05f, hurtFadeTime));

        float low = 0f;
        if (health != null)
        {
            float f = health.CurrentHealth / Mathf.Max(1f, health.maxHealth);
            if (f < lowHealthFraction)
                low = Mathf.Lerp(0.55f, 0.25f, f / lowHealthFraction) * (0.75f + 0.25f * Mathf.Sin(Time.time * 4f));
        }

        Color c = hurtVignette.color;
        c.a = Mathf.Max(hurtAlpha, low);
        hurtVignette.color = c;
    }

    // ------------------------------------------------------------------ ammo

    void UpdateAmmo()
    {
        bool has = inventory != null && inventory.HasShotgun && shotgun != null;
        if (ammoPanel != null) ammoPanel.SetActive(has);
        if (!has) return;

        if (ammoText != null)
        {
            ammoText.text = shotgun.Loaded + " <size=55%>/ " + inventory.Shells + "</size>";
            ammoText.color = (shotgun.Loaded == 0 && inventory.Shells == 0) ? new Color(1f, 0.3f, 0.25f) : Color.white;
        }
        if (reloadText != null) reloadText.gameObject.SetActive(shotgun.IsReloading);
    }

    // ------------------------------------------------------------------ objective and blueprints

    void UpdateObjective()
    {
        if (inventory == null) return;

        if (objectiveText != null)
        {
            string text;
            if (!inventory.HasShotgun)
            {
                text = inventory.HasAllBlueprints
                    ? "Build the shotgun at the workbench"
                    : "Find the blueprints (" + inventory.Blueprints + "/" + inventory.blueprintsNeeded + ")";
            }
            else
            {
                int alive = 0;
                if (monsters != null)
                    foreach (MonsterHealth m in monsters)
                        if (m != null && !m.IsDead) alive++;

                if (alive > 1) text = "Destroy the monsters (" + alive + " left)";
                else if (alive == 1) text = "Destroy the monster";
                else text = "All monsters destroyed";
            }
            objectiveText.text = text;
        }

        bool showSlots = !inventory.HasShotgun;
        if (blueprintPanel != null) blueprintPanel.SetActive(showSlots);
        if (showSlots && blueprintSlots != null)
        {
            for (int i = 0; i < blueprintSlots.Length; i++)
                if (blueprintSlots[i] != null)
                    blueprintSlots[i].color = i < inventory.Blueprints ? slotFullColor : slotEmptyColor;
        }
    }

    void UpdateKeys()
    {
        if (keysText == null || inventory == null) return;
        string k = inventory.KeysText;
        keysText.gameObject.SetActive(!string.IsNullOrEmpty(k));
        keysText.text = k;
    }

    // ------------------------------------------------------------------ prompt, message

    void UpdatePrompt()
    {
        string prompt = interact != null ? interact.CurrentPrompt : null;
        if (string.IsNullOrEmpty(prompt) && hiding != null) prompt = hiding.CurrentPrompt;

        if (promptText != null)
        {
            promptText.gameObject.SetActive(!string.IsNullOrEmpty(prompt));
            promptText.text = prompt;
        }

        float p = interact != null ? interact.BuildProgress01 : -1f;
        if (buildBar != null) buildBar.SetActive(p >= 0f);
        SetBar(buildFill, Mathf.Clamp01(p));
    }

    void UpdateMessage()
    {
        if (messageText == null || inventory == null) return;

        float left = inventory.MessageTimeLeft;
        messageText.gameObject.SetActive(left > 0f);
        if (left > 0f)
        {
            messageText.text = inventory.CurrentMessage;
            messageText.alpha = Mathf.Clamp01(left / 0.6f);     // fades out at the end
        }
    }

    // ------------------------------------------------------------------ crosshair, monster bar

    void UpdateCrosshair()
    {
        if (crosshair == null) return;
        if (!useCanvasCrosshair)
        {
            crosshair.gameObject.SetActive(false);
            return;
        }

        bool show = inventory != null && inventory.HasShotgun && shotgun != null && !(hiding != null && hiding.IsHidden);
        crosshair.gameObject.SetActive(show);
        if (!show) return;

        float kick = Mathf.Clamp01(1f - shotgun.TimeSinceLastShot / 0.25f);       // opens up for a moment after each shot
        crosshair.rectTransform.localScale = Vector3.one * (1f + 0.4f * kick);

        Color c = crosshairColor;
        if (shotgun.IsReloading) c.a *= 0.35f;                                    // dimmed while reloading
        crosshair.color = c;
    }

    void UpdateMonsterBar()
    {
        if (monsterBar == null) return;

        if (monsterTimer > 0f) monsterTimer -= Time.deltaTime;
        bool show = lastMonster != null && monsterTimer > 0f;
        monsterBar.SetActive(show);
        if (!show) return;

        SetBar(monsterFill, Mathf.Clamp01(lastMonster.CurrentHealth / Mathf.Max(1f, lastMonster.maxHealth)));
    }

    // ------------------------------------------------------------------ helper

    // a bar is a "Fill" rectangle whose right edge moves between 0 and 1
    static void SetBar(RectTransform fill, float value)
    {
        if (fill == null) return;
        Vector2 max = fill.anchorMax;
        max.x = Mathf.Clamp01(value);
        fill.anchorMax = max;
    }
}