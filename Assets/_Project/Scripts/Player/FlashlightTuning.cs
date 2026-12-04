using UnityEngine;

[CreateAssetMenu(menuName = "Svinki/Player/Flashlight Tuning")]
public sealed class FlashlightTuning : ScriptableObject
{
    public const string ResourcePath = "Player/FlashlightTuning";

    [Header("Beam")]
    public Color color = new Color(1f, 0.93f, 0.8f);
    [Tooltip("Brightness of every pig's flashlight before it is dimmed near walls.")]
    [Min(0f)] public float intensity = 40f;
    [Min(1f)] public float range = 16f;
    [Range(1f, 170f)] public float spotAngle = 55f;
    [Range(1f, 170f)] public float innerSpotAngle = 26f;
    [Tooltip("Light pattern of the reflector. Empty gives a plain disc.")]
    public Texture cookie;
    public LightShadows shadows = LightShadows.Soft;
    [Range(0f, 1f)] public float shadowStrength = 0.85f;

    [Header("Glare")]
    [Tooltip("A surface closer than this to the lens is lit no brighter than one at this distance, metres.")]
    [Min(0.1f)] public float comfortDistance = 3f;
    [Tooltip("Brightness kept when the lens touches a wall.")]
    [Range(0f, 1f)] public float minimumBrightness = 0.06f;
    [Tooltip("How fast the beam dims when something comes close.")]
    [Min(0.1f)] public float dimSpeed = 14f;
    [Tooltip("How fast the beam recovers when the way ahead clears.")]
    [Min(0.1f)] public float brightenSpeed = 5f;
    [Tooltip("Thickness of the rays that look for close surfaces, metres.")]
    [Min(0f)] public float probeRadius = 0.06f;
    [Tooltip("Brightness of a pig's flashlight while Grandpa carries the pig.")]
    [Range(0f, 1f)] public float carriedBrightness = 0.55f;

    [Header("Glow")]
    [ColorUsage(false, true)] public Color bulbGlow = new Color(4f, 3.3f, 2.3f);
    [ColorUsage(false, true)] public Color lensGlow = new Color(2.6f, 2.2f, 1.6f);

    [Header("First person")]
    [Tooltip("Where the torch is held, in camera space, metres.")]
    public Vector3 firstPersonGrip = new Vector3(-0.26f, -0.28f, 0.32f);
    [Tooltip("The beam aims at the point under the crosshair, but never closer than this, metres.")]
    [Min(0.5f)] public float aimMinimumDistance = 4f;
    [Tooltip("How quickly the aim follows the point under the crosshair.")]
    [Min(0.1f)] public float aimSmoothing = 10f;

    [Header("In the hoof")]
    [Tooltip("Seconds to switch between aiming where the pig looks and dangling with the hoof.")]
    [Min(0.01f)] public float limpBlendSeconds = 0.25f;

    [Header("Model")]
    public Flashlight model;

    private static FlashlightTuning cached;
    public static FlashlightTuning Current
    {
        get
        {
            if (cached == null) cached = Resources.Load<FlashlightTuning>(ResourcePath);
            if (cached == null) cached = CreateInstance<FlashlightTuning>();
            return cached;
        }
    }
}
