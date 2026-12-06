using UnityEngine;

// Put this on each "Drawer_N" object of the cabinet (Tools > Horror Game > Set Up Selected Cabinet does it for you).
// The player looks at the drawer front and presses E to slide it out or push it back in.
// By default it slides straight out of the cabinet front, whichever way the cabinet is turned.
public class InteractiveDrawer : MonoBehaviour
{
    [Header("Opening")]
    [Tooltip("How far the drawer slides out, in metres")]
    public float openDistance = 0.38f;
    [Tooltip("Slide away from the cabinet centre (the direction the drawer front faces). Untick to use the direction below.")]
    public bool autoDirection = true;
    [Tooltip("Only used when Auto Direction is off. In this object's own space, e.g. (0,0,1) = its local forward")]
    public Vector3 manualDirection = Vector3.forward;
    public float smoothTime = 0.2f;     // lower = faster
    public bool startOpen = false;

    [Header("Sounds (optional)")]
    public AudioClip openSound;
    public AudioClip closeSound;
    [Range(0f, 1f)] public float soundVolume = 1f;

    public bool IsOpen { get; private set; }

    Vector3 closedLocalPos, openLocalPos;
    float amount, velocity, target;
    AudioSource audioSrc;

    void Awake()
    {
        closedLocalPos = transform.localPosition;

        float parentScale = transform.parent != null ? Mathf.Max(0.0001f, transform.parent.lossyScale.x) : 1f;
        Vector3 dirWorld = SlideDirectionWorld();
        Vector3 dirLocal = transform.parent != null ? transform.parent.InverseTransformDirection(dirWorld) : dirWorld;
        openLocalPos = closedLocalPos + dirLocal * (openDistance / parentScale);

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 1f;
        audioSrc.minDistance = 1.5f;
        audioSrc.maxDistance = 12f;

        if (startOpen)
        {
            IsOpen = true;
            amount = target = 1f;
            transform.localPosition = openLocalPos;
        }
    }

    void Update()
    {
        if (Mathf.Abs(amount - target) > 0.0005f || Mathf.Abs(velocity) > 0.0005f)
        {
            amount = Mathf.SmoothDamp(amount, target, ref velocity, smoothTime);
            transform.localPosition = Vector3.Lerp(closedLocalPos, openLocalPos, amount);
        }
    }

    // ---- called by PlayerInteract ----
    public void Toggle()
    {
        if (IsOpen) Close(); else Open();
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        target = 1f;
        if (openSound != null) audioSrc.PlayOneShot(openSound, soundVolume);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        target = 0f;
        if (closeSound != null) audioSrc.PlayOneShot(closeSound, soundVolume);
    }

    // the direction the drawer slides, in world space
    Vector3 SlideDirectionWorld()
    {
        if (autoDirection && transform.parent != null)
        {
            Vector3 outward = Vector3.ProjectOnPlane(transform.position - transform.parent.position, Vector3.up);
            if (outward.sqrMagnitude > 0.0001f) return outward.normalized;
        }
        return transform.TransformDirection(manualDirection).normalized;
    }

    // select a drawer to see the way it will slide (a yellow arrow)
    void OnDrawGizmosSelected()
    {
        Vector3 dir = SlideDirectionWorld();
        Vector3 start = transform.position;
        Vector3 end = start + dir * openDistance;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(start, end);
        Gizmos.DrawSphere(end, 0.03f);
    }
}
