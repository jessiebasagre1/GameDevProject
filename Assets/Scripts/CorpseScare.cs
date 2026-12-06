using System.Collections;
using UnityEngine;

// Put this on the corpse (the root of Corpse_Character, next to its Animator).
// Animator Controller: Corpse_Animator (made by Tools > Corpse Character > Build Materials & Animator).
//
// WHEN it fires (use any of these, or call Play() yourself from a UnityEvent / another script):
//   * watchDoor        - fires when that door becomes open (player OR monster)
//   * proximityRadius  - fires when the player walks within this distance (0 = off)
//   * triggerWhenSeen  - fires when the player looks at the corpse from within seenDistance
//
// WHAT it does: see ScareType below. The Jumpscare options lunge at the player, hurt them,
// shake the camera and make noise so the monster comes to investigate.
[RequireComponent(typeof(Animator))]
public class CorpseScare : MonoBehaviour
{
    public enum ScareType
    {
        HeadTurn,            // lying corpse suddenly snaps its head toward the player
        SuddenSit,           // lying corpse sits straight up
        Twitch,              // lying corpse twitches
        HeadTurnThenLunge,   // head snap, short pause, then the corpse lunges at the player
        FallOut,             // standing corpse (in a closet / behind a door) collapses forward
        CrawlTowardPlayer    // starts crawling toward the player, then lunges when close
    }

    [Header("What happens")]
    public ScareType scare = ScareType.HeadTurnThenLunge;
    [Tooltip("HeadTurnThenLunge / CrawlTowardPlayer: seconds between the first move and the lunge")]
    public float lungeDelay = 1.0f;
    public float crawlSpeed = 1.2f;
    [Tooltip("CrawlTowardPlayer: lunges when this close")]
    public float lungeDistance = 2.2f;
    [Tooltip("Turn the corpse on the spot to face the player when the lunge starts (hides the snap if the player is looking away)")]
    public bool faceWhenLunging = true;
    public float turnToFaceTime = 0.35f;

    [Header("When it happens")]
    public InteractiveDoor watchDoor;
    public float proximityRadius = 0f;
    public bool triggerWhenSeen = false;
    public float seenDistance = 6f;
    [Range(5f, 90f)] public float seenAngle = 35f;
    public float triggerDelay = 0f;
    public bool oneShot = true;

    [Header("Lunge impact")]
    public int damage = 20;
    [Tooltip("Seconds after the lunge starts when it reaches the player")]
    public float damageDelay = 0.5f;
    public float damageRange = 2.4f;
    public float noiseRadius = 25f;
    public float shakeTime = 0.35f;
    public float shakeStrength = 0.06f;

    [Header("Sounds (optional) - the CorpseSFX pack matches these slots")]
    public AudioClip stinger;                 // SFX_Corpse_Stinger      - flat (2D) hit when the scare starts
    public AudioClip lungeSound;              // SFX_Corpse_LungeScream  - scream + impact (lands 0.5 s in)
    public AudioClip headTurnSound;           // SFX_Corpse_HeadSnap
    public AudioClip sitSound;                // SFX_Corpse_SitUp
    public AudioClip twitchSound;             // SFX_Corpse_Twitch
    public AudioClip fallSound;               // SFX_Corpse_FallThud
    public AudioClip crawlLoop;               // SFX_Corpse_CrawlLoop    - loops while crawling
    public AudioClip idleBreathLoop;          // SFX_Corpse_RaspBreathLoop - quiet rasp before the scare (leave empty for a silent corpse)
    [Range(0f, 1f)] public float volume = 1f;
    [Range(0f, 1f)] public float idleBreathVolume = 0.25f;
    [Tooltip("Seconds to wait so the sound lines up with the animation")]
    public float headTurnSoundDelay = 0.1f, sitSoundDelay = 0.1f, twitchSoundDelay = 0.05f, fallSoundDelay = 0.45f;

    [Header("Cleanup")]
    [Tooltip("Hide the corpse this many seconds after the scare (0 = leave it there)")]
    public float disappearAfter = 0f;

    [Header("Animator parameter names (match Corpse_Animator)")]
    public string twitchTrigger = "Twitch";
    public string headTurnTrigger = "HeadTurn";
    public string sitTrigger = "Sit";
    public string attackTrigger = "Attack";
    public string dieTrigger = "Die";
    public string crawlBool = "Crawl";

