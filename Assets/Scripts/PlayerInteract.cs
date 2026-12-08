using UnityEngine;

// Put this on the Player cylinder (next to FPSPlayer, PlayerHiding and PlayerInventory).
// Look at something and press E: open doors, pick up blueprints and shells, hold E at the workbench to build.
[RequireComponent(typeof(FPSPlayer))]
public class PlayerInteract : MonoBehaviour
{
    public Transform cameraTransform;
    public KeyCode interactKey = KeyCode.E;
    public float interactDistance = 2.5f;

    PlayerHiding hiding;
    PlayerInventory inventory;

    InteractiveDoor door;
    InteractiveDrawer drawer;
    WorldPickup pickup;
    Workbench bench;
    Workbench buildingBench;     // the bench being used right now
    IInteractable other;         // generator, elevator buttons, SimpleInteractable...

    string message;
    float messageTimer;
    GUIStyle style;

    void Awake()
    {
        hiding = GetComponent<PlayerHiding>();
        inventory = GetComponent<PlayerInventory>();

        if (inventory == null)
            Debug.LogWarning("PlayerInteract: there is no PlayerInventory on the Player, so pickups can't work. Add it next to PlayerInteract.");
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        if (cameraTransform == null)
            Debug.LogWarning("PlayerInteract: Camera Transform is not assigned.");
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;   // the game is paused

        if (messageTimer > 0f) messageTimer -= Time.deltaTime;

        door = null; drawer = null; pickup = null; bench = null; other = null;

        if (hiding != null && hiding.IsHidden)    // E is used to come out while hiding
        {
            StopBuilding();
            return;
        }

        if (Physics.Raycast(cameraTransform.position, cameraTransform.forward, out RaycastHit hit,
                            interactDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            door = hit.collider.GetComponentInParent<InteractiveDoor>();
            drawer = hit.collider.GetComponentInParent<InteractiveDrawer>();
            pickup = hit.collider.GetComponentInParent<WorldPickup>();
            bench = hit.collider.GetComponentInParent<Workbench>();
            other = hit.collider.GetComponentInParent<IInteractable>();
        }

        if (door != null && Input.GetKeyDown(interactKey))
        {
            if (!door.Toggle(transform, inventory))
            {
                message = door.LockedMessage;
                messageTimer = 2f;
            }
        }

        if (drawer != null && Input.GetKeyDown(interactKey))
            drawer.Toggle();

        if (pickup != null && inventory != null && Input.GetKeyDown(interactKey))
            pickup.Collect(inventory);

        if (other != null && inventory != null && Input.GetKeyDown(interactKey))
            other.Interact(inventory);

        // workbench: keep holding the key to build
        if (bench != null && inventory != null && bench.CanBuild(inventory) && Input.GetKey(interactKey))
        {
            buildingBench = bench;
            bench.Hold(inventory, Time.deltaTime);
        }
        else
        {
            StopBuilding();
        }
    }

    void StopBuilding()
    {
        if (buildingBench != null)
        {
            buildingBench.Release();
            buildingBench = null;
        }
    }

    // simple on-screen prompts (no UI setup needed)
    void OnGUI()
    {
        if (GameHUD.Active) return;       // the Canvas HUD shows these instead

        string text = CurrentPrompt;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = 22;
            style.normal.textColor = Color.white;
        }

        float y = Screen.height * 0.62f;
        if (text != null) GUI.Label(new Rect(0f, y, Screen.width, 40f), text, style);

        // build progress bar
        if (buildingBench != null)
        {
            float w = 300f, h = 14f;
            Rect back = new Rect((Screen.width - w) / 2f, y + 45f, w, h);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(back, Texture2D.whiteTexture);
            GUI.color = new Color(0.8f, 0.1f, 0.1f, 0.95f);
            GUI.DrawTexture(new Rect(back.x, back.y, w * buildingBench.Progress01, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }

    // the Canvas HUD reads these
    public string CurrentPrompt
    {
        get
        {
            if (messageTimer > 0f) return message;
            if (door != null)
            {
                if (door.IsOpen) return "Press " + interactKey + " to close";
                if (door.locked) return door.CanUnlockWith(inventory) ? "Press " + interactKey + " to unlock" : "Locked";
                return "Press " + interactKey + " to open";
            }
            if (drawer != null) return "Press " + interactKey + (drawer.IsOpen ? " to close the drawer" : " to open the drawer");
            if (pickup != null) return "Press " + interactKey + " to pick up " + pickup.itemName;
            if (other != null)
            {
                string p = other.GetPrompt(inventory, interactKey);
                if (!string.IsNullOrEmpty(p)) return p;
            }
            if (bench != null && inventory != null && !inventory.HasShotgun)
            {
                if (!inventory.HasAllBlueprints)
                    return "You need all " + inventory.blueprintsNeeded + " blueprints (" + inventory.Blueprints + "/" + inventory.blueprintsNeeded + ")";
                return buildingBench != null ? "Building..." : "Hold " + interactKey + " to build the shotgun";
            }
            return null;
        }
    }

    // 0..1 while the player is building at the workbench, otherwise -1
    public float BuildProgress01 { get { return buildingBench != null ? buildingBench.Progress01 : -1f; } }
}