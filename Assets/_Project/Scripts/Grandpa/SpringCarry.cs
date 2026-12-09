using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(200)]
public sealed class SpringCarry : MonoBehaviour
{
    public const float LiftStrength = 0.999f;

    private const float AimSharpness = 25f;
    private const float GroundNormal = 0.5f;
    private const float GroundMemory = 0.15f;
    private const float BumpMemorySteps = 1.5f;
    private const float ClimbFacing = 0.3f;
    private const float ClimbSpeed = 1f;
    private const float ClimbResponse = 30f;
    private const float ClimbAcceleration = 30f;
    private const float MaxTurnAcceleration = 60f;
    private const float FollowExtrapolation = 0.12f;
    private const float FollowTimeout = 2f;
    private const float ArrivedDistance = 0.003f;
    private const float ArrivedDegrees = 0.5f;
    private const float CastShrink = 0.85f;
    private const float CastSkin = 0.02f;
    private const float MaxCompensation = 1.2f;
    private const float LostBelow = -60f;
    private const int HistorySize = 64;
    private const float HistoryStep = 1f / 90f;

    [SerializeField] private Rigidbody body;
    [Tooltip("Solid shapes of the thing. Its carriers walk through them.")]
    [SerializeField] private Collider[] shapes = new Collider[0];

    private readonly List<PlayerAvatar> carriers = new List<PlayerAvatar>();
    private readonly List<float> strengths = new List<float>();
    private readonly List<float> slipping = new List<float>();
    private readonly List<Vector3> targets = new List<Vector3>();
    private readonly List<PlayerAvatar> lost = new List<PlayerAvatar>();
    private readonly List<PlayerAvatar> ghosts = new List<PlayerAvatar>();
    private readonly Dictionary<PlayerAvatar, Collider[]> bodies = new Dictionary<PlayerAvatar, Collider[]>();
    private readonly RaycastHit[] castHits = new RaycastHit[16];
    private readonly Vector3[] history = new Vector3[HistorySize];
    private readonly float[] historyTimes = new float[HistorySize];
    private GrandpaTuning tuning;
    private PlayerAvatar leader;
    private PlayerAvatar lastHand;
    private float leaderTurn;
    private Vector3 aim;
    private Vector3 aimVelocity;
    private bool aimed;
    private bool awake;
    private float groundedUntil;
    private float bumpUntil;
    private Vector3 bumpNormal;
    private float quietUntil;
    private float nextScrape;
    private Vector3 restPosition;
    private Quaternion restRotation = Quaternion.identity;
    private bool following;
    private bool settling;
    private Vector3 wantedPosition;
    private Vector3 wantedVelocity;
    private float wantedYaw;
    private float heardAt;
    private float latency;
    private int historyCount;
    private int historyHead;

    public event Action Settled;
    public event Action Stopped;

    public static bool Authority
    {
        get
        {
            NetworkLobby lobby = NetworkLobby.Instance;
            return lobby == null || lobby.Offline || lobby.IsHost;
        }
    }

    public Rigidbody Body => body;
    public IReadOnlyList<PlayerAvatar> Carriers => carriers;
    public PlayerAvatar Leader => carriers.Count > 0 ? carriers[0] : null;
    public bool Full => carriers.Count >= Tuning.carryMaxCarriers;
    public bool Lifted => Strength >= LiftStrength;
    public bool Driven => Authority ? body != null && !body.isKinematic : following || carriers.Count > 0;
    public bool Moving => Authority ? body != null && !body.isKinematic && !body.IsSleeping() : following && !settling;

    public float Strength
    {
        get
        {
            float total = 0f;
            foreach (float strength in strengths) total += strength;
            return total;
        }
    }

    private GrandpaTuning Tuning => tuning != null ? tuning : tuning = GrandpaTuning.Current;

    private BoxCollider Box
    {
        get
        {
            foreach (Collider shape in shapes)
                if (shape is BoxCollider box) return box;
            return null;
        }
    }

