using System.Collections;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(GrayboxPlayerController))]
public sealed partial class NetworkPlayer : NetworkBehaviour, IPlayerViewSource
{
    [SerializeField] private ClothingDefinition[] clothingCatalog;

    private readonly SyncList<string> wornClothing = new SyncList<string>(new SyncTypeSettings(ReadPermission.Observers));

    private GrayboxPlayerController motor;
    private PlayerOutfit outfit;
    private MannequinWardrobe wardrobe;
    private WorldOutfitRenderer worldOutfit;
    private float viewFieldOfView = 60f;
    private float viewAspect = 16f / 9f;
    private float sentFieldOfView = -1f;
    private float sentAspect = -1f;
    private GrayboxFirstPersonCamera view;
    private PlayerPickupInteractor interactor;
    private Vector2 move;
    private float yaw;
    private float pitch;
    private bool sprint;
    private bool crouch;
    private float nextPoseSend;
    private readonly SyncVar<uint> emote = new SyncVar<uint>();
    private PigMotion pigMotion;
    private readonly SyncVar<string> participantId = new SyncVar<string>();
    private readonly SyncVar<string> participantName = new SyncVar<string>();
    private readonly SyncVar<PlayerPose> pose = new SyncVar<PlayerPose>();
    private readonly SyncVar<long> pigFace = new SyncVar<long>();
    private readonly SyncVar<int> hitsTaken = new SyncVar<int>();
    public bool IsDead => hitsTaken.Value >= 2;
    private readonly SyncVar<KnockdownPose> knockdownPose = new SyncVar<KnockdownPose>();
    private PlayerKnockdown knockdown;
    private PigAppearance pigAppearance;
    public string ParticipantId => participantId.Value;
    public string ParticipantName => participantName.Value;
    public bool FlashlightOn => pose.Value.Flashlight;
    public float MotionSpeed => pose.Value.Speed;
    public float VerticalSpeed => pose.Value.VerticalSpeed;
    public bool Grounded => pose.Value.Grounded;

    public void SetIdentity(string id, string nickname)
    {
        participantId.Value = id;
        participantName.Value = nickname;
    }

    public void SetAppearance(long value)
    {
        pigFace.Value = PigFace.Sanitize(value);
        pigAppearance?.Apply(pigFace.Value);
    }

    private void OnPigFaceChanged(long previous, long next, bool asServer) => pigAppearance?.Apply(next);

    public void FreezeDisconnected()
    {
        ReleaseGrandpaFood();
        ReleaseThing();
        StowCamera();
        GetComponent<PlayerMonkeyCarry>()?.Release();
        move = Vector2.zero;
        sprint = false;
        GetComponent<PlayerLobbyHands>()?.Release(false);
        GetComponent<PlayerMannequinCarry>()?.Release(false);
        ShoppingCart.For(GetComponent<PlayerAvatar>())?.Release(GetComponent<PlayerAvatar>(), false);
    }

    public override void OnOwnershipClient(NetworkConnection previousOwner)
    {
        base.OnOwnershipClient(previousOwner);
        if (worldOutfit != null) worldOutfit.SetFirstPersonHidden(IsOwner && !IsDead);
        if (IsOwner) StartCoroutine(BindLocalView());
        else UnbindLocalView();
    }

    private void UnbindLocalView()
    {
        if (view == null) return;
        view.SetTarget(null);
        if (interactor != null)
        {
            interactor.SetLocalPlayer(null);
            interactor.enabled = false;
        }
        if (wardrobe != null) wardrobe.Bind(null);
        view = null;
        interactor = null;
    }

    public float ViewYaw => yaw;
    public float ViewPitch => pitch;

