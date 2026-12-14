using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class GrayboxPlayerController : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField, Min(0f)] private float sprintSpeed = 10f;
    [SerializeField, Min(0f)] private float crouchSpeed = 2.5f;
    [SerializeField, Min(0.9f)] private float crouchHeight = 1.2f;
    [SerializeField, Min(0.1f)] private float stanceChangeSpeed = 6f;
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;

    private CharacterController characterController;
    private float verticalSpeed;
    internal float PigClassSpeedMultiplier { get; set; } = 1f;
    internal float PigClassJumpMultiplier { get; set; } = 1f;
    internal float PigClassStamina { get; set; } = 1f;
    private float LoadDistance => LoadCarryDistance * Mathf.Max(.1f, PigClassStamina);
    internal float SurroundingsSpeedMultiplier { get; set; } = 1f;
    internal float LoadSpeedMultiplier { get; set; } = 1f;
    internal float LoadEffort { get; set; } = 1f;
    private const float LoadCarryDistance = 10f;
    private const float LeastLoadEffort = 0.05f;
    private const float LoadRecoverySeconds = 6.5f;
    private float loadDistanceLeft = LoadCarryDistance;
    private float loadRecoveryEnds;
    internal bool LoadExhausted => loadDistanceLeft <= 0f && Time.time < loadRecoveryEnds;
    internal float LoadRecoveryProgress => Mathf.Clamp01(1f - (loadRecoveryEnds - Time.time) / LoadRecoverySeconds);
    private float standingHeight, fittedCrouchHeight;
    private const float PigHeight = 1.86f;
    private const float PigRadius = .47f;
    private const float MiniRadius = .39f;
    public const float StandingEye = 1.76f;
    public const float CrouchedEye = 1.1f;
    public float PigScale { get; private set; } = 1f;
    private bool fittedPig;
    public float ViewYaw => cameraView != null ? cameraView.LookYaw : cameraTransform != null ? cameraTransform.eulerAngles.y : transform.eulerAngles.y;
    private GrayboxFirstPersonCamera cameraView;
    private Vector3 standingCenter;
    private bool isCrouching;
    private PlayerKnockdown knockdown;
    private PigMotion motion;
    private Vector3 push;
    private readonly Collider[] standingOverlaps = new Collider[16];
    public bool Grounded => characterController != null && characterController.isGrounded;
    public float VerticalVelocity => verticalSpeed;
    public float MotionSpeed => characterController != null
        ? new Vector2(characterController.velocity.x, characterController.velocity.z).magnitude : 0;

    public bool IsCrouching => isCrouching;
    internal float SprintAnimationWeight(float speed)
    {
        float speedScale = PigClassSpeedMultiplier * SurroundingsSpeedMultiplier * LoadSpeedMultiplier;
        if (speedScale <= .01f || sprintSpeed <= moveSpeed) return 0f;
        return Mathf.InverseLerp(moveSpeed * 1.03f, Mathf.Lerp(moveSpeed, sprintSpeed, .72f), speed / speedScale);
    }

    public float CrouchAmount => standingHeight > fittedCrouchHeight
        ? Mathf.Clamp01((standingHeight - characterController.height) / (standingHeight - fittedCrouchHeight))
        : 0f;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        knockdown = GetComponent<PlayerKnockdown>();
        standingHeight = characterController.height;
        standingCenter = characterController.center;
        fittedCrouchHeight = crouchHeight;
        if (GetComponentInChildren<PigAppearance>(true) != null) SetPigSize(PigClassPreset.Default);
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        SetCamera(cameraTransform);
    }

    private void Update()
    {
        if (GetComponent<NetworkPlayer>() != null) return;
        if (knockdown != null && knockdown.IsDown)
        { Simulate(Vector2.zero, transform.eulerAngles.y, false, false, false, Time.deltaTime); return; }
        if (EmoteWheel.BlocksInput)
        {
            Simulate(Vector2.zero, ViewYaw,
                false, false, false, Time.deltaTime);
            return;
        }
        if (PlayerChat.BlocksInput || NetworkLobby.Instance != null && !NetworkLobby.Instance.InputAllowed) return;
        if (Keyboard.current == null || cameraTransform == null)
            return;

        bool wantsCrouch = Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed;
        Vector2 input = ReadMoveInput();
        Simulate(input, Facing(input, ViewYaw), Keyboard.current.spaceKey.wasPressedThisFrame,
            Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed,
            wantsCrouch, Time.deltaTime);
    }

    public float Facing(Vector2 input, float viewYaw)
    {
        if (motion == null) motion = GetComponentInChildren<PigMotion>(true);
        return input == Vector2.zero && motion != null && motion.ActiveEmote != PigEmote.None ? transform.eulerAngles.y : viewYaw;
    }

    public static Vector2 ReadMoveInput()
    {
        if (Keyboard.current == null) return Vector2.zero;
        Vector2 input = Vector2.zero;
        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) input.y += 1f;
        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) input.y -= 1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) input.x += 1f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) input.x -= 1f;
        return Vector2.ClampMagnitude(input, 1f);
    }

    public void Simulate(Vector2 input, float yaw, bool jump, bool sprint, bool wantsCrouch, float deltaTime)
    {
        if (!characterController.enabled || GetComponent<PlayerBallForm>()?.IsBall == true) return;
        if (ShoppingCart.For(GetComponent<PlayerAvatar>()) != null) { verticalSpeed = 0; return; }
        if (knockdown != null && knockdown.IsDown)
        {
            isCrouching = true;
            SetDownStance();
            if (characterController.isGrounded) verticalSpeed = -2;
            verticalSpeed += gravity * deltaTime;
            characterController.Move((knockdown.ConsumeSlide(deltaTime) + Vector3.up * verticalSpeed) * deltaTime);
            return;
        }
        input = Vector2.ClampMagnitude(input, 1f);
        bool carryingLoad = LoadSpeedMultiplier < 1f;
        if (loadRecoveryEnds > 0f && Time.time >= loadRecoveryEnds)
        {
            loadDistanceLeft = LoadDistance;
            loadRecoveryEnds = 0f;
        }
        if (loadDistanceLeft > LoadDistance) loadDistanceLeft = LoadDistance;
        if (!carryingLoad && loadDistanceLeft < LoadDistance && loadRecoveryEnds == 0f)
            loadRecoveryEnds = Time.time + LoadRecoverySeconds;
        else if (carryingLoad && loadDistanceLeft > 0f)
            loadRecoveryEnds = 0f;
        if (carryingLoad && LoadExhausted)
        {
            input = Vector2.zero;
            jump = false;
        }
        isCrouching = wantsCrouch || (isCrouching && !CanStandUp());
        float targetHeight = isCrouching ? fittedCrouchHeight : standingHeight;
        characterController.height = Mathf.MoveTowards(characterController.height, targetHeight,
            stanceChangeSpeed * PigScale * deltaTime);
        characterController.center = standingCenter + Vector3.up * ((characterController.height - standingHeight) * 0.5f);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 forward = transform.forward;
        Vector3 right = transform.right;
        Vector3 movement = forward * input.y + right * input.x;

        if (characterController.isGrounded)
        {
            verticalSpeed = -2f;
            if (!isCrouching && jump)
                verticalSpeed = Mathf.Sqrt(jumpHeight * PigClassJumpMultiplier * -2f * gravity);
        }
        verticalSpeed += gravity * deltaTime;
        bool sprinting = !isCrouching && sprint;
        float speed = isCrouching ? crouchSpeed : sprinting ? sprintSpeed : moveSpeed;
        Vector3 step = movement * (speed * PigClassSpeedMultiplier * SurroundingsSpeedMultiplier * LoadSpeedMultiplier * deltaTime);
        if (carryingLoad) step = Vector3.ClampMagnitude(step, loadDistanceLeft / Mathf.Max(LeastLoadEffort, LoadEffort));
        Vector3 start = transform.position;
        characterController.Move(step + push * deltaTime + Vector3.up * (verticalSpeed * deltaTime));
        push *= Mathf.Exp(-7f * deltaTime);
        if (carryingLoad && step.sqrMagnitude > 0f)
        {
            Vector3 travel = transform.position - start;
            loadDistanceLeft -= new Vector2(travel.x, travel.z).magnitude * Mathf.Max(LeastLoadEffort, LoadEffort);
            if (loadDistanceLeft <= .001f)
            {
                loadDistanceLeft = 0f;
                loadRecoveryEnds = Time.time + LoadRecoverySeconds;
            }
        }
    }

    public void Nudge(Vector3 velocity)
    {
        velocity = Vector3.ProjectOnPlane(velocity, Vector3.up);
        push = Vector3.ClampMagnitude(push + velocity, 5f);
        if (cameraView != null) cameraView.Jolt(velocity);
    }

    public void SetRemoteStance(float amount)
    {
        if (knockdown != null && knockdown.IsDown) { SetDownStance(); return; }
        characterController.height = Mathf.Lerp(standingHeight, fittedCrouchHeight, Mathf.Clamp01(amount));
        characterController.center = standingCenter + Vector3.up * ((characterController.height - standingHeight) * .5f);
    }

    public void SetCamera(Transform value)
    {
        cameraTransform = value;
        cameraView = value != null ? value.GetComponent<GrayboxFirstPersonCamera>() : null;
    }

    internal void SetPigSize(PigClassPreset preset)
    {
        if (characterController == null) characterController = GetComponent<CharacterController>();
        float stance = CrouchAmount;
        PigScale = preset != null ? preset.Size : 1f;
        fittedPig = true;
        standingHeight = PigHeight * PigScale;
        characterController.radius = (preset?.Id == PigClassPreset.MiniId ? MiniRadius : PigRadius) * PigScale;
        fittedCrouchHeight = Mathf.Max(crouchHeight * PigScale, 2f * characterController.radius);
        standingCenter = Vector3.up * (standingHeight * .5f);
        characterController.skinWidth = .060f * PigScale;
        characterController.stepOffset = .27f * PigScale;
        characterController.minMoveDistance = 0f;
        SetRemoteStance(stance);
    }

    public Vector3 CapsuleCenterAt(Vector3 ground) => ground + transform.rotation * standingCenter;
    public float StandingCapsuleHeight => standingHeight;
    public float StandingEyeHeight => (fittedPig ? StandingEye : 1.65f) * PigScale;
    public float CrouchedEyeHeight => (fittedPig ? CrouchedEye : .95f) * PigScale;

    private void SetDownStance()
    {
        characterController.height = Mathf.Max(characterController.radius * 2, .65f * PigScale);
        characterController.center = standingCenter + Vector3.up * ((characterController.height - standingHeight) * .5f);
    }

    private bool CanStandUp()
    {
        float radius = Mathf.Max(0.01f, characterController.radius - characterController.skinWidth * 0.5f);
        Vector3 center = transform.TransformPoint(standingCenter);
        float halfSegment = Mathf.Max(0f, standingHeight * 0.5f - radius);
        int count = gameObject.scene.GetPhysicsScene().OverlapCapsule(center - transform.up * halfSegment,
            center + transform.up * halfSegment, radius, standingOverlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider overlap = standingOverlaps[i];
            if (overlap != characterController && !overlap.transform.IsChildOf(transform))
                return false;
        }
        return true;
    }
}
