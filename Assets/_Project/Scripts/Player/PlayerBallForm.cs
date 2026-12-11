using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent, DefaultExecutionOrder(220)]
public sealed class PlayerBallForm : MonoBehaviour
{
    private static readonly List<PlayerBallForm> balls = new List<PlayerBallForm>();
    private PlayerAvatar avatar;
    private NetworkPlayer network;
    private CharacterController controller;
    private GameObject visual;
    private Rigidbody body;
    private SphereCollider shape;
    private PigBallVisual identity;
    private PhysicsMaterial bounce;
    private PlayerBallPose remote;
    private PigAppearance pig;
    private PigMotion motion;
    private GrayboxPlayerController motor;
    private float foldStarted;
    private const float FoldTime = .46f;
    public float FoldProgress => IsBall ? Mathf.Clamp01((Time.unscaledTime - foldStarted) / FoldTime) : 0f;
    public float Radius => .43f * (motor != null ? motor.PigScale : 1f);
    public bool OwnsCollider(Collider collider) => collider == shape;
    private readonly Collider[] exitHits = new Collider[24];
    public bool IsBall { get; private set; }
    public PlayerAvatar Holder { get; private set; }
    public Vector3 Position => visual != null ? visual.transform.position : transform.position + Vector3.up * Radius;
    public bool Authority => network == null || network.IsServerInitialized;
    public static PlayerBallForm ForHolder(PlayerAvatar player) => player == null ? null : balls.Find(b => b != null && b.Holder == player);

    private void Awake()
    {
        avatar = GetComponent<PlayerAvatar>();
        network = GetComponent<NetworkPlayer>();
        controller = GetComponent<CharacterController>();
        motor = GetComponent<GrayboxPlayerController>();
        pig = GetComponentInChildren<PigAppearance>(true);
        motion = pig != null ? pig.GetComponent<PigMotion>() : null;
    }

    private void OnEnable() { if (!balls.Contains(this)) balls.Add(this); }

    private void OnDisable()
    {
        balls.Remove(this);
        if (visual != null) visual.SetActive(false);
    }

    private void Build()
    {
        if (visual != null) return;
        visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        visual.name = "Player ball";
        SceneManager.MoveGameObjectToScene(visual, gameObject.scene);
        visual.transform.localScale = Vector3.one * (2f * Radius);
        shape = visual.GetComponent<SphereCollider>();
        identity = new PigBallVisual(visual.transform);
        RefreshIdentity();
        bounce = new PhysicsMaterial("Player volleyball")
        {
            bounciness = .58f,
            bounceCombine = PhysicsMaterialCombine.Maximum,
            dynamicFriction = .2f,
            staticFriction = .2f
        };
        shape.sharedMaterial = bounce;
        body = visual.AddComponent<Rigidbody>();
        body.mass = Mathf.Lerp(1.15f, 3f, motor != null ? motor.PigScale : 1f);
        body.linearDamping = .38f;
        body.angularDamping = .45f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        visual.AddComponent<PlayerBallCollision>().Owner = this;
        body.isKinematic = true;
        visual.SetActive(false);
    }

    private void RefreshIdentity()
    {
        long face = pig != null ? pig.FaceCode : PigFace.Selected;
        identity?.Apply(face, avatar.PigClass?.Id == PigClassPreset.BoarId);
        if (visual != null && !Mathf.Approximately(visual.transform.localScale.x, 2f * Radius))
            visual.transform.localScale = Vector3.one * (2f * Radius);
    }

