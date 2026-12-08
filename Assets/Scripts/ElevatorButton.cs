using UnityEngine;

// A button on the cabin panel (go to a floor) or on the wall next to the door (call the elevator).
// Needs a normal (NOT trigger) Collider. The builder tool adds this to the buttons for you.
public class ElevatorButton : MonoBehaviour, IInteractable
{
    public Elevator elevator;
    [Tooltip("0 = lower floor, 1 = upper floor. For a call button: the floor the button is on.")]
    public int targetFloor;
    [Tooltip("Tick for the button on the wall outside (it calls the elevator)")]
    public bool isCallButton;
    [Tooltip("Shown as: Press E to go to <floorName>")]
    public string floorName = "the other floor";
    public Renderer lamp;
    public AudioClip pressSound;
    [Range(0f, 1f)] public float soundVolume = 1f;
    public Color unpoweredColor = new Color(0.25f, 0.12f, 0.03f);
    public Color poweredColor = new Color(1f, 0.6f, 0.12f);

    MaterialPropertyBlock block;

    void Start()
    {
        if (elevator == null) return;
        elevator.PowerChanged += OnPower;
        OnPower(elevator.Powered);
    }

    void OnDestroy()
    {
        if (elevator != null) elevator.PowerChanged -= OnPower;
    }

    public string GetPrompt(PlayerInventory inv, KeyCode key)
    {
        if (elevator == null) return null;
        if (!elevator.Powered) return "The elevator has no power";
        if (elevator.IsMoving) return null;
        if (isCallButton)
        {
            if (elevator.CurrentFloor != targetFloor) return "Press " + key + " to call the elevator";
            return elevator.DoorsOpen ? null : "Press " + key + " to open the doors";
        }
        if (elevator.CurrentFloor == targetFloor) return elevator.DoorsOpen ? null : "Press " + key + " to open the doors";
        return "Press " + key + " to go to " + floorName;
    }

    public void Interact(PlayerInventory inv)
    {
        if (elevator == null) return;
        if (!elevator.Powered)
        {
            if (inv != null) inv.ShowMessage("Nothing happens. There is no power.");
            return;
        }
        if (elevator.IsMoving) return;
        if (elevator.GoToFloor(targetFloor) && pressSound != null)
            AudioSource.PlayClipAtPoint(pressSound, transform.position, soundVolume);
    }

    void OnPower(bool on)
    {
        if (lamp == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        Color c = on ? poweredColor : unpoweredColor;
        lamp.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c);
        block.SetColor("_Color", c);
        block.SetColor("_EmissionColor", on ? c * 2f : Color.black);
        lamp.SetPropertyBlock(block);
    }
}
