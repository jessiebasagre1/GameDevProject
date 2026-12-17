using UnityEngine;

// Put this on the Player cylinder (needs a CharacterController).
// Drag the child Camera into "cameraTransform".
// Space = jump, hold Left Ctrl (or C) = crouch, Left Shift = sprint.
[RequireComponent(typeof(CharacterController))]
public class FPSPlayer : MonoBehaviour
{
    public Transform cameraTransform;

    [Header("Movement")]
    public float walkSpeed = 3.5f;
    public float sprintSpeed = 5.5f;
    public float mouseSensitivity = 2f;
    public float gravity = -20f;

    [Header("Jump")]
    public KeyCode jumpKey = KeyCode.Space;
    public float jumpHeight = 1.0f;            // metres
    [Tooltip("Pressing jump up to this long BEFORE landing still counts, so jumps never feel ignored")]
    public float jumpBuffer = 0.12f;
    [Tooltip("You can still jump this long after walking off an edge")]
    public float coyoteTime = 0.1f;
    [Tooltip("Gravity while in the air as a fraction of Gravity. Lower = floatier jump and slower fall. 1 = full gravity.")]
    [Range(0.2f, 1f)] public float airGravityMultiplier = 0.6f;
    public float maxFallSpeed = 25f;           // falling never gets faster than this (m/s)

    [Header("Ground check")]
    [Tooltip("How far below the feet the ground may be and still count as standing on it")]
    public float groundCheckDistance = 0.12f;
    [Tooltip("Which layers count as ground (Everything is fine to start with)")]
    public LayerMask groundMask = ~0;

    [Header("Crouch")]
    public KeyCode crouchKey = KeyCode.LeftControl;
    public KeyCode crouchKeyAlt = KeyCode.C;   // Ctrl can clash with Editor shortcuts, so C works too
    [Tooltip("Tick: press once to crouch and again to stand. Untick: hold to crouch. This is the starting value: the player can change it in Settings > Controls.")]
    public bool toggleCrouch = false;
    public float crouchHeight = 1.2f;          // capsule height while crouching (standing height is read from the Character Controller)
    public float crouchSpeed = 1.8f;
    public float crouchTransitionSpeed = 6f;   // metres per second the height changes (higher = faster)

    [Header("Footstep noise (the monster hears it)")]
    [Tooltip("Running makes noise that monsters can hear. Walking and crouching are silent.")]
    public bool runningMakesNoise = true;
    [Tooltip("How far away a monster can hear a running footstep (metres)")]
    public float runNoiseRadius = 15f;
    [Tooltip("Distance run between two noisy footsteps (metres). Smaller = the monster is alerted more often.")]
    public float runStepDistance = 2.5f;

    // other scripts (like PlayerHiding and GameMenus) switch these on and off
    [HideInInspector] public bool lookEnabled = true;
    [HideInInspector] public bool movementEnabled = true;

    CharacterController controller;
    float xRotation;
    float yVelocity;

    // limited look (used while hiding)
    bool limitLook;
    float baseYaw, yawOffset, yawLimit, pitchLimit;

    // crouch state
    float standHeight, currentHeight, standCameraY;
    Vector3 standCenter;
    bool wantCrouch, crouching;
    float lastGroundedTime = -10f, jumpPressedTime = -10f;
    float stepDistance;                        // distance run since the last noisy footstep

    // true while the feet are on the ground (other scripts, such as footsteps, can use this)
    public bool IsGrounded { get; private set; }

    void Start()
    {
        controller = GetComponent<CharacterController>();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        ControlSettings.SetDefaultToggleCrouch(toggleCrouch);      // used until the player chooses in Settings > Controls

        standHeight = controller.height;
        standCenter = controller.center;
        currentHeight = standHeight;
        crouchHeight = Mathf.Max(crouchHeight, controller.radius * 2f + 0.01f);   // can't be shorter than the capsule is wide
        if (cameraTransform != null) standCameraY = cameraTransform.localPosition.y;
    }

