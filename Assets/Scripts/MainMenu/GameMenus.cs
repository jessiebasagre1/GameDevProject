using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Put this on an empty "GameMenus" object in the GAME scene (not in the main menu scene).
// - Press Esc (or P) to pause: Resume / Settings / Restart / Main Menu / Quit.
//   The Settings page holds the Music and SFX volume sliders, the look sensitivity and the graphics (Low / Medium / High) choice.
// - When the player dies, a "YOU DIED" screen appears with Try Again / Main Menu.
// It draws its own screens, so there is nothing else to set up.
public class GameMenus : MonoBehaviour
{
    [Header("Scenes")]
    [Tooltip("Exactly the name of your main menu scene (it must be in Build Profiles / Build Settings)")]
    public string mainMenuSceneName = "MainMenu";

    [Header("Keys")]
    public KeyCode pauseKey = KeyCode.Escape;
    public KeyCode pauseKeyAlt = KeyCode.P;      // Esc also releases the mouse in the Editor, so P works too

    [Header("Death screen")]
    public float deathScreenDelay = 1.5f;        // seconds after dying before the screen starts to appear
    public float deathFadeTime = 1.0f;

    [Header("Look")]
    public Color accentColor = new Color(0.75f, 0.08f, 0.06f, 1f);

    [Header("Victory screen (when every monster is dead)")]
    public bool showVictoryScreen = true;
    public float victoryScreenDelay = 3f;        // lets the monster's death animation play first
    public float victoryFadeTime = 1.5f;
    public Color victoryColor = new Color(0.85f, 0.92f, 1f, 1f);

    [Header("Canvas UI (optional) - filled in for you by  Tools > Horror Game > Build Pause Menu UI")]
    [Tooltip("If any of these are assigned, the Canvas screens are used instead of the built-in simple ones")]
    public GameObject pausePanel;
    public CanvasGroup deathPanel;       // needs a CanvasGroup so it can fade in
    public CanvasGroup victoryPanel;     // needs a CanvasGroup so it can fade in
    public CanvasGroup fadeOverlay;      // full-screen black, used when changing scene
    [HideInInspector] public Slider volumeSlider;   // old single volume slider: not used any more (kept so older editor tools still compile). Use VolumeOptionsUI.
    [Tooltip("Inside pausePanel: the object holding Resume / Settings / Restart / Main Menu / Quit")]
    public GameObject pauseMainGroup;    // optional
    [Tooltip("Inside pausePanel: the Settings page (VolumeOptionsUI + SensitivityOptionsUI + GraphicsOptionsUI + Back button)")]
    public GameObject settingsPanel;     // optional
    public TMP_Text victorySubtitle;     // optional: text under "YOU SURVIVED"

    PlayerHealth health;
    FPSPlayer fps;
    bool paused, loading, settingsOpen;
    bool prevLook, prevMove;
    float deathTimer, screenFade;
    MonsterHealth[] monsters;
    bool victory, victoryActive, victoryDismissed;
    float victoryTimer;

    GUIStyle titleStyle, buttonStyle, labelStyle, subtitleStyle;
    Texture2D texNormal, texHover, texActive;

