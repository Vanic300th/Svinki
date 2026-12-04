using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(200)]
public class GrayboxFirstPersonCamera : MonoBehaviour
{
    public const float EyeForwardOffset = 0.3f;
    [SerializeField] private Transform target;
    [SerializeField] private float eyeHeight = 1.65f;
    [SerializeField] private float crouchEyeHeight = 0.95f;
    [SerializeField] private float mouseSensitivity = 0.12f;

    [Header("Looking down")]
    [SerializeField, Tooltip("Extra distance the eyes lean forward when looking straight down, metres.")] private float lookDownLean = 0.15f;
    [SerializeField, Tooltip("How far the eyes sink when looking straight down, metres.")] private float lookDownDrop = 0.06f;
    [SerializeField, Tooltip("Room kept between the eyes and a wall in front, metres.")] private float eyeWallMargin = 0.1f;

    [Header("Carried by grandpa")]
    [SerializeField, Tooltip("How far the third-person camera stays from the carried pig.")] private float carriedDistance = 3.2f;
    [SerializeField, Tooltip("Height of the orbit centre above the carried pig's eyes.")] private float carriedPivotLift = 0.3f;
    [SerializeField] private float carriedMinPitch = -15f;
    [SerializeField] private float carriedMaxPitch = 60f;
    [SerializeField, Tooltip("Where the camera starts around grandpa, in degrees from the way he faces.")] private float carriedStartAngle = 210f;
    [SerializeField] private float carriedStartPitch = 12f;
    [SerializeField, Tooltip("Seconds the camera takes to pull out of the pig's eyes after the grab.")] private float carriedBlendSeconds = 0.5f;
    [SerializeField, Tooltip("Room kept between the camera and walls.")] private float carriedCameraRadius = 0.2f;
    [SerializeField, Tooltip("Loose things smaller than this (metres across) never push the camera in.")] private float carriedSmallThing = 0.9f;
    [SerializeField, Tooltip("Loose things thinner than this (poles, rails) never push the camera in.")] private float carriedThinThing = 0.2f;

    public float MouseSensitivity => mouseSensitivity * MouseSettings.Multiplier;
    private float yaw;
    private float pitch;
    private GrayboxPlayerController playerController;
    private PlayerKnockdown knockdown;
    private Camera view;
    private bool carriedView;
    private float carriedSince;
    private float carriedArm;
    private float carriedHolderYaw;
    private ExecutionPoint carriedPlace;
    private int firstPersonMask;
    private int carriedBlockers;
    private readonly RaycastHit[] carriedHits = new RaycastHit[16];
    private float eyeReach = EyeForwardOffset;

    private void Awake()
    {
        // Своя 3D-модель остаётся видимой зеркалу, но не закрывает обзор от первого лица.
        int mirrorLayer = LayerMask.NameToLayer("LocalPlayerMirror");
        view = GetComponent<Camera>();
        carriedBlockers = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("LocalPlayerMirror", "FirstPersonBody", "PigPreview", "UI", "TransparentFX");
        if (view != null) view.nearClipPlane = Mathf.Min(view.nearClipPlane, 0.05f);
        if (view != null && mirrorLayer >= 0)
            view.cullingMask &= ~(1 << mirrorLayer);
    }

    private void Start()
    {
        if (target != null)
            yaw = target.eulerAngles.y;
        playerController = target != null ? target.GetComponent<GrayboxPlayerController>() : null;
        knockdown = target != null ? target.GetComponent<PlayerKnockdown>() : null;
        if (target != null) LockCursor();
    }

    private void LateUpdate()
    {
        if (target == null) return;

        if ((knockdown == null || !knockdown.IsDown) && !PlayerChat.BlocksInput && !EmoteWheel.BlocksInput && (NetworkLobby.Instance == null || NetworkLobby.Instance.InputAllowed) && Cursor.lockState == CursorLockMode.Locked && Mouse.current != null)
        {
            Vector2 delta = Mouse.current.delta.ReadValue();
            yaw += delta.x * MouseSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * MouseSensitivity, -85f, 85f);
        }

