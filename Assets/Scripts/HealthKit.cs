using UnityEngine;

// A health kit lying in the level. Look at it and press E: it heals the player and disappears.
// If the player is already at full health it stays where it is, so it isn't wasted.
// Needs a normal (NOT trigger) Collider. The builder tool (Tools > Horror Floor 2 > 2 - Build Prefabs) makes the prefab for you.
public class HealthKit : MonoBehaviour, IInteractable
{
    public int healAmount = 40;
    public string itemName = "Health Kit";

    [Header("Sound (optional)")]
    public AudioClip useSound;
    [Range(0f, 1f)] public float soundVolume = 1f;

    bool used;

    PlayerHealth Health(PlayerInventory inv)
    {
        PlayerHealth h = inv != null ? inv.GetComponent<PlayerHealth>() : null;
        if (h == null) h = FindFirstObjectByType<PlayerHealth>();
        return h;
    }

    public string GetPrompt(PlayerInventory inv, KeyCode key)
    {
        if (used) return null;
        PlayerHealth h = Health(inv);
        if (h == null || h.isDead) return null;
        if (h.IsFullHealth) return "Your health is full";
        return "Press " + key + " to use the " + itemName + " (+" + healAmount + " health)";
    }

    public void Interact(PlayerInventory inv)
    {
        if (used) return;
        PlayerHealth h = Health(inv);
        if (h == null || h.isDead) return;

        if (h.IsFullHealth)
        {
            if (inv != null) inv.ShowMessage("You are not hurt. Keep it for later.");
            return;
        }

        int healed = h.Heal(healAmount);
        used = true;
        if (useSound != null) AudioSource.PlayClipAtPoint(useSound, transform.position, soundVolume);
        if (inv != null) inv.ShowMessage("Used a " + itemName.ToLower() + " (+" + healed + " health)");

        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (Light l in GetComponentsInChildren<Light>()) l.enabled = false;
        Destroy(gameObject, 0.1f);
    }
}