    void Start()
    {
        health = FindFirstObjectByType<PlayerHealth>();
        fps = FindFirstObjectByType<FPSPlayer>();
        monsters = FindObjectsByType<MonsterHealth>(FindObjectsSortMode.None);   // only monsters that are switched on

        RefreshCanvas();
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    void Update()
    {
        if (loading) return;

        if (health != null && health.isDead)
        {
            if (paused) SetPaused(false);
            if (deathTimer == 0f) ShowCursor(true);
            deathTimer += Time.unscaledDeltaTime;
            return;
        }

        UpdateVictory();

        if (!victoryActive && (Input.GetKeyDown(pauseKey) || Input.GetKeyDown(pauseKeyAlt)))
        {
            if (paused && settingsOpen) CloseSettings();     // Esc inside Settings goes back to the pause menu
            else SetPaused(!paused);
        }
    }

    // ------------------------------------------------------------------ victory

    void UpdateVictory()
    {
        if (!showVictoryScreen || victoryDismissed || monsters == null || monsters.Length == 0) return;

        if (!victory && AllMonstersDead())
        {
            victory = true;
            victoryTimer = 0f;
        }

        if (victory)
        {
            victoryTimer += Time.unscaledDeltaTime;
            if (!victoryActive && victoryTimer >= victoryScreenDelay) BeginVictoryScreen();
        }
    }

    bool AllMonstersDead()
    {
        foreach (MonsterHealth m in monsters)
        {
            if (m != null && !m.IsDead) return false;
        }
        return true;
    }

    void BeginVictoryScreen()
    {
        victoryActive = true;
        Time.timeScale = 0f;                 // freeze the game so a click on a button can't fire the shotgun

        if (fps != null)
        {
            prevLook = fps.lookEnabled;
            prevMove = fps.movementEnabled;
            fps.lookEnabled = false;
            fps.movementEnabled = false;
        }
        ShowCursor(true);
    }

    public void KeepExploring()
    {
        victoryActive = false;
        victoryDismissed = true;
        Time.timeScale = 1f;

        if (fps != null)
        {
            fps.lookEnabled = prevLook;
            fps.movementEnabled = prevMove;
        }
        ShowCursor(false);
    }

    // ------------------------------------------------------------------ pause

    void SetPaused(bool value)
    {
        paused = value;
        settingsOpen = false;                // always reopen on the main pause page
        if (!value) SensitivitySettings.Save();
        Time.timeScale = value ? 0f : 1f;
        AudioListener.pause = value;

        if (fps != null)
        {
            if (value)
            {
                prevLook = fps.lookEnabled;
                prevMove = fps.movementEnabled;
                fps.lookEnabled = false;       // otherwise the camera keeps turning with the mouse
                fps.movementEnabled = false;
            }
            else
            {
                fps.lookEnabled = prevLook;
                fps.movementEnabled = prevMove;
            }
        }
        ShowCursor(value);
    }

    static void ShowCursor(bool show)
    {
        Cursor.lockState = show ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = show;
    }

    // ------------------------------------------------------------------ changing scene

    public void RestartLevel() { if (!loading) StartCoroutine(Load(SceneManager.GetActiveScene().name)); }
    public void GoToMainMenu() { if (!loading) StartCoroutine(Load(mainMenuSceneName)); }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    IEnumerator Load(string sceneName)
    {
        loading = true;
        const float fadeTime = 0.6f;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)   // unscaled: works while the game is paused
        {
            screenFade = t / fadeTime;
            yield return null;
        }
        screenFade = 1f;

        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(sceneName);
    }

    // ------------------------------------------------------------------ drawing

