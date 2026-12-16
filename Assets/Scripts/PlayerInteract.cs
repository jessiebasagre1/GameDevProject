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
    IHoldInteractable holdTarget; // the thing the player is holding the key on (pouring fuel...)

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
            StopHold();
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

        // things you HOLD the key on (pouring fuel): the object keeps its progress when you stop
        IHoldInteractable hold = other as IHoldInteractable;
        bool holdMode = hold != null && inventory != null && hold.WantsHold(inventory);

        if (other != null && inventory != null && !holdMode && Input.GetKeyDown(interactKey))
            other.Interact(inventory);

        if (holdMode && Input.GetKey(interactKey))
        {
            if (holdTarget != null && holdTarget != hold) holdTarget.HoldEnd();
            holdTarget = hold;
            hold.HoldTick(inventory, Time.deltaTime);
        }
        else StopHold();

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

    void StopHold()
    {
        if (holdTarget != null)
        {
            holdTarget.HoldEnd();
            holdTarget = null;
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

        // progress bar (building, pouring fuel, or the saved progress when you look at it again)
        float shown = BuildProgress01;
        if (shown >= 0f)
        {
            float w = 300f, h = 14f;
            Rect back = new Rect((Screen.width - w) / 2f, y + 45f, w, h);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(back, Texture2D.whiteTexture);
            GUI.color = new Color(0.8f, 0.1f, 0.1f, 0.95f);
            GUI.DrawTexture(new Rect(back.x, back.y, w * shown, h), Texture2D.whiteTexture);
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
                int pct = Mathf.RoundToInt(bench.Progress01 * 100f);
                if (buildingBench != null) return "Building... " + pct + "%";
                return bench.HasProgress ? "Hold " + interactKey + " to continue building the shotgun (" + pct + "%)" : "Hold " + interactKey + " to build the shotgun";
            }
            return null;
        }
    }

    // 0..1 while the player is building or pouring, otherwise -1. When the player looks at something that still has
    // saved progress, the bar is shown too, so they see where they left off. (The Canvas HUD reads this.)
    public float BuildProgress01
    {
        get
        {
            if (holdTarget != null) return holdTarget.HoldProgress01;
            if (buildingBench != null) return buildingBench.Progress01;
            IHoldInteractable h = other as IHoldInteractable;
            if (h != null && inventory != null && h.WantsHold(inventory) && h.HoldProgress01 > 0f) return h.HoldProgress01;
            if (bench != null && inventory != null && bench.CanBuild(inventory) && bench.HasProgress) return bench.Progress01;
            return -1f;
        }
    }
}