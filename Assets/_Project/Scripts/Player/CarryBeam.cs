using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(400)]
public sealed class CarryBeam : MonoBehaviour
{
    private const string HandBone = "Hand_R";
    private const int Points = 28;
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int StrainId = Shader.PropertyToID("_Strain");
    private static readonly int LengthId = Shader.PropertyToID("_Length");
    private static readonly int GlowId = Shader.PropertyToID("_Glow");

    [SerializeField] private LineRenderer line;
    [Tooltip("Colour from a calm beam on the left to one about to lose its load on the right.")]
    [SerializeField, GradientUsage(true)] private Gradient tension = new Gradient();
    [Tooltip("Width of the beam, metres: slack and stretched to the limit.")]
    [SerializeField] private Vector2 width = new Vector2(0.05f, 0.022f);
    [Tooltip("Share of that width for this pig's own beam, which runs close to the camera.")]
    [SerializeField, Range(0.1f, 1f)] private float ownWidth = 0.7f;
    [Tooltip("Where the beam starts in front of this pig's own eyes, metres.")]
    [SerializeField] private Vector3 ownHand = new Vector3(0.3f, -0.3f, 0.5f);
    [Tooltip("How far from the trotter the beam starts on other pigs, metres.")]
    [SerializeField, Min(0f)] private float handGap = 0.06f;
    [Tooltip("Shorter than the first length, metres, the beam is gone, from the second one on it is at full strength: food at the snout needs no beam.")]
    [SerializeField] private Vector2 fadeLength = new Vector2(0.3f, 0.55f);
    [Tooltip("How far the middle of the beam leans towards where the pig points it.")]
    [SerializeField, Range(0f, 1f)] private float bend = 0.75f;
    [Tooltip("How strongly and how quickly the beam swings back after a jerk.")]
    [SerializeField, Min(0f)] private float swingSpring = 160f;
    [SerializeField, Min(0f)] private float swingDamping = 9f;
    [Tooltip("Share of the load's speed the middle of the beam lags behind by, seconds.")]
    [SerializeField, Min(0f)] private float swingLag = 0.05f;
    [Tooltip("Height of the shiver that runs along a beam about to snap, metres.")]
    [SerializeField, Min(0f)] private float shiver = 0.02f;
    [SerializeField, Min(0.01f)] private float appearSeconds = 0.12f;
    [SerializeField, Min(0.01f)] private float vanishSeconds = 0.18f;

    private readonly Vector3[] points = new Vector3[Points];
    private PlayerAvatar avatar;
    private Transform hand;
    private MaterialPropertyBlock look;
    private Vector3 end;
    private Vector3 target;
    private Vector3 swing;
    private Vector3 swingVelocity;
    private Vector3 lastEnd;
    private float strain;
    private float shown;
    private bool own;

    public bool Shown => line != null && line.enabled;
    public float Strain => strain;

    private void Awake()
    {
        avatar = GetComponentInParent<PlayerAvatar>(true);
        look = new MaterialPropertyBlock();
        line.positionCount = Points;
        line.enabled = false;
        foreach (Transform bone in avatar.GetComponentsInChildren<Transform>(true))
            if (bone.name == HandBone)
            {
                hand = bone;
                break;
            }
    }

    private void OnDisable()
    {
        shown = 0f;
        if (line != null) line.enabled = false;
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        SpringGrip grip = SpringGrip.Of(avatar);
        bool held = grip != null && grip.Load != null;
        if (held && shown <= 0f)
        {
            lastEnd = grip.GrabPoint(avatar);
            swing = swingVelocity = Vector3.zero;
            strain = 0f;
        }
        shown = Mathf.MoveTowards(shown, held ? 1f : 0f, deltaTime / (held ? appearSeconds : vanishSeconds));
        line.enabled = shown > 0f;
        if (shown <= 0f || deltaTime <= 0f) return;
        Vector3 start = Start();
        if (held)
        {
            end = grip.TouchPoint(avatar, start);
            target = grip.TargetFor(avatar);
            if (!grip.Lifted) target.y = end.y;
            strain = Mathf.Lerp(strain, grip.Strain(avatar), 1f - Mathf.Exp(-12f * deltaTime));
        }
        Swing(deltaTime);
        Draw(start, held);
    }

    private Vector3 Start()
    {
        own = avatar.IsLocal && !Detached;
        if (own && avatar.TryGetView(out PlayerView view))
            return view.Eye + view.Rotation * ownHand;
        if (hand == null) return avatar.EyePosition;
        Vector3 ahead = end - hand.position;
        return hand.position + (ahead.sqrMagnitude > 0.0001f ? ahead.normalized * handGap : Vector3.zero);
    }

    private bool Detached
    {
        get
        {
            Camera camera = avatar.EyeCamera;
            return camera != null && camera.TryGetComponent(out GrayboxFirstPersonCamera view) && view.UsesEmoteView(avatar.transform);
        }
    }

    private void Swing(float deltaTime)
    {
        Vector3 velocity = (end - lastEnd) / deltaTime;
        lastEnd = end;
        Vector3 rest = Vector3.ClampMagnitude(-velocity * swingLag, 0.35f);
        float step = Mathf.Min(deltaTime, 0.033f);
        swingVelocity += ((rest - swing) * swingSpring - swingVelocity * swingDamping) * step;
        swing += swingVelocity * step;
    }

    private void Draw(Vector3 start, bool held)
    {
        Vector3 span = end - start;
        float length = span.magnitude;
        Vector3 aimed = start + Vector3.Project(target - start, Forward(start));
        Vector3 near = Vector3.Lerp(start + span * 0.33f, start + (aimed - start) * 0.5f, bend) + swing * 0.6f;
        Vector3 far = Vector3.Lerp(start + span * 0.67f, aimed, bend * 0.6f) + swing;
        Vector3 side = Vector3.Cross(span.sqrMagnitude > 0.0001f ? span.normalized : Vector3.forward, Vector3.up);
        float reach = held ? shown : 1f;
        float alarm = Mathf.InverseLerp(0.55f, 1f, strain);
        for (int i = 0; i < Points; i++)
        {
            float t = i / (Points - 1f);
            float along = held ? t * reach : Mathf.Lerp(1f - shown, 1f, t);
            float left = 1f - along;
            Vector3 point = left * left * left * start + 3f * left * left * along * near + 3f * left * along * along * far + along * along * along * end;
            float shake = Mathf.Sin(along * Mathf.PI) * alarm * shiver;
            points[i] = point + side * (Mathf.Sin(Time.time * 70f + along * 24f) * shake) + Vector3.up * (Mathf.Cos(Time.time * 57f + along * 19f) * shake);
        }
        line.SetPositions(points);
        line.widthMultiplier = Mathf.Lerp(width.x, width.y, strain) * (own ? ownWidth : 1f);
        line.GetPropertyBlock(look);
        look.SetColor(TintId, tension.Evaluate(strain));
        look.SetFloat(StrainId, strain);
        look.SetFloat(LengthId, length);
        look.SetFloat(GlowId, shown * Mathf.InverseLerp(fadeLength.x, fadeLength.y, length));
        line.SetPropertyBlock(look);
    }

    private Vector3 Forward(Vector3 start)
    {
        Vector3 ahead = target - start;
        return ahead.sqrMagnitude > 0.0001f ? ahead.normalized : Vector3.forward;
    }
}