    void OnGUI()
    {
        if (UseCanvas) return;           // the Canvas screens are in use

        GUI.depth = -1000;                 // on top of the HUD
        EnsureStyles();

        float s = Mathf.Max(0.6f, Screen.height / 1080f);
        titleStyle.fontSize = Mathf.RoundToInt(72 * s);
        buttonStyle.fontSize = Mathf.RoundToInt(28 * s);
        labelStyle.fontSize = Mathf.RoundToInt(22 * s);
        subtitleStyle.fontSize = Mathf.RoundToInt(28 * s);

        bool dead = health != null && health.isDead;
        if (dead) DrawDeathScreen(s);
        else if (victoryActive) DrawVictoryScreen(s);
        else if (paused) DrawPauseScreen(s);

        if (screenFade > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, screenFade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }

    void DrawDeathScreen(float s)
    {
        float a = Mathf.Clamp01((deathTimer - deathScreenDelay) / Mathf.Max(0.01f, deathFadeTime));
        if (a <= 0f) return;

        Overlay(new Color(0.10f, 0f, 0f, 0.88f * a));
        GUI.color = new Color(1f, 1f, 1f, a);

        float w = 400f * s, h = 64f * s, gap = 18f * s;
        float x = (Screen.width - w) / 2f;
        float y = Screen.height * 0.5f - 40f * s;

        GUI.contentColor = accentColor;
        GUI.Label(new Rect(0f, y - 190f * s, Screen.width, 100f * s), "YOU DIED", titleStyle);
        GUI.contentColor = Color.white;

        if (GUI.Button(new Rect(x, y, w, h), "Try Again", buttonStyle)) RestartLevel();
        y += h + gap;
        if (GUI.Button(new Rect(x, y, w, h), "Main Menu", buttonStyle)) GoToMainMenu();

        GUI.color = Color.white;
    }

    void DrawVictoryScreen(float s)
    {
        float a = Mathf.Clamp01((victoryTimer - victoryScreenDelay) / Mathf.Max(0.01f, victoryFadeTime));

        Overlay(new Color(0f, 0.02f, 0.04f, 0.85f * a));
        GUI.color = new Color(1f, 1f, 1f, a);

        float w = 400f * s, h = 60f * s, gap = 16f * s;
        float x = (Screen.width - w) / 2f;
        float y = Screen.height * 0.5f - 30f * s;

        GUI.contentColor = victoryColor;
        GUI.Label(new Rect(0f, y - 220f * s, Screen.width, 100f * s), "YOU SURVIVED", titleStyle);
        GUI.contentColor = Color.white;

        string sub = (monsters != null && monsters.Length > 1) ? "All the monsters have been destroyed." : "The monster has been destroyed.";
        GUI.Label(new Rect(0f, y - 120f * s, Screen.width, 50f * s), sub, subtitleStyle);

        if (GUI.Button(new Rect(x, y, w, h), "Keep Exploring", buttonStyle)) KeepExploring();
        y += h + gap;
        if (GUI.Button(new Rect(x, y, w, h), "Play Again", buttonStyle)) RestartLevel();
        y += h + gap;
        if (GUI.Button(new Rect(x, y, w, h), "Main Menu", buttonStyle)) GoToMainMenu();

        GUI.color = Color.white;
    }


    void DrawPauseScreen(float s)
    {
        if (settingsOpen && settingsPanel != null) return;       // the Canvas settings panel is on screen instead

        Overlay(new Color(0f, 0f, 0f, 0.72f));

        float w = 400f * s, h = 60f * s, gap = 16f * s;
        float x = (Screen.width - w) / 2f;

        if (settingsOpen)
        {
            float sy = Screen.height * 0.5f - 240f * s;
            GUI.Label(new Rect(0f, sy - 150f * s, Screen.width, 100f * s), "SETTINGS", titleStyle);

            float music = VolumeSettings.Music;
            GUI.Label(new Rect(x, sy, w, 30f * s), "Music Volume: " + Mathf.RoundToInt(music * 100f) + "%", labelStyle);
            float newMusic = GUI.HorizontalSlider(new Rect(x, sy + 36f * s, w, 20f * s), music, 0f, 1f);
            if (!Mathf.Approximately(newMusic, music)) VolumeSettings.SetMusic(newMusic);
            sy += 90f * s;

            float sfx = VolumeSettings.Sfx;
            GUI.Label(new Rect(x, sy, w, 30f * s), "SFX Volume: " + Mathf.RoundToInt(sfx * 100f) + "%", labelStyle);
            float newSfx = GUI.HorizontalSlider(new Rect(x, sy + 36f * s, w, 20f * s), sfx, 0f, 1f);
            if (!Mathf.Approximately(newSfx, sfx)) VolumeSettings.SetSfx(newSfx);
            sy += 90f * s;

            float sens = SensitivitySettings.Multiplier;
            GUI.Label(new Rect(x, sy, w, 30f * s), "Look Sensitivity: " + sens.ToString("0.00") + "x", labelStyle);
            float newSens = GUI.HorizontalSlider(new Rect(x, sy + 36f * s, w, 20f * s), sens, SensitivitySettings.Min, SensitivitySettings.Max);
            if (!Mathf.Approximately(newSens, sens)) SensitivitySettings.Set(newSens);
            sy += 90f * s;

            GUI.Label(new Rect(x, sy, w, 30f * s), "Graphics", labelStyle);
            int level = (int)GraphicsQuality.Current;
            int picked = GUI.Toolbar(new Rect(x, sy + 36f * s, w, 44f * s), level, new string[] { "Low", "Medium", "High" }, buttonStyle);
            if (picked != level) GraphicsQuality.Set((GraphicsLevel)picked);
            sy += 110f * s;

            if (GUI.Button(new Rect(x, sy, w, h), "Back", buttonStyle)) CloseSettings();
            return;
        }

        float y = Screen.height * 0.5f - 170f * s;

        GUI.Label(new Rect(0f, y - 150f * s, Screen.width, 100f * s), "PAUSED", titleStyle);

        if (GUI.Button(new Rect(x, y, w, h), "Resume", buttonStyle)) SetPaused(false);
        y += h + gap;
        if (GUI.Button(new Rect(x, y, w, h), "Settings", buttonStyle)) OpenSettings();
        y += h + gap;
        if (GUI.Button(new Rect(x, y, w, h), "Restart", buttonStyle)) RestartLevel();
        y += h + gap;
        if (GUI.Button(new Rect(x, y, w, h), "Main Menu", buttonStyle)) GoToMainMenu();
        y += h + gap;
        if (GUI.Button(new Rect(x, y, w, h), "Quit Game", buttonStyle)) QuitGame();
    }

    static void Overlay(Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    static Texture2D MakeTex(Color c)
    {
        Texture2D t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    void EnsureStyles()
    {
        if (buttonStyle != null) return;

        texNormal = MakeTex(new Color(0.07f, 0.07f, 0.08f, 0.95f));
        texHover = MakeTex(accentColor * 0.55f + new Color(0f, 0f, 0f, 0.45f));
        texActive = MakeTex(accentColor);

        titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = Color.white;

        labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
        labelStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);

        subtitleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
        subtitleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);

        buttonStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter };
        buttonStyle.normal.background = texNormal;
        buttonStyle.focused.background = texNormal;
        buttonStyle.hover.background = texHover;
        buttonStyle.active.background = texActive;
        buttonStyle.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
        buttonStyle.focused.textColor = new Color(0.9f, 0.9f, 0.9f);
        buttonStyle.hover.textColor = Color.white;
        buttonStyle.active.textColor = Color.white;
        buttonStyle.onNormal.background = texActive;       // the selected choice in the Graphics row
        buttonStyle.onHover.background = texActive;
        buttonStyle.onActive.background = texActive;
        buttonStyle.onFocused.background = texActive;
        buttonStyle.onNormal.textColor = Color.white;
        buttonStyle.onHover.textColor = Color.white;
        buttonStyle.onActive.textColor = Color.white;
        buttonStyle.onFocused.textColor = Color.white;
    }

