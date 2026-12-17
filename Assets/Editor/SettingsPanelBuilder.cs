using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Tools > Horror Game > Build Settings Panel
//
// Builds a complete Settings panel with three tabs (AUDIO, GRAPHICS, CONTROLS) and connects it:
//   - In the MAIN MENU scene it becomes the "Options Panel" of MainMenu (Back button -> MainMenu.CloseOptions).
//   - In the GAME scene it becomes the "Settings Panel" of GameMenus (Back button -> GameMenus.CloseSettings).
//   - Anywhere else it is just built inside the first Canvas.
//
// This file must be inside a folder called "Editor" (for example Assets/Editor/SettingsPanelBuilder.cs).
public static class SettingsPanelBuilder
{
    static readonly Color Dim = new Color(0f, 0f, 0f, 0.80f);
    static readonly Color WindowColor = new Color(0.08f, 0.08f, 0.09f, 0.98f);
    static readonly Color TabNormal = new Color(0.17f, 0.17f, 0.19f, 1f);
    static readonly Color Accent = new Color(0.75f, 0.08f, 0.06f, 1f);
    static readonly Color Track = new Color(0.24f, 0.24f, 0.27f, 1f);
    static readonly Color TextColor = new Color(0.93f, 0.93f, 0.93f, 1f);
    static readonly Color Muted = new Color(0.66f, 0.66f, 0.70f, 1f);