    public bool HasFired { get; private set; }

    Animator anim;
    Transform player;
    PlayerHealth health;
    PlayerHiding hiding;
    Transform cam;
    AudioSource src2D, src3D, srcLoop, srcBreath;
    bool wasOpen;
    bool running;

    void Awake()
    {
        anim = GetComponent<Animator>();
        FPSPlayer p = FindFirstObjectByType<FPSPlayer>();
        if (p != null)
        {
            player = p.transform;
            health = p.GetComponent<PlayerHealth>();
            hiding = p.GetComponent<PlayerHiding>();
            cam = p.cameraTransform != null ? p.cameraTransform : (Camera.main != null ? Camera.main.transform : null);
        }
        else Debug.LogWarning("CorpseScare: no FPSPlayer found in the scene.");

        src2D = gameObject.AddComponent<AudioSource>();
        src2D.playOnAwake = false; src2D.spatialBlend = 0f;
        src3D = gameObject.AddComponent<AudioSource>();
        src3D.playOnAwake = false; src3D.spatialBlend = 1f; src3D.minDistance = 2f; src3D.maxDistance = 20f;

        srcLoop = gameObject.AddComponent<AudioSource>();
        srcLoop.playOnAwake = false; srcLoop.loop = true; srcLoop.spatialBlend = 1f; srcLoop.minDistance = 2f; srcLoop.maxDistance = 18f;
        srcLoop.clip = crawlLoop;

        srcBreath = gameObject.AddComponent<AudioSource>();
        srcBreath.playOnAwake = false; srcBreath.loop = true; srcBreath.spatialBlend = 1f; srcBreath.minDistance = 0.6f; srcBreath.maxDistance = 6f;
        srcBreath.clip = idleBreathLoop; srcBreath.volume = idleBreathVolume;
        if (idleBreathLoop != null) srcBreath.Play();

        if (scare == ScareType.FallOut)
        {
            // hold the first frame of Death_Fall (standing) until the scare fires
            anim.Play("Death_Fall", 0, 0f);
            anim.speed = 0f;
        }
    }

    void Update()
    {
        if (player == null || running || (HasFired && oneShot)) return;

        if (watchDoor != null)
        {
            if (watchDoor.IsOpen && !wasOpen) { wasOpen = true; Play(); return; }
            if (!watchDoor.IsOpen) wasOpen = false;
        }

        if (proximityRadius > 0f &&
            (player.position - transform.position).sqrMagnitude <= proximityRadius * proximityRadius)
        {
            Play(); return;
        }

        if (triggerWhenSeen && PlayerSeesMe()) Play();
    }

    // call this from a UnityEvent (door.onOpenedByPlayer, pickup.onCollected, SimpleInteractable.onInteract ...)
    public void Play()
    {
        if (running || (HasFired && oneShot)) return;
        HasFired = true;
        StartCoroutine(Sequence());
    }

    public void ResetScare()
    {
        StopAllCoroutines();
        running = false; HasFired = false;
        anim.speed = 1f;
        if (srcLoop != null) srcLoop.Stop();
        if (srcBreath != null && idleBreathLoop != null) srcBreath.Play();
    }

    // ------------------------------------------------------------------ the scares
    IEnumerator Sequence()
    {
        running = true;
        if (triggerDelay > 0f) yield return new WaitForSeconds(triggerDelay);

        if (srcBreath.isPlaying) srcBreath.Stop();
        if (stinger != null) src2D.PlayOneShot(stinger, volume);

        switch (scare)
        {
            case ScareType.HeadTurn: Trig(headTurnTrigger); StartCoroutine(PlayLater(headTurnSound, headTurnSoundDelay)); break;
            case ScareType.SuddenSit: Trig(sitTrigger); StartCoroutine(PlayLater(sitSound, sitSoundDelay)); break;
            case ScareType.Twitch: Trig(twitchTrigger); StartCoroutine(PlayLater(twitchSound, twitchSoundDelay)); break;

            case ScareType.HeadTurnThenLunge:
                Trig(headTurnTrigger);
                StartCoroutine(PlayLater(headTurnSound, headTurnSoundDelay));
                yield return new WaitForSeconds(lungeDelay);
                yield return Lunge();
                break;

            case ScareType.FallOut:
                anim.speed = 1f;
                StartCoroutine(PlayLater(fallSound, fallSoundDelay));
                // Death_Fall is already holding its first frame, just let it run
                MonsterAI.BroadcastNoise(transform.position, noiseRadius * 0.5f);
                break;

            case ScareType.CrawlTowardPlayer:
                yield return CrawlThenLunge();
                break;
        }

        if (scare != ScareType.HeadTurnThenLunge && scare != ScareType.CrawlTowardPlayer)
            MonsterAI.BroadcastNoise(transform.position, noiseRadius * 0.4f);

        running = false;
        if (disappearAfter > 0f) { yield return new WaitForSeconds(disappearAfter); gameObject.SetActive(false); }
    }

