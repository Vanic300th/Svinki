using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(200)]
public class GrayboxFirstPersonCamera : MonoBehaviour
{
    public const float EyeForwardOffset = 0.65f;
    [SerializeField] private Transform target;
    [SerializeField] private float eyeHeight = 1.65f;
    [SerializeField] private float crouchEyeHeight = 0.95f;
    [SerializeField] private float mouseSensitivity = 0.12f;

    [Header("Looking down")]
    [SerializeField, Tooltip("Extra distance the eyes lean forward when looking straight down, metres.")] private float lookDownLean = 0.35f;
    [SerializeField, Tooltip("How far the eyes sink when looking straight down, metres.")] private float lookDownDrop = 0.06f;
    [SerializeField, Tooltip("Room kept between the eyes and a wall in front, metres.")] private float eyeWallMargin = 0.1f;

    [Header("Running shake")]
    [SerializeField, Range(0f, 2f), Tooltip("Strength of the view shake that follows the pig's steps while running. 0 turns it off.")] private float runShake = 1f;
    [SerializeField, Range(0f, 3f), Tooltip("How far the view rolls to each side with the steps at full running shake, degrees.")] private float runShakeRoll = 1f;
    [SerializeField, Range(0f, 1f), Tooltip("Share of the running shake kept while walking.")] private float walkShake = 0.5f;

    [Header("Emote view")]
    [SerializeField, Tooltip("How far the camera stays behind the pig during an emote, metres for a pig of size 1.")] private float emoteDistance = 3.2f;
    [SerializeField, Tooltip("Height of the point the camera looks at above the pig's eyes during an emote, metres for a pig of size 1.")] private float emotePivotLift = 0.25f;
    [SerializeField, Tooltip("How far the camera swings to the side of the pig's back during an emote, degrees.")] private float emoteSideAngle = 20f;
    [SerializeField, Tooltip("Lowest angle the camera looks down at the emoting pig, degrees.")] private float emoteMinPitch = 4f;
    [SerializeField, Tooltip("Highest angle the camera looks down at the emoting pig, degrees.")] private float emoteMaxPitch = 40f;
    [SerializeField, Tooltip("Seconds the camera takes to pull out behind the pig when an emote starts.")] private float emoteEnterSeconds = 0.35f;
    [SerializeField, Tooltip("Seconds the camera takes to come back to the eyes when an emote ends.")] private float emoteReturnSeconds = 0.5f;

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
    public float LookYaw => yaw;
    public float LookPitch => pitch;
    public Quaternion LookRotation => Quaternion.Euler(pitch, yaw, 0f);
    public Vector3 ActorEye { get; private set; }
    public bool UsesEmoteView(Transform player) => target == player && emoteView;
    public bool ShowsEmoteBody(Transform player) => UsesEmoteView(player) && !emoteFromBall && emoteBlend > EmoteBodyBlend;
    private const float EmoteBodyBlend = .28f;
    private PigMotion pigMotion;
    private PlayerBallForm ballForm;
    private bool emoteView, emoteFromBall;
    private float emoteBlend, emoteArm;
    private Vector3 emotePivot;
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
    private int carriedBlockers;
    private readonly RaycastHit[] carriedHits = new RaycastHit[16];
    private float eyeReach = EyeForwardOffset;
    private float shakeWeight;
    private Vector3 jolt;
    private float joltAt = -1f;

    private void Awake()
    {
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
        ReadTargetComponents();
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
        if (target.GetComponent<NetworkPlayer>() == null && !held && (pigMotion == null || pigMotion.ActiveEmote == PigEmote.None))
            target.rotation = Quaternion.Euler(0f, yaw, 0f);
        float scale = playerController != null ? playerController.PigScale : 1f;
        float crouchAmount = playerController != null ? playerController.CrouchAmount : 0f;
        float standing = pigMotion != null && playerController != null ? playerController.StandingEyeHeight : eyeHeight;
        float crouched = pigMotion != null && playerController != null ? playerController.CrouchedEyeHeight : crouchEyeHeight;
        ActorEye = EyePoint(Mathf.Lerp(standing, crouched, crouchAmount), scale);
        if (knockdown != null && knockdown.VisualAmount > 0)
            ActorEye = knockdown.EyePosition + Quaternion.Euler(0, yaw, 0) * Vector3.forward * (EyeForwardOffset * scale);
        var firstPerson = Quaternion.Euler(pitch, yaw, knockdown != null ? 28 * knockdown.VisualAmount : 0);
        bool steady = held || emoteView || knockdown != null && knockdown.VisualAmount > 0 || ballForm?.IsBall == true;
        RunShake(steady ? 0f : 1f - crouchAmount, scale, out Vector3 shake, out Quaternion tilt);
        transform.SetPositionAndRotation(ActorEye + shake, firstPerson * tilt * JoltTilt());
        if (held)
        {
            emoteView = false;
            emoteBlend = emoteArm = 0f;
            PlaceCarriedView(capture);
        }
        else
        {
            LeaveCarriedView();
            PlaceEmoteView(firstPerson, scale, standing, crouched);
        }
        ShowFullBody(held || emoteBlend > EmoteBodyBlend);
    }

