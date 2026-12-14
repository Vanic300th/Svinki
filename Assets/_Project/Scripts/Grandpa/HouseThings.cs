using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class HouseThings : NetworkBehaviour
{
    private sealed class Walker
    {
        public Transform Root;
        public Collider[] Own;
        public PlayerAvatar Pig;
        public CharacterController Controller;
        public CapsuleCollider Capsule;
        public Vector3 Before;
        public Vector3 Velocity;
        public Vector3 Moved;
        public float MovedFor;
        public bool Seen;
        public readonly HashSet<Collider> Floors = new HashSet<Collider>();
    }

    private const float SendInterval = 0.1f;
    private const int PosesPerMessage = 24;
    private const float ReachBeyondBody = 0.08f;
    private const float TeleportStep = 1.5f;
    private const float LookAhead = 0.06f;
    private const float SmallestMass = 0.3f;
    private const float ChairMass = 25f;
    private const float KickLift = 0.12f;
    private const float KickSpin = 0.6f;
    private const float KickAside = 0.5f;
    private const float ShoveHeight = 1.3f;
    private const float ShoveCooldown = 0.6f;
    private const float PigShoveSpeedShare = 0.9f;
    private const float GrandpaShoveSpeedShare = 0.8f;
    private const int BurstPieces = 6;
    private const float BreakLift = 0.6f;
    private const float BreakSpin = 6f;
    private const float LegReach = 0.1f;
    private const float ToppleSpin = 0.36f;
    private const float ToppleSeconds = 0.8f;
    private const float ToucherMemory = 5f;
    private const float SettleSeconds = 1f;
    private const float FollowSharpness = 15f;
    private const float ArrivedDistance = 0.002f;
    private const float ArrivedDegrees = 0.2f;
    private const float MovedDistance = 0.01f;
    private const float MovedDegrees = 1f;
    private const float StandTolerance = 0.12f;
    private const float StandLookBelow = 0.75f;
    private const float SolidReach = 0.6f;
    private const float InsideSkins = 1.5f;
    private const float SupportWidth = 0.9f;
    private const float VelocityWindow = 0.15f;
    private const float UnsettleSpeed = 0.3f;
    private const float UnsettleInterval = 0.5f;

    [SerializeField] private HouseThing[] things = new HouseThing[0];

    private readonly Dictionary<Rigidbody, int> byBody = new Dictionary<Rigidbody, int>();
    private readonly Dictionary<Transform, Walker> walkers = new Dictionary<Transform, Walker>();
    private readonly List<Walker> walking = new List<Walker>();
    private readonly List<Transform> gone = new List<Transform>();
    private readonly List<PlayerAvatar> pigs = new List<PlayerAvatar>();
    private readonly List<int> following = new List<int>();
    private readonly List<int> batch = new List<int>();
    private readonly Collider[] touched = new Collider[96];
    private readonly Collider[] below = new Collider[48];
    private readonly HashSet<Collider> floorsNow = new HashSet<Collider>();
    private readonly HashSet<Collider> inside = new HashSet<Collider>();
    private readonly List<Collider> floorsGone = new List<Collider>();
    private readonly SceneSearch<GrandpaBrain> grandpaSearch = new SceneSearch<GrandpaBrain>();
    private GrandpaTuning tuning;
    private GrandpaBrain grandpa;
    private bool simulating;
    private bool charging;
    private float startedAt;
    private float nextSend;
    private int stamp;
    private uint sequence;
    private uint[] heard;
    private int[] stamps;
    private List<int>[] pieces;
    private bool[] moving;
    private bool[] displaced;
    private bool[] traced;
    private bool[] shattered;
    private bool[] settling;
    private bool[] followed;
    private bool[] byGrandpa;
    private bool[] announced;
    private float[] quietUntil;
    private float[] shoveAt;
    private float[] breakAt;
    private float[] touchedAt;
    private float[] unsettleAt;
    private PlayerAvatar[] toucher;
    private Vector3[] wantedPosition;
    private Quaternion[] wantedRotation;

    public int Count => things.Length;
    public int MovingCount { get; private set; }

    private bool OfflineMode => NetworkLobby.Instance == null || NetworkLobby.Instance.Offline;
    private bool Networked => NetworkObject != null && IsServerInitialized;
    private bool Driving => OfflineMode || Networked;

    public static HouseThings ForScene(Scene scene) => SceneRegistry<HouseThings>.ForScene(scene);

    public HouseThing Thing(int index) => index >= 0 && index < things.Length ? things[index] : null;

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        int count = things.Length;
        stamps = new int[count];
        heard = new uint[count];
        pieces = new List<int>[count];
        moving = new bool[count];
        displaced = new bool[count];
        traced = new bool[count];
        shattered = new bool[count];
        settling = new bool[count];
        followed = new bool[count];
        byGrandpa = new bool[count];
        announced = new bool[count];
        hauled = new bool[count];
        quietUntil = new float[count];
        shoveAt = new float[count];
        breakAt = new float[count];
        touchedAt = new float[count];
        unsettleAt = new float[count];
        toucher = new PlayerAvatar[count];
        wantedPosition = new Vector3[count];
        wantedRotation = new Quaternion[count];
        for (int i = 0; i < count; i++)
        {
            if (things[i] == null) continue;
            things[i].Bind(this, i);
            if (things[i].Body != null) byBody[things[i].Body] = i;
        }
        for (int i = 0; i < count; i++)
        {
            HouseThing thing = things[i];
            if (thing == null || !thing.Piece || thing.Core == null || thing.Core.Index < 0) continue;
            int core = thing.Core.Index;
            if (pieces[core] == null) pieces[core] = new List<int>();
            pieces[core].Add(i);
            thing.FindLeg(LegReach);
        }
    }

    private void OnEnable() => SceneRegistry<HouseThings>.Add(this);
    private void OnDisable() => SceneRegistry<HouseThings>.Remove(this);

    public override void OnSpawnServer(NetworkConnection connection)
    {
        base.OnSpawnServer(connection);
        batch.Clear();
        for (int i = 0; i < things.Length; i++)
        {
            if (!displaced[i] || things[i] == null || things[i].Body == null) continue;
            batch.Add(i);
            if (batch.Count == PosesPerMessage) SendSnapshot(connection);
        }
        if (batch.Count > 0) SendSnapshot(connection);
    }

    private void Update()
    {
        FindWalkers();
        foreach (Walker walker in walking)
        {
            Track(walker, Time.deltaTime);
            StandOn(walker);
        }
        if (!Driving) Follow(Time.deltaTime);
    }

    private void FixedUpdate()
    {
        if (!Driving)
        {
            Carry(Time.fixedDeltaTime);
            return;
        }
        if (!simulating) Begin();
        foreach (Walker walker in walking) Push(walker);
        Carry(Time.fixedDeltaTime);
        Watch();
        MakeWay(grandpa != null && grandpa.State == GrandpaState.Chase);
        ClearHauled(grandpa != null && grandpa.Hunting);
        if (!Networked) return;
        SendCarried();
        if (Time.time < nextSend) return;
        nextSend = Time.time + SendInterval;
        SendMoving();
    }

    private void Begin()
    {
        simulating = true;
        startedAt = Time.time;
        foreach (HouseThing thing in things)
        {
            if (thing == null || thing.Body == null || thing.Hung) continue;
            thing.Body.isKinematic = false;
            thing.Body.interpolation = RigidbodyInterpolation.Interpolate;
            thing.Body.Sleep();
        }
    }

    private void FindWalkers()
    {
        foreach (Walker walker in walking) walker.Seen = false;
        PlayerRegistry.GetPlayers(gameObject.scene, pigs);
        foreach (PlayerAvatar pig in pigs)
        {
            if (pig == null) continue;
            Walker walker = Meet(pig.transform);
            walker.Pig = pig;
            if (walker.Controller == null) walker.Controller = pig.GetComponent<CharacterController>();
        }
        grandpa = grandpaSearch.Find(gameObject.scene);
        if (grandpa != null)
        {
            Walker walker = Meet(grandpa.transform);
            if (walker.Capsule == null) walker.Capsule = grandpa.GetComponent<CapsuleCollider>();
        }
        gone.Clear();
        foreach (Walker walker in walking)
            if (!walker.Seen || walker.Root == null) gone.Add(walker.Root);
        if (gone.Count == 0) return;
        walking.RemoveAll(walker => !walker.Seen || walker.Root == null);
        foreach (Transform root in gone)
            if (!ReferenceEquals(root, null)) walkers.Remove(root);
    }

    private Walker Meet(Transform root)
    {
        if (!walkers.TryGetValue(root, out Walker walker))
        {
            walker = new Walker { Root = root, Before = root.position, Own = root.GetComponentsInChildren<Collider>(true) };
            walkers[root] = walker;
            walking.Add(walker);
            foreach (HouseThing thing in things)
                if (thing != null && (thing.Unsteady ||
                    thing.Weight == HouseThingWeight.Light && (!thing.Attached || thing.Core.Weight == HouseThingWeight.Light)))
                    PassThrough(walker, thing);
        }
        walker.Seen = true;
        return walker;
    }

    private static void PassThrough(Walker walker, HouseThing thing)
    {
        foreach (Collider shape in thing.Shapes)
        {
            if (!shape.enabled) continue;
            foreach (Collider part in walker.Own)
                if (part != null && part.enabled && !part.isTrigger) Physics.IgnoreCollision(part, shape, true);
        }
    }

    private void GiveWay(HouseThing whole)
    {
        GripOn(whole)?.GiveWay();
        foreach (Walker walker in walking) PassThrough(walker, whole);
    }

    private bool Sturdy(HouseThing thing)
    {
        if (thing == null || thing.Weight != HouseThingWeight.Light && !thing.Unsteady || thing.Hung ||
            thing.Piece && !thing.Attached) return false;
        HouseThing whole = thing.Attached && thing.Core != null ? thing.Core : thing;
        return whole.Mass >= tuning.thingSturdyMass;
    }

    private void StandOn(Walker walker)
    {
        CharacterController body = walker.Controller;
        if (walker.Pig == null || !walker.Pig.IsLocal || body == null || !body.enabled)
        {
            if (walker.Floors.Count > 0) LeaveFloors(walker, null);
            return;
        }
        PhysicsScene physics = gameObject.scene.GetPhysicsScene();
        float radius = body.radius;
        Vector3 bottom = body.transform.TransformPoint(body.center) - Vector3.up * Mathf.Max(0f, body.height * 0.5f - radius);
        Vector3 top = bottom + Vector3.up * Mathf.Max(0f, body.height - 2f * radius);
        float feet = bottom.y - radius;
        Vector3 velocity = body.velocity;
        velocity.y = 0f;
        bool barging = velocity.magnitude >= tuning.thingBargeSpeed;
        float skin = body.skinWidth * InsideSkins;
        inside.Clear();
        int count = physics.OverlapCapsule(bottom + Vector3.up * skin, top, Mathf.Max(0.01f, radius - skin), below,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++) inside.Add(below[i]);
        count = physics.OverlapCapsule(bottom - Vector3.up * StandLookBelow, top, radius + SolidReach, below,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);
        floorsNow.Clear();
        for (int i = 0; i < count; i++)
        {
            Collider shape = below[i];
            Rigidbody owner = shape.attachedRigidbody;
            if (owner == null || !byBody.TryGetValue(owner, out int index) || !Sturdy(things[index]) || Holds(walker.Pig, index)) continue;
            bool underFeet = shape.bounds.max.y <= feet + StandTolerance;
            if (!underFeet && (barging || inside.Contains(shape))) continue;
            floorsNow.Add(shape);
        }
        LeaveFloors(walker, floorsNow);
        foreach (Collider shape in floorsNow)
            if (walker.Floors.Add(shape)) Physics.IgnoreCollision(body, shape, false);
    }

    private int Support(CharacterController body)
    {
        if (body == null) return -1;
        float radius = body.radius;
        Vector3 bottom = body.transform.TransformPoint(body.center) - Vector3.up * Mathf.Max(0f, body.height * 0.5f - radius);
        if (!gameObject.scene.GetPhysicsScene().SphereCast(bottom, radius * SupportWidth, Vector3.down, out RaycastHit hit,
                StandLookBelow, Physics.AllLayers, QueryTriggerInteraction.Ignore)) return -1;
        Rigidbody owner = hit.collider.attachedRigidbody;
        return owner != null && byBody.TryGetValue(owner, out int index) ? index : -1;
    }

    private void LeaveFloors(Walker walker, HashSet<Collider> kept)
    {
        floorsGone.Clear();
        foreach (Collider shape in walker.Floors)
            if (kept == null || !kept.Contains(shape)) floorsGone.Add(shape);
        foreach (Collider shape in floorsGone)
        {
            walker.Floors.Remove(shape);
            if (shape != null && walker.Controller != null) Physics.IgnoreCollision(walker.Controller, shape, true);
        }
    }

    private static void Track(Walker walker, float deltaTime)
    {
        Vector3 position = walker.Root.position;
        Vector3 step = position - walker.Before;
        walker.Before = position;
        if (step.sqrMagnitude > TeleportStep * TeleportStep)
        {
            walker.Velocity = Vector3.zero;
            walker.Moved = Vector3.zero;
            walker.MovedFor = 0f;
            return;
        }
        CharacterController body = walker.Controller;
        if (walker.Pig != null && walker.Pig.IsLocal && body != null && body.enabled)
        {
            walker.Velocity = step.sqrMagnitude > 0f ? body.velocity : Vector3.zero;
            return;
        }
        walker.Moved += step;
        walker.MovedFor += deltaTime;
        if (walker.MovedFor < VelocityWindow) return;
        walker.Velocity = walker.Moved / walker.MovedFor;
        walker.Moved = Vector3.zero;
        walker.MovedFor = 0f;
    }

    private void Push(Walker walker)
    {
        Vector3 position = walker.Root.position;
        Vector3 centre;
        float radius, height;
        if (walker.Controller != null)
        {
            centre = walker.Root.TransformPoint(walker.Controller.center);
            radius = walker.Controller.radius;
            height = walker.Controller.height;
        }
        else if (walker.Capsule != null)
        {
            centre = walker.Root.TransformPoint(walker.Capsule.center);
            radius = walker.Capsule.radius;
            height = walker.Capsule.height;
        }
        else return;
        Vector3 flat = walker.Velocity;
        flat.y = 0f;
        float speed = flat.magnitude;
        Vector3 probe = centre + flat * LookAhead;
        float half = Mathf.Max(0f, height * 0.5f - radius);
        int count = gameObject.scene.GetPhysicsScene().OverlapCapsule(probe - Vector3.up * half, probe + Vector3.up * half,
            radius + ReachBeyondBody, touched, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        if (count == 0) return;
        float impact = walker.Pig != null ? PigClassPreset.For(walker.Pig).FurnitureImpact : 1f;
        bool ramming = walker.Pig != null && speed * impact >= tuning.thingRamBreakSpeed;
        int support = walker.Pig != null ? Support(walker.Controller) : -1;
        stamp++;
        for (int i = 0; i < count; i++)
        {
            Rigidbody body = touched[i].attachedRigidbody;
            if (body == null || !byBody.TryGetValue(body, out int index) || stamps[index] == stamp || index == support ||
                Holds(walker.Pig, index)) continue;
            stamps[index] = stamp;
            toucher[index] = walker.Pig;
            touchedAt[index] = Time.time;
            byGrandpa[index] = walker.Pig == null;
            HouseThing thing = things[index];
            if (ramming && thing.Breakable) Break(index, centre, walker.Pig, false);
            if (thing.Hung) continue;
            if (thing.Weight == HouseThingWeight.Light) Kick(thing, body, position, flat, speed, impact);
            else if (walker.Pig == null && hauled[index]) Fling(body, position, flat, speed);
            else Shove(index, body, walker, position, flat, speed);
        }
    }

    private void Kick(HouseThing thing, Rigidbody body, Vector3 from, Vector3 flat, float speed, float impact)
    {
        Vector3 away = body.worldCenterOfMass - from;
        away.y = 0f;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward;
        Vector3 direction;
        float wanted;
        if (speed < tuning.thingNudgeSpeed)
        {
            direction = away;
            wanted = tuning.thingNudgeSpeed;
        }
        else
        {
            direction = (flat / speed + away * KickAside).normalized;
            float share = Mathf.Lerp(tuning.thingKickShare, tuning.thingChairKickShare, Mathf.InverseLerp(SmallestMass, ChairMass, thing.Mass));
            wanted = Mathf.Min(speed * share * impact, tuning.thingMaxKickSpeed);
        }
        float along = Vector3.Dot(body.linearVelocity, direction);
        if (along >= wanted) return;
        float gain = wanted - along;
        body.WakeUp();
        body.AddForce(direction * gain + Vector3.up * (gain * KickLift), ForceMode.VelocityChange);
        body.AddTorque(Random.insideUnitSphere * (gain * KickSpin), ForceMode.VelocityChange);
    }

    private void Shove(int index, Rigidbody body, Walker walker, Vector3 from, Vector3 flat, float speed)
    {
        float needed = walker.Pig != null ? tuning.runSpeedThreshold * PigShoveSpeedShare : tuning.chaseSpeed * GrandpaShoveSpeedShare;
        if (speed < needed || Time.time < shoveAt[index]) return;
        shoveAt[index] = Time.time + ShoveCooldown;
        Unsettle(index);
        Vector3 point = body.ClosestPointOnBounds(from + Vector3.up * ShoveHeight);
        body.WakeUp();
        body.AddForceAtPosition(flat / speed * (things[index].Mass * tuning.thingShoveSpeed), point, ForceMode.Impulse);
    }

    private void Break(int index, Vector3 point, PlayerAvatar source, bool grandpaDid)
    {
        List<int> own = pieces[index];
        if (own == null || Time.time < breakAt[index]) return;
        bool burst = things[index].WholeShapes.Length > 0 || own.Count > BurstPieces;
        int nearest = -1;
        float best = float.PositiveInfinity;
        int broken = 0;
        foreach (int part in own)
        {
            if (!things[part].Attached) continue;
            if (burst)
            {
                BreakOff(index, part, point);
                broken++;
                continue;
            }
            float distance = (things[part].Centre - point).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            nearest = part;
        }
        if (nearest >= 0)
        {
            BreakOff(index, nearest, point);
            broken++;
        }
        if (broken == 0) return;
        breakAt[index] = Time.time + tuning.thingBreakCooldown;
        if (grandpaDid) return;
        HouseRound.Note(source, PigFeat.Broke, broken);
        HouseNoise noise = HouseNoise.ForScene(gameObject.scene);
        if (noise != null) noise.Emit(point, tuning.thingBreakLoudness, NoiseKind.Other, source);
        if (shattered[index]) return;
        shattered[index] = true;
        Mess(point, TraceKind.Breakage);
    }

    private void Mess(Vector3 point, TraceKind kind)
    {
        HouseTraces traces = HouseTraces.ForScene(gameObject.scene);
        if (traces == null) return;
        float spacing = tuning.thingTraceSpacing * tuning.thingTraceSpacing;
        foreach (HouseTrace known in traces.All)
            if (!known.Noticed && known.Kind >= kind && (known.Position - point).sqrMagnitude < spacing) return;
        traces.Leave(point, kind);
    }

    private void BreakOff(int core, int part, Vector3 point)
    {
        HouseThing piece = things[part];
        Rigidbody whole = things[core].Body;
        Vector3 centre = piece.Centre;
        Vector3 carried = whole != null ? whole.GetPointVelocity(centre) : Vector3.zero;
        if (!Loosen(part, true)) return;
        Vector3 away = centre - point;
        away.y = 0f;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : Random.onUnitSphere;
        piece.Body.linearVelocity = carried + (away + Vector3.up * BreakLift) * tuning.thingBreakFling;
        piece.Body.angularVelocity = Random.insideUnitSphere * BreakSpin;
        piece.Body.WakeUp();
        moving[part] = true;
        toucher[part] = toucher[core];
        touchedAt[part] = touchedAt[core];
        byGrandpa[part] = byGrandpa[core];
        if (whole == null || whole.isKinematic) return;
        Unsettle(core);
        whole.WakeUp();
        if (!piece.Leg) return;
        Topple(whole, centre, things[core].Bounds.min.y);
        shoveAt[core] = Time.time + ToppleSeconds;
    }

    private static void Topple(Rigidbody body, Vector3 lost, float floor)
    {
        Vector3 toward = lost - body.worldCenterOfMass;
        float height = body.worldCenterOfMass.y - floor;
        toward.y = 0f;
        toward = toward.normalized * ToppleSpin;
        body.AddTorque(Vector3.Cross(Vector3.up, toward), ForceMode.VelocityChange);
        body.AddForce(toward * height, ForceMode.VelocityChange);
    }

    private bool Loosen(int part, bool simulated)
    {
        HouseThing piece = things[part];
        if (!piece.Attached || piece.Core == null) return false;
        piece.BreakOff(simulated);
        byBody[piece.Body] = part;
        List<int> siblings = pieces[piece.Core.Index];
        if (siblings != null)
            foreach (int other in siblings)
                if (other != part)
                    foreach (Collider shape in piece.Shapes)
                        foreach (Collider near in things[other].Shapes)
                            if (shape.enabled && near.enabled) Physics.IgnoreCollision(shape, near, true);
        foreach (Walker walker in walking) PassThrough(walker, piece);
        if (piece.Leg) GiveWay(piece.Core);
        return true;
    }

    private void Watch()
    {
        int awake = 0;
        for (int i = 0; i < things.Length; i++)
        {
            HouseThing thing = things[i];
            if (thing == null || thing.Body == null || thing.Hung) continue;
            bool sleeping = thing.Body.IsSleeping();
            if (!sleeping)
            {
                awake++;
                moving[i] = true;
                if (thing.Body.linearVelocity.sqrMagnitude >= UnsettleSpeed * UnsettleSpeed) Unsettle(i);
                continue;
            }
            if (!moving[i]) continue;
            moving[i] = false;
            Rested(i, thing);
        }
        MovingCount = awake;
    }

    private void Unsettle(int index)
    {
        if (Time.time < unsettleAt[index]) return;
        unsettleAt[index] = Time.time + UnsettleInterval;
        HouseFood.ForScene(gameObject.scene)?.LoosenOn(things[index]);
    }

    private void MakeWay(bool chase)
    {
        if (chase == charging) return;
        charging = chase;
        foreach (HouseThing thing in things)
            if (thing != null && thing.Weight == HouseThingWeight.Light && thing.Obstacle != null) thing.Obstacle.carving = !chase;
    }

    private void Rested(int index, HouseThing thing)
    {
        Rigidbody body = thing.Body;
        float distance = Vector3.Distance(body.position, thing.HomePosition);
        float angle = Quaternion.Angle(body.rotation, thing.HomeRotation);
        if (distance > MovedDistance || angle > MovedDegrees) displaced[index] = true;
        if (Networked && (displaced[index] || announced[index])) RestObserversRpc(++sequence, (ushort)index, body.position, body.rotation);
        announced[index] = false;
        if (traced[index] || distance < tuning.thingOutOfPlaceDistance && angle < tuning.thingTippedDegrees) return;
        if (byGrandpa[index] && Time.time - touchedAt[index] <= ToucherMemory) return;
        traced[index] = true;
        if (!byGrandpa[index]) HouseRound.Note(toucher[index], PigFeat.Mess);
        Mess(body.position, TraceKind.Anomaly);
    }

    internal void Struck(HouseThing thing, Collision collision)
    {
        if (!simulating || !Driving || collision.contactCount == 0 || Time.time < startedAt + SettleSeconds) return;
        int index = thing.Index;
        float weight = thing.Mass;
        bool first = true;
        if (collision.rigidbody != null && byBody.TryGetValue(collision.rigidbody, out int other))
        {
            if (touchedAt[other] > touchedAt[index])
            {
                toucher[index] = toucher[other];
                touchedAt[index] = touchedAt[other];
                byGrandpa[index] = byGrandpa[other];
            }
            first = other > index;
            weight = Mathf.Min(weight, things[other].Mass);
        }
        float speed = collision.relativeVelocity.magnitude;
        bool fresh = touchedAt[index] > 0f && Time.time - touchedAt[index] <= ToucherMemory;
        bool grandpaDid = fresh && byGrandpa[index];
        PlayerAvatar source = fresh ? toucher[index] : null;
        Vector3 point = collision.GetContact(0).point;
        if (thing.Breakable && speed >= (thing.Fragile ? tuning.thingFragileBreakSpeed : tuning.thingBreakSpeed)) Break(index, point, source, grandpaDid);
        if (!first || grandpaDid || Time.time < quietUntil[index] || speed < tuning.thingQuietSpeed) return;
        quietUntil[index] = Time.time + tuning.thingNoiseCooldown;
        float loudness = Mathf.Min(tuning.thingMaxLoudness,
            speed * thing.Loudness * (tuning.thingLoudnessBase + tuning.thingLoudnessPerMassDecade * Mathf.Log10(1f + weight)));
        HouseNoise noise = HouseNoise.ForScene(gameObject.scene);
        if (noise != null) noise.Emit(point, loudness, NoiseKind.Other, source);
    }

    private void SendMoving()
    {
        batch.Clear();
        for (int i = 0; i < things.Length; i++)
        {
            if (!moving[i] || Carried(i)) continue;
            batch.Add(i);
            announced[i] = true;
            if (batch.Count == PosesPerMessage) SendPoses();
        }
        if (batch.Count > 0) SendPoses();
    }

    private void Pack(out ushort[] ids, out Vector3[] positions, out Quaternion[] rotations)
    {
        ids = new ushort[batch.Count];
        positions = new Vector3[batch.Count];
        rotations = new Quaternion[batch.Count];
        for (int i = 0; i < batch.Count; i++)
        {
            Rigidbody body = things[batch[i]].Body;
            ids[i] = (ushort)batch[i];
            positions[i] = body.position;
            rotations[i] = body.rotation;
        }
        batch.Clear();
    }

    private void SendPoses()
    {
        Pack(out ushort[] ids, out Vector3[] positions, out Quaternion[] rotations);
        PosesObserversRpc(++sequence, ids, positions, rotations);
    }

    private void SendSnapshot(NetworkConnection connection)
    {
        Pack(out ushort[] ids, out Vector3[] positions, out Quaternion[] rotations);
        SnapshotTargetRpc(connection, ++sequence, ids, positions, rotations);
    }

    [ObserversRpc(ExcludeServer = true)]
    private void PosesObserversRpc(uint sent, ushort[] ids, Vector3[] positions, Quaternion[] rotations, Channel channel = Channel.Unreliable)
    {
        if (IsServerInitialized || ids == null) return;
        for (int i = 0; i < ids.Length; i++) Aim(sent, ids[i], positions[i], rotations[i], false);
    }

    [ObserversRpc(ExcludeServer = true)]
    private void RestObserversRpc(uint sent, ushort id, Vector3 position, Quaternion rotation)
    {
        if (!IsServerInitialized) Aim(sent, id, position, rotation, true);
    }

    [TargetRpc]
    private void SnapshotTargetRpc(NetworkConnection connection, uint sent, ushort[] ids, Vector3[] positions, Quaternion[] rotations)
    {
        if (IsServerInitialized || ids == null) return;
        for (int i = 0; i < ids.Length; i++)
        {
            HouseThing thing = Thing(ids[i]);
            if (thing == null || sent <= heard[ids[i]]) continue;
            heard[ids[i]] = sent;
            if (thing.Attached) Loosen(ids[i], false);
            thing.transform.SetPositionAndRotation(positions[i], rotations[i]);
            wantedPosition[ids[i]] = positions[i];
            wantedRotation[ids[i]] = rotations[i];
        }
    }

    private void Aim(uint sent, int index, Vector3 position, Quaternion rotation, bool rest)
    {
        HouseThing thing = Thing(index);
        if (thing == null || sent <= heard[index]) return;
        heard[index] = sent;
        if (thing.Attached) Loosen(index, false);
        wantedPosition[index] = position;
        wantedRotation[index] = rotation;
        settling[index] = rest;
        if (followed[index]) return;
        followed[index] = true;
        following.Add(index);
    }

    private void Follow(float deltaTime)
    {
        float share = 1f - Mathf.Exp(-FollowSharpness * deltaTime);
        for (int i = following.Count - 1; i >= 0; i--)
        {
            int index = following[i];
            if (FollowCarried(index, deltaTime)) continue;
            Transform body = things[index].transform;
            Vector3 position = Vector3.Lerp(body.position, wantedPosition[index], share);
            Quaternion rotation = Quaternion.Slerp(body.rotation, wantedRotation[index], share);
            bool arrived = settling[index] && (position - wantedPosition[index]).sqrMagnitude < ArrivedDistance * ArrivedDistance &&
                Quaternion.Angle(rotation, wantedRotation[index]) < ArrivedDegrees;
            if (arrived)
            {
                body.SetPositionAndRotation(wantedPosition[index], wantedRotation[index]);
                followed[index] = false;
                following.RemoveAt(i);
            }
            else body.SetPositionAndRotation(position, rotation);
        }
        MovingCount = following.Count;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => SceneRegistry<HouseThings>.Clear();
}