    [MenuItem("Tools/Horror Game/Build Settings Panel")]
    public static void Build()
    {
        MainMenu mainMenu = Object.FindFirstObjectByType<MainMenu>(FindObjectsInactive.Include);
        GameMenus gameMenus = Object.FindFirstObjectByType<GameMenus>(FindObjectsInactive.Include);

        EnsureEventSystem();
        Transform parent = ChooseParent(mainMenu, gameMenus);

        Transform old = parent.Find("SettingsPanel");
        if (old != null)
        {
            if (!EditorUtility.DisplayDialog("Settings Panel",
                    "There is already a \"SettingsPanel\" inside \"" + parent.name + "\". Replace it with a new one?", "Replace", "Cancel"))
                return;
            Undo.DestroyObjectImmediate(old.gameObject);
        }

        // ------------------------------------------------------------ frame: dim background, window, title, tabs, back button
        GameObject root = NewUI("SettingsPanel", parent);
        Undo.RegisterCreatedObjectUndo(root, "Build Settings Panel");
        Stretch(root.GetComponent<RectTransform>());
        root.AddComponent<Image>().color = Dim;
        SettingsPanel panel = root.AddComponent<SettingsPanel>();
        panel.selectedColor = Accent;
        panel.normalColor = TabNormal;

        GameObject window = NewUI("Window", root.transform);
        RectTransform wr = window.GetComponent<RectTransform>();
        wr.anchorMin = wr.anchorMax = new Vector2(0.5f, 0.5f);
        wr.pivot = new Vector2(0.5f, 0.5f);
        wr.sizeDelta = new Vector2(1200f, 900f);
        window.AddComponent<Image>().color = WindowColor;

        TextMeshProUGUI title = NewText(window.transform, "Title", "SETTINGS", 56f, FontStyles.Bold, TextAlignmentOptions.Center, TextColor);
        RectTransform tr = title.rectTransform;
        tr.anchorMin = new Vector2(0f, 1f); tr.anchorMax = new Vector2(1f, 1f); tr.pivot = new Vector2(0.5f, 1f);
        tr.anchoredPosition = new Vector2(0f, -24f); tr.sizeDelta = new Vector2(0f, 70f);

        GameObject tabBar = NewUI("Tabs", window.transform);
        RectTransform tbr = tabBar.GetComponent<RectTransform>();
        tbr.anchorMin = new Vector2(0f, 1f); tbr.anchorMax = new Vector2(1f, 1f); tbr.pivot = new Vector2(0.5f, 1f);
        tbr.anchoredPosition = new Vector2(0f, -110f); tbr.sizeDelta = new Vector2(-80f, 70f);
        HorizontalLayoutGroup tabLayout = tabBar.AddComponent<HorizontalLayoutGroup>();
        tabLayout.spacing = 16f;
        tabLayout.childControlWidth = true; tabLayout.childControlHeight = true;
        tabLayout.childForceExpandWidth = true; tabLayout.childForceExpandHeight = true;

        GameObject content = NewUI("Content", window.transform);
        RectTransform cr = content.GetComponent<RectTransform>();
        cr.anchorMin = Vector2.zero; cr.anchorMax = Vector2.one;
        cr.offsetMin = new Vector2(40f, 110f); cr.offsetMax = new Vector2(-40f, -200f);

        Button back = MakeButton(window.transform, "BackButton", "BACK", 32f);
        RectTransform br = back.GetComponent<RectTransform>();
        br.anchorMin = br.anchorMax = new Vector2(0.5f, 0f);
        br.pivot = new Vector2(0.5f, 0f);
        br.anchoredPosition = new Vector2(0f, 30f);
        br.sizeDelta = new Vector2(320f, 70f);

        Button audioTab = MakeButton(tabBar.transform, "AudioTab", "AUDIO", 30f);
        Button graphicsTab = MakeButton(tabBar.transform, "GraphicsTab", "GRAPHICS", 30f);
        Button controlsTab = MakeButton(tabBar.transform, "ControlsTab", "CONTROLS", 30f);

        // ------------------------------------------------------------ AUDIO page
        GameObject audioPage = NewPage("AudioPage", content.transform);
        TextMeshProUGUI musicLabel = MakeLabel(audioPage.transform, "MusicLabel", "Music Volume: 100%", 30f, 44f, TextColor);
        Slider musicSlider = MakeSlider(audioPage.transform, "MusicSlider", 40f);
        TextMeshProUGUI sfxLabel = MakeLabel(audioPage.transform, "SfxLabel", "SFX Volume: 100%", 30f, 44f, TextColor);
        Slider sfxSlider = MakeSlider(audioPage.transform, "SfxSlider", 40f);
        TextMeshProUGUI audioHint = MakeLabel(audioPage.transform, "Hint", "Music: menu and background music.   SFX: monster, doors, shotgun and every other sound.", 22f, 60f, Muted);
        audioHint.fontStyle = FontStyles.Italic;

        VolumeOptionsUI volumeUI = audioPage.AddComponent<VolumeOptionsUI>();
        volumeUI.musicSlider = musicSlider; volumeUI.sfxSlider = sfxSlider;
        volumeUI.musicLabel = musicLabel; volumeUI.sfxLabel = sfxLabel;

        // ------------------------------------------------------------ GRAPHICS page
        GameObject graphicsPage = NewPage("GraphicsPage", content.transform);
        MakeLabel(graphicsPage.transform, "QualityLabel", "Graphics Quality", 30f, 44f, TextColor);

        GameObject qualityRow = NewUI("QualityButtons", graphicsPage.transform);
        SetLayout(qualityRow, 80f);
        HorizontalLayoutGroup rowLayout = qualityRow.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 16f;
        rowLayout.childControlWidth = true; rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true; rowLayout.childForceExpandHeight = true;
        Button lowBtn = MakeButton(qualityRow.transform, "LowButton", "LOW", 30f);
        Button medBtn = MakeButton(qualityRow.transform, "MediumButton", "MEDIUM", 30f);
        Button highBtn = MakeButton(qualityRow.transform, "HighButton", "HIGH", 30f);

        TextMeshProUGUI gHint = MakeLabel(graphicsPage.transform, "Hint", "Lower quality runs smoother on weaker computers. The change is applied right away.", 22f, 60f, Muted);
        gHint.fontStyle = FontStyles.Italic;

        GraphicsOptionsUI graphicsUI = graphicsPage.AddComponent<GraphicsOptionsUI>();
        graphicsUI.lowButton = lowBtn; graphicsUI.mediumButton = medBtn; graphicsUI.highButton = highBtn;
        graphicsUI.selectedColor = Accent; graphicsUI.normalColor = TabNormal;

        // ------------------------------------------------------------ CONTROLS page
        GameObject controlsPage = NewPage("ControlsPage", content.transform);
        TextMeshProUGUI sensLabel = MakeLabel(controlsPage.transform, "SensitivityLabel", "Look Sensitivity: 1.00x", 30f, 44f, TextColor);
        Slider sensSlider = MakeSlider(controlsPage.transform, "SensitivitySlider", 40f);
        Toggle invertToggle = MakeToggle(controlsPage.transform, "InvertYToggle", "Invert Look (Y axis)");
        Toggle crouchToggle = MakeToggle(controlsPage.transform, "ToggleCrouchToggle", "Toggle Crouch (press once to crouch, again to stand)");
        MakeLabel(controlsPage.transform, "BindingsHeader", "KEY BINDINGS", 24f, 36f, Muted).fontStyle = FontStyles.Bold;
        TextMeshProUGUI bindings = MakeLabel(controlsPage.transform, "Bindings",
            "Move<pos=32%>W A S D\n" +
            "Look<pos=32%>Mouse\n" +
            "Run<pos=32%>Hold Left Shift\n" +
            "Crouch<pos=32%>Left Ctrl or C\n" +
            "Jump<pos=32%>Space\n" +
            "Interact / Hide<pos=32%>E\n" +
            "Shoot / Reload<pos=32%>Left Click / R\n" +
            "Pause<pos=32%>Esc or P",
            22f, 224f, TextColor);
        bindings.alignment = TextAlignmentOptions.TopLeft;

        SensitivityOptionsUI sensUI = controlsPage.AddComponent<SensitivityOptionsUI>();
        sensUI.slider = sensSlider; sensUI.valueLabel = sensLabel;
        ControlsOptionsUI controlsUI = controlsPage.AddComponent<ControlsOptionsUI>();
        controlsUI.invertYToggle = invertToggle; controlsUI.toggleCrouchToggle = crouchToggle;

        // ------------------------------------------------------------ tabs
        panel.tabs = new SettingsPanel.Tab[]
        {
            new SettingsPanel.Tab { name = "Audio",    button = audioTab,    page = audioPage },
            new SettingsPanel.Tab { name = "Graphics", button = graphicsTab, page = graphicsPage },
            new SettingsPanel.Tab { name = "Controls", button = controlsTab, page = controlsPage },
        };
        panel.Show(0);

        // ------------------------------------------------------------ connect to the menus
        string report = ConnectToMenus(root, back, mainMenu, gameMenus);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);

