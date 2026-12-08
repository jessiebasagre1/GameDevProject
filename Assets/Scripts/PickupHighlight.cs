using UnityEngine;

// Makes a small pickup (like the key in a drawer) easy to spot: a soft glow that always faces the camera,
// plus a little warm light that shows up the dark inside of the drawer.
// It needs no materials or textures: the glow is drawn by the script.
// If the pickup lies in a drawer, the glow only shows while the drawer is open, so it never gives the key away through the wood.
public class PickupHighlight : MonoBehaviour
{
    [Header("Glow")]
    public bool showGlow = true;
    public Color glowColor = new Color(1f, 0.82f, 0.3f, 0.9f);
    [Tooltip("Width of the glow in metres")]
    public float glowSize = 0.28f;
    [Tooltip("How far above the pickup the glow sits, in metres")]
    public float glowHeight = 0.02f;

    [Header("Light")]
    public bool addLight = true;
    public Color lightColor = new Color(1f, 0.85f, 0.45f);
    public float lightRange = 0.8f;
    public float lightIntensity = 1.5f;

    [Header("Pulse")]
    public float pulseSpeed = 2.5f;
    [Range(0f, 1f)] public float pulseAmount = 0.25f;

    [Header("Drawers")]
    [Tooltip("When the pickup lies in a drawer, only glow while that drawer is open")]
    public bool onlyWhenDrawerOpen = true;

    static Sprite glowSprite;

    GameObject glowObject;
    SpriteRenderer glowRenderer;
    Light glowLight;
    InteractiveDrawer drawer;
    Camera cam;

    void Start()
    {
        drawer = GetComponentInParent<InteractiveDrawer>();
        float parentScale = Mathf.Max(0.0001f, transform.lossyScale.x);

        if (showGlow)
        {
            glowObject = new GameObject("Glow");
            glowObject.transform.SetParent(transform, false);
            glowObject.transform.position = transform.position + Vector3.up * glowHeight;
            glowObject.transform.localScale = Vector3.one * (glowSize / parentScale);

            glowRenderer = glowObject.AddComponent<SpriteRenderer>();
            glowRenderer.sprite = GetGlowSprite();
            glowRenderer.color = glowColor;
            glowRenderer.sortingOrder = 5;
        }

        if (addLight)
        {
            GameObject lightObject = new GameObject("GlowLight");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.position = transform.position + Vector3.up * (glowHeight + 0.05f);

            glowLight = lightObject.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = lightColor;
            glowLight.range = lightRange;
            glowLight.intensity = lightIntensity;
            glowLight.shadows = LightShadows.None;
        }
    }

    void Update()
    {
        bool visible = !onlyWhenDrawerOpen || drawer == null || drawer.IsOpen;
        float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;

        if (glowRenderer != null)
        {
            glowRenderer.enabled = visible;
            Color c = glowColor;
            c.a = Mathf.Clamp01(glowColor.a * pulse);
            glowRenderer.color = c;
        }
        if (glowLight != null)
        {
            glowLight.enabled = visible;
            glowLight.intensity = lightIntensity * pulse;
        }
    }

    // the glow is a flat picture, so keep it turned toward the player's camera
    void LateUpdate()
    {
        if (glowObject == null) return;
        if (cam == null) cam = Camera.main;
        if (cam != null) glowObject.transform.forward = cam.transform.forward;
    }

    // a soft round gradient made in code (1 unit wide)
    static Sprite GetGlowSprite()
    {
        if (glowSprite != null) return glowSprite;

        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }
        tex.Apply();

        glowSprite = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
        return glowSprite;
    }
}
