using UnityEngine;

[DisallowMultipleComponent]
public sealed class Flashlight : MonoBehaviour
{
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly RaycastHit[] Hits = new RaycastHit[8];

    [SerializeField] private Light beam;
    [SerializeField] private Renderer bulb;
    [SerializeField] private Renderer lens;

    private MaterialPropertyBlock glow;
    private float brightness = 1f;
    private bool glowing = true;
    private bool ready;
    private bool settled;
    private int probeMask;

    public Light Beam => beam;

    public static int ProbeMask => Physics.DefaultRaycastLayers &
        ~LayerMask.GetMask("LocalPlayerMirror", "FirstPersonBody", "PigPreview", "UI", "TransparentFX");

    private void Awake() => Prepare();

    private void OnDisable()
    {
        if (beam != null) beam.enabled = false;
    }

    private void Prepare()
    {
        if (ready) return;
        ready = true;
        probeMask = ProbeMask;
        Configure();
        if (beam != null) beam.enabled = false;
        SetGlow(false);
    }

    public void Configure()
    {
        if (beam == null) return;
        FlashlightTuning tuning = FlashlightTuning.Current;
        beam.type = LightType.Spot;
        beam.color = tuning.color;
        beam.range = tuning.range;
        beam.spotAngle = tuning.spotAngle;
        beam.innerSpotAngle = Mathf.Min(tuning.innerSpotAngle, tuning.spotAngle);
        beam.cookie = tuning.cookie;
        beam.shadows = tuning.shadows;
        beam.shadowStrength = tuning.shadowStrength;
        beam.shadowBias = 0.02f;
        beam.shadowNormalBias = 0.2f;
        beam.shadowNearPlane = 0.08f;
        beam.cullingMask = ~LayerMask.GetMask("UI");
        beam.intensity = tuning.intensity * brightness;
    }

    public void Show(bool lit, bool shining)
    {
        Prepare();
        SetGlow(lit);
        bool on = lit && shining;
        if (beam == null || beam.enabled == on) return;
        beam.enabled = on;
        settled = false;
    }

    public void Settle(float limit, Transform ignore, PhysicsScene physics)
    {
        if (beam == null || !beam.enabled) return;
        FlashlightTuning tuning = FlashlightTuning.Current;
        float target = Mathf.Min(limit, Clearance(tuning, ignore, physics));
        float speed = target < brightness ? tuning.dimSpeed : tuning.brightenSpeed;
        brightness = settled ? Mathf.Lerp(brightness, target, 1f - Mathf.Exp(-speed * Time.deltaTime)) : target;
        settled = true;
        beam.intensity = tuning.intensity * brightness;
    }

    private float Clearance(FlashlightTuning tuning, Transform ignore, PhysicsScene physics)
    {
        Transform frame = beam.transform;
        Vector3 origin = frame.position;
        Vector3 forward = frame.forward;
        float spread = Mathf.Tan(Mathf.Min(tuning.innerSpotAngle, tuning.spotAngle) * 0.5f * Mathf.Deg2Rad);
        float result = Probe(physics, origin, forward, ignore, tuning) * 0.4f;
        result += Probe(physics, origin, forward + frame.up * spread, ignore, tuning) * 0.15f;
        result += Probe(physics, origin, forward - frame.up * spread, ignore, tuning) * 0.15f;
        result += Probe(physics, origin, forward + frame.right * spread, ignore, tuning) * 0.15f;
        result += Probe(physics, origin, forward - frame.right * spread, ignore, tuning) * 0.15f;
        return result;
    }

    private float Probe(PhysicsScene physics, Vector3 origin, Vector3 direction, Transform ignore, FlashlightTuning tuning)
    {
        float reach = tuning.comfortDistance;
        float distance = reach;
        int count = physics.SphereCast(origin, tuning.probeRadius, direction.normalized, Hits, reach, probeMask,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = Hits[i];
            if (hit.collider == null || hit.distance <= 0f) continue;
            if (ignore != null && hit.collider.transform.IsChildOf(ignore)) continue;
            distance = Mathf.Min(distance, hit.distance + tuning.probeRadius);
        }
        float ratio = distance / reach;
        return Mathf.Clamp(ratio * ratio, tuning.minimumBrightness, 1f);
    }

    private void SetGlow(bool on)
    {
        if (glowing == on) return;
        glowing = on;
        if (glow == null) glow = new MaterialPropertyBlock();
        FlashlightTuning tuning = FlashlightTuning.Current;
        Paint(bulb, on ? tuning.bulbGlow : Color.black);
        Paint(lens, on ? tuning.lensGlow : Color.black);
    }

    private void Paint(Renderer part, Color colour)
    {
        if (part == null) return;
        part.GetPropertyBlock(glow);
        glow.SetColor(EmissionColor, colour);
        part.SetPropertyBlock(glow);
    }
}