    void Update()
    {
        if (lookEnabled) Look();
        if (movementEnabled) Move();
    }

    void Look()
    {
        float sens = mouseSensitivity * SensitivitySettings.Multiplier;   // the player's Settings slider scales your Inspector value
        float mx = Input.GetAxis("Mouse X") * sens;
        float my = Input.GetAxis("Mouse Y") * sens;
        if (ControlSettings.InvertY) my = -my;                      // Settings > Controls > Invert Look

        if (limitLook)
        {
            yawOffset = Mathf.Clamp(yawOffset + mx, -yawLimit, yawLimit);
            transform.rotation = Quaternion.Euler(0f, baseYaw + yawOffset, 0f);
            xRotation = Mathf.Clamp(xRotation - my, -pitchLimit, pitchLimit);
        }
        else
        {
            xRotation = Mathf.Clamp(xRotation - my, -85f, 85f);
            transform.Rotate(Vector3.up * mx);
        }

        cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }

    void Move()
    {
        if (!controller.enabled) return;

        HandleCrouch();

        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");

        bool sprinting = Input.GetKey(KeyCode.LeftShift) && !crouching;
        float speed = crouching ? crouchSpeed : (sprinting ? sprintSpeed : walkSpeed);

        Vector3 move = (transform.right * x + transform.forward * z);
        if (move.sqrMagnitude > 1f) move.Normalize();

        // ---- ground check
        IsGrounded = CheckGrounded();
        bool onGround = IsGrounded && yVelocity <= 0.1f;          // not while still rising from a jump
        if (onGround)
        {
            lastGroundedTime = Time.time;
            if (yVelocity < 0f) yVelocity = -2f;                  // keeps the feet pressed to the floor
        }

        // ---- jump (only when standing, and not twice in a row)
        if (Input.GetKeyDown(jumpKey)) jumpPressedTime = Time.time;

        bool standingUp = !crouching && currentHeight >= standHeight - 0.01f;
        bool wantsJump = Time.time - jumpPressedTime <= jumpBuffer;
        bool couldBeGrounded = Time.time - lastGroundedTime <= coyoteTime;
        if (standingUp && wantsJump && couldBeGrounded)
        {
            yVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity * airGravityMultiplier);     // reaches Jump Height whatever the air gravity is
            jumpPressedTime = -10f;
            lastGroundedTime = -10f;
        }

        // ---- gravity (lighter in the air, and never faster than Max Fall Speed)
        float g = onGround ? gravity : gravity * airGravityMultiplier;
        yVelocity = Mathf.Max(yVelocity + g * Time.deltaTime, -maxFallSpeed);

        Vector3 velocity = move * speed + Vector3.up * yVelocity;
        CollisionFlags flags = controller.Move(velocity * Time.deltaTime);

        // ---- footstep noise: only RUNNING is loud enough for a monster to hear (walking and crouching are silent)
        if (runningMakesNoise && sprinting && onGround && move.sqrMagnitude > 0.1f)
        {
            stepDistance += speed * move.magnitude * Time.deltaTime;
            if (stepDistance >= runStepDistance)
            {
                stepDistance = 0f;
                MonsterAI.BroadcastNoise(transform.position, runNoiseRadius);    // the monster goes to check where the steps were
            }
        }
        else stepDistance = 0f;

