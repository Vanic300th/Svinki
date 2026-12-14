using System;
using System.Linq;
using FishNet.Object.Synchronizing;
using UnityEngine;

[Serializable] public struct AirHockeyState { public string A, B; public Vector2 PaddleA, PaddleB; public int ScoreA, ScoreB; }
public sealed class AirHockeyTable : LobbyInteractable
{
    [SerializeField] private Rigidbody paddleA, paddleB;
    [SerializeField] private LobbyProp puck;
    [SerializeField, Tooltip("Half width and half length of the playing field, measured from the table centre.")] private Vector2 halfSize = new Vector2(1.1356f, 2.2808f);
    [SerializeField, Min(.3f), Tooltip("Height of the playing field above the floor under the table.")] private float surfaceHeight = .85f;
    [SerializeField, Min(.02f)] private float paddleRadius = .122f;
    [SerializeField, Min(.02f), Tooltip("How far the puck may leave the field before it is put back in the centre.")] private float puckEscapeMargin = .3f;
    [SerializeField, Min(.01f)] private float puckRadius = .0873f;
    [SerializeField, Min(.1f), Tooltip("Radius of the rounded corners of the playing field.")] private float cornerRadius = .3085f;
    [SerializeField, Min(.05f), Tooltip("Half width of each goal mouth: the puck scores when it reaches the end inside it.")] private float goalHalfWidth = .3f;
    [SerializeField, Min(1), Tooltip("Fastest the puck may slide, in metres per second.")] private float puckTopSpeed = 8;
    [SerializeField, Min(1)] private float paddleSpeed = 8;
    [SerializeField, Min(4)] private float controlRange = 6;
    private readonly SyncVar<AirHockeyState> state = new SyncVar<AirHockeyState>(new SyncTypeSettings(1f / 30f));
    private AirHockeyState offlineState;
    private float lastA, lastB;
    private Rigidbody puckBody;
    private float puckBounce;
    private Vector2 stepVelocity, bounceVelocity;
    private bool bouncing;
    private Vector2 aim;
    private int aimSide = -1;
    private float aimedAt;
    private AirHockeyState State => NetworkLobby.Instance?.Offline == true ? offlineState : state.Value;
    public float SurfaceHeight => surfaceHeight;
    public string Status => "AIR HOCKEY  " + State.ScoreA + " : " + State.ScoreB + "\nRed: " + PlayerName(State.A) + " · Blue: " + PlayerName(State.B);
    private static string PlayerName(string id) => string.IsNullOrEmpty(id) ? GameLanguage.Text("free") : id == "offline" ? NetworkLobby.Instance.Nickname :
        NetworkLobby.Instance.Snapshot.players.FirstOrDefault(p => p.id == id)?.nickname ?? GameLanguage.Text("Pig");
    private void Set(AirHockeyState next) { if (NetworkLobby.Instance?.Offline == true) offlineState = next; else state.Value = next; }
    private static AirHockeyState Fresh => new AirHockeyState { PaddleA = new Vector2(0, -1.3f), PaddleB = new Vector2(0, 1.3f) };
    public override void OnStartServer() { base.OnStartServer(); Set(Fresh); }
    private void Awake()
    {
        puckBody = puck != null ? puck.GetComponent<Rigidbody>() : null;
        var shape = puck != null ? puck.GetComponent<Collider>() : null;
        puckBounce = shape != null && shape.sharedMaterial != null ? shape.sharedMaterial.bounciness : .9f;
    }
    private void Start() { if (NetworkLobby.Instance?.Offline == true) offlineState = Fresh; }
    public override string Prompt(PlayerAvatar player) => "E — air hockey · control a paddle";
    public bool CanPlayFrom(PlayerAvatar player) => player != null && transform.InverseTransformPoint(player.EyePosition).y >= surfaceHeight + .15f &&
        transform.InverseTransformPoint(player.Position).y >= -.2f;
    public bool IsTopHit(PlayerAvatar player, RaycastHit hit) => CanPlayFrom(player) &&
        Vector3.Dot(hit.normal, transform.up) > .45f && transform.InverseTransformPoint(hit.point).y >= surfaceHeight - .05f;
    protected override bool OwnsInteractionHit(Collider hit) => base.OwnsInteractionHit(hit) || hit.GetComponentInParent<LobbyProp>() == puck;
    public override bool Validate(PlayerAvatar player) => CanPlayFrom(player) && base.Validate(player);
    public int PreferredSide(PlayerAvatar player) => transform.InverseTransformPoint(player.Position).z <= 0 ? 0 : 1;
    public int Seat(PlayerAvatar player) => State.A == Identity(player) ? 0 : State.B == Identity(player) ? 1 : -1;
    private float CenterLimit => paddleRadius;
    private float HorizontalLimit => Mathf.Max(.1f, halfSize.x - paddleRadius - .01f);
    private float EndLimit => Mathf.Max(CenterLimit + .1f, halfSize.y - paddleRadius - .01f);
    public Vector2 EncodePointer(Vector3 local, int side) => new Vector2(Mathf.InverseLerp(-HorizontalLimit, HorizontalLimit, local.x),
        side == 0 ? Mathf.InverseLerp(-CenterLimit, -EndLimit, local.z) : Mathf.InverseLerp(CenterLimit, EndLimit, local.z));
    public override void Interact(PlayerAvatar player) => AirHockeyControls.Open(this, player);
    public override void Apply(PlayerAvatar player, LobbyAction action, string text, int index, Vector2[] points)
    {
        if (action != LobbyAction.Reset && !CanPlayFrom(player)) return;
        string id = Identity(player); var next = State;
        if (action == LobbyAction.Toggle)
        {
            if (next.A == id || next.B == id) return;
            if (index == 1 && string.IsNullOrEmpty(next.B)) next.B = id;
            else if (string.IsNullOrEmpty(next.A)) next.A = id;
            else if (string.IsNullOrEmpty(next.B)) next.B = id;
            if (next.A == id) lastA = Time.unscaledTime - .1f;
            if (next.B == id) lastB = Time.unscaledTime - .1f;
        }
        else if (action == LobbyAction.Reset) { if (next.A == id) next.A = null; if (next.B == id) next.B = null; }
        else if (action == LobbyAction.Stroke && points != null && points.Length > 0)
        {
            var point = points[points.Length - 1];
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y) || point.x < 0 || point.x > 1 || point.y < 0 || point.y > 1) return;
            float now = Time.unscaledTime;
            if (next.A == id)
            {
                next.PaddleA = Vector2.MoveTowards(next.PaddleA, Target(point, 0), paddleSpeed * Mathf.Min(.15f, now - lastA)); lastA = now;
            }
            else if (next.B == id)
            {
                next.PaddleB = Vector2.MoveTowards(next.PaddleB, Target(point, 1), paddleSpeed * Mathf.Min(.15f, now - lastB)); lastB = now;
            }
        }
        Set(next);
    }
    public override void LobbyTick(float delta)
    {
        var next = State;
        if (Authority)
        {
            if (!CanKeepPaddle(next.A)) next.A = null;
            if (!CanKeepPaddle(next.B)) next.B = null;
            if (next.A != State.A || next.B != State.B) Set(next);
        }
    }
    private bool CanKeepPaddle(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        return PlayerRegistry.Players.Any(player => player != null && player.isActiveAndEnabled &&
            player.gameObject.scene == gameObject.scene && Identity(player) == id && player.IsAlive &&
            player.GetComponent<PlayerKnockdown>()?.IsDown != true && CanPlayFrom(player) &&
            (player.Position - transform.position).sqrMagnitude <= controlRange * controlRange &&
            (NetworkLobby.Instance?.Offline == true || NetworkLobby.Instance?.CanUseLobby(player.GetComponent<NetworkPlayer>()) == true));
    }
    private Vector2 Target(Vector2 point, int side) => new Vector2((point.x * 2 - 1) * HorizontalLimit,
        (side == 0 ? -1 : 1) * (CenterLimit + point.y * (EndLimit - CenterLimit)));
    public void Aim(Vector2 point, int side)
    {
        aim = Target(point, side);
        aimSide = side;
        aimedAt = Time.unscaledTime;
    }
    public void PhysicsFrame()
    {
        Move(paddleA, 0, State.PaddleA); Move(paddleB, 1, State.PaddleB);
        if (Authority) KeepPuckOnTable();
    }
    private void Move(Rigidbody paddle, int side, Vector2 point)
    {
        bool predicted = !Authority && aimSide == side && Time.unscaledTime - aimedAt < .5f;
        var position = transform.TransformPoint(predicted ? new Vector3(aim.x, surfaceHeight, aim.y) : new Vector3(point.x, surfaceHeight, point.y));
        if (Authority) paddle.MovePosition(Vector3.MoveTowards(paddle.position, position, paddleSpeed * Time.fixedDeltaTime));
        else if (predicted) paddle.position = Vector3.MoveTowards(paddle.position, position, paddleSpeed * Time.fixedDeltaTime);
        else paddle.position = Vector3.Lerp(paddle.position, position, Time.fixedDeltaTime * 15);
    }
    private void KeepPuckOnTable()
    {
        if (puckBody == null || puck.Holder != null) { bouncing = false; return; }
        var local = transform.InverseTransformPoint(puckBody.position);
        var point = new Vector2(local.x, local.z);
        if (Mathf.Abs(local.y - surfaceHeight) > puckEscapeMargin || Outside(point) > puckEscapeMargin)
        {
            bouncing = false;
            if (Mathf.Abs(point.x) < goalHalfWidth && Mathf.Abs(point.y) > halfSize.y) Goal(puck, point.y < 0);
            else puck.ResetHome();
            return;
        }
        var moving = transform.InverseTransformDirection(puckBody.linearVelocity);
        var velocity = new Vector2(moving.x, moving.z);
        if (bouncing && (velocity - stepVelocity).sqrMagnitude < .01f) velocity = bounceVelocity;
        bouncing = false;
        if (velocity.sqrMagnitude > puckTopSpeed * puckTopSpeed) velocity = velocity.normalized * puckTopSpeed;
        float outside = Outside(point);
        if (outside > 0 && !InGoalMouth(point))
        {
            var normal = Normal(point);
            if (outside > .005f) { point -= normal * outside; puckBody.position = transform.TransformPoint(new Vector3(point.x, local.y, point.y)); }
            velocity = Reflect(velocity, normal);
        }
        float step = Time.fixedDeltaTime;
        var next = point + velocity * step;
        if (Outside(next) > 0 && !InGoalMouth(next))
        {
            float hit = ContactTime(point, velocity, step);
            var contact = point + velocity * hit;
            var after = Reflect(velocity, Normal(contact));
            var end = contact + after * (step - hit);
            float over = Outside(end);
            if (over > 0) end -= Normal(end) * over;
            stepVelocity = (end - point) / step;
            bounceVelocity = after;
            bouncing = true;
            velocity = stepVelocity;
        }
        puckBody.linearVelocity = transform.TransformDirection(new Vector3(velocity.x, 0, velocity.y));
    }
    private bool InGoalMouth(Vector2 point) => Mathf.Abs(point.x) < goalHalfWidth && Mathf.Abs(point.y) > halfSize.y - cornerRadius;
    private Vector2 Reflect(Vector2 velocity, Vector2 normal)
    {
        float into = Vector2.Dot(velocity, normal);
        return into > 0 ? velocity - (1 + puckBounce) * into * normal : velocity;
    }
    private Vector2 Corner(Vector2 point) => new Vector2(Mathf.Abs(point.x) - (halfSize.x - cornerRadius), Mathf.Abs(point.y) - (halfSize.y - cornerRadius));
    private float Outside(Vector2 point)
    {
        var corner = Corner(point);
        return Vector2.Max(corner, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(corner.x, corner.y), 0) - (cornerRadius - puckRadius);
    }
    private Vector2 Normal(Vector2 point)
    {
        var corner = Corner(point);
        var normal = corner.x > 0 && corner.y > 0 ? corner.normalized : corner.x > corner.y ? Vector2.right : Vector2.up;
        return new Vector2(normal.x * Mathf.Sign(point.x), normal.y * Mathf.Sign(point.y));
    }
    private float ContactTime(Vector2 from, Vector2 velocity, float step)
    {
        float inside = 0, outside = step;
        for (int i = 0; i < 12; i++)
        {
            float middle = (inside + outside) / 2;
            if (Outside(from + velocity * middle) > 0) outside = middle; else inside = middle;
        }
        return inside;
    }
    public void Goal(LobbyProp hit, bool sideA)
    {
        if (!Authority || hit != puck || hit.Holder != null) return;
        var next = State; if (sideA) next.ScoreB++; else next.ScoreA++; Set(next); puck.ResetHome();
    }
}