    private float Radius
    {
        get
        {
            float radius = 0f;
            foreach (Collider shape in shapes)
            {
                if (shape == null) continue;
                if (shape is BoxCollider box)
                {
                    Vector3 scale = box.transform.lossyScale;
                    radius = Mathf.Max(radius, Mathf.Abs(box.size.x * scale.x) * 0.5f, Mathf.Abs(box.size.z * scale.z) * 0.5f);
                }
                else radius = Mathf.Max(radius, shape.bounds.extents.x, shape.bounds.extents.z);
            }
            return radius;
        }
    }

    public bool Carries(PlayerAvatar pig) => pig != null && carriers.Contains(pig);

    public bool Lost(PlayerAvatar pig) => pig != null && lost.Contains(pig);

    private void Awake()
    {
        if (body == null) body = GetComponent<Rigidbody>();
        tuning = GrandpaTuning.Current;
    }

    public bool Join(PlayerAvatar pig)
    {
        if (pig == null || carriers.Contains(pig) || Authority && Full) return false;
        carriers.Add(pig);
        strengths.Add(PigClassPreset.For(pig).HeavyCarrySpeed);
        slipping.Add(0f);
        lost.Remove(pig);
        ghosts.Remove(pig);
        bodies[pig] = pig.GetComponentsInChildren<Collider>(true);
        PassThrough(pig, true);
        if (Authority) Wake();
        Relead();
        return true;
    }

    public void Leave(PlayerAvatar pig)
    {
        for (int i = carriers.Count - 1; i >= 0; i--)
            if (ReferenceEquals(carriers[i], pig)) Drop(i);
    }

    public void LeaveAll()
    {
        for (int i = carriers.Count - 1; i >= 0; i--) Drop(i);
    }

    public void Freeze()
    {
        LeaveAll();
        awake = false;
        if (body == null || body.isKinematic) return;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.interpolation = RigidbodyInterpolation.None;
        body.isKinematic = true;
    }

    public void Hear(Vector3 position, float yaw, Vector3 velocity, bool rest, float roundTrip)
    {
        wantedPosition = position;
        wantedYaw = yaw;
        wantedVelocity = rest ? Vector3.zero : velocity;
        heardAt = Time.time;
        settling = rest;
        if (!rest) latency = roundTrip;
        following = true;
    }