        // bumped the head on a ceiling: stop going up
        if ((flags & CollisionFlags.Above) != 0 && yVelocity > 0f) yVelocity = 0f;
    }

    // ------------------------------------------------------------------ ground check

    // The Character Controller's own "isGrounded" flickers on slopes and edges, so we also look just below the feet.
    bool CheckGrounded()
    {
        if (controller.isGrounded) return true;

        float r = controller.radius;
        Vector3 feet = transform.TransformPoint(controller.center) + Vector3.down * (controller.height / 2f - r);   // centre of the capsule's bottom
        float distance = r * 0.1f + groundCheckDistance;

        // (a sphere that starts inside our own capsule ignores it, so we never "stand" on ourselves)
        if (Physics.SphereCast(feet, r * 0.9f, Vector3.down, out RaycastHit hit, distance, groundMask, QueryTriggerInteraction.Ignore))
            return Vector3.Angle(hit.normal, Vector3.up) <= controller.slopeLimit + 10f;    // a very steep wall is not ground

        return false;
    }

    // select the Player to see the ground check: green sphere = on the ground, red = in the air
    void OnDrawGizmosSelected()
    {
        CharacterController cc = GetComponent<CharacterController>();
        if (cc == null) return;

        float r = cc.radius;
        Vector3 feet = transform.TransformPoint(cc.center) + Vector3.down * (cc.height / 2f - r);
        Gizmos.color = (Application.isPlaying && IsGrounded) ? Color.green : Color.red;
        Gizmos.DrawWireSphere(feet + Vector3.down * (r * 0.1f + groundCheckDistance), r * 0.9f);
    }

    // ------------------------------------------------------------------ crouch

    void HandleCrouch()
    {
        bool pressed = Input.GetKeyDown(crouchKey) || Input.GetKeyDown(crouchKeyAlt);
        bool held = Input.GetKey(crouchKey) || Input.GetKey(crouchKeyAlt);

        if (ControlSettings.ToggleCrouch)
        {
            if (pressed) wantCrouch = !wantCrouch;
        }
        else
        {
            wantCrouch = held;
        }

        // stay crouched if there is a low ceiling above (you can't stand up into it)
        crouching = wantCrouch || (currentHeight < standHeight - 0.01f && !HasHeadroom());

        float target = crouching ? crouchHeight : standHeight;
        if (!Mathf.Approximately(currentHeight, target))
        {
            currentHeight = Mathf.MoveTowards(currentHeight, target, crouchTransitionSpeed * Time.deltaTime);
            ApplyShape();
        }
    }

    bool HasHeadroom()
    {
        float extra = standHeight - currentHeight;
        if (extra <= 0.01f) return true;

        Vector3 top = transform.TransformPoint(controller.center) + Vector3.up * (currentHeight / 2f - controller.radius);
        return !Physics.SphereCast(top, controller.radius * 0.9f, Vector3.up, out RaycastHit hit,
                                   extra + 0.05f, ~0, QueryTriggerInteraction.Ignore);
    }

    // keeps the feet on the floor while the capsule gets shorter, and lowers the camera with it
    void ApplyShape()
    {
        controller.height = currentHeight;
        controller.center = new Vector3(standCenter.x,
                                        standCenter.y - (standHeight - currentHeight) / 2f,
                                        standCenter.z);

        if (cameraTransform != null)
        {
            Vector3 p = cameraTransform.localPosition;
            p.y = standCameraY - (standHeight - currentHeight);
            cameraTransform.localPosition = p;
        }
    }

    // used by PlayerHiding: get up instantly before sliding under a bed
    public void ForceStand()
    {
        wantCrouch = false;
        crouching = false;
        currentHeight = standHeight;
        ApplyShape();
    }

    // ------------------------------------------------------------------ used by other scripts

    public void BeginLimitedLook(float yawLimitDegrees, float pitchLimitDegrees)
    {
        limitLook = true;
        baseYaw = transform.eulerAngles.y;
        yawOffset = 0f;
        yawLimit = yawLimitDegrees;
        pitchLimit = pitchLimitDegrees;
        xRotation = 0f;
    }

    public void EndLimitedLook()
    {
        limitLook = false;
    }

    public void ResetLook()
    {
        xRotation = 0f;
        yVelocity = 0f;
    }

    // used by the shotgun: tilts the view up a little
    public void AddPitchKick(float degrees)
    {
        xRotation = Mathf.Clamp(xRotation - degrees, -85f, 85f);
        cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }
}