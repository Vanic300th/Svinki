using System.Collections.Generic;
using UnityEngine;

public enum CarryKind
{
    [Tooltip("Any pig lifts it alone, and it follows the look: small food, keys.")]
    Light,
    [Tooltip("Lifted, dragged or left alone by its mass and the strength of the pigs: furniture, treasures.")]
    Weighed,
    [Tooltip("A big dish: hangs low in front of the pigs and needs the heavy carry of their classes.")]
    BigDish
}

public sealed class SpringGrip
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
    private const float WeakTurnAcceleration = 10f;
    private const float HelplessStrain = 0.9f;
    private const float TouchDepth = 0.2f;
    private const float FloorFriction = 0.6f;
    private const float SlidingSpeed = 0.4f;
    private const float SmallThing = 0.4f;
    private const float FurnitureSize = 2f;

    private static readonly Dictionary<PlayerAvatar, SpringGrip> held = new Dictionary<PlayerAvatar, SpringGrip>();

    private sealed class Hand
    {
        public PlayerAvatar Pig;
        public float Strength;
        public Vector3 Point;
        public float Distance;
        public bool AtMouth;
        public float Slipping;
        public bool Lost;
        public Vector3 Target;
        public Vector3 Gap;
    }

    private readonly Transform load;
    private readonly Rigidbody body;
    private readonly Collider[] shapes;
    private readonly CarryKind kind;
    private readonly List<Hand> hands = new List<Hand>();
    private readonly List<PlayerAvatar> carriers = new List<PlayerAvatar>();
    private readonly List<PlayerAvatar> ghosts = new List<PlayerAvatar>();
    private readonly Dictionary<PlayerAvatar, Collider[]> bodies = new Dictionary<PlayerAvatar, Collider[]>();
    private readonly GrandpaTuning tuning;
    private bool solidToPigs;
    private PlayerAvatar leader;
    private Quaternion leaderTurn = Quaternion.identity;
    private Vector3 aim;
    private Vector3 aimVelocity;
    private bool aimed;
    private float groundedUntil;
    private float bumpUntil;
    private Vector3 bumpNormal;
    private float nextScrape;

    public SpringGrip(Transform load, Rigidbody body, Collider[] shapes, CarryKind kind, bool solidToPigs)
    {
        this.load = load;
        this.body = body;
        this.shapes = shapes;
        this.kind = kind;
        this.solidToPigs = solidToPigs;
        tuning = GrandpaTuning.Current;
    }

    public void GiveWay() => solidToPigs = false;

    public Transform Load => load;
    public IReadOnlyList<PlayerAvatar> Carriers => carriers;
    public PlayerAvatar Leader => carriers.Count > 0 ? carriers[0] : null;
    public bool Full => carriers.Count >= (kind == CarryKind.Light ? 1 : tuning.carryMaxCarriers);
    public bool Released => carriers.Count == 0 && ghosts.Count == 0;
    public bool Lifted => Strength >= LiftStrength;
    public bool Budges => kind != CarryKind.Weighed || Strength * tuning.carryDragShare >= LiftStrength;
    public bool Easy => kind != CarryKind.BigDish && Strength >= tuning.carryEasyStrength;
    public bool Dragged => carriers.Count > 0 && !Lifted;
    public float Effort => 1f / Mathf.Max(1f, Strength);

    public float Strength
    {
        get
        {
            float total = 0f;
            foreach (Hand hand in hands) total += hand.Strength;
            return total;
        }
    }

    public float Speed
    {
        get
        {
            float strength = Strength;
            if (kind == CarryKind.BigDish) return Mathf.Min(1f, strength);
            if (strength >= LiftStrength)
                return Mathf.Lerp(tuning.carryLoadedSpeed, 1f, Mathf.InverseLerp(1f, tuning.carryEasyStrength, strength));
            return Mathf.Lerp(tuning.carryDraggingSpeed, tuning.carryLoadedSpeed, strength);
        }
    }

    public static SpringGrip Of(PlayerAvatar pig) => pig != null && held.TryGetValue(pig, out SpringGrip grip) ? grip : null;

    public static float StrengthOf(PlayerAvatar pig, CarryKind kind, float mass)
    {
        PigClassPreset preset = PigClassPreset.For(pig);
        if (kind == CarryKind.BigDish) return preset.HeavyCarrySpeed;
        float strength = preset.LiftMass / Mathf.Max(0.01f, mass);
        return kind == CarryKind.Light ? Mathf.Max(strength, GrandpaTuning.Current.carryEasyStrength) : strength;
    }

    public bool Carries(PlayerAvatar pig) => Find(pig) != null;

    public bool Lost(PlayerAvatar pig) => Find(pig)?.Lost == true;

    public void BringToMouth(PlayerAvatar pig, bool close)
    {
        Hand hand = Find(pig);
        if (hand != null) hand.AtMouth = close;
    }

    public Vector3 GrabPoint(PlayerAvatar pig)
    {
        Hand hand = Find(pig);
        return hand == null || kind != CarryKind.Weighed ? Middle : load.TransformPoint(hand.Point);
    }

    public Vector3 TouchPoint(PlayerAvatar pig, Vector3 from)
    {
        Vector3 point = GrabPoint(pig);
        if (kind == CarryKind.Weighed) return point;
        Vector3 way = point - from;
        float distance = way.magnitude;
        if (distance < 0.001f) return point;
        foreach (Collider shape in shapes)
            if (shape != null && shape.enabled && shape.Raycast(new Ray(from, way / distance), out RaycastHit hit, distance))
                return Vector3.Lerp(hit.point, point, TouchDepth);
        return point;
    }

    public Vector3 TargetFor(PlayerAvatar pig)
    {
        Hand hand = Find(pig);
        return hand != null ? TargetFor(hand) : Middle;
    }

    public float Strain(PlayerAvatar pig)
    {
        Hand hand = Find(pig);
        if (hand == null) return 0f;
        Vector3 gap = TargetFor(hand) - GrabPoint(pig);
        if (!Lifted) gap.y = 0f;
        float strain = Mathf.Clamp01(gap.magnitude / SlipDistance);
        return Budges ? strain : Mathf.Max(HelplessStrain, strain);
    }

    public bool Join(PlayerAvatar pig, float mass, Vector3 point)
    {
        if (pig == null || Carries(pig)) return false;
        View(pig, out Vector3 eye, out _, out _);
        float nearest = Nearest;
        hands.Add(new Hand
        {
            Pig = pig,
            Strength = StrengthOf(pig, kind, mass),
            Point = load.InverseTransformPoint(point),
            Distance = kind == CarryKind.Light
                ? nearest
                : Mathf.Clamp(Vector3.Distance(eye, point), nearest, Mathf.Max(nearest, tuning.carryFarthest))
        });
        carriers.Add(pig);
        held[pig] = this;
        ghosts.Remove(pig);
        bodies[pig] = pig.GetComponentsInChildren<Collider>(true);
        PassThrough(pig, true);
        Relead();
        return true;
    }

    public bool Leave(PlayerAvatar pig)
    {
        for (int i = hands.Count - 1; i >= 0; i--)
        {
            if (!ReferenceEquals(hands[i].Pig, pig)) continue;
            Drop(i);
            return true;
        }
        return false;
    }

    public void LeaveAll()
    {
        for (int i = hands.Count - 1; i >= 0; i--) Drop(i);
    }

    public void Prune()
    {
        for (int i = hands.Count - 1; i >= 0; i--)
            if (hands[i].Pig == null || !hands[i].Pig.isActiveAndEnabled) Drop(i);
        for (int i = ghosts.Count - 1; i >= 0; i--)
        {
            PlayerAvatar pig = ghosts[i];
            if (solidToPigs && pig != null && Overlaps(pig)) continue;
            ghosts.RemoveAt(i);
            if (solidToPigs && pig != null) PassThrough(pig, false);
            bodies.Remove(pig);
        }
    }

    public void Contact(Collision collision)
    {
        Ground(collision);
        Bump(collision);
    }

    public void Pull(float deltaTime)
    {
        if (hands.Count == 0)
        {
            aimed = false;
            return;
        }
        body.WakeUp();
        float strength = Strength;
        bool lifted = strength >= LiftStrength;
        Vector3 centre = body.worldCenterOfMass;
        Aim(centre, deltaTime);
        float ease = kind == CarryKind.BigDish ? 0f : Mathf.InverseLerp(1f, tuning.carryEasyStrength, strength);
        float spring = Mathf.Lerp(tuning.carrySpring, tuning.carryEasySpring, ease);
        float damping = Mathf.Lerp(tuning.carryDamping, tuning.carryEasyDamping, ease);
        Vector3 pull = (aim - centre) * spring + (aimVelocity - body.linearVelocity) * damping;
        if (!lifted) pull.y = 0f;
        if (!Budges) pull = Vector3.zero;
        pull = Vector3.ClampMagnitude(pull, lifted
            ? Mathf.Lerp(tuning.carryMaxAcceleration, tuning.carryEasyAcceleration, ease)
            : tuning.carryDragAcceleration);
        bool grounded = Time.time < groundedUntil;
        if (lifted && grounded && kind == CarryKind.Weighed) pull.y = Mathf.Max(0f, pull.y);
        if (lifted) pull -= Physics.gravity;
        else if (Climbs(pull))
            pull.y = Mathf.Clamp((ClimbSpeed - body.linearVelocity.y) * ClimbResponse, 0f, ClimbAcceleration) - Physics.gravity.y;
        else if (grounded) pull -= Physics.gravity * DragLift(strength);
        body.AddForce(pull, ForceMode.Acceleration);
        if (kind == CarryKind.Weighed && !lifted && grounded) Steady(pull, centre);
        if (Budges) Turn(centre, lifted ? 1f : strength);
        Slip(deltaTime, lifted);
        Scrape(lifted);
    }

    private float DragLift(float strength) => kind == CarryKind.Weighed
        ? Mathf.Lerp(tuning.carryFurnitureLift, 1f, strength * tuning.carryDragLift)
        : Mathf.Clamp01(strength * tuning.carryDragLift);

    private void Steady(Vector3 pull, Vector3 centre)
    {
        float grip = FloorFriction * Mathf.Max(0f, -Physics.gravity.y - pull.y);
        Vector3 slide = body.linearVelocity / SlidingSpeed;
        slide.y = 0f;
        pull.y = 0f;
        float sliding = Mathf.Clamp01(slide.magnitude);
        Vector3 drag = Vector3.ClampMagnitude(Vector3.Lerp(pull, slide.normalized * grip, sliding), grip);
        body.AddTorque(Vector3.Cross(Vector3.down * (centre.y - Bottom()), drag) * body.mass, ForceMode.Force);
    }

    private float SlipDistance => kind == CarryKind.BigDish ? tuning.carrySlipDistance : tuning.carryLookSlipDistance;

    private Vector3 Middle
    {
        get
        {
            foreach (Collider shape in shapes)
            {
                if (shape == null || !shape.enabled) continue;
                return shape is BoxCollider box ? box.transform.TransformPoint(box.center) : shape.bounds.center;
            }
            return load.position;
        }
    }

    private float Nearest => kind == CarryKind.Weighed
        ? Mathf.Lerp(tuning.carryNearest, tuning.carryFurnitureNearest, Mathf.InverseLerp(SmallThing, FurnitureSize, Size))
        : Radius + tuning.carryNearest;

    private float Size
    {
        get
        {
            var bounds = new Bounds(load.position, Vector3.zero);
            foreach (Collider shape in shapes)
                if (Solid(shape)) bounds.Encapsulate(shape.bounds);
            return bounds.size.magnitude;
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

    private Hand Find(PlayerAvatar pig)
    {
        if (pig == null) return null;
        foreach (Hand hand in hands)
            if (hand.Pig == pig) return hand;
        return null;
    }

    private Vector3 TargetFor(Hand hand)
    {
        View(hand.Pig, out Vector3 eye, out float yaw, out float pitch);
        if (kind == CarryKind.BigDish)
        {
            float lift = -Mathf.Sin(Mathf.Clamp(pitch, -89f, 89f) * Mathf.Deg2Rad) * tuning.carryPitchLift;
            return eye + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, lift - tuning.carryDrop, tuning.carryReach + Radius);
        }
        Quaternion look = Quaternion.Euler(Mathf.Clamp(pitch, -tuning.carryLookUp, tuning.carryLookDown), yaw, 0f);
        return hand.AtMouth
            ? eye + look * new Vector3(0f, -tuning.carryMouthDrop, tuning.carryMouthReach + Radius)
            : eye + look * new Vector3(0f, -tuning.carryLookDrop, hand.Distance);
    }

    private void Drop(int at)
    {
        PlayerAvatar pig = hands[at].Pig;
        hands.RemoveAt(at);
        carriers.RemoveAt(at);
        if (!ReferenceEquals(pig, null) && held.TryGetValue(pig, out SpringGrip grip) && grip == this) held.Remove(pig);
        if (pig != null && !ghosts.Contains(pig)) ghosts.Add(pig);
        Relead();
        if (hands.Count == 0) aimed = false;
    }

    private void Relead()
    {
        PlayerAvatar next = Leader;
        if (ReferenceEquals(next, leader)) return;
        leader = next;
        if (leader == null) return;
        View(leader, out _, out float yaw, out _);
        leaderTurn = Quaternion.Euler(0f, -yaw, 0f) * load.rotation;
    }

    private void Aim(Vector3 centre, float deltaTime)
    {
        Vector3 sum = Vector3.zero;
        foreach (Hand hand in hands)
        {
            hand.Target = TargetFor(hand);
            Vector3 reach = kind == CarryKind.Weighed
                ? body.position + body.rotation * Vector3.Scale(hand.Point, load.lossyScale) - centre
                : Vector3.zero;
            hand.Gap = hand.Target - reach - centre;
            sum += hand.Target - reach;
        }
        Vector3 wanted = sum / hands.Count;
        if (!aimed)
        {
            aim = wanted;
            aimVelocity = Vector3.zero;
            aimed = true;
            return;
        }
        Vector3 next = Vector3.Lerp(aim, wanted, 1f - Mathf.Exp(-AimSharpness * deltaTime));
        aimVelocity = (next - aim) / deltaTime;
        aim = next;
    }

    private void Turn(Vector3 centre, float share)
    {
        if (leader == null) return;
        View(leader, out _, out float yaw, out _);
        Quaternion wanted = Quaternion.Euler(0f, yaw, 0f) * leaderTurn;
        if (kind == CarryKind.Weighed && share >= 1f) wanted = Sway(aim - centre) * wanted;
        Quaternion error = wanted * Quaternion.Inverse(body.rotation);
        if (error.w < 0f) error = new Quaternion(-error.x, -error.y, -error.z, -error.w);
        error.ToAngleAxis(out float angle, out Vector3 axis);
        if (float.IsNaN(axis.x) || float.IsInfinity(axis.x)) return;
        Vector3 spin = axis * (angle * Mathf.Deg2Rad * tuning.carryTurnSpring) - body.angularVelocity * tuning.carryTurnDamping;
        float limit = kind == CarryKind.BigDish ? MaxTurnAcceleration : Mathf.Lerp(WeakTurnAcceleration, MaxTurnAcceleration, share);
        body.AddTorque(Vector3.ClampMagnitude(spin, limit), ForceMode.Acceleration);
    }

    private Quaternion Sway(Vector3 gap)
    {
        gap.y = 0f;
        float distance = gap.magnitude;
        if (distance < 0.001f) return Quaternion.identity;
        float lean = Mathf.Min(distance * tuning.carrySwayPerMetre, tuning.carrySwayMost);
        return Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, gap / distance));
    }

    private void Slip(float deltaTime, bool lifted)
    {
        float limit = SlipDistance * SlipDistance;
        foreach (Hand hand in hands)
        {
            Vector3 gap = hand.Gap;
            if (!lifted) gap.y = 0f;
            hand.Slipping = gap.sqrMagnitude > limit ? hand.Slipping + deltaTime : 0f;
            if (hand.Slipping >= tuning.carrySlipSeconds) hand.Lost = true;
        }
    }

    private void Scrape(bool lifted)
    {
        if (lifted || Time.time >= groundedUntil || Time.time < nextScrape) return;
        Vector3 flat = body.linearVelocity;
        flat.y = 0f;
        if (flat.sqrMagnitude < tuning.carryScrapeQuietSpeed * tuning.carryScrapeQuietSpeed) return;
        nextScrape = Time.time + tuning.carryScrapeInterval;
        HouseNoise noise = HouseNoise.ForScene(load.gameObject.scene);
        if (noise != null) noise.Emit(body.worldCenterOfMass, tuning.carryScrapeLoudness, NoiseKind.Other, Leader);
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
        if (hands.Count == 0 || collision.rigidbody != null || collision.collider is CharacterController) return;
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
        if (push.sqrMagnitude < 0.0001f || highest - Bottom() > tuning.carryDragStep) return;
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => held.Clear();
}
