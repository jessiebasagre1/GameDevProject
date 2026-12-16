using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Put this on the Options panel (main menu) or on the Settings page of the pause panel, then drag in:
//   - a Slider      (GameObject > UI > Slider)  -> its range is set for you in code
//   - optional: a TMP text to show "Look Sensitivity: 1.00x"
//   - optional: a Reset button (back to 1.00x)
// Don't also set the slider's On Value Changed in the Inspector: it is connected here.
public class SensitivityOptionsUI : MonoBehaviour
{
    public Slider slider;
    public TMP_Text valueLabel;
    public Button resetButton;

    bool wired;

    void OnEnable()
    {
        Wire();
        SensitivitySettings.Changed += Refresh;
        Refresh(SensitivitySettings.Multiplier);
    }

    void OnDisable()
    {
        SensitivitySettings.Changed -= Refresh;
        SensitivitySettings.Save();
    }

    void Wire()
    {
        if (wired) return;
        wired = true;
        if (slider != null)
        {
            slider.wholeNumbers = false;
            slider.minValue = SensitivitySettings.Min;
            slider.maxValue = SensitivitySettings.Max;
            slider.onValueChanged.AddListener(SensitivitySettings.Set);
        }
        if (resetButton != null) resetButton.onClick.AddListener(ResetToDefault);
    }

    void Refresh(float value)
    {
        if (slider != null) slider.SetValueWithoutNotify(value);
        if (valueLabel != null) valueLabel.text = "Look Sensitivity: " + value.ToString("0.00") + "x";
    }

    public void ResetToDefault() { SensitivitySettings.Set(SensitivitySettings.Default); }
}