    private void Awake()
    {
        motor = GetComponent<GrayboxPlayerController>();
        grandpaProfile.OnChange += OnGrandpaProfileChanged;
        grandpaFood.OnChange += OnGrandpaFoodChanged;
        heldThing.OnChange += OnHeldThingChanged;
        knockdown = GetComponent<PlayerKnockdown>();
        knockdownPose.OnChange += OnKnockdownChanged;
        hitsTaken.OnChange += (previous, next, asServer) => knockdown?.ApplyHit(next);
        outfit = GetComponent<PlayerOutfit>();
        worldOutfit = GetComponent<WorldOutfitRenderer>();
        pigAppearance = GetComponentInChildren<PigAppearance>(true);
        pigMotion = pigAppearance?.GetComponent<PigMotion>();
        emote.OnChange += OnEmoteChanged;
        pigFace.OnChange += OnPigFaceChanged;
        wornClothing.OnChange += OnWornClothingChanged;
        SetupPhotoCamera();
        SetupMechanics();
        SetupCapture();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        outfit.Changed += ServerSyncOutfit;
        outfit.Removed += ServerOutfitRemoved;
        ServerSyncOutfit();
    }

    public override void OnStopServer()
    {
        ReleaseGrandpaFood();
        ReleaseThing();
        outfit.Changed -= ServerSyncOutfit;
        outfit.Removed -= ServerOutfitRemoved;
        base.OnStopServer();
    }

    public override void OnStartClient()
    {
        ApplyGrandpaProfile(grandpaProfile.Value);
        base.OnStartClient();
        if (worldOutfit != null) worldOutfit.SetFirstPersonHidden(IsOwner && !IsDead);
        ApplyWornClothing();
        ApplyPhotoCamera();
        pigAppearance?.Apply(pigFace.Value);
        pigMotion?.PlayEmote((PigEmote)(emote.Value & EmoteMask));
        knockdown?.ApplyHit(hitsTaken.Value);
        knockdown?.ApplyNetworkPose(knockdownPose.Value);
        bodyCarry.Apply(bodyAttachment.Value.Holder, bodyAttachment.Value.Cart);
        ApplyCapture(captureState.Value);
        if (!IsServerInitialized) ball.Apply(ballPose.Value);
        if (IsOwner) StartCoroutine(BindLocalView());
    }

    private IEnumerator BindLocalView()
    {
        while (Camera.main == null)
        {
            if (!IsOwner) yield break;
            yield return null;
        }
        if (!IsOwner) yield break;
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(gameObject.scene);
        view = Camera.main.GetComponent<GrayboxFirstPersonCamera>();
        interactor = Camera.main.GetComponent<PlayerPickupInteractor>();
        if (view != null) view.SetTarget(transform);
        if (interactor != null)
        {
            interactor.SetLocalPlayer(this);
            interactor.enabled = true;
        }
        wardrobe = FindWardrobe();
        if (wardrobe != null) wardrobe.Bind(outfit);
        ApplyWornClothing();
        NetworkLobby.Instance?.SetPlaying(true);
    }

    public override void OnStopClient()
    {
        UnbindLocalView();
        if (!IsServerInitialized)
        {
            ApplyHeldGrandpaFood(null);
            ApplyHeldThing(default);
        }
        base.OnStopClient();
    }

