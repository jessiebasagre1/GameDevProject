using System.Collections;
using UnityEngine;

// Background music for the MainMenu scene.
// Put this on any object in the MainMenu scene (for example your "MenuManager"), assign a music clip,
// and (optionally) drag this component into the "Music" slot of MainMenu so it fades out when the game starts.
[RequireComponent(typeof(AudioSource))]
public class MenuMusic : MonoBehaviour
{
    public AudioClip music;
    [Range(0f, 1f)] public float volume = 0.6f;
    [Tooltip("Seconds to fade in when the menu opens")]
    public float fadeInTime = 2f;
    [Tooltip("Seconds to fade out when FadeOut() is called without a time")]
    public float fadeOutTime = 1f;

    AudioSource src;
    Coroutine fading;

    void Awake()
    {
        src = GetComponent<AudioSource>();
        src.clip = music;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;          // 2D: same loudness everywhere
        src.volume = 0f;
    }

    void Start()
    {
        if (music == null) { Debug.LogWarning("MenuMusic: no music clip assigned."); return; }
        src.Play();
        Fade(volume, fadeInTime);
    }

    // call from MainMenu when the game starts (or from a button)
    public void FadeOut() { Fade(0f, fadeOutTime); }
    public void FadeOut(float seconds) { Fade(0f, seconds); }

    public void SetMusicVolume(float v) { volume = v; if (src != null) src.volume = v; }   // optional separate music slider

    void Fade(float target, float seconds)
    {
        if (fading != null) StopCoroutine(fading);
        fading = StartCoroutine(FadeRoutine(target, seconds));
    }

    IEnumerator FadeRoutine(float target, float seconds)
    {
        float start = src.volume;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            src.volume = Mathf.Lerp(start, target, t / seconds);
            yield return null;
        }
        src.volume = target;
        if (target <= 0f) src.Stop();
    }
}
