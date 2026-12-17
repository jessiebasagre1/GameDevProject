using UnityEngine;
using UnityEngine.UI;

// The toggles of the Controls page (Invert Look Y, Toggle Crouch). The Settings Panel builder fills these in.
// (The look sensitivity slider has its own script: SensitivityOptionsUI.)
public class ControlsOptionsUI : MonoBehaviour
{
    public Toggle invertYToggle;
    public Toggle toggleCrouchToggle;

    bool wired;

    void OnEnable()
    {
        Wire();
        Refresh();
    }

    void OnDisable() { ControlSettings.Save(); }

    void Wire()
    {
        if (wired) return;
        wired = true;
        if (invertYToggle != null) invertYToggle.onValueChanged.AddListener(ControlSettings.SetInvertY);
        if (toggleCrouchToggle != null) toggleCrouchToggle.onValueChanged.AddListener(ControlSettings.SetToggleCrouch);
    }

    void Refresh()
    {
        if (invertYToggle != null) invertYToggle.SetIsOnWithoutNotify(ControlSettings.InvertY);
        if (toggleCrouchToggle != null) toggleCrouchToggle.SetIsOnWithoutNotify(ControlSettings.ToggleCrouch);
    }
}
