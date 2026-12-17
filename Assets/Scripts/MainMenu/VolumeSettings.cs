using System;
using UnityEngine;

// The two volume settings chosen by the player. Both go from 0 to 1 and are saved with PlayerPrefs.
//
//   SFX   - every sound effect (monster, doors, shotgun, generator, footsteps...). It is applied through
//           AudioListener.volume, so you do not have to change any of your sound scripts.
//   Music - music / ambience. Only AudioSources that ignore the listener volume follow this slider:
//           MenuMusic does it by itself, and you put the MusicTrack script on any other music source.
//
// Use it from code:  VolumeSettings.SetMusic(0.5f);   VolumeSettings.SetSfx(1f);   float v = VolumeSettings.Music;
public static class VolumeSettings
{
    const string MusicKey = "MusicVolume";
    const string SfxKey = "SfxVolume";

    public static event Action Changed;

    static float music = -1f, sfx = -1f;

    public static float Music
    {
        get
        {
            if (music < 0f) music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
            return music;
        }
    }

    public static float Sfx
    {
        get
        {
            if (sfx < 0f) sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f));
            return sfx;
        }
    }

    // applies the saved SFX volume every time the game starts
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplySavedVolumes()
    {
        music = sfx = -1f;                       // read the saved values again
        AudioListener.volume = Sfx;
    }

    public static void SetMusic(float value)
    {
        music = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicKey, music);   // written to disk by Save() / when the game quits
        if (Changed != null) Changed();
    }

    public static void SetSfx(float value)
    {
        sfx = Mathf.Clamp01(value);
        AudioListener.volume = sfx;
        PlayerPrefs.SetFloat(SfxKey, sfx);
        if (Changed != null) Changed();
    }

    public static void Save() { PlayerPrefs.Save(); }
}