    public Vector3 TargetFor(PlayerAvatar pig)
    {
        View(pig, out Vector3 eye, out float yaw, out float pitch);
        GrandpaTuning numbers = Tuning;
        float lift = -Mathf.Sin(Mathf.Clamp(pitch, -89f, 89f) * Mathf.Deg2Rad) * numbers.carryPitchLift;
        return eye + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, lift - numbers.carryDrop, numbers.carryReach + Radius);
    }

    private void Drop(int at)
    {
        PlayerAvatar pig = carriers[at];
        carriers.RemoveAt(at);
        strengths.RemoveAt(at);
        slipping.RemoveAt(at);
        lost.Remove(pig);
        if (pig != null)
        {
            lastHand = pig;
            if (!ghosts.Contains(pig)) ghosts.Add(pig);
        }
        Relead();
        if (carriers.Count > 0) return;
        aimed = false;
        historyCount = 0;
    }

    private void Relead()
    {
        PlayerAvatar next = Leader;
        if (ReferenceEquals(next, leader)) return;
        leader = next;
        if (leader == null) return;
        View(leader, out _, out float yaw, out _);
        leaderTurn = Mathf.DeltaAngle(yaw, transform.eulerAngles.y);
    }

    private void Wake()
    {
        if (body == null || !body.isKinematic) return;
        restPosition = body.position;
        restRotation = body.rotation;
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.WakeUp();
        awake = true;
    }

    private void FixedUpdate()
    {
        Prune();
        Unghost();
        if (!Authority || body == null || body.isKinematic) return;
        if (body.position.y < LostBelow)
        {
            Recover();
            return;
        }
        if (carriers.Count > 0) Pull(Time.fixedDeltaTime);
        else aimed = false;
        if (!body.IsSleeping())
        {
            awake = true;
            return;
        }
        if (!awake || carriers.Count > 0) return;
        awake = false;
        restPosition = body.position;
        restRotation = body.rotation;
        Settled?.Invoke();
    }

    private void Prune()
    {
        for (int i = carriers.Count - 1; i >= 0; i--)
            if (carriers[i] == null || !carriers[i].isActiveAndEnabled) Drop(i);
    }

    private void Unghost()
    {
        for (int i = ghosts.Count - 1; i >= 0; i--)
        {
            PlayerAvatar pig = ghosts[i];
            if (pig != null && Overlaps(pig)) continue;
            ghosts.RemoveAt(i);
            if (pig != null) PassThrough(pig, false);
            bodies.Remove(pig);
        }
    }

    private bool Overlaps(PlayerAvatar pig)
    {
        if (!bodies.TryGetValue(pig, out Collider[] parts)) return false;
        foreach (Collider part in parts)
        {
            if (!Solid(part)) continue;
            Bounds near = part.bounds;
            foreach (Collider shape in shapes)
                if (Solid(shape) && near.Intersects(shape.bounds)) return true;
        }
        return false;
    }

    private void PassThrough(PlayerAvatar pig, bool ignore)
    {
        if (!bodies.TryGetValue(pig, out Collider[] parts)) return;
        foreach (Collider part in parts)
        {
            if (!Solid(part)) continue;
            foreach (Collider shape in shapes)
                if (Solid(shape)) Physics.IgnoreCollision(part, shape, ignore);
        }
    }

    private static bool Solid(Collider shape) => shape != null && !shape.isTrigger && shape.enabled && shape.gameObject.activeInHierarchy;

    private void Recover()
    {
        LeaveAll();
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.position = restPosition;
        body.rotation = restRotation;
        transform.SetPositionAndRotation(restPosition, restRotation);
        body.Sleep();
        awake = false;
        Settled?.Invoke();
    }

    private void Pull(float deltaTime)
    {
        GrandpaTuning numbers = Tuning;
        body.WakeUp();
        float strength = 0f;
        Vector3 sum = Vector3.zero;
        targets.Clear();
        for (int i = 0; i < carriers.Count; i++)
        {
            Vector3 target = TargetFor(carriers[i]);
            targets.Add(target);
            sum += target;
            strength += strengths[i];
        }
        bool lifted = strength >= LiftStrength;
        Vector3 wanted = sum / carriers.Count;
        if (!aimed)
        {
            aim = wanted;
            aimVelocity = Vector3.zero;
            aimed = true;
        }
        else
        {
            Vector3 next = Vector3.Lerp(aim, wanted, 1f - Mathf.Exp(-AimSharpness * deltaTime));
            aimVelocity = (next - aim) / deltaTime;
            aim = next;
        }
        Vector3 centre = body.worldCenterOfMass;
        Vector3 pull = (aim - centre) * numbers.carrySpring + (aimVelocity - body.linearVelocity) * numbers.carryDamping;
        if (!lifted) pull.y = 0f;
        pull = Vector3.ClampMagnitude(pull, lifted ? numbers.carryMaxAcceleration : numbers.carryDragAcceleration);
        if (lifted) pull -= Physics.gravity;
        else if (Climbs(pull))
            pull.y = Mathf.Clamp((ClimbSpeed - body.linearVelocity.y) * ClimbResponse, 0f, ClimbAcceleration) - Physics.gravity.y;
        else if (Time.time < groundedUntil) pull -= Physics.gravity * Mathf.Clamp01(strength * numbers.carryDragLift);
        body.AddForce(pull, ForceMode.Acceleration);
        Turn(numbers);
        Slip(deltaTime, centre, lifted, numbers);
        Scrape(lifted, numbers);
    }

    private void Turn(GrandpaTuning numbers)
    {
        if (leader == null) return;
        View(leader, out _, out float yaw, out _);
        float error = Mathf.DeltaAngle(body.rotation.eulerAngles.y, yaw + leaderTurn) * Mathf.Deg2Rad;
        float spin = error * numbers.carryTurnSpring - body.angularVelocity.y * numbers.carryTurnDamping;
        body.AddTorque(Vector3.up * Mathf.Clamp(spin, -MaxTurnAcceleration, MaxTurnAcceleration), ForceMode.Acceleration);
    }

    private void Slip(float deltaTime, Vector3 centre, bool lifted, GrandpaTuning numbers)
    {
        float limit = numbers.carrySlipDistance * numbers.carrySlipDistance;
        for (int i = 0; i < carriers.Count; i++)
        {
            Vector3 gap = targets[i] - centre;
            if (!lifted) gap.y = 0f;
            slipping[i] = gap.sqrMagnitude > limit ? slipping[i] + deltaTime : 0f;
            if (slipping[i] >= numbers.carrySlipSeconds && !lost.Contains(carriers[i])) lost.Add(carriers[i]);
        }
    }

    private void Scrape(bool lifted, GrandpaTuning numbers)
    {
        if (lifted || Time.time >= groundedUntil || Time.time < nextScrape) return;
        Vector3 flat = body.linearVelocity;
        flat.y = 0f;
        if (flat.sqrMagnitude < numbers.carryScrapeQuietSpeed * numbers.carryScrapeQuietSpeed) return;
        nextScrape = Time.time + numbers.carryScrapeInterval;
        HouseNoise noise = HouseNoise.ForScene(gameObject.scene);
        if (noise != null) noise.Emit(body.worldCenterOfMass, numbers.carryScrapeLoudness, NoiseKind.Other, Leader);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!Authority || body == null || body.isKinematic || collision.contactCount == 0) return;
        Ground(collision);
        Bump(collision);
        GrandpaTuning numbers = Tuning;
        float speed = collision.relativeVelocity.magnitude;
        if (Time.time < quietUntil || speed < numbers.thingQuietSpeed) return;
        quietUntil = Time.time + numbers.thingNoiseCooldown;
        float loudness = Mathf.Min(numbers.thingMaxLoudness,
            speed * (numbers.thingLoudnessBase + numbers.thingLoudnessPerMassDecade * Mathf.Log10(1f + body.mass)));
        HouseNoise noise = HouseNoise.ForScene(gameObject.scene);
        PlayerAvatar source = Leader != null ? Leader : lastHand;
        if (noise != null) noise.Emit(collision.GetContact(0).point, loudness, NoiseKind.Other, source);
    }

    private void OnCollisionStay(Collision collision)
    {
        if (!Authority) return;
        Ground(collision);
        Bump(collision);
    }

    private void Ground(Collision collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y < GroundNormal) continue;
            groundedUntil = Time.time + GroundMemory;
            return;
        }
    }

    private void Bump(Collision collision)
    {
        if (carriers.Count == 0 || collision.rigidbody != null || collision.collider is CharacterController) return;
        float highest = float.NegativeInfinity;
        Vector3 push = Vector3.zero;
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            if (Mathf.Abs(contact.normal.y) >= GroundNormal) continue;
            highest = Mathf.Max(highest, contact.point.y);
            push += contact.normal;
        }
        push.y = 0f;
        if (push.sqrMagnitude < 0.0001f || highest - Bottom() > Tuning.carryDragStep) return;
        bumpNormal = push.normalized;
        bumpUntil = Time.time + Time.fixedDeltaTime * BumpMemorySteps;
    }

    private bool Climbs(Vector3 pull)
    {
        if (Time.time >= bumpUntil) return false;
        Vector3 flat = new Vector3(pull.x, 0f, pull.z);
        return flat.sqrMagnitude > 0.0001f && Vector3.Dot(flat.normalized, bumpNormal) < -ClimbFacing;
    }

    private float Bottom()
    {
        float bottom = float.PositiveInfinity;
        foreach (Collider shape in shapes)
            if (Solid(shape)) bottom = Mathf.Min(bottom, shape.bounds.min.y);
        return float.IsPositiveInfinity(bottom) ? body.position.y : bottom;
    }

    private void Update()
    {
        if (Authority || !following) return;
        if (!settling && carriers.Count == 0 && Time.time - heardAt > FollowTimeout)
        {
            following = false;
            Stopped?.Invoke();
            return;
        }
        Vector3 goal = wantedPosition;
        if (!settling)
        {
            goal += wantedVelocity * Mathf.Min(Time.time - heardAt, FollowExtrapolation);
            goal += Compensation(goal);
        }
        float share = 1f - Mathf.Exp(-Tuning.carryFollowSharpness * Time.deltaTime);
        Vector3 position = Vector3.Lerp(transform.position, goal, share);
        float yaw = Mathf.LerpAngle(transform.eulerAngles.y, wantedYaw, share);
        if (settling && (position - wantedPosition).sqrMagnitude < ArrivedDistance * ArrivedDistance &&
            Mathf.Abs(Mathf.DeltaAngle(yaw, wantedYaw)) < ArrivedDegrees)
        {
            transform.SetPositionAndRotation(wantedPosition, Quaternion.Euler(0f, wantedYaw, 0f));
            following = false;
            return;
        }
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
    }

    private Vector3 Compensation(Vector3 goal)
    {
        PlayerAvatar mine = null;
        foreach (PlayerAvatar pig in carriers)
        {
            if (pig == null || !pig.IsLocal) continue;
            mine = pig;
            break;
        }
        if (mine == null)
        {
            historyCount = 0;
            return Vector3.zero;
        }
        Vector3 now = TargetFor(mine);
        Record(now);
        if (!Recall(Time.time - Tuning.carryLagCompensation - latency, out Vector3 then)) return Vector3.zero;
        Vector3 shift = Vector3.ClampMagnitude((now - then) / carriers.Count, MaxCompensation);
        return Clear(goal, shift);
    }

    private void Record(Vector3 target)
    {
        float now = Time.time;
        int previous = (historyHead - 1 + HistorySize) % HistorySize;
        if (historyCount < 2 || now - historyTimes[previous] >= HistoryStep)
        {
            historyHead = (historyHead + 1) % HistorySize;
            historyCount = Mathf.Min(historyCount + 1, HistorySize);
        }
        history[historyHead] = target;
        historyTimes[historyHead] = now;
    }

    private bool Recall(float time, out Vector3 target)
    {
        target = default;
        if (historyCount == 0) return false;
        int newer = historyHead;
        for (int step = 1; step < historyCount; step++)
        {
            int older = (historyHead - step + HistorySize) % HistorySize;
            if (historyTimes[older] <= time)
            {
                float span = historyTimes[newer] - historyTimes[older];
                float share = span > 0f ? Mathf.Clamp01((time - historyTimes[older]) / span) : 0f;
                target = Vector3.Lerp(history[older], history[newer], share);
                return true;
            }
            newer = older;
        }
        target = history[newer];
        return true;
    }

    private Vector3 Clear(Vector3 from, Vector3 shift)
    {
        float distance = shift.magnitude;
        BoxCollider box = Box;
        if (distance < 0.001f || box == null || !box.enabled) return shift;
        Vector3 direction = shift / distance;
        Quaternion turn = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Vector3 scale = box.transform.lossyScale;
        Vector3 half = Vector3.Scale(box.size, scale) * (0.5f * CastShrink);
        Vector3 centre = from + turn * Vector3.Scale(box.center, scale);
        int count = gameObject.scene.GetPhysicsScene().BoxCast(centre, half, direction, castHits, turn, distance + CastSkin,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float allowed = distance;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = castHits[i];
            if (hit.collider == null || hit.distance <= 0f || Owns(hit.collider)) continue;
            allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - CastSkin));
        }
        return direction * allowed;
    }

    private bool Owns(Collider shape)
    {
        if (body != null && shape.attachedRigidbody == body) return true;
        foreach (Collider own in shapes)
            if (own == shape) return true;
        return false;
    }

    private static void View(PlayerAvatar pig, out Vector3 eye, out float yaw, out float pitch)
    {
        if (pig.TryGetComponent(out NetworkPlayer player))
        {
            eye = player.EyePosition;
            yaw = player.ViewYaw;
            pitch = player.ViewPitch;
            return;
        }
        if (pig.TryGetView(out PlayerView view))
        {
            Vector3 angles = view.Rotation.eulerAngles;
            eye = view.Eye;
            yaw = angles.y;
            pitch = Mathf.DeltaAngle(0f, angles.x);
            return;
        }
        eye = pig.EyePosition;
        yaw = pig.transform.eulerAngles.y;
        pitch = 0f;
    }
}
