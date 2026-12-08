using UnityEngine;

// Anything the player can press E on (generator, elevator buttons, SimpleInteractable...).
// PlayerInteract finds it with GetComponentInParent, shows GetPrompt on screen, and calls Interact when E is pressed.
public interface IInteractable
{
    // text shown on screen while the player looks at it (return null or "" to show nothing)
    string GetPrompt(PlayerInventory inventory, KeyCode interactKey);
    void Interact(PlayerInventory inventory);
}