    IEnumerator CrawlThenLunge()
    {
        SetBool(crawlBool, true);
        if (crawlLoop != null) { srcLoop.volume = volume; srcLoop.Play(); }
        float t = 0f, timeout = 12f;
        while (player != null && t < timeout)
        {
            Vector3 to = player.position - transform.position; to.y = 0f;
            if (to.magnitude <= lungeDistance) break;
            Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 6f * Time.deltaTime);
            transform.position += to.normalized * crawlSpeed * Time.deltaTime;
            t += Time.deltaTime;
            yield return null;
        }
        SetBool(crawlBool, false);
        srcLoop.Stop();
        yield return Lunge();
    }

    IEnumerator Lunge()
    {
        if (player != null && faceWhenLunging) yield return TurnToPlayer();

        Trig(attackTrigger);
        if (lungeSound != null) src3D.PlayOneShot(lungeSound, volume);

        yield return new WaitForSeconds(damageDelay);

        MonsterAI.BroadcastNoise(transform.position, noiseRadius);
        if (cam != null && shakeTime > 0f) StartCoroutine(Shake());

        bool hidden = hiding != null && hiding.IsHidden;
        if (health != null && !hidden && damage > 0 &&
            Vector3.Distance(player.position, transform.position) <= damageRange)
            health.TakeDamage(damage);
    }

    IEnumerator TurnToPlayer()
    {
        Vector3 to = player.position - transform.position; to.y = 0f;
        if (to.sqrMagnitude < 0.01f) yield break;
        Quaternion from = transform.rotation, target = Quaternion.LookRotation(to.normalized, Vector3.up);
        for (float t = 0f; t < turnToFaceTime; t += Time.deltaTime)
        {
            transform.rotation = Quaternion.Slerp(from, target, t / turnToFaceTime);
            yield return null;
        }
        transform.rotation = target;
    }

    IEnumerator Shake()
    {
        Vector3 basePos = cam.localPosition;
        for (float t = 0f; t < shakeTime; t += Time.deltaTime)
        {
            float k = 1f - t / shakeTime;
            cam.localPosition = basePos + Random.insideUnitSphere * shakeStrength * k;
            yield return null;
        }
        cam.localPosition = basePos;
    }

    // ------------------------------------------------------------------ helpers
    IEnumerator PlayLater(AudioClip clip, float delay)
    {
        if (clip == null) yield break;
        if (delay > 0f) yield return new WaitForSeconds(delay);
        src3D.PlayOneShot(clip, volume);
    }

    bool PlayerSeesMe()
    {
        if (cam == null) return false;
        Vector3 target = transform.position + Vector3.up * 0.3f;
        Vector3 to = target - cam.position;
        float dist = to.magnitude;
        if (dist > seenDistance) return false;
        if (Vector3.Angle(cam.forward, to) > seenAngle) return false;
        if (Physics.Linecast(cam.position, target, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!hit.collider.transform.IsChildOf(transform) && !hit.collider.transform.IsChildOf(player))
                return false;       // something is in the way
        }
        return true;
    }

    void Trig(string name) { if (HasParam(name, AnimatorControllerParameterType.Trigger)) anim.SetTrigger(name); }
    void SetBool(string name, bool v) { if (HasParam(name, AnimatorControllerParameterType.Bool)) anim.SetBool(name, v); }

    bool HasParam(string name, AnimatorControllerParameterType type)
    {
        foreach (var p in anim.parameters)
            if (p.name == name && p.type == type) return true;
        Debug.LogWarning("CorpseScare: Animator has no " + type + " parameter called '" + name + "'.");
        return false;
    }

    void OnDrawGizmosSelected()
    {
        if (proximityRadius > 0f) { Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, proximityRadius); }
        if (triggerWhenSeen) { Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(transform.position, seenDistance); }
        Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, damageRange);
    }
}
