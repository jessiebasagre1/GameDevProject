using System;
using UnityEngine;
using UnityEngine.UI;

// The tabs of the Settings panel (Audio / Graphics / Controls). The Settings Panel builder
// (Tools > Horror Game > Build Settings Panel) creates and connects everything for you.
//
// Clicking a tab button shows its page and hides the others. The panel always opens on the first tab.
// Optional: Q / E (or Page Up / Page Down) switch to the previous / next tab.
public class SettingsPanel : MonoBehaviour
{
    [Serializable]
    public class Tab
    {
        public string name;
        public Button button;
        public GameObject page;
    }

    public Tab[] tabs;
    public int startTab = 0;
    public Color selectedColor = new Color(0.75f, 0.08f, 0.06f, 1f);
    public Color normalColor = new Color(0.17f, 0.17f, 0.19f, 1f);
    [Tooltip("Q / E (or Page Up / Page Down) switch to the previous / next tab")]
    public bool keyboardShortcuts = true;

    int current;
    bool wired;

    void Awake() { Wire(); }

    void OnEnable()
    {
        Wire();
        Show(startTab);
    }

    void Wire()
    {
        if (wired || tabs == null) return;
        wired = true;
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            if (tabs[i].button != null) tabs[i].button.onClick.AddListener(() => Show(index));
        }
    }

    void Update()
    {
        if (!keyboardShortcuts || tabs == null || tabs.Length < 2) return;
        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.PageDown)) Show((current + 1) % tabs.Length);
        if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.PageUp)) Show((current - 1 + tabs.Length) % tabs.Length);
    }

    public void Show(int index)
    {
        if (tabs == null || tabs.Length == 0) return;
        current = Mathf.Clamp(index, 0, tabs.Length - 1);

        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i].page != null) tabs[i].page.SetActive(i == current);
            if (tabs[i].button != null)
            {
                Image img = tabs[i].button.targetGraphic as Image;
                if (img != null) img.color = (i == current) ? selectedColor : normalColor;
            }
        }
    }
}
