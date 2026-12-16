using UnityEngine;

// Anything the player can press E on (generator, elevator buttons, SimpleInteractable...).
// PlayerInteract finds it with GetComponentInParent, shows GetPrompt on screen, and calls Interact when E is pressed.
public interface IInteractable
{
    // text shown on screen while the player looks at it (return null or "" to show nothing)
    string GetPrompt(PlayerInventory inventory, KeyCode interactKey);
    void Interact(PlayerInventory inventory);
}

// For things where the player must HOLD the key (pouring fuel...).
// PlayerInteract calls HoldTick every frame while the key is held (and WantsHold is true) and HoldEnd when the player
// lets go, looks away or walks away. The object keeps its own progress, so the player can come back and continue.
public interface IHoldInteractable : IInteractable
{
    bool WantsHold(PlayerInventory inventory);
    void HoldTick(PlayerInventory inventory, float deltaTime);
    void HoldEnd();
    float HoldProgress01 { get; }
}