    public bool Enter()
    {
        if (!Authority || IsBall || !CarryRules.FreeHands(avatar) || NetworkLobby.Instance?.Results != null) return false;
        Build();
        RefreshIdentity();
        if (!ClothingDropper.TryDropAll(avatar, network != null ? network.NetworkObject.NetworkManager : null)) return false;
        IsBall = true;
        Holder = null;
        foldStarted = Time.unscaledTime;
        motion?.ResetPose();
        visual.SetActive(true);
        shape.enabled = true;
        body.isKinematic = false;
        body.position = transform.position + Vector3.up * (Radius + .025f);
        body.rotation = Quaternion.Euler(-8f, transform.eulerAngles.y, 0f);
        visual.transform.SetPositionAndRotation(body.position, body.rotation);
        body.linearVelocity = transform.forward * (.45f * (motor != null ? motor.PigScale : 1f));
        body.angularVelocity = transform.right * 1.35f;
        ApplyVisibility();
        return true;
    }

    private void ApplyVisibility()
    {
        if (controller != null) controller.enabled = !IsBall && avatar.IsAlive;
        ShowForm();
    }

    private void ShowForm()
    {
        bool tucked = IsBall && (Holder != null || FoldProgress >= 1f);
        if (pig != null && pig.gameObject.activeSelf == tucked) pig.gameObject.SetActive(!tucked);
        if (visual != null && visual.activeSelf != IsBall) visual.SetActive(IsBall);
        identity?.SetVisible(tucked);
    }

    public bool Exit(bool forced = false)
    {
        if (!Authority || !IsBall) return false;
        if (!TryExitPosition(out Vector3 point) && !forced) return false;
        Holder = null;
        IsBall = false;
        transform.position = point;
        body.isKinematic = true;
        motion?.ResetPose();
        ApplyVisibility();
        return true;
    }

