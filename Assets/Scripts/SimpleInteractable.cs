using UnityEngine;
using UnityEngine.Events;

// Put this on anything the player should be able to press E on (a drawer, a body bag, a switch, a radio...).
// It needs a normal (NOT trigger) Collider so the player can look at it.
// Needs the small PlayerInteract edit described in the instructions.
public class SimpleInteractable : MonoBehaviour
{
    [Tooltip("Shown as: Press E to <actionText>")]
    public string actionText = "examine";
    public bool once = true;
    public AudioClip sound;
    [Range(0f, 1f)] public float soundVolume = 1f;
    public UnityEvent onInteract;

    bool used;
    public bool CanUse { get { return !(once && used); } }

    public void Interact()
    {
        if (!CanUse) return;
        used = true;
        if (sound != null) AudioSource.PlayClipAtPoint(sound, transform.position, soundVolume);
        onInteract.Invoke();
    }
}
