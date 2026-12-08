using UnityEngine;
using UnityEngine.Events;

// Put this on anything the player should be able to press E on (a drawer, a body bag, a switch, a radio...).
// It needs a normal (NOT trigger) Collider so the player can look at it.
// Works with the updated PlayerInteract (it finds anything with IInteractable).
public class SimpleInteractable : MonoBehaviour, IInteractable
{
    [Tooltip("Shown as: Press E to <actionText>")]
    public string actionText = "examine";
    public bool once = true;
    public AudioClip sound;
    [Range(0f, 1f)] public float soundVolume = 1f;
    public UnityEvent onInteract;

    bool used;
    public bool CanUse { get { return !(once && used); } }

    // used by PlayerInteract (through IInteractable)
    public string GetPrompt(PlayerInventory inventory, KeyCode key)
    {
        return CanUse ? "Press " + key + " to " + actionText : null;
    }

    public void Interact(PlayerInventory inventory) { Interact(); }

    public void Interact()
    {
        if (!CanUse) return;
        used = true;
        if (sound != null) AudioSource.PlayClipAtPoint(sound, transform.position, soundVolume);
        onInteract.Invoke();
    }
}