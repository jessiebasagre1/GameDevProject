using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Put this on the Options panel (main menu) or on the pause panel, then drag in ONE of these:
//   - a TMP Dropdown  (GameObject > UI > Dropdown - TextMeshPro)  -> its options are filled in for you
//   - or three Buttons (Low, Medium, High)                         -> the chosen one is highlighted
// Both can be used together. A TMP text can show "Graphics: High".
// Don't also set the buttons' OnClick in the Inspector: the buttons are connected here.
public class GraphicsOptionsUI : MonoBehaviour
{
    public TMP_Dropdown dropdown;
    public Button lowButton;
    public Button mediumButton;
    public Button highButton;
    public TMP_Text currentLabel;

    [Header("Button highlight")]
    public Color selectedColor = new Color(0.75f, 0.08f, 0.06f, 1f);
    public Color normalColor = Color.white;

    bool wired;

    void OnEnable()
    {
        Wire();
        GraphicsQuality.Changed += Refresh;
        Refresh(GraphicsQuality.Current);
    }

    void OnDisable()
    {
        GraphicsQuality.Changed -= Refresh;
    }

    void Wire()
    {
        if (wired) return;
        wired = true;
        if (dropdown != null)
        {
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string> { "Low", "Medium", "High" });
            dropdown.onValueChanged.AddListener(delegate (int i) { GraphicsQuality.Set((GraphicsLevel)i); });
        }
        if (lowButton != null) lowButton.onClick.AddListener(SetLow);
        if (mediumButton != null) mediumButton.onClick.AddListener(SetMedium);
        if (highButton != null) highButton.onClick.AddListener(SetHigh);
    }

    void Refresh(GraphicsLevel level)
    {
        if (dropdown != null) dropdown.SetValueWithoutNotify((int)level);
        Tint(lowButton, level == GraphicsLevel.Low);
        Tint(mediumButton, level == GraphicsLevel.Medium);
        Tint(highButton, level == GraphicsLevel.High);
        if (currentLabel != null) currentLabel.text = "Graphics: " + level;
    }

    void Tint(Button b, bool selected)
    {
        if (b == null) return;
        Image img = b.targetGraphic as Image;
        if (img != null) img.color = selected ? selectedColor : normalColor;
    }

    public void SetLow() { GraphicsQuality.Set(GraphicsLevel.Low); }
    public void SetMedium() { GraphicsQuality.Set(GraphicsLevel.Medium); }
    public void SetHigh() { GraphicsQuality.Set(GraphicsLevel.High); }
}