    private Vector3 EyePoint(float height, float scale)
    {
        float down = Mathf.Clamp01(pitch / 85f);
        down *= down;
        Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 head = target.position + Vector3.up * (height - lookDownDrop * down * scale);
        float reach = (EyeForwardOffset + lookDownLean * down) * scale;
        float clear = reach;
        if (target.gameObject.scene.GetPhysicsScene().SphereCast(head, .08f * scale, forward,
                out RaycastHit hit, reach + eyeWallMargin * scale, carriedBlockers, QueryTriggerInteraction.Ignore) &&
            !hit.collider.transform.IsChildOf(target) && ballForm?.OwnsCollider(hit.collider) != true)
            clear = Mathf.Max(0f, hit.distance - eyeWallMargin * scale);
        float wanted = Mathf.Min(reach, clear);
        eyeReach = wanted < eyeReach ? wanted : Mathf.MoveTowards(eyeReach, wanted, Time.deltaTime * 1.5f * scale);
        return head + forward * eyeReach;
    }

    private void RunShake(float allowed, float scale, out Vector3 offset, out Quaternion tilt)
    {
        float wanted = pigMotion != null ? allowed * pigMotion.StepAmount * Mathf.Lerp(walkShake, 1f, pigMotion.RunAmount) : 0f;
        shakeWeight = Mathf.MoveTowards(shakeWeight, wanted, Time.deltaTime * 4f);
        float weight = shakeWeight * runShake * CameraShakeSettings.Strength;
        if (weight <= 0f || pigMotion == null)
        {
            offset = Vector3.zero;
            tilt = Quaternion.identity;
            return;
        }
        float phase = pigMotion.StepPhase;
        float settle = .5f * Mathf.Cos(2f * phase);
        float swing = Mathf.Sin(phase);
        offset = Quaternion.Euler(0f, yaw, 0f) * new Vector3(-.027f * swing, -.054f * settle, 0f) * (scale * weight);
        tilt = Quaternion.Euler(1.6f * settle * weight, 0f, runShakeRoll * swing * weight);
    }

    public void Jolt(Vector3 push)
    {
        jolt = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * push;
        joltAt = Time.time;
    }

    private Quaternion JoltTilt()
    {
        float age = Time.time - joltAt;
        if (joltAt < 0f || age > .5f) return Quaternion.identity;
        float wave = Mathf.Sin(age * 24f) * Mathf.Exp(-age * 8f) * CameraShakeSettings.Strength;
        return Quaternion.Euler(jolt.z * 1.8f * wave, 0f, -jolt.x * 2.4f * wave);
    }

