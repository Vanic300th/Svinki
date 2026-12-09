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
public sealed class GrandpaBrain : MonoBehaviour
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
    public PigCapture Carried => carried;
    public Vector3 LastKnownPosition => lastKnown;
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
    private float ChaseSpeed => tuning.chaseSpeed * Mathf.Lerp(1f, tuning.angrySpeedMultiplier, AngerShare);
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

    private bool EnsureAgent()
    {
        if (!agent.enabled)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, filter)) return false;
            agent.enabled = true;
            agent.Warp(hit.position);
        }
        return agent.isOnNavMesh;
    }

    private void Go(Vector3 point, float speed, bool braking)
    {
        agent.isStopped = false;
        agent.updateRotation = true;
        agent.autoBraking = braking;
        agent.speed = speed;
        destination = point; hasDestination = true;
        lastRequested = point; repathAt = Time.time + 0.15f;
        agent.SetDestination(point);
    }

    private void Follow(Vector3 point)
    {
        if (Time.time < repathAt && (point - lastRequested).sqrMagnitude < 4f) return;
        lastRequested = point; repathAt = Time.time + 0.15f;
        destination = ApproachPoint(point, out chaseDirect);
        agent.stoppingDistance = chaseDirect ? 1.1f : 0.1f;
        agent.SetDestination(destination);
    }

    private Vector3 ApproachPoint(Vector3 place, out bool direct)
    {
        direct = true;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
        bool floor = NavMesh.SamplePosition(place, out NavMeshHit near, 3f, filter) && Mathf.Abs(near.position.y - place.y) <= 1.2f;
        if (Mathf.Abs(place.y - transform.position.y) > 1.6f) return floor ? near.position : place;
        if (floor)
        {
            if (FlatDistance(near.position, place) < 0.35f) return near.position;
            float straight = FlatDistance(place, transform.position);
            if (agent.CalculatePath(near.position, scratchPath) && scratchPath.status == NavMeshPathStatus.PathComplete &&
                PathLength(scratchPath) <= straight * 2.5f + 4f) return near.position;
        }
        direct = false;
        agent.Raycast(place, out NavMeshHit edge);
        return edge.position;
    }

    private void Stop()
    {
        hasDestination = false;
        if (!agent.isOnNavMesh) return;
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        agent.ResetPath();
    }

    private bool Arrived(float tolerance) =>
        !agent.pathPending && (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + tolerance);

    private bool Unreachable => !agent.pathPending && agent.pathStatus != NavMeshPathStatus.PathComplete;

    private void Face(Vector3 point, float degreesPerSecond)
    {
        Vector3 direction = point - transform.position; direction.y = 0f;
        if (direction.sqrMagnitude < 0.0004f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), degreesPerSecond * Time.deltaTime);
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

    private static bool IsDown(PlayerAvatar pig) => pig.GetComponent<PlayerKnockdown>()?.IsDown == true;

    private bool Eligible(PlayerAvatar pig)
    {
        if (pig == null || !pig.isActiveAndEnabled || !pig.IsAlive || pig.gameObject.scene != gameObject.scene) return false;
        if (pig.GetComponent<PigCapture>()?.IsHeld == true) return false;
        var player = pig.GetComponent<NetworkPlayer>();
        if (player != null && player.IsSpawned && !player.Owner.IsValid) return false;
        return !ignoreUntil.TryGetValue(pig, out float until) || Time.time >= until;
    }

    private void Ignore(PlayerAvatar pig, float seconds)
    {
        if (pig != null) ignoreUntil[pig] = Time.time + seconds;
    }

    public void LeaveAlone(PlayerAvatar pig, float seconds)
    {
        if (!HasAuthority || pig == null || seconds <= 0f) return;
        if (!ignoreUntil.TryGetValue(pig, out float until) || until < Time.time + seconds) Ignore(pig, seconds);
        if (target == pig) target = null;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private bool CanSee(PlayerAvatar pig)
    {
        Vector3 feet = pig.Position;
        Vector3 flat = feet - transform.position; flat.y = 0f;
        float distance = flat.magnitude;
        float crouch = IsDown(pig) ? 0f : pig.CrouchAmount;

        HidingSpot spot = HidingSpot.Hiding(pig);
        if (spot == null) exposed.Remove(pig);
        else if (!exposed.TryGetValue(pig, out HidingSpot known) || known != spot)
        {
            bool sawItHide = seenAt.TryGetValue(pig, out float at) && Time.time - at <= tuning.hideSeenGrace;
            if (!sawItHide && distance > tuning.hidingRevealDistance) return false;
            exposed[pig] = spot;
        }

        if (distance > tuning.sightDistance * Mathf.Lerp(1f, tuning.crouchedSightMultiplier, crouch) * PigClassPreset.For(pig).Visibility) return false;
        if (distance > tuning.closeAwareness && Vector3.Angle(transform.forward, flat) > tuning.sightAngle * 0.5f) return false;
        Vector3 eye = EyePoint;
        bool visible = ClearLine(eye, feet + Vector3.up * Mathf.Lerp(0.8f, 0.45f, crouch)) ||
                       ClearLine(eye, feet + Vector3.up * Mathf.Lerp(1.35f, 0.75f, crouch));
        if (visible) seenAt[pig] = Time.time;
        return visible;
    }

    private bool ClearLine(Vector3 from, Vector3 to)
    {
        Vector3 direction = to - from;
        float distance = direction.magnitude;
        if (distance < 0.01f) return true;
        int count = gameObject.scene.GetPhysicsScene().Raycast(from, direction / distance, hits, distance, sightBlockers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!Transparent(hits[i].collider)) return false;
        return true;
    }

    private bool Transparent(Collider collider) =>
        collider.transform.IsChildOf(transform) || collider.GetComponentInParent<PlayerAvatar>() != null ||
        collider.GetComponent<PlayerBallCollision>() != null;

    private bool TrySpot(out PlayerAvatar seen)
    {
        seen = null;
        float best = float.PositiveInfinity;
        foreach (PlayerAvatar pig in pigs)
        {
            if (!Eligible(pig)) continue;
            float distance = FlatDistance(pig.Position, transform.position);
            if (distance < best && CanSee(pig)) { best = distance; seen = pig; }
        }
        return seen != null;
    }

    private void Remember(PlayerAvatar pig)
    {
        target = pig;
        lastKnown = pig.Position;
        lastSeen = Time.time;
    }

    private void EnterWaiting()
    {
        DropCarried(0f);
        attack = AttackKind.None; target = null; pullTarget = null;
        dozePoint = null; inspecting = null; checking = null; placeTarget = null;
        hideQueue.Clear(); exposed.Clear(); seenAt.Clear(); checkedAt.Clear();
        sidestepping = false; sidestepped.Clear();
        anger = 0f; attention = 0f;
        CancelAction();
        anim.SetGait(GrandpaGait.Normal);
        Stop();
        Enter(GrandpaState.Waiting);
    }

    private void BeginLevel()
    {
        patrolsUntilDoze = NextDozeGap();
        EnterPatrol();
        HeadToDoze(Random.Range(tuning.dozeAtStartSeconds.x, tuning.dozeAtStartSeconds.y));
    }

    private void EnterPatrol()
    {
        target = null; chaseTime = 0f; stuckTime = 0f;
        dozePoint = null;
        sidestepping = false;
        agent.updateRotation = true;
        agent.stoppingDistance = 0.3f;
        hasDestination = false;
        pauseUntil = Time.time + Random.Range(0.3f, 1f);
        Enter(GrandpaState.Patrol);
    }

    private void TickPatrol()
    {
        if (TrySpot(out PlayerAvatar seen)) { EnterNotice(seen); return; }
        if (TrySpotTrace(out HouseTrace trace)) { EnterInspect(trace); return; }
        if (TrySpotTrap(out int trap)) { EnterScold(trap); return; }
        if (!hasDestination)
        {
            if (Time.time < pauseUntil) return;
            sidestepped.Clear();
            if (patrolsUntilDoze <= 0 && HeadToDoze(Random.Range(tuning.dozeSeconds.x, tuning.dozeSeconds.y))) return;
            PickPatrolPoint();
            return;
        }
        if (sidestepping)
        {
            if (!Arrived(0.3f) && !Unreachable && Time.time - sidestepSince <= SidestepTimeout) return;
            sidestepping = false;
            Go(sidestepResume, tuning.patrolSpeed, true);
            return;
        }
        if (Sidestep()) return;
        if (!Arrived(0.5f) && !Unreachable && Time.time - stateSince <= 60f) return;
        if (dozePoint != null) { EnterDoze(); return; }
        Stop();
        stateSince = Time.time;
        patrolsUntilDoze--;
        pauseUntil = Time.time + Random.Range(tuning.patrolPause.x, tuning.patrolPause.y);
    }

    private void PickPatrolPoint()
    {
        IReadOnlyList<Transform> points = layout != null ? layout.PatrolPoints : null;
        if (points == null || points.Count == 0)
        {
            if (RandomPointNear(transform.position, 10f, out Vector3 anywhere)) Go(anywhere, tuning.patrolSpeed, true);
            else pauseUntil = Time.time + 1f;
            return;
        }
        int chosen = -1;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            int index = Random.Range(0, points.Count);
            if (index == lastPatrolIndex || points[index] == null) continue;
            if (!agent.CalculatePath(points[index].position, scratchPath) || scratchPath.status != NavMeshPathStatus.PathComplete) continue;
            chosen = index;
            float length = PathLength(scratchPath);
            if (length >= 4f && length <= 35f) break;
        }
        if (chosen < 0) { pauseUntil = Time.time + 1f; return; }
        lastPatrolIndex = chosen;
        stateSince = Time.time;
        Go(points[chosen].position, tuning.patrolSpeed, true);
    }

    private static float PathLength(NavMeshPath path)
    {
        float length = 0f;
        Vector3[] corners = path.corners;
        for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    private bool RandomPointNear(Vector3 center, float radius, out Vector3 result)
    {
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
        for (int i = 0; i < 8; i++)
        {
            Vector2 offset = Random.insideUnitCircle * radius;
            if (NavMesh.SamplePosition(center + new Vector3(offset.x, 0f, offset.y), out NavMeshHit hit, 2f, filter))
            {
                result = hit.position;
                return true;
            }
        }
        result = center;
        return false;
    }

    private int NextDozeGap() =>
        Random.Range(tuning.patrolPointsBetweenDozes.x, Mathf.Max(tuning.patrolPointsBetweenDozes.x, tuning.patrolPointsBetweenDozes.y) + 1);

    private bool HeadToDoze(float seconds)
    {
        IReadOnlyList<Transform> points = layout != null ? layout.DozePoints : null;
        Transform nearest = null;
        float nearestLength = float.PositiveInfinity;
        if (points != null)
            foreach (Transform point in points)
            {
                if (point == null) continue;
                if (!agent.CalculatePath(point.position, scratchPath) || scratchPath.status != NavMeshPathStatus.PathComplete) continue;
                float length = PathLength(scratchPath);
                if (length < nearestLength) { nearestLength = length; nearest = point; }
            }
        if (nearest == null)
        {
            patrolsUntilDoze = NextDozeGap();
            return false;
        }
        dozePoint = nearest;
        dozeDuration = seconds;
        stateSince = Time.time;
        Go(nearest.position, tuning.patrolSpeed, true);
        return true;
    }

    private void EnterDoze()
    {
        Vector3 forward = dozePoint != null ? dozePoint.forward : transform.forward;
        forward.y = 0f;
        dozeFacing = forward.sqrMagnitude > 0.001f ? Quaternion.LookRotation(forward) : transform.rotation;
        dozePoint = null;
        Stop();
        agent.updateRotation = false;
        anim.SetGait(GrandpaGait.Crouch);
        dozeUntil = Time.time + dozeDuration;
        Enter(GrandpaState.Doze);
    }

    private void TickDoze()
    {
        transform.rotation = Quaternion.RotateTowards(transform.rotation, dozeFacing, 180f * Time.deltaTime);
        foreach (PlayerAvatar pig in pigs)
        {
            if (!Eligible(pig) || Mathf.Abs(pig.Position.y - transform.position.y) > 1.6f) continue;
            if (FlatDistance(pig.Position, transform.position) > tuning.dozeTouchDistance) continue;
            if (!ClearLine(transform.position + Vector3.up, pig.Position + Vector3.up * 0.5f)) continue;
            EnterNotice(pig);
            return;
        }
        if (Time.time >= dozeUntil) EnterPatrol();
    }

    private void OnNoise(NoiseEvent heard)
    {
        if (!isActiveAndEnabled || noise == null || !HasAuthority) return;
        switch (State)
        {
            case GrandpaState.Patrol:
            case GrandpaState.Doze:
            case GrandpaState.Listen:
            case GrandpaState.CheckNoise:
            case GrandpaState.Search:
            case GrandpaState.Inspect:
            case GrandpaState.GiveUp:
            case GrandpaState.Scold:
                break;
            default:
                return;
        }
        if (heard.Source != null && !Eligible(heard.Source)) return;
        float level = noise.Level(heard, EyePoint) * Hearing;
        if (level < 1f) return;

        bool clear = level >= tuning.clearNoiseLevel;
        if (!clear)
        {
            attention += tuning.faintNoiseAttention;
            if (attention < 1f)
            {
                if (State == GrandpaState.Patrol) EnterListen(heard.Position, false, false);
                else if (State == GrandpaState.Listen && !listenThenCheck) listenPoint = heard.Position;
                return;
            }
        }
        attention = 0f;
        bool loud = level >= tuning.loudNoiseLevel;
        if (State == GrandpaState.Doze) { EnterListen(heard.Position, true, loud); return; }
        if (State == GrandpaState.CheckNoise && noiseLoud && !loud) return;
        EnterCheckNoise(heard.Position, loud);
    }

    private void EnterListen(Vector3 point, bool thenCheck, bool loud)
    {
        CancelAction();
        Stop();
        agent.updateRotation = false;
        listenPoint = point; listenThenCheck = thenCheck; listenLoud = loud;
        listenUntil = Time.time + (thenCheck ? tuning.listenSeconds * 0.5f : tuning.listenSeconds);
        Enter(GrandpaState.Listen);
    }

    private void TickListen()
    {
        if (TrySpot(out PlayerAvatar seen)) { EnterNotice(seen); return; }
        Face(listenPoint, 240f);
        if (Time.time < listenUntil) return;
        if (listenThenCheck) EnterCheckNoise(listenPoint, listenLoud);
        else EnterPatrol();
    }

    private void EnterCheckNoise(Vector3 point, bool loud)
    {
        CancelAction();
        target = null;
        noiseLoud = loud;
        lastKnown = point;
        agent.stoppingDistance = 0.3f;
        Enter(GrandpaState.CheckNoise);
        Go(ApproachPoint(point, out _), loud ? ChaseSpeed : tuning.investigateSpeed, true);
    }

    private void TickCheckNoise()
    {
        if (TrySpot(out PlayerAvatar seen)) { EnterNotice(seen); return; }
        if (Arrived(1f) || Unreachable || Time.time - stateSince > tuning.checkNoiseTimeout) EnterSearch();
    }

    private bool TrySpotTrace(out HouseTrace seen)
    {
        seen = null;
        if (traces == null || Time.time < nextTraceLook) return false;
        nextTraceLook = Time.time + 0.25f;
        float best = float.PositiveInfinity;
        Vector3 eye = EyePoint;
        foreach (HouseTrace trace in traces.All)
        {
            if (trace.Noticed) continue;
            Vector3 flat = trace.Position - transform.position;
            if (Mathf.Abs(flat.y) > 2.5f) continue;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance >= best || distance > tuning.traceSightDistance) continue;
            if (distance > tuning.closeAwareness && Vector3.Angle(transform.forward, flat) > tuning.sightAngle * 0.5f) continue;
            if (!ClearLine(eye, trace.Position + Vector3.up * 0.3f)) continue;
            best = distance; seen = trace;
        }
        return seen != null;
    }

    private void EnterInspect(HouseTrace trace)
    {
        trace.Noticed = true;
        inspecting = trace;
        inspectStanding = false;
        agent.stoppingDistance = 0.3f;
        Enter(GrandpaState.Inspect);
        Go(ApproachPoint(trace.Position, out _), tuning.investigateSpeed, true);
    }

    private void TickInspect()
    {
        if (TrySpot(out PlayerAvatar seen)) { EnterNotice(seen); return; }
        if (!inspectStanding)
        {
            if (!Arrived(1.2f) && !Unreachable && Time.time - stateSince <= 10f) return;
            Stop();
            agent.updateRotation = false;
            inspectStanding = true;
            AddAnger(inspecting.Anger);
            PlayAction(AngerEmote());
            inspectUntil = Mathf.Max(actionUntil, Time.time + tuning.inspectSeconds);
            return;
        }
        Face(inspecting.Position, 300f);
        if (Time.time < inspectUntil) return;
        lastKnown = inspecting.Position;
        inspecting = null;
        EnterSearch();
    }

    private void EnterNotice(PlayerAvatar pig)
    {
        Remember(pig);
        AddAnger(tuning.angerPerSighting);
        Stop();
        agent.updateRotation = false;
        PlayAction(GrandpaAction.FistShake);
        Enter(GrandpaState.Notice);
    }

    private void TickNotice()
    {
        if (Eligible(target) && CanSee(target)) Remember(target);
        Face(lastKnown, 360f);
        if (Time.time - stateSince >= tuning.noticeSeconds) EnterChase();
    }

    private void EnterChase()
    {
        CancelAction();
        stuckTime = 0f;
        Enter(GrandpaState.Chase);
        Go(ApproachPoint(target != null ? target.Position : lastKnown, out chaseDirect), ChaseSpeed, false);
        agent.stoppingDistance = chaseDirect ? 1.1f : 0.1f;
    }

    private void TickChase()
    {
        if (!Eligible(target))
        {
            if (TrySpot(out PlayerAvatar other)) Remember(other);
            else { EnterSearch(); return; }
        }
        if (CanSee(target)) Remember(target);
        else if (Time.time - lastSeen <= tuning.trackAfterLost) lastKnown = target.Position;
        else { EnterInvestigate(); return; }

        if (attack == AttackKind.None && TrySpot(out PlayerAvatar nearer) && nearer != target &&
            FlatDistance(nearer.Position, transform.position) < FlatDistance(target.Position, transform.position) * 0.6f)
            Remember(nearer);

        chaseTime += Time.deltaTime;
        if (chaseTime >= tuning.chaseStaminaSeconds && attack == AttackKind.None && !IsDown(target)) { EnterWinded(); return; }

        agent.speed = ChaseSpeed;
        Follow(target.Position);

        float distance = FlatDistance(target.Position, transform.position);
        bool standing = !agent.pathPending && agent.velocity.sqrMagnitude < 0.09f;
        bool outOfHands = distance > tuning.catchRange || Mathf.Abs(target.Position.y - transform.position.y) > 1.6f;
        bool cornered = outOfHands && (standing || !chaseDirect && FlatDistance(destination, transform.position) < 0.8f);
        if (cornered && attack == AttackKind.None)
        {
            HidingSpot den = Den(target);
            if (den != null && (!checkedAt.TryGetValue(den, out float checkedTime) || Time.time - checkedTime >= tuning.hideRecheckSeconds))
            {
                EnterCheckHide(den);
                return;
            }
            Face(target.Position, 360f);
        }
        stuckTime = cornered ? stuckTime + Time.deltaTime : 0f;
        if (stuckTime >= tuning.stuckSeconds && attack == AttackKind.None)
        {
            Ignore(target, 6f);
            AddAnger(tuning.angerPerEscape);
            EnterGiveUp();
            return;
        }
        TryStartAttack(distance, cornered && stuckTime >= 0.25f);
    }

    private void EnterInvestigate()
    {
        Enter(GrandpaState.Investigate);
        agent.stoppingDistance = 0.3f;
        Go(ApproachPoint(lastKnown, out _), ChaseSpeed, true);
    }

    private void TickInvestigate()
    {
        if (TrySpot(out PlayerAvatar seen)) { Remember(seen); EnterChase(); return; }
        chaseTime += Time.deltaTime;
        if (Arrived(1f) || Time.time - stateSince > 6f) EnterSearch();
    }

    private void EnterSearch()
    {
        agent.stoppingDistance = 0.3f;
        agent.updateRotation = true;
        hasDestination = false;
        lookUntil = 0f;
        searchEnds = Time.time + tuning.searchDuration;
        QueueHideChecks();
        Enter(GrandpaState.Search);
    }

    private void QueueHideChecks()
    {
        hideQueue.Clear();
        foreach (HidingSpot spot in HidingSpot.All)
        {
            if (spot == null || spot.gameObject.scene != gameObject.scene) continue;
            if (Mathf.Abs(spot.Center.y - lastKnown.y) > 2.5f) continue;
            if (FlatDistance(spot.Center, lastKnown) > tuning.hideCheckRadius) continue;
            if (checkedAt.TryGetValue(spot, out float at) && Time.time - at < tuning.hideRecheckSeconds) continue;
            hideQueue.Add(spot);
        }
        Vector3 origin = lastKnown;
        hideQueue.Sort((a, b) => FlatDistance(a.Center, origin).CompareTo(FlatDistance(b.Center, origin)));
        if (hideQueue.Count > tuning.hideChecksPerSearch)
            hideQueue.RemoveRange(tuning.hideChecksPerSearch, hideQueue.Count - tuning.hideChecksPerSearch);
    }

    private void TickSearch()
    {
        if (TrySpot(out PlayerAvatar seen)) { Remember(seen); EnterChase(); return; }
        if (hideQueue.Count > 0)
        {
            HidingSpot next = hideQueue[0];
            hideQueue.RemoveAt(0);
            if (next != null) { EnterCheckHide(next); return; }
        }
        if (Time.time >= searchEnds) { EnterGiveUp(); return; }
        if (!hasDestination)
        {
            if (lookUntil > 0f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, lookYaw, 0f), 140f * Time.deltaTime);
                if (Time.time < lookUntil) return;
                lookUntil = 0f;
            }
            if (RandomPointNear(lastKnown, tuning.searchRadius, out Vector3 point)) Go(point, tuning.investigateSpeed, true);
            else searchEnds = 0f;
            return;
        }
        if (Arrived(0.5f) || Unreachable)
        {
            Stop();
            lookUntil = Time.time + tuning.lookAroundTime;
            lookYaw = transform.eulerAngles.y + Random.Range(70f, 160f) * (Random.value < 0.5f ? -1f : 1f);
        }
    }

    private void EnterCheckHide(HidingSpot spot)
    {
        checking = spot;
        checkStanding = false;
        agent.stoppingDistance = 0.3f;
        Enter(GrandpaState.CheckHide);
        Go(ApproachPoint(spot.CheckPosition, out _), tuning.investigateSpeed, true);
    }

    private void TickCheckHide()
    {
        if (checking == null) { ReturnToSearch(); return; }
        if (TrySpot(out PlayerAvatar seen))
        {
            Remember(seen);
            if (!checking.Holds(seen)) { EnterChase(); return; }
        }
        if (!checkStanding)
        {
            if (!Arrived(0.6f) && !Unreachable && Time.time - stateSince <= 10f) return;
            if (FlatDistance(transform.position, checking.CheckPosition) > 2f) { ReturnToSearch(); return; }
            Stop();
            agent.updateRotation = false;
            checkStanding = true;
            HouseDoors doors = HouseDoors.ForScene(gameObject.scene);
            if (doors != null) doors.Open(checking);
            anim.SetGait(GrandpaGait.Crouch);
            checkUntil = Time.time + tuning.hideCheckSeconds;
            return;
        }
        Face(checking.Center, 300f);
        if (Time.time < checkUntil) return;
        checkedAt[checking] = Time.time;

        PlayerAvatar found = null;
        float nearest = float.PositiveInfinity;
        foreach (PlayerAvatar pig in pigs)
        {
            if (!Eligible(pig) || !checking.Holds(pig)) continue;
            exposed[pig] = checking;
            float distance = FlatDistance(pig.Position, transform.position);
            if (distance < nearest) { nearest = distance; found = pig; }
        }
        if (found == null) { ReturnToSearch(); return; }

        Remember(found);
        AddAnger(tuning.angerPerSighting);
        if (CanPull(found))
        {
            pullTarget = found;
            StartStanding(AttackKind.Catch);
        }
        else EnterChase();
    }

    private static HidingSpot Den(PlayerAvatar pig)
    {
        foreach (HidingSpot spot in HidingSpot.All)
            if (spot != null && spot.Holds(pig)) return spot;
        return null;
    }

    private bool CanPull(PlayerAvatar pig) => checking != null && Eligible(pig) && checking.Holds(pig) &&
        Mathf.Abs(pig.Position.y - transform.position.y) <= 1.6f &&
        FlatDistance(pig.Position, transform.position) <= tuning.hidePullReach;

    private void ReturnToSearch()
    {
        checking = null;
        agent.updateRotation = true;
        hasDestination = false;
        lookUntil = 0f;
        if (hideQueue.Count == 0) searchEnds = Time.time + tuning.searchDuration * 0.5f;
        Enter(GrandpaState.Search);
    }

    private void EnterGiveUp()
    {
        Stop();
        if (target != null) exposed.Remove(target);
        target = null;
        PlayAction(AngerEmote());
        Enter(GrandpaState.GiveUp);
    }

    private void TickGiveUp()
    {
        if (TrySpot(out PlayerAvatar seen)) { Remember(seen); EnterChase(); return; }
        if (Time.time >= actionUntil) EnterPatrol();
    }

    private void EnterWinded()
    {
        Stop();
        chaseTime = 0f;
        windedRecovering = false;
        windedUntil = Time.time + tuning.windedSeconds;
        anim.Play(GrandpaAction.BreathIn);
        Enter(GrandpaState.Winded);
    }

    private void TickWinded()
    {
        if (Eligible(target) && CanSee(target)) Remember(target);
        if (!windedRecovering)
        {
            if (Time.time < windedUntil) return;
            windedRecovering = true;
            PlayAction(GrandpaAction.BreathOut);
            return;
        }
        if (Time.time >= actionUntil) ResumeHunt();
    }

    private void ResumeHunt()
    {
        agent.updateRotation = true;
        if (Eligible(target) && Time.time - lastSeen <= 1.5f) { EnterChase(); return; }
        if (TrySpot(out PlayerAvatar seen)) { Remember(seen); EnterChase(); return; }
        if (target != null || Time.time - lastSeen <= 6f) EnterSearch();
        else EnterPatrol();
    }

    private bool Facing(Vector3 point, float fullAngle)
    {
        Vector3 direction = point - transform.position; direction.y = 0f;
        return direction.sqrMagnitude < 0.04f || Vector3.Angle(transform.forward, direction) <= fullAngle * 0.5f;
    }

    private void TryStartAttack(float distance, bool cornered)
    {
        if (attack != AttackKind.None) return;
        if (Mathf.Abs(target.Position.y - transform.position.y) > 1.6f) return;
        bool down = IsDown(target);
        if (distance <= tuning.catchRange && (down || Time.time >= nextAttackAt)) { StartStanding(AttackKind.Catch); return; }
        if (down || Time.time < nextAttackAt) return;
        if (distance <= tuning.sweepRange && HouseNoise.GroundSpeed(target) >= 1f && Facing(target.Position, 150f)) { StartSweep(); return; }
        if (cornered && distance <= tuning.chopRange && Facing(target.Position, 40f)) StartStanding(AttackKind.Chop);
    }

    private void StartSweep()
    {
        attack = AttackKind.Sweep;
        attackSince = Time.time; attackResolved = false;
        attackEnds = Time.time + anim.Length(GrandpaAction.MeleeSweep);
        anim.Play(GrandpaAction.MeleeSweep);
    }

    private void TickSweep()
    {
        if (!attackResolved && Time.time - attackSince >= tuning.sweepHitTime)
        {
            attackResolved = true;
            StrikePigs(tuning.sweepReach, tuning.sweepArc);
        }
        if (Time.time < attackEnds) return;
        attack = AttackKind.None;
        nextAttackAt = Time.time + tuning.attackCooldown;
    }

    private void StartStanding(AttackKind kind)
    {
        attack = kind;
        attackSince = Time.time; attackResolved = false; grabbed = false;
        Stop();
        agent.updateRotation = false;
        GrandpaAction action = kind == AttackKind.Catch ? GrandpaAction.Catch : GrandpaAction.MeleeChop;
        attackEnds = Time.time + anim.Length(action);
        PlayAction(action);
        Enter(GrandpaState.Attack);
    }

    private void TickStandingAttack()
    {
        float elapsed = Time.time - attackSince;
        if (!attackResolved)
        {
            if (Eligible(target))
            {
                if (CanSee(target)) Remember(target);
                Face(target.Position, 300f);
            }
            if (attack == AttackKind.Catch && elapsed >= tuning.catchDecisionTime)
            {
                attackResolved = true;
                PlayerAvatar pig = pullTarget != null && CanPull(pullTarget) ? pullTarget : PigInReach(tuning.catchReach, tuning.catchArc);
                pullTarget = null;
                PigCapture capture = pig != null ? pig.GetComponent<PigCapture>() : null;
                if (capture != null && capture.TryHold(anim))
                {
                    grabbed = true; carried = capture;
                    anim.SetGait(GrandpaGait.Carry);
                }
                else
                {
                    AddAnger(tuning.angerPerEscape);
                    PlayAction(GrandpaAction.CatchMiss, tuning.catchDecisionTime);
                    attackEnds = actionUntil;
                }
            }
            else if (attack == AttackKind.Chop && elapsed >= tuning.chopHitTime)
            {
                attackResolved = true;
                StrikePigs(tuning.chopReach, tuning.chopArc);
            }
        }
        if (Time.time < attackEnds) return;
        attack = AttackKind.None;
        checking = null;
        nextAttackAt = Time.time + tuning.attackCooldown;
        if (grabbed && carried != null && carried.IsHeld) EnterCarry();
        else { carried = null; ResumeHunt(); }
    }

    private bool Reachable(PlayerAvatar pig, float reach, float fullArc)
    {
        if (!Eligible(pig) || Mathf.Abs(pig.Position.y - transform.position.y) > 1.6f) return false;
        if (FlatDistance(pig.Position, transform.position) > reach || !Facing(pig.Position, fullArc)) return false;
        return ClearLine(transform.position + Vector3.up * 1f, pig.Position + Vector3.up * 0.5f);
    }

    private PlayerAvatar PigInReach(float reach, float fullArc)
    {
        if (target != null && Reachable(target, reach, fullArc)) return target;
        PlayerAvatar best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (PlayerAvatar pig in pigs)
        {
            if (!Reachable(pig, reach, fullArc)) continue;
            float distance = FlatDistance(pig.Position, transform.position);
            if (distance < bestDistance) { bestDistance = distance; best = pig; }
        }
        return best;
    }

    private void StrikePigs(float reach, float fullArc)
    {
        foreach (PlayerAvatar pig in pigs)
        {
            if (!Reachable(pig, reach, fullArc)) continue;
            Vector3 push = pig.Position - transform.position; push.y = 0f;
            pig.GetComponent<PlayerKnockdown>()?.TryFall(push.sqrMagnitude > 0.01f ? push.normalized : transform.forward);
        }
    }

    private void EnterCarry()
    {
        target = null; chaseTime = 0f;
        anim.SetGait(GrandpaGait.Carry);
        agent.stoppingDistance = 0.3f;
        Enter(GrandpaState.Carry);
        if (!PickPlace()) { EnterRelease(); return; }
        Go(placeTarget.StandPosition, tuning.carrySpeed, true);
    }

    private bool PickPlace()
    {
        placeTarget = null;
        placeSlot = -1;
        if (executions == null) return false;
        float bestLength = float.PositiveInfinity;
        for (int i = 0; i < executions.Count; i++)
        {
            ExecutionPoint point = executions.Point(i);
            if (point == null) continue;
            int slot = point.FreeSlot();
            if (slot < 0) continue;
            if (!agent.CalculatePath(point.StandPosition, scratchPath) || scratchPath.status != NavMeshPathStatus.PathComplete) continue;
            float length = PathLength(scratchPath);
            if (length >= bestLength) continue;
            bestLength = length;
            placeTarget = point;
            placeSlot = slot;
        }
        return placeTarget != null;
    }

    private void TickCarry()
    {
        if (carried == null || !carried.InHands)
        {
            carried = null;
            placeTarget = null;
            anim.SetGait(GrandpaGait.Normal);
            EnterPatrol();
            return;
        }
        bool late = Time.time - stateSince > tuning.carryTimeout;
        if (placeTarget != null && !late && Arrived(0.6f) &&
            FlatDistance(transform.position, placeTarget.StandPosition) <= PlaceStandTolerance)
        {
            EnterPlace();
            return;
        }
        if (Arrived(0.6f) || Unreachable || late) EnterRelease();
    }

    private void EnterPlace()
    {
        Stop();
        agent.updateRotation = false;
        releaseDone = false;
        PlayAction(placeTarget.PlaceAction);
        Enter(GrandpaState.Release);
    }

    private void EnterRelease()
    {
        placeTarget = null;
        Stop();
        releaseDone = false;
        PlayAction(GrandpaAction.ReleaseFloor);
        Enter(GrandpaState.Release);
    }

    private void TickRelease()
    {
        float moment = tuning.releaseFloorTime;
        if (placeTarget != null)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, placeTarget.StandRotation, 360f * Time.deltaTime);
            if (!releaseDone)
            {
                Vector3 step = placeTarget.StandPosition - transform.position;
                step.y = 0f;
                agent.Move(Vector3.ClampMagnitude(step, PlaceShuffleSpeed * Time.deltaTime));
            }
            moment = placeTarget.PlaceAction == GrandpaAction.ReleaseFire ? tuning.releaseFireTime : tuning.releaseTableTime;
        }
        if (!releaseDone && Time.time - stateSince >= moment)
        {
            releaseDone = true;
            if (placeTarget != null && carried != null && carried.InHands && placeTarget.Occupant(placeSlot) == null)
            {
                carried.PutOn(executions, placeTarget, placeSlot);
                carried = null;
            }
            else
            {
                DropCarried(tuning.afterReleaseIgnoreSeconds);
                placeTarget = null;
            }
            anim.SetGait(GrandpaGait.Normal);
        }
        if (Time.time < actionUntil) return;
        if (placeTarget != null) EnterGloat();
        else EnterPatrol();
    }

    private void EnterGloat()
    {
        gloatPoint = placeTarget.LookPosition;
        placeTarget = null;
        PlayAction(GrandpaAction.Happy);
        gloatUntil = Time.time + tuning.executionWatchSeconds;
        Enter(GrandpaState.Gloat);
    }

    private void TickGloat()
    {
        if (TrySpot(out PlayerAvatar seen))
        {
            CancelAction();
            EnterNotice(seen);
            return;
        }
        Face(gloatPoint, 240f);
        if (Time.time < gloatUntil) return;
        CancelAction();
        EnterPatrol();
    }

    private bool Hurrying => State == GrandpaState.Chase || State == GrandpaState.Investigate || State == GrandpaState.Search ||
        State == GrandpaState.CheckNoise || State == GrandpaState.CheckHide || State == GrandpaState.Carry;

    private bool StepOnTrap()
    {
        if (traps == null || !Hurrying) return false;
        Vector3 velocity = agent.velocity;
        velocity.y = 0f;
        if (velocity.magnitude < tuning.trapFallSpeed) return false;
        int trap = traps.Under(transform.position, tuning.trapFootReach.x);
        if (trap < 0) return false;
        Fall(trap);
        return true;
    }

    private void Fall(int trap)
    {
        bool tripped = traps.Kind(trap) == FoodSpill.Peas;
        traps.Spring(trap);
        if (carried != null && carried.InHands)
        {
            var pig = carried.GetComponent<PlayerAvatar>();
            DropCarried(tuning.rescueImmunitySeconds);
            if (pig != null) lastKnown = pig.Position;
        }
        carried = null;
        placeTarget = null; pullTarget = null; checking = null; inspecting = null;
        if (attack == AttackKind.Sweep) anim.Play(GrandpaAction.None);
        attack = AttackKind.None;
        anim.SetGait(GrandpaGait.Normal);
        AddAnger(tuning.angerPerFall);
        Stop();
        agent.updateRotation = false;
        GrandpaAction fall = tripped ? GrandpaAction.TripFall : GrandpaAction.SlipFall;
        PlayAction(fall);
        float length = anim.Length(fall);
        fallUntil = Time.time + (length > 0f ? length * tuning.trapRiseShare : FallWithoutClip);
        Enter(tripped ? GrandpaState.Tripped : GrandpaState.Slipped);
    }

    private void TickFallen()
    {
        if (Time.time < fallUntil) return;
        agent.updateRotation = true;
        if (TrySpot(out PlayerAvatar seen)) { Remember(seen); EnterChase(); return; }
        EnterSearch();
    }

    private bool TrySpotTrap(out int seen)
    {
        seen = -1;
        if (traps == null || Time.time < nextTrapLook) return false;
        nextTrapLook = Time.time + TrapLookInterval;
        float best = float.PositiveInfinity;
        Vector3 eye = EyePoint;
        for (int i = 0; i < traps.Count; i++)
        {
            if (!traps.Laid(i) || traps.Known(i)) continue;
            Vector3 place = traps.Position(i);
            Vector3 flat = place - transform.position;
            if (Mathf.Abs(flat.y) > 2.5f) continue;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance >= best || distance > tuning.trapSightDistance) continue;
            if (distance > tuning.closeAwareness && Vector3.Angle(transform.forward, flat) > tuning.sightAngle * 0.5f) continue;
            if (!ClearLine(eye, place + Vector3.up * 0.15f)) continue;
            best = distance; seen = i;
        }
        return seen >= 0;
    }

    private void EnterScold(int trap)
    {
        traps.Notice(trap);
        scoldPoint = traps.Position(trap);
        AddAnger(tuning.angerPerTrap);
        Stop();
        agent.updateRotation = false;
        PlayAction(AngerEmote());
        scoldUntil = Mathf.Max(actionUntil, Time.time + tuning.trapScoldSeconds);
        Enter(GrandpaState.Scold);
    }

    private void TickScold()
    {
        if (TrySpot(out PlayerAvatar seen))
        {
            CancelAction();
            EnterNotice(seen);
            return;
        }
        Face(scoldPoint, 300f);
        if (Time.time >= scoldUntil) EnterPatrol();
    }

    private bool Sidestep()
    {
        if (traps == null || Time.time < nextSidestep || agent.pathPending || !agent.hasPath) return false;
        nextSidestep = Time.time + SidestepInterval;
        Vector3 from = transform.position;
        Vector3 ahead = agent.steeringTarget - from;
        ahead.y = 0f;
        float length = ahead.magnitude;
        if (length < 0.3f) return false;
        Vector3 heading = ahead / length;
        Vector3 right = Vector3.Cross(Vector3.up, heading);
        length = Mathf.Min(length, tuning.trapLookAhead);
        for (int i = 0; i < traps.Count; i++)
        {
            if (!traps.Laid(i) || !traps.Known(i) || sidestepped.Contains(i)) continue;
            Vector3 place = traps.Position(i);
            Vector3 offset = place - from;
            if (Mathf.Abs(offset.y) > 1.2f) continue;
            offset.y = 0f;
            float keep = traps.Radius(i) + tuning.trapFootReach.x;
            float along = Vector3.Dot(offset, heading);
            if (along < 0f || (offset - heading * Mathf.Min(along, length)).magnitude > keep) continue;
            sidestepped.Add(i);
            float clear = traps.Radius(i) + agent.radius + tuning.trapSidestepGap;
            float side = Vector3.Dot(offset, right) >= 0f ? -1f : 1f;
            for (int attempt = 0; attempt < 2; attempt++, side = -side)
            {
                if (!Walkable(place + right * (side * clear), out Vector3 point)) continue;
                sidestepResume = destination;
                sidestepping = true;
                sidestepSince = Time.time;
                Go(point, tuning.patrolSpeed, false);
                return true;
            }
        }
        return false;
    }

    private bool Walkable(Vector3 candidate, out Vector3 point)
    {
        point = candidate;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 0.3f, filter) ||
            Mathf.Abs(hit.position.y - transform.position.y) > 1f || agent.Raycast(hit.position, out _)) return false;
        if (!NavMesh.CalculatePath(hit.position, destination, filter, scratchPath) ||
            scratchPath.status != NavMeshPathStatus.PathComplete) return false;
        point = hit.position;
        return true;
    }

    public void LoseCarried(bool sneezing)
    {
        if (!HasAuthority || carried == null || !carried.InHands) return;
        var pig = carried.GetComponent<PlayerAvatar>();
        DropCarried(tuning.rescueImmunitySeconds);
        placeTarget = null;
        attack = AttackKind.None;
        anim.SetGait(GrandpaGait.Normal);
        AddAnger(tuning.angerPerEscape);
        if (pig != null) lastKnown = pig.Position;
        Stop();
        agent.updateRotation = false;
        if (sneezing)
        {
            windedRecovering = false;
            windedUntil = Time.time + tuning.pepperStunSeconds;
            anim.Play(GrandpaAction.BreathIn);
            Enter(GrandpaState.Sneeze);
            return;
        }
        PlayAction(GrandpaAction.CatchMiss, tuning.catchDecisionTime);
        fumbleUntil = Mathf.Max(actionUntil, Time.time + tuning.fumbleSeconds);
        Enter(GrandpaState.Fumble);
    }

    private void TickFumble()
    {
        if (Time.time >= fumbleUntil) EnterSearch();
    }

    private void TickSneeze()
    {
        if (!windedRecovering)
        {
            if (Time.time < windedUntil) return;
            windedRecovering = true;
            PlayAction(GrandpaAction.BreathOut);
            return;
        }
        if (Time.time >= actionUntil) EnterSearch();
    }

    private void DropCarried(float ignoreSeconds)
    {
        if (carried == null) return;
        if (carried.IsHeld)
        {
            var pig = carried.GetComponent<PlayerAvatar>();
            carried.Release(FloorPointNear(carried.HeldBodyPosition, carried.transform));
            if (ignoreSeconds > 0f) Ignore(pig, ignoreSeconds);
        }
        carried = null;
    }

    private Vector3 FloorPointNear(Vector3 near, Transform pig)
    {
        Transform socket = anim.PigSocket;
        Vector3[] candidates = { near, socket != null ? socket.position : transform.position,
            transform.position + transform.forward * 1.4f, transform.position - transform.forward * 1.4f };
        PhysicsScene physics = gameObject.scene.GetPhysicsScene();
        var capsule = pig.GetComponent<CharacterController>();
        var motor = pig.GetComponent<GrayboxPlayerController>();
        float radius = capsule != null ? capsule.radius : .38f;
        float halfHeight = motor != null ? motor.StandingCapsuleHeight * .5f : .94f;
        float halfSpan = Mathf.Max(0f, halfHeight - radius);
        foreach (Vector3 candidate in candidates)
        {
            Vector3 start = new Vector3(candidate.x, Mathf.Max(candidate.y, transform.position.y) + 0.6f, candidate.z);
            int count = physics.Raycast(start, Vector3.down, hits, 5f, sightBlockers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Vector3 floor = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Collider collider = hits[i].collider;
                if (Transparent(collider) || collider.transform.IsChildOf(pig) || hits[i].distance >= nearest) continue;
                nearest = hits[i].distance; floor = hits[i].point;
            }
            if (float.IsPositiveInfinity(nearest)) continue;
            Vector3 landing = floor + Vector3.up * .06f;
            Vector3 center = motor != null ? motor.CapsuleCenterAt(landing) : landing + Vector3.up * halfHeight;
            int blocking = physics.OverlapCapsule(center - Vector3.up * halfSpan, center + Vector3.up * halfSpan,
                radius, overlaps, sightBlockers, QueryTriggerInteraction.Ignore);
            bool free = true;
            for (int i = 0; i < blocking; i++)
                if (!Transparent(overlaps[i]) && !overlaps[i].transform.IsChildOf(pig)) { free = false; break; }
            if (free) return landing;
        }
        return transform.position;
    }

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
