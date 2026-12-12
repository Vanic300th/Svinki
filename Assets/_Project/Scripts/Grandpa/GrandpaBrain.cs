using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum GrandpaState : byte
{
    Waiting = 0, Patrol = 1, Notice = 2, Chase = 3, Investigate = 4, Search = 5,
    GiveUp = 6, Winded = 7, Attack = 8, Carry = 9, Release = 10,
    Doze = 11, Listen = 12, CheckNoise = 13, Inspect = 14, CheckHide = 15,
    Gloat = 16, Fumble = 17, Sneeze = 18, Slipped = 19, Tripped = 20, Scold = 21
}

[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent), typeof(GrandpaAnimator))]
public sealed partial class GrandpaBrain : MonoBehaviour
{
    private enum AttackKind { None, Catch, Sweep, Chop }

    private const float PlaceStandTolerance = 1.2f;
    private const float PlaceShuffleSpeed = 1.5f;
    private const float TrapLookInterval = 0.25f;
    private const float SidestepInterval = 0.2f;
    private const float SidestepTimeout = 6f;
    private const float FallWithoutClip = 3f;

    [Tooltip("What blocks Grandpa's sight and stick. Triggers are always ignored.")]
    [SerializeField] private LayerMask sightBlockers = Physics.DefaultRaycastLayers;
    [SerializeField] private bool showStateLabel = true;

    public GrandpaState State { get; private set; } = GrandpaState.Waiting;
    public PlayerAvatar Target => target;
    public bool Hunting => State != GrandpaState.Waiting && State != GrandpaState.Patrol && State != GrandpaState.Doze;
    public PigCapture Carried => carried;
    public float Anger => anger;

    private GrandpaTuning tuning;
    private NavMeshAgent agent;
    private GrandpaAnimator anim;
    private NetworkGrandpa network;
    private HouseLayout layout;
    private HouseRound round;
    private HouseNoise noise;
    private HouseTraces traces;
    private HouseExecutions executions;
    private HouseTraps traps;
    private readonly List<PlayerAvatar> pigs = new List<PlayerAvatar>();
    private readonly Dictionary<PlayerAvatar, float> ignoreUntil = new Dictionary<PlayerAvatar, float>();
    private readonly Dictionary<PlayerAvatar, float> seenAt = new Dictionary<PlayerAvatar, float>();
    private readonly Dictionary<PlayerAvatar, HidingSpot> exposed = new Dictionary<PlayerAvatar, HidingSpot>();
    private readonly List<HidingSpot> hideQueue = new List<HidingSpot>();
    private readonly Dictionary<HidingSpot, float> checkedAt = new Dictionary<HidingSpot, float>();
    private readonly RaycastHit[] hits = new RaycastHit[24];
    private readonly Collider[] overlaps = new Collider[16];
    private NavMeshPath scratchPath;

    private PlayerAvatar target, pullTarget;
    private PigCapture carried;
    private Vector3 lastKnown, destination, lastRequested;
    private float lastSeen = -999f;
    private float stateSince, repathAt, pauseUntil, chaseTime, stuckTime, searchEnds, lookUntil, lookYaw, windedUntil, actionUntil;
    private bool hasDestination, windedRecovering, releaseDone;
    private bool chaseDirect = true;
    private int lastPatrolIndex = -1;
    private AttackKind attack;
    private float attackSince, attackEnds, nextAttackAt;
    private bool attackResolved, grabbed;

    private float anger, attention;
    private Transform dozePoint;
    private Quaternion dozeFacing;
    private float dozeDuration, dozeUntil;
    private int patrolsUntilDoze;
    private Vector3 listenPoint;
    private float listenUntil;
    private bool listenThenCheck, listenLoud, noiseLoud;
    private HouseTrace inspecting;
    private bool inspectStanding;
    private float inspectUntil, nextTraceLook;
    private HidingSpot checking;
    private bool checkStanding;
    private float checkUntil;
    private ExecutionPoint placeTarget;
    private int placeSlot = -1;
    private Vector3 gloatPoint;
    private float gloatUntil, fumbleUntil;
    private readonly HashSet<int> sidestepped = new HashSet<int>();
    private Vector3 scoldPoint, sidestepResume;
    private float fallUntil, scoldUntil, nextTrapLook, nextSidestep, sidestepSince;
    private bool sidestepping;

    private bool HasAuthority
    {
        get
        {
            NetworkLobby lobby = NetworkLobby.Instance;
            if (lobby == null || lobby.Offline) return true;
            return network != null && network.ServerActive;
        }
    }

    private Vector3 EyePoint => anim.Head != null
        ? anim.Head.position + Vector3.up * 0.3f
        : transform.position + Vector3.up * 2.9f + transform.forward * 0.8f;

    private float AngerShare => Mathf.Clamp01(anger / 100f);
    private float ChaseSpeed => tuning.chaseSpeed * Mathf.Lerp(1f, tuning.angrySpeedMultiplier, AngerShare) * PursuitBoost;

    // Чем дольше дед гонится за одной и той же свинкой, тем он быстрее, чтобы нельзя было убегать вечно.
    // Отдых после одышки не сбрасывает разгон; сбрасывает другая цель или долгий перерыв.
    private PlayerAvatar pursued;
    private float pursuitSeconds, pursuitLastAt;
    private float PursuitBoost => Mathf.Min(tuning.pursuitSpeedMax, 1f + tuning.pursuitSpeedPerSecond * pursuitSeconds);

