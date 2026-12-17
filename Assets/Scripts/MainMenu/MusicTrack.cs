using UnityEngine;

// Put this on any AudioSource that plays MUSIC or background ambience (not sound effects), for example the
// background track in your game scene. Its loudness then follows the Music slider and ignores the SFX slider.
// The volume you set on the AudioSource stays the track's loudness at 100% on the Music slider.
[RequireComponent(typeof(AudioSource))]
public class MusicTrack : MonoBehaviour
{
    AudioSource src;
    float baseVolume = 1f;

    void Awake()
    {
        src = GetComponent<AudioSource>();
        baseVolume = src.volume;
        src.ignoreListenerVolume = true;         // the SFX slider (AudioListener.volume) must not change the music
        Apply();
    }

    void OnEnable()
    {
        VolumeSettings.Changed += Apply;
        Apply();
    }

    void OnDisable() { VolumeSettings.Changed -= Apply; }

    // change the track's own loudness from code (for example when fading it)
    public void SetBaseVolume(float value)
    {
        baseVolume = value;
        Apply();
    }

    void Apply()
    {
        if (src != null) src.volume = baseVolume * VolumeSettings.Music;
    }
}