    private void PlaceEmoteView(Quaternion firstPerson, float scale, float standingEye, float crouchedEye)
    {
        bool ball = ballForm?.IsBall == true;
        float reclined = pigMotion != null ? pigMotion.ReclineAmount : 0f;
        float lying = Mathf.SmoothStep(0f, 1f, (reclined - .035f) / .56f);
        bool emoting = pigMotion != null && (pigMotion.ActiveEmote != PigEmote.None || lying > 0f);
        float weight = ball || emoting ? 1f : 0f;
        if (knockdown?.IsDown == true) weight = 0f;
        if (ball) emoteFromBall = true;
        else if (weight > 0f) emoteFromBall = false;
        float time = Time.unscaledDeltaTime;
        float rate = emoteFromBall ? weight > emoteBlend ? 3.2f : 4.1f :
            1f / Mathf.Max(.01f, weight > emoteBlend ? emoteEnterSeconds : emoteReturnSeconds);
        emoteBlend = Mathf.MoveTowards(emoteBlend, weight, time * rate);
        emoteView = emoteBlend > .02f;
        if (!emoteView)
        {
            emoteArm = 0f;
            emotePivot = ActorEye;
            return;
        }

        float orbitYaw, orbitPitch, distance;
        if (emoteFromBall)
        {
            if (ball) emotePivot = ballForm.Position + Vector3.up * (.07f * scale);
            orbitYaw = yaw + 12f;
            orbitPitch = Mathf.Clamp(pitch + 16f, 8f, 54f);
            distance = Mathf.Lerp(1.38f, 2.85f, scale);
        }
        else
        {
            float kneel = pigMotion != null ? pigMotion.KneelAmount : 0f;
            Vector3 eye = target.position + Vector3.up * Mathf.Lerp(standingEye, crouchedEye, kneel);
            Vector3 head = eye + Vector3.up * ClearDistance(eye, Vector3.up, emotePivotLift * scale, null);
            Vector3 lyingPivot = pigMotion != null ? pigMotion.ReclineCenter + Vector3.up * (.13f * scale) : head;
            float lyingDistance = .30f + 2.75f * scale;
            float drop = Mathf.SmoothStep(0f, .20f * scale, reclined);
            float roomAbovePig = Mathf.Max(.06f * scale, ActorEye.y - drop - lyingPivot.y);
            float lyingPitch = Mathf.Min(Mathf.Clamp(pitch * .38f + 12f, 7f, 28f),
                Mathf.Asin(Mathf.Clamp01(roomAbovePig / lyingDistance)) * Mathf.Rad2Deg);
            emotePivot = Vector3.Lerp(head, lyingPivot, lying);
            orbitYaw = yaw + Mathf.Lerp(emoteSideAngle, 35f, lying);
            orbitPitch = Mathf.Lerp(Mathf.Clamp(pitch * .45f + 14f, emoteMinPitch, emoteMaxPitch), lyingPitch, lying);
            distance = Mathf.Lerp(emoteDistance * scale, lyingDistance, lying);
        }
        var orbit = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
        Vector3 back = orbit * Vector3.back;
        float clear = ClearDistance(emotePivot, back, distance, null);
        emoteArm = clear < emoteArm ? clear : Mathf.MoveTowards(emoteArm, clear, time * 10f);
        Vector3 orbitPosition = emotePivot + back * emoteArm;
        float blend = Mathf.SmoothStep(0f, 1f, emoteBlend);
        Vector3 lift = Vector3.up * (.24f * scale * Mathf.Sin(Mathf.PI * blend));
        transform.SetPositionAndRotation(Vector3.Lerp(ActorEye, orbitPosition, blend) + lift, Quaternion.Slerp(firstPerson, orbit, blend));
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
        float radius = emoteView && playerController != null ? Mathf.Max(.065f, .16f * playerController.PigScale) : carriedCameraRadius;
        int count = target.gameObject.scene.GetPhysicsScene().SphereCast(pivot, radius, direction, carriedHits,
            wanted, carriedBlockers, QueryTriggerInteraction.Ignore);
        float clear = wanted;
        for (int i = 0; i < count; i++)
        {
            Collider other = carriedHits[i].collider;
            if (carriedHits[i].distance <= 0f || other == null || other is CharacterController) continue;
            if (other.transform.IsChildOf(target) || holder != null && other.transform.IsChildOf(holder) ||
                ballForm?.OwnsCollider(other) == true) continue;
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
        ShowFullBody(true);
    }

    private void LeaveCarriedView()
    {
        if (!carriedView) return;
        carriedView = false;
        carriedPlace = null;
        ShowFullBody(false);
    }

    private void ShowFullBody(bool visible)
    {
        if (view == null) return;
        int mirrorLayer = LayerMask.NameToLayer("LocalPlayerMirror");
        int bodyLayer = LayerMask.NameToLayer("FirstPersonBody");
        if (mirrorLayer >= 0)
            view.cullingMask = visible ? view.cullingMask | 1 << mirrorLayer : view.cullingMask & ~(1 << mirrorLayer);
        if (bodyLayer >= 0)
            view.cullingMask = visible ? view.cullingMask & ~(1 << bodyLayer) : view.cullingMask | 1 << bodyLayer;
    }

    private void ReadTargetComponents()
    {
        playerController = target != null ? target.GetComponent<GrayboxPlayerController>() : null;
        knockdown = target != null ? target.GetComponent<PlayerKnockdown>() : null;
        pigMotion = target != null ? target.GetComponentInChildren<PigMotion>(true) : null;
        ballForm = target != null ? target.GetComponent<PlayerBallForm>() : null;
        if (playerController != null) playerController.SetCamera(transform);
    }

    public void SetSpectatorMode()
    {
        SetTarget(null);
        int bodyLayer = LayerMask.NameToLayer("FirstPersonBody");
        if (view != null && bodyLayer >= 0) view.cullingMask &= ~(1 << bodyLayer);
    }

    public void SetTarget(Transform value)
    {
        LeaveCarriedView();
        emoteBlend = emoteArm = 0f;
        emoteView = false;
        ShowFullBody(false);
        target = value;
        ReadTargetComponents();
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