        EditorUtility.DisplayDialog("Settings Panel built",
            "\"SettingsPanel\" was created inside \"" + parent.name + "\" with the tabs AUDIO, GRAPHICS and CONTROLS.\n\n" + report +
            "\n\nIt hides itself when the game starts. In the Hierarchy you can switch it off while you work on the scene.", "OK");
    }

    // ================================================================== where / how it is connected

    static Transform ChooseParent(MainMenu mainMenu, GameMenus gameMenus)
    {
        if (gameMenus != null && gameMenus.pausePanel != null) return gameMenus.pausePanel.transform;

        if (mainMenu != null && mainMenu.mainPanel != null && mainMenu.mainPanel.transform.parent != null)
            return mainMenu.mainPanel.transform.parent;

        Canvas canvas = Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
        if (canvas == null) canvas = CreateCanvas();
        return canvas.transform;
    }

    static string ConnectToMenus(GameObject root, Button back, MainMenu mainMenu, GameMenus gameMenus)
    {
        if (gameMenus != null)
        {
            Undo.RecordObject(gameMenus, "Assign Settings Panel");
            gameMenus.settingsPanel = root;
            EditorUtility.SetDirty(gameMenus);
            UnityEventTools.AddPersistentListener(back.onClick, gameMenus.CloseSettings);
            return "Connected to GameMenus: Settings Panel is assigned and the BACK button calls GameMenus.CloseSettings.\n\n" +
                   "Your pause menu's \"Settings\" button must call GameMenus.OpenSettings. If your pause menu is made of Canvas buttons, " +
                   "also drag the object holding those buttons into GameMenus > Pause Main Group.";
        }

        if (mainMenu != null)
        {
            if (mainMenu.optionsPanel != null && mainMenu.optionsPanel != root)
            {
                bool replace = EditorUtility.DisplayDialog("Options Panel",
                    "MainMenu already has an Options Panel (\"" + mainMenu.optionsPanel.name + "\").\n\nUse the new settings panel instead? " +
                    "The old one is only switched off, not deleted.", "Use the new one", "Keep the old one");
                if (!replace)
                    return "Not connected: MainMenu keeps its old Options Panel. Drag the new SettingsPanel into MainMenu > Options Panel yourself when you want it.";

                Undo.RecordObject(mainMenu.optionsPanel, "Switch off old Options Panel");
                mainMenu.optionsPanel.SetActive(false);
            }

            Undo.RecordObject(mainMenu, "Assign Options Panel");
            mainMenu.optionsPanel = root;
            EditorUtility.SetDirty(mainMenu);
            UnityEventTools.AddPersistentListener(back.onClick, mainMenu.CloseOptions);
            return "Connected to MainMenu: Options Panel is assigned and the BACK button calls MainMenu.CloseOptions.\n\n" +
                   "Your main menu's \"Settings\" button must call MainMenu.OpenOptions.";
        }

        return "No MainMenu or GameMenus was found in this scene, so nothing was connected. " +
               "Set the BACK button's On Click yourself, and show / hide the panel from your own script.";
    }

    // ================================================================== canvas / event system

    static Canvas CreateCanvas()
    {
        GameObject go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = 5;
        Undo.RegisterCreatedObjectUndo(go, "Create Canvas");
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;
        GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
    }

    // ================================================================== small UI helpers

    static GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        return go;
    }

    static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    static void SetLayout(GameObject go, float height)
    {
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
    }

    static GameObject NewPage(string name, Transform parent)
    {
        GameObject page = NewUI(name, parent);
        Stretch(page.GetComponent<RectTransform>());
        VerticalLayoutGroup v = page.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(20, 20, 20, 20);
        v.spacing = 16f;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true; v.childControlHeight = true;
        v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        return page;
    }

    static TextMeshProUGUI NewText(Transform parent, string name, string text, float size, FontStyles style, TextAlignmentOptions align, Color color)
    {
        GameObject go = NewUI(name, parent);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        return t;
    }

    static TextMeshProUGUI MakeLabel(Transform parent, string name, string text, float size, float height, Color color)
    {
        TextMeshProUGUI t = NewText(parent, name, text, size, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, color);
        SetLayout(t.gameObject, height);
        return t;
    }

    static Button MakeButton(Transform parent, string name, string label, float fontSize)
    {
        GameObject go = NewUI(name, parent);
        Image img = go.AddComponent<Image>();
        img.color = TabNormal;
        Button b = go.AddComponent<Button>();
        b.targetGraphic = img;
        ColorBlock cb = b.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        cb.pressedColor = new Color(0.62f, 0.62f, 0.62f, 1f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.08f;
        b.colors = cb;

        TextMeshProUGUI t = NewText(go.transform, "Label", label, fontSize, FontStyles.Bold, TextAlignmentOptions.Center, TextColor);
        Stretch(t.rectTransform);
        return b;
    }

    static Slider MakeSlider(Transform parent, string name, float height)
    {
        GameObject go = NewUI(name, parent);
        SetLayout(go, height);
        Slider slider = go.AddComponent<Slider>();

        GameObject bg = NewUI("Background", go.transform);
        bg.AddComponent<Image>().color = Track;
        RectTransform bgr = bg.GetComponent<RectTransform>();
        bgr.anchorMin = new Vector2(0f, 0.3f); bgr.anchorMax = new Vector2(1f, 0.7f);
        bgr.offsetMin = Vector2.zero; bgr.offsetMax = Vector2.zero;

        GameObject fillArea = NewUI("Fill Area", go.transform);
        RectTransform far = fillArea.GetComponent<RectTransform>();
        far.anchorMin = new Vector2(0f, 0.3f); far.anchorMax = new Vector2(1f, 0.7f);
        far.offsetMin = new Vector2(5f, 0f); far.offsetMax = new Vector2(-15f, 0f);

        GameObject fill = NewUI("Fill", fillArea.transform);
        Image fillImg = fill.AddComponent<Image>();
        fillImg.color = Accent;
        fill.GetComponent<RectTransform>().sizeDelta = new Vector2(10f, 0f);

        GameObject handleArea = NewUI("Handle Slide Area", go.transform);
        RectTransform har = handleArea.GetComponent<RectTransform>();
        har.anchorMin = Vector2.zero; har.anchorMax = Vector2.one;
        har.offsetMin = new Vector2(10f, 0f); har.offsetMax = new Vector2(-10f, 0f);

        GameObject handle = NewUI("Handle", handleArea.transform);
        Image handleImg = handle.AddComponent<Image>();
        handleImg.color = Color.white;
        handle.GetComponent<RectTransform>().sizeDelta = new Vector2(20f, 0f);

        slider.fillRect = fill.GetComponent<RectTransform>();
        slider.handleRect = handle.GetComponent<RectTransform>();
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 1f;
        return slider;
    }

    static Toggle MakeToggle(Transform parent, string name, string label)
    {
        GameObject go = NewUI(name, parent);
        SetLayout(go, 52f);
        Toggle toggle = go.AddComponent<Toggle>();

        GameObject box = NewUI("Background", go.transform);
        Image boxImg = box.AddComponent<Image>();
        boxImg.color = Track;
        RectTransform boxr = box.GetComponent<RectTransform>();
        boxr.anchorMin = boxr.anchorMax = new Vector2(0f, 0.5f);
        boxr.pivot = new Vector2(0f, 0.5f);
        boxr.anchoredPosition = Vector2.zero;
        boxr.sizeDelta = new Vector2(44f, 44f);

        GameObject check = NewUI("Checkmark", box.transform);
        Image checkImg = check.AddComponent<Image>();
        checkImg.color = Accent;
        RectTransform cr = check.GetComponent<RectTransform>();
        cr.anchorMin = Vector2.zero; cr.anchorMax = Vector2.one;
        cr.offsetMin = new Vector2(8f, 8f); cr.offsetMax = new Vector2(-8f, -8f);

        TextMeshProUGUI t = NewText(go.transform, "Label", label, 28f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextColor);
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = new Vector2(64f, 0f); t.rectTransform.offsetMax = Vector2.zero;

        toggle.targetGraphic = boxImg;
        toggle.graphic = checkImg;
        toggle.isOn = false;
        return toggle;
    }
}