        var capture = target.GetComponent<PigCapture>();
        bool held = capture != null && capture.IsHeld;
        if (target.GetComponent<NetworkPlayer>() == null && !held)
            target.rotation = Quaternion.Euler(0f, yaw, 0f);
        float crouchAmount = playerController != null ? playerController.CrouchAmount : 0f;
        // Place the eyes in front of the torso so looking down shows its outer surface.
        transform.position = EyePoint(Mathf.Lerp(eyeHeight, crouchEyeHeight, crouchAmount));
        if (knockdown != null && knockdown.VisualAmount > 0)
            transform.position = knockdown.EyePosition + Quaternion.Euler(0, yaw, 0) * Vector3.forward * EyeForwardOffset;
        transform.rotation = Quaternion.Euler(pitch, yaw, knockdown != null ? 28 * knockdown.VisualAmount : 0);
        var ball = target.GetComponent<PlayerBallForm>();
        if (ball?.IsBall == true) transform.position = ball.Position + Vector3.up * 1.1f;
        if (held) PlaceCarriedView(capture);
        else LeaveCarriedView();
    }

    private Vector3 EyePoint(float height)
    {
        float down = Mathf.Clamp01(pitch / 85f);
        down *= down;
        Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 head = target.position + Vector3.up * (height - lookDownDrop * down);
        float reach = EyeForwardOffset + lookDownLean * down;
        float clear = reach;
        if (target.gameObject.scene.GetPhysicsScene().SphereCast(head, 0.08f, forward, out RaycastHit hit, reach + eyeWallMargin,
                carriedBlockers, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(target))
            clear = Mathf.Max(0f, hit.distance - eyeWallMargin);
        float wanted = Mathf.Min(reach, clear);
        eyeReach = wanted < eyeReach ? wanted : Mathf.MoveTowards(eyeReach, wanted, Time.deltaTime * 1.5f);
        return head + forward * eyeReach;
    }

    private void PlaceCarriedView(PigCapture capture)
    {
        Transform holder = capture.Holder != null ? capture.Holder.transform : null;
        if (!carriedView) EnterCarriedView(holder);
        if (holder != null)
        {
            yaw += Mathf.DeltaAngle(carriedHolderYaw, holder.eulerAngles.y);
            carriedHolderYaw = holder.eulerAngles.y;
        }
        if (capture.Place != carriedPlace)
        {
            carriedPlace = capture.Place;
            if (carriedPlace != null) FacePlace(carriedPlace);
        }
        pitch = Mathf.Clamp(pitch, carriedMinPitch, carriedMaxPitch);
        Quaternion look = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = capture.EyePosition + Vector3.up * carriedPivotLift;
        Vector3 back = look * Vector3.back;
        float wanted = carriedDistance * Mathf.SmoothStep(0f, 1f, (Time.time - carriedSince) / Mathf.Max(0.01f, carriedBlendSeconds));
        float clear = ClearDistance(pivot, back, wanted, holder);
        carriedArm = clear < carriedArm ? clear : Mathf.MoveTowards(carriedArm, clear, Time.deltaTime * 12f);
        transform.SetPositionAndRotation(pivot + back * carriedArm, look);
    }

    private float ClearDistance(Vector3 pivot, Vector3 direction, float wanted, Transform holder)
    {
        if (wanted <= 0.01f) return wanted;
        int count = Physics.SphereCastNonAlloc(pivot, carriedCameraRadius, direction, carriedHits, wanted, carriedBlockers, QueryTriggerInteraction.Ignore);
        float clear = wanted;
        for (int i = 0; i < count; i++)
        {
            Collider other = carriedHits[i].collider;
            if (carriedHits[i].distance <= 0f || other == null || other is CharacterController) continue;
            if (other.transform.IsChildOf(target) || holder != null && other.transform.IsChildOf(holder)) continue;
            if (other.attachedRigidbody != null && !other.attachedRigidbody.isKinematic && Slight(other.bounds.size)) continue;
            clear = Mathf.Min(clear, carriedHits[i].distance);
        }
        return clear;
    }

    private void FacePlace(ExecutionPoint place)
    {
        Vector3 into = place.LookPosition - place.StandPosition;
        if (place.Kind == ExecutionKind.Stove) into = -into;
        into.y = 0f;
        if (into.sqrMagnitude < 0.0001f) return;
        yaw = Quaternion.LookRotation(into).eulerAngles.y;
        pitch = carriedStartPitch;
    }

    private bool Slight(Vector3 size) =>
        size.magnitude < carriedSmallThing || Mathf.Min(size.x, Mathf.Min(size.y, size.z)) < carriedThinThing;

    private void EnterCarriedView(Transform holder)
    {
        carriedView = true;
        carriedSince = Time.time;
        carriedArm = 0f;
        if (holder != null)
        {
            carriedHolderYaw = holder.eulerAngles.y;
            yaw = carriedHolderYaw + carriedStartAngle;
            pitch = carriedStartPitch;
        }
        if (view == null) return;
        firstPersonMask = view.cullingMask;
        int mirrorLayer = LayerMask.NameToLayer("LocalPlayerMirror");
        int bodyLayer = LayerMask.NameToLayer("FirstPersonBody");
        if (mirrorLayer >= 0) view.cullingMask |= 1 << mirrorLayer;
        if (bodyLayer >= 0) view.cullingMask &= ~(1 << bodyLayer);
    }

    private void LeaveCarriedView()
    {
        if (!carriedView) return;
        carriedView = false;
        carriedPlace = null;
        if (view != null) view.cullingMask = firstPersonMask;
    }

    public void SetSpectatorMode() { LeaveCarriedView(); target = null; playerController = null; }

    public void SetTarget(Transform value)
    {
        LeaveCarriedView();
        target = value;
        playerController = target != null ? target.GetComponent<GrayboxPlayerController>() : null;
        knockdown = target != null ? target.GetComponent<PlayerKnockdown>() : null;
        if (target != null)
        {
            yaw = target.eulerAngles.y;
            LockCursor();
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnDisable()
    {
        LeaveCarriedView();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
