using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Put this on the Options panel (main menu) or on the Settings page of the pause panel, then drag in:
//   - Music Slider  (GameObject > UI > Slider)
//   - SFX Slider    (GameObject > UI > Slider)
//   - optional: a TMP text for each, which shows "Music Volume: 80%"
// The slider ranges are set for you in code. Don't also set the sliders' On Value Changed in the Inspector.
public class VolumeOptionsUI : MonoBehaviour
{
    public Slider musicSlider;
    public Slider sfxSlider;
    public TMP_Text musicLabel;
    public TMP_Text sfxLabel;

    bool wired;

    void OnEnable()
    {
        Wire();
        VolumeSettings.Changed += Refresh;
        Refresh();
    }

    void OnDisable()
    {
        VolumeSettings.Changed -= Refresh;
        VolumeSettings.Save();
    }

    void Wire()
    {
        if (wired) return;
        wired = true;
        Setup(musicSlider, VolumeSettings.SetMusic);
        Setup(sfxSlider, VolumeSettings.SetSfx);
    }

    static void Setup(Slider slider, UnityAction<float> onChange)
    {
        if (slider == null) return;
        slider.wholeNumbers = false;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.onValueChanged.AddListener(onChange);
    }

    void Refresh()
    {
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(VolumeSettings.Music);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(VolumeSettings.Sfx);
        if (musicLabel != null) musicLabel.text = "Music Volume: " + Mathf.RoundToInt(VolumeSettings.Music * 100f) + "%";
        if (sfxLabel != null) sfxLabel.text = "SFX Volume: " + Mathf.RoundToInt(VolumeSettings.Sfx * 100f) + "%";
    }
}
