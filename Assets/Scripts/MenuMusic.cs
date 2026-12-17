using System.Collections;
using UnityEngine;

// Background music for the MainMenu scene.
// Put this on any object in the MainMenu scene (for example your "MenuManager"), assign a music clip,
// and (optionally) drag this component into the "Music" slot of MainMenu so it fades out when the game starts.
// Its loudness follows the Music slider in the settings (and ignores the SFX slider).
[RequireComponent(typeof(AudioSource))]
public class MenuMusic : MonoBehaviour
{
    public AudioClip music;
    [Range(0f, 1f)] public float volume = 0.6f;      // loudness of the track when the Music slider is at 100%
    [Tooltip("Seconds to fade in when the menu opens")]
    public float fadeInTime = 2f;
    [Tooltip("Seconds to fade out when FadeOut() is called without a time")]
    public float fadeOutTime = 1f;

    AudioSource src;
    Coroutine fading;
    float fade;                                      // 0..1, used for the fade in / fade out

    void Awake()
    {
        src = GetComponent<AudioSource>();
        src.clip = music;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;          // 2D: same loudness everywhere
        src.ignoreListenerVolume = true;    // the SFX slider must not change the music
        fade = 0f;
        Apply();
    }

    void OnEnable() { VolumeSettings.Changed += Apply; }
    void OnDisable() { VolumeSettings.Changed -= Apply; }

    void Start()
    {
        if (music == null) { Debug.LogWarning("MenuMusic: no music clip assigned."); return; }
        src.Play();
        Fade(1f, fadeInTime);
    }

    // call from MainMenu when the game starts (or from a button)
    public void FadeOut() { Fade(0f, fadeOutTime); }
    public void FadeOut(float seconds) { Fade(0f, seconds); }

    // optional: hook a Slider to this, or use VolumeOptionsUI (it does the same thing)
    public void SetMusicVolume(float v) { VolumeSettings.SetMusic(v); }

    void Apply()
    {
        if (src != null) src.volume = volume * fade * VolumeSettings.Music;
    }

    void Fade(float target, float seconds)
    {
        if (fading != null) StopCoroutine(fading);
        fading = StartCoroutine(FadeRoutine(target, seconds));
    }

    IEnumerator FadeRoutine(float target, float seconds)
    {
        float start = fade;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            fade = Mathf.Lerp(start, target, t / seconds);
            Apply();
            yield return null;
        }
        fade = target;
        Apply();
        if (target <= 0f) src.Stop();
    }
}