    private void Update()
    {
        TickMechanics();
        if (IsServerInitialized)
        {
            TickGrandpaEating();
            TickHeldThing();
        }
        if (NetworkObject != null && IsServerInitialized && (emote.Value & EmoteMask) != 0 &&
            (Time.time >= emoteUntil || MotionSpeed > .3f || !PigMotion.CanEmote(GetComponent<PlayerAvatar>())
                || NetworkLobby.Instance?.CanCommunicate(this) != true))
            emote.Value &= ~EmoteMask;
        if (IsOwner && view != null && Keyboard.current != null)
        {
            bool allowed = (knockdown == null || !knockdown.IsDown) && !PlayerChat.BlocksInput
                && (NetworkLobby.Instance == null || NetworkLobby.Instance.InputAllowed);
            move = allowed ? GrayboxPlayerController.ReadMoveInput() : Vector2.zero;
            yaw = view.LookYaw;
            pitch = view.LookPitch;
            sprint = allowed && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
            crouch = allowed && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed);
            if (!IsDead && !ball.IsBall)
                motor.Simulate(move, yaw, allowed && Keyboard.current.spaceKey.wasPressedThisFrame, sprint, crouch, Time.deltaTime);
            if (ball.IsBall && !PlayerChat.BlocksInput && !EmoteWheel.BlocksInput && NetworkLobby.Instance?.MenuVisible != true &&
                (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.leftCtrlKey.wasPressedThisFrame
                    || Keyboard.current.rightCtrlKey.wasPressedThisFrame))
                RequestBallExit();
            if (Time.unscaledTime >= nextPoseSend)
            {
                nextPoseSend = Time.unscaledTime + .05f;
                var cart = ShoppingCart.For(GetComponent<PlayerAvatar>());
                if (cart != null && cart.Driver == GetComponent<PlayerAvatar>())
                    CartControlServerRpc(cart.GetComponent<NetworkObject>(), move, sprint);
                bool lightOn = !IsDead && (view.GetComponentInChildren<FlashlightController>()?.IsOn ?? false);
                SubmitPoseServerRpc(new PlayerPose
                {
                    Yaw = yaw,
                    Pitch = pitch,
                    Crouch = motor.CrouchAmount,
                    IsCrouching = motor.IsCrouching,
                    Flashlight = lightOn,
                    Speed = motor.MotionSpeed,
                    VerticalSpeed = motor.VerticalVelocity,
                    Grounded = motor.Grounded
                });
            }
            Camera camera = view.GetComponent<Camera>();
            if (camera != null && (Mathf.Abs(camera.fieldOfView - sentFieldOfView) > .5f || Mathf.Abs(camera.aspect - sentAspect) > .01f))
            {
                sentFieldOfView = camera.fieldOfView;
                sentAspect = camera.aspect;
                SubmitViewServerRpc(sentFieldOfView, sentAspect);
            }
        }
        else
        {
            yaw = pose.Value.Yaw;
            pitch = pose.Value.Pitch;
            motor.SetRemoteStance(pose.Value.Crouch);
        }
    }

    [ServerRpc(RequireOwnership = true)]
    private void SubmitPoseServerRpc(PlayerPose value, Channel channel = Channel.Unreliable)
    {
        if (!float.IsFinite(value.Yaw) || !float.IsFinite(value.Pitch) || !float.IsFinite(value.Crouch) ||
            !float.IsFinite(value.Speed) || !float.IsFinite(value.VerticalSpeed)) return;
        value.Speed = Mathf.Clamp(value.Speed, 0, 12);
        value.VerticalSpeed = Mathf.Clamp(value.VerticalSpeed, -40, 12);
        value.Crouch = Mathf.Clamp01(value.Crouch);
        pose.Value = value;
        yaw = value.Yaw;
        pitch = value.Pitch;
    }

    [ServerRpc(RequireOwnership = true)]
    private void SubmitViewServerRpc(float fieldOfView, float aspect)
    {
        if (!float.IsFinite(fieldOfView) || !float.IsFinite(aspect)) return;
        viewFieldOfView = Mathf.Clamp(fieldOfView, 20f, 120f);
        viewAspect = Mathf.Clamp(aspect, 0.5f, 4f);
    }

    bool IPlayerViewSource.IsLocalPlayer => IsOwner;
    bool IPlayerViewSource.HasView => IsServerStarted;

    public Vector3 EyePosition =>
        (knockdown != null && knockdown.VisualAmount > 0 ? knockdown.EyePosition :
            transform.position + Vector3.up * Mathf.Lerp(motor.StandingEyeHeight, motor.CrouchedEyeHeight, motor.CrouchAmount))
        + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (GrayboxFirstPersonCamera.EyeForwardOffset * motor.PigScale);

    public Quaternion EyeRotation => Quaternion.Euler(pitch, yaw, 0f);
    float IPlayerViewSource.FieldOfView => viewFieldOfView;
    float IPlayerViewSource.Aspect => viewAspect;
}

public struct PlayerPose
{
    public bool IsCrouching;
    public float Yaw, Pitch, Crouch, Speed, VerticalSpeed;
    public bool Flashlight, Grounded;
}
