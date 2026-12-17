using UnityEngine;

// Control options chosen by the player (saved with PlayerPrefs):
//   InvertY      - moving the mouse up looks down (flight-stick style)
//   ToggleCrouch - press once to crouch and again to stand (otherwise: hold to crouch)
// The look sensitivity has its own script: SensitivitySettings.
public static class ControlSettings
{
    const string InvertKey = "InvertLookY";
    const string CrouchKey = "ToggleCrouch";

    static int invertY = -1;
    static int toggleCrouch = -1;
    static bool defaultToggleCrouch;

    public static bool InvertY
    {
        get
        {
            if (invertY < 0) invertY = PlayerPrefs.GetInt(InvertKey, 0);
            return invertY == 1;
        }
    }

    public static bool ToggleCrouch
    {
        get
        {
            if (toggleCrouch < 0) toggleCrouch = PlayerPrefs.GetInt(CrouchKey, defaultToggleCrouch ? 1 : 0);
            return toggleCrouch == 1;
        }
    }

    public static void SetInvertY(bool value)
    {
        invertY = value ? 1 : 0;
        PlayerPrefs.SetInt(InvertKey, invertY);
    }

    public static void SetToggleCrouch(bool value)
    {
        toggleCrouch = value ? 1 : 0;
        PlayerPrefs.SetInt(CrouchKey, toggleCrouch);
    }

    // FPSPlayer tells us what its Inspector setting is, which is used until the player chooses something
    public static void SetDefaultToggleCrouch(bool value)
    {
        defaultToggleCrouch = value;
        toggleCrouch = -1;
    }

    public static void Save() { PlayerPrefs.Save(); }
}