    // ------------------------------------------------------------------ Canvas UI

    public void Resume() { SetPaused(false); }
    public void Pause()                                    // used by the touch Pause button
    {
        if (paused || loading || victoryActive) return;
        if (health != null && health.isDead) return;
        SetPaused(true);
    }
    public void OpenSettings() { settingsOpen = true; }      // hook to the pause menu's Settings button
    public void CloseSettings() { settingsOpen = false; SensitivitySettings.Save(); }    // hook to the Back button on the Settings page

    // old single volume slider: it now sets the SFX volume. Use VolumeOptionsUI (Music + SFX sliders) instead.
    public void SetVolume(float value) { VolumeSettings.SetSfx(value); }

    bool UseCanvas
    {
        get { return pausePanel != null || deathPanel != null || victoryPanel != null; }
    }

    void LateUpdate()
    {
        RefreshCanvas();

        // code-drawn menus: when a Canvas settings panel is assigned (Tools > Horror Game > Build Settings Panel),
        // it is shown instead of the simple settings page
        if (!UseCanvas && settingsPanel != null)
        {
            bool dead = health != null && health.isDead;
            settingsPanel.SetActive(paused && settingsOpen && !dead && !victoryActive);
        }
    }

    void RefreshCanvas()
    {
        if (!UseCanvas) return;

        bool dead = health != null && health.isDead;

        if (pausePanel != null)
        {
            pausePanel.SetActive(paused && !dead);
            if (pauseMainGroup != null) pauseMainGroup.SetActive(!settingsOpen);
            if (settingsPanel != null) settingsPanel.SetActive(settingsOpen);
        }

        if (deathPanel != null)
        {
            float a = dead ? Mathf.Clamp01((deathTimer - deathScreenDelay) / Mathf.Max(0.01f, deathFadeTime)) : 0f;
            SetGroup(deathPanel, a);
        }

        if (victoryPanel != null)
        {
            float a = (victoryActive && !dead) ? Mathf.Clamp01((victoryTimer - victoryScreenDelay) / Mathf.Max(0.01f, victoryFadeTime)) : 0f;
            SetGroup(victoryPanel, a);
            if (victorySubtitle != null)
                victorySubtitle.text = (monsters != null && monsters.Length > 1) ? "All the monsters have been destroyed." : "The monster has been destroyed.";
        }

        if (fadeOverlay != null)
        {
            fadeOverlay.alpha = screenFade;
            fadeOverlay.blocksRaycasts = screenFade > 0f;
        }
    }

    static void SetGroup(CanvasGroup group, float alpha)
    {
        bool show = alpha > 0f;
        if (group.gameObject.activeSelf != show) group.gameObject.SetActive(show);
        group.alpha = alpha;
        group.interactable = alpha >= 0.5f;
        group.blocksRaycasts = show;
    }
}