    private bool TryExitPosition(out Vector3 point)
    {
        Vector3 start = Position - Vector3.up * Radius;
        point = start;
        if (controller == null || motor == null) return false;
        var physics = gameObject.scene.GetPhysicsScene();
        bool wasEnabled = shape.enabled;
        shape.enabled = false;
        try
        {
            float radius = controller.radius;
            float half = Mathf.Max(0f, motor.StandingCapsuleHeight * .5f - radius);
            for (int i = 0; i <= 8; i++)
            {
                Vector3 offset = i == 0 ? Vector3.zero : Quaternion.Euler(0f, (i - 1) * 45f, 0f) * Vector3.forward * (2f * radius);
                Vector3 near = start + offset;
                if (!physics.Raycast(near + Vector3.up * .55f, Vector3.down, out var hit, 2.8f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    hit.normal.y < .56f) continue;
                near.y = hit.point.y + controller.skinWidth * .9f;
                Vector3 center = motor.CapsuleCenterAt(near);
                int count = physics.OverlapCapsule(center - Vector3.up * half, center + Vector3.up * half,
                    radius, exitHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool clear = true;
                for (int contact = 0; contact < count; contact++)
                    if (!exitHits[contact].transform.IsChildOf(transform))
                    {
                        clear = false;
                        break;
                    }
                if (!clear) continue;
                point = near;
                return true;
            }
            return false;
        }
        finally { shape.enabled = wasEnabled; }
    }

    public bool Grab(PlayerAvatar player)
    {
        if (!Authority || !IsBall || Holder != null || player == avatar || !CarryRules.FreeHands(player) ||
            player.gameObject.scene != gameObject.scene || NetworkLobby.Instance?.Results != null || Vector3.Distance(player.EyePosition, Position) > 3.8f)
            return false;
        Vector3 direction = Position - player.EyePosition;
        if (direction.sqrMagnitude > .01f && gameObject.scene.GetPhysicsScene().Raycast(player.EyePosition, direction.normalized, out var hit,
            direction.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.gameObject != visual)
            return false;
        Holder = player;
        body.isKinematic = true;
        shape.enabled = false;
        return true;
    }

    public bool Release(PlayerAvatar player, bool thrown)
    {
        if (!Authority || !IsBall || Holder != player) return false;
        Holder = null;
        body.isKinematic = false;
        shape.enabled = true;
        body.linearVelocity = thrown ? player.EyeRotation() * Vector3.forward * 11 + Vector3.up * 1.5f : Vector3.zero;
        body.angularVelocity = player.transform.right * 7;
        return true;
    }

    public PlayerBallPose Capture() => new PlayerBallPose
    {
        Active = IsBall,
        Position = IsBall ? Position : transform.position,
        Rotation = visual != null ? visual.transform.rotation : transform.rotation,
        Holder = Holder?.GetComponent<FishNet.Object.NetworkObject>()
    };

    public void Apply(PlayerBallPose value)
    {
        remote = value;
        bool previous = IsBall;
        IsBall = value.Active;
        Holder = value.Holder?.GetComponent<PlayerAvatar>();
        if (IsBall)
        {
            Build();
            RefreshIdentity();
            body.isKinematic = true;
            shape.enabled = Holder == null;
            if (!previous)
            {
                foldStarted = Time.unscaledTime;
                motion?.ResetPose();
                visual.transform.SetPositionAndRotation(value.Position, value.Rotation);
            }
        }
        else if (previous)
        {
            if (controller != null) controller.enabled = false;
            transform.position = value.Position;
            motion?.ResetPose();
        }
        ApplyVisibility();
    }

    private void LateUpdate()
    {
        if (!IsBall) return;
        RefreshIdentity();
        if (Authority && (!avatar.IsAlive || NetworkLobby.Instance?.Results != null))
        {
            if (network != null) network.StopBall();
            else Exit(true);
            return;
        }
        if (Authority && Holder != null && !Holder.IsAlive) Release(Holder, false);
        if (Holder != null)
        {
            Vector3 wanted = Holder.EyePosition + Holder.EyeRotation() * new Vector3(0, -.2f, 1.05f);
            Vector3 direction = wanted - Holder.EyePosition;
            if (gameObject.scene.GetPhysicsScene().Raycast(Holder.EyePosition, direction.normalized, out var obstruction, direction.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                wanted = Holder.EyePosition + direction.normalized * Mathf.Max(.25f, obstruction.distance - .45f);
            visual.transform.SetPositionAndRotation(wanted, Holder.EyeRotation());
        }
        else if (!Authority)
            visual.transform.SetPositionAndRotation(Vector3.Lerp(Position, remote.Position, 1 - Mathf.Exp(-Time.deltaTime * 20)),
                Quaternion.Slerp(visual.transform.rotation, remote.Rotation, 1 - Mathf.Exp(-Time.deltaTime * 20)));
        if (Authority || avatar.IsLocal) transform.position = Position - Vector3.up * Radius;
        ShowForm();
        if (network == null && avatar.IsLocal && !PlayerChat.BlocksInput && NetworkLobby.Instance?.MenuVisible != true &&
            (Keyboard.current?.spaceKey.wasPressedThisFrame == true || Keyboard.current?.leftCtrlKey.wasPressedThisFrame == true ||
                Keyboard.current?.rightCtrlKey.wasPressedThisFrame == true)) Exit();
    }

    public void Hit(Collision collision)
    {
        if (!Authority || !IsBall || Holder != null || collision.contactCount == 0 || collision.relativeVelocity.magnitude < 2.5f) return;
        var target = collision.collider.GetComponentInParent<MannequinStun>();
        var proxy = collision.collider.GetComponentInParent<RagdollColliderOwner>();
        if (target == null && proxy?.Owner != null) target = proxy.Owner.GetComponent<MannequinStun>();
        target?.TryStun(body.linearVelocity.sqrMagnitude > .01f ? body.linearVelocity.normalized : -collision.GetContact(0).normal);
    }

    private void OnDestroy()
    {
        if (visual != null) Destroy(visual);
        identity?.Dispose();
        if (bounce != null) Destroy(bounce);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => balls.Clear();
}

public sealed class PlayerBallCollision : MonoBehaviour
{
    public PlayerBallForm Owner { get; set; }
    private void OnCollisionEnter(Collision collision) => Owner?.Hit(collision);
}