    private void Pursue(PlayerAvatar pig, float deltaTime)
    {
        if (pig == null) return;
        if (pig != pursued || Time.time - pursuitLastAt > tuning.pursuitForgetSeconds)
        {
            pursued = pig;
            pursuitSeconds = 0f;
        }
        pursuitSeconds += deltaTime;
        pursuitLastAt = Time.time;
    }
    private float Hearing => tuning.hearingMultiplier * Mathf.Lerp(1f, tuning.angryHearingMultiplier, AngerShare) *
        (State == GrandpaState.Doze ? tuning.dozingHearingMultiplier : 1f);

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        agent = GetComponent<NavMeshAgent>();
        anim = GetComponent<GrandpaAnimator>();
        network = GetComponent<NetworkGrandpa>();
        scratchPath = new NavMeshPath();
        agent.acceleration = tuning.acceleration;
        agent.angularSpeed = tuning.angularSpeed;
        agent.stoppingDistance = 0.3f;
    }

    private void OnDisable()
    {
        if (noise != null) noise.Emitted -= OnNoise;
        noise = null;
    }

    private void Update()
    {
        if (!HasAuthority || !EnsureAgent()) return;
        if (layout == null) layout = HouseLayout.ForScene(gameObject.scene);
        if (round == null) round = HouseRound.ForScene(gameObject.scene);
        if (traces == null) traces = HouseTraces.ForScene(gameObject.scene);
        if (executions == null) executions = HouseExecutions.ForScene(gameObject.scene);
        if (traps == null) traps = HouseTraps.ForScene(gameObject.scene);
        if (noise == null)
        {
            noise = HouseNoise.ForScene(gameObject.scene);
            if (noise != null) noise.Emitted += OnNoise;
        }
        if (round != null && !round.Running)
        {
            if (State != GrandpaState.Waiting) EnterWaiting();
            return;
        }
        if (State == GrandpaState.Waiting) BeginLevel();
        PlayerRegistry.GetPlayers(gameObject.scene, pigs);

        attention = Mathf.MoveTowards(attention, 0f, tuning.attentionDecayPerSecond * Time.deltaTime);
        if (State == GrandpaState.Patrol || State == GrandpaState.Doze)
            anger = Mathf.MoveTowards(anger, 0f, tuning.angerDecayPerSecond * Time.deltaTime);

        if (StepOnTrap()) return;
        switch (State)
        {
            case GrandpaState.Patrol: TickPatrol(); break;
            case GrandpaState.Notice: TickNotice(); break;
            case GrandpaState.Chase: TickChase(); break;
            case GrandpaState.Investigate: TickInvestigate(); break;
            case GrandpaState.Search: TickSearch(); break;
            case GrandpaState.GiveUp: TickGiveUp(); break;
            case GrandpaState.Winded: TickWinded(); break;
            case GrandpaState.Attack: TickStandingAttack(); break;
            case GrandpaState.Carry: TickCarry(); break;
            case GrandpaState.Release: TickRelease(); break;
            case GrandpaState.Doze: TickDoze(); break;
            case GrandpaState.Listen: TickListen(); break;
            case GrandpaState.CheckNoise: TickCheckNoise(); break;
            case GrandpaState.Inspect: TickInspect(); break;
            case GrandpaState.CheckHide: TickCheckHide(); break;
            case GrandpaState.Gloat: TickGloat(); break;
            case GrandpaState.Fumble: TickFumble(); break;
            case GrandpaState.Sneeze: TickSneeze(); break;
            case GrandpaState.Slipped:
            case GrandpaState.Tripped: TickFallen(); break;
            case GrandpaState.Scold: TickScold(); break;
        }
        if (attack == AttackKind.Sweep) TickSweep();
    }

    private void Enter(GrandpaState next)
    {
        if (State != next && (State == GrandpaState.Doze || State == GrandpaState.CheckHide))
            anim.SetGait(GrandpaGait.Normal);
        if (State == GrandpaState.Doze && next != GrandpaState.Doze) patrolsUntilDoze = NextDozeGap();
        State = next;
        stateSince = Time.time;
    }

    private void PlayAction(GrandpaAction action, float offset = 0f)
    {
        anim.Play(action, offset);
        actionUntil = Time.time + Mathf.Max(0f, anim.Length(action) - offset);
    }

    private void CancelAction()
    {
        if (Time.time >= actionUntil) return;
        actionUntil = 0f;
        anim.Play(GrandpaAction.None);
    }

    private void AddAnger(float amount) => anger = Mathf.Clamp(anger + amount, 0f, 100f);

    private GrandpaAction AngerEmote() =>
        anger < 34f ? GrandpaAction.FistShake : anger < 67f ? GrandpaAction.Stomp : GrandpaAction.HairPull;

#if UNITY_EDITOR || DEBUG
    public bool ForceCarry(PlayerAvatar pig)
    {
        if (!HasAuthority || carried != null || pig == null || State == GrandpaState.Waiting) return false;
        var capture = pig.GetComponent<PigCapture>();
        if (capture == null || !capture.TryHold(anim)) return false;
        CancelAction();
        attack = AttackKind.None;
        carried = capture;
        EnterCarry();
        return true;
    }
#endif

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!showStateLabel || !Application.isPlaying) return;
        string label = State + (attack != AttackKind.None ? " / " + attack : "") + (target != null ? " → " + target.name : "") +
            "  anger " + Mathf.RoundToInt(anger);
        UnityEditor.Handles.Label(transform.position + Vector3.up * 4.1f, label);
        if (target != null)
        {
            Gizmos.color = Time.time - lastSeen < 0.1f ? Color.green : new Color(0.5f, 0.5f, 0.5f, 0.5f);
            Gizmos.DrawLine(EyePoint, target.Position + Vector3.up * 0.8f);
        }
        if (State == GrandpaState.Investigate || State == GrandpaState.Search || State == GrandpaState.CheckNoise)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(lastKnown, 0.4f);
        }
        if (hasDestination)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(destination, 0.3f);
        }
    }
#endif
}
