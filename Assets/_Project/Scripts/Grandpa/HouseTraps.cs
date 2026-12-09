using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.SceneManagement;

public struct TrapState
{
    public bool Laid;
    public bool Sprung;
    public byte Turn;
    public float Size;
    public float Yaw;
    public Vector3 Position;
}

public sealed class HouseTraps : NetworkBehaviour
{
    private const float ProbeHeight = 0.6f;
    private const float FloorTolerance = 0.45f;
    private const float FloorGap = 0.003f;
    private const float WallGap = 0.15f;
    private const float RimShare = 0.75f;
    private const float RimTolerance = 0.03f;
    private const float RimProbeHeight = 0.2f;
    private const float LevelFloor = 0.9f;
    private const float SameFloor = 1.2f;
    private const int RimRays = 6;
    private const int Nearer = 3;

    private static readonly List<HouseTraps> instances = new List<HouseTraps>();

    [Tooltip("Spills kept ready in the scene. A dish emptied on the floor takes a free one of its kind, or the oldest.")]
    [SerializeField] private HouseTrap[] slots = new HouseTrap[0];

    private readonly SyncList<TrapState> states = new SyncList<TrapState>();
    private readonly List<PlayerAvatar> pigs = new List<PlayerAvatar>();
    private readonly RaycastHit[] hits = new RaycastHit[12];
    private TrapState[] offline = new TrapState[0];
    private bool[] known = new bool[0];
    private uint[] laidAt = new uint[0];
    private uint sequence;
    private int laidCount;
    private GrandpaTuning tuning;
    private HouseRound round;

    public int Count => slots.Length;

    private bool OfflineMode => NetworkLobby.Instance == null || NetworkLobby.Instance.Offline;
    private bool Networked => NetworkObject != null && IsServerInitialized;
    private bool Driving => OfflineMode || Networked;

    public static HouseTraps ForScene(Scene scene)
    {
        foreach (HouseTraps registry in instances)
            if (registry != null && registry.gameObject.scene == scene) return registry;
        return null;
    }

    public HouseTrap Slot(int index) => index >= 0 && index < slots.Length ? slots[index] : null;

    public TrapState State(int index)
    {
        if (index < 0 || index >= slots.Length) return default;
        if (OfflineMode) return index < offline.Length ? offline[index] : default;
        return index < states.Count ? states[index] : default;
    }

    public bool Laid(int index) => State(index).Laid;
    public Vector3 Position(int index) => State(index).Position;
    public FoodSpill Kind(int index) => Slot(index) != null ? slots[index].Kind : FoodSpill.None;
    public float Radius(int index) => Slot(index) != null ? slots[index].Radius * State(index).Size : 0f;
    public bool Known(int index) => index >= 0 && index < known.Length && known[index];

    public void Notice(int index)
    {
        if (Driving && index >= 0 && index < known.Length) known[index] = true;
    }

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        offline = new TrapState[slots.Length];
        known = new bool[slots.Length];
        laidAt = new uint[slots.Length];
        states.OnChange += OnStateChanged;
    }

    private void OnEnable() { if (!instances.Contains(this)) instances.Add(this); }
    private void OnDisable() => instances.Remove(this);

    public override void OnStartServer()
    {
        base.OnStartServer();
        states.Clear();
        laidCount = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            states.Add(default);
            known[i] = false;
        }
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (IsServerInitialized) return;
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] != null) slots[i].Show(State(i), true);
    }

    private void OnStateChanged(SyncListOperation op, int index, TrapState previous, TrapState next, bool asServer)
    {
        if (index >= 0 && index < slots.Length && slots[index] != null) slots[index].Show(next, false);
    }

    private void Set(int index, TrapState next)
    {
        if (OfflineMode) offline[index] = next;
        else if (index < states.Count) states[index] = next;
        if (slots[index] != null) slots[index].Show(next, false);
    }

    public float Size(float share) => Mathf.Lerp(tuning.trapSmallestShare, 1f, Mathf.Clamp01(share));

    public bool Fits(FoodSpill kind, PlayerAvatar pig, float share, out Vector3 floor)
    {
        floor = default;
        HouseTrap model = Model(kind);
        return model != null && pig != null && FloorAhead(pig, model.Radius * Size(share), out floor);
    }

    public bool Lay(FoodSpill kind, PlayerAvatar pig, float share, out Vector3 floor)
    {
        floor = default;
        if (!Driving || !Fits(kind, pig, share, out floor)) return false;
        int index = Free(kind);
        if (index < 0) return false;
        TrapState next = State(index);
        if (!next.Laid) laidCount++;
        next.Laid = true;
        next.Sprung = false;
        next.Turn++;
        next.Size = Size(share);
        next.Yaw = Random.Range(0f, 360f);
        next.Position = floor;
        known[index] = false;
        laidAt[index] = ++sequence;
        Set(index, next);
        HouseNoise noise = HouseNoise.ForScene(gameObject.scene);
        if (noise != null)
            noise.Emit(floor, kind == FoodSpill.Peas ? tuning.scatterLoudness : tuning.pourLoudness, NoiseKind.Other, pig);
        return true;
    }

    public int Under(Vector3 feet, float reach)
    {
        if (laidCount == 0) return -1;
        for (int i = 0; i < slots.Length; i++)
        {
            TrapState state = State(i);
            if (!state.Laid || slots[i] == null) continue;
            Vector3 offset = feet - state.Position;
            if (Mathf.Abs(offset.y) > SameFloor) continue;
            offset.y = 0f;
            float limit = slots[i].Radius * state.Size + reach;
            if (offset.sqrMagnitude <= limit * limit) return i;
        }
        return -1;
    }

    public void Spring(int index)
    {
        if (!Driving || index < 0 || index >= slots.Length) return;
        TrapState next = State(index);
        if (!next.Laid) return;
        next.Laid = false;
        next.Sprung = true;
        laidCount = Mathf.Max(0, laidCount - 1);
        Set(index, next);
    }

    private HouseTrap Model(FoodSpill kind)
    {
        foreach (HouseTrap slot in slots)
            if (slot != null && slot.Kind == kind) return slot;
        return null;
    }

    private int Free(FoodSpill kind)
    {
        int oldest = -1;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null || slots[i].Kind != kind) continue;
            if (!State(i).Laid) return i;
            if (oldest < 0 || laidAt[i] < laidAt[oldest]) oldest = i;
        }
        return oldest;
    }

    private void Update()
    {
        if (!Driving || laidCount == 0) return;
        if (round == null) round = HouseRound.ForScene(gameObject.scene);
        if (round != null && !round.Running) return;
        PlayerRegistry.GetPlayers(gameObject.scene, pigs);
        foreach (PlayerAvatar pig in pigs)
        {
            if (pig == null || !pig.isActiveAndEnabled || !pig.IsAlive || pig.CrouchAmount > 0.5f || !HouseNoise.OnGround(pig)) continue;
            if (!pig.TryGetComponent(out PlayerKnockdown footing) || !footing.CanFall) continue;
            if (pig.TryGetComponent(out PigCapture capture) && capture.IsHeld) continue;
            if (HouseNoise.GroundSpeed(pig) < tuning.runSpeedThreshold * PigClassPreset.For(pig).MovementMultiplier) continue;
            int index = Under(pig.Position, tuning.trapFootReach.y);
            if (index < 0) continue;
            Vector3 heading = pig.Velocity;
            heading.y = 0f;
            if (heading.sqrMagnitude < 1f) heading = pig.transform.forward;
            if (!footing.TryFall(heading, tuning.pigSlipSeconds)) continue;
            slots[index].Slip();
            if (Networked) SlipObserversRpc((byte)index);
        }
    }

    [ObserversRpc(ExcludeServer = true)]
    private void SlipObserversRpc(byte index)
    {
        if (!IsServerInitialized && index < slots.Length && slots[index] != null) slots[index].Slip();
    }

    private bool FloorAhead(PlayerAvatar pig, float radius, out Vector3 floor)
    {
        PhysicsScene physics = gameObject.scene.GetPhysicsScene();
        Vector3 feet = pig.Position;
        Vector3 start = feet + Vector3.up * ProbeHeight;
        Vector3 forward = pig.transform.forward;
        forward.y = 0f;
        forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
        float distance = tuning.trapThrowDistance;
        float reach = distance + radius + WallGap;
        if (Solid(physics, start, forward, reach, out RaycastHit wall)) distance = Mathf.Max(0f, wall.distance - radius - WallGap);
        for (int step = 0; step <= Nearer; step++)
        {
            Vector3 above = start + forward * (distance * (1f - (float)step / Nearer));
            if (Flat(physics, above, feet.y, radius, out floor)) return true;
        }
        floor = default;
        return false;
    }

    private bool Flat(PhysicsScene physics, Vector3 above, float level, float radius, out Vector3 floor)
    {
        floor = default;
        if (!Solid(physics, above, Vector3.down, ProbeHeight + FloorTolerance, out RaycastHit ground) ||
            Mathf.Abs(ground.point.y - level) > FloorTolerance || ground.normal.y < LevelFloor) return false;
        Vector3 centre = ground.point;
        float rim = radius * RimShare;
        for (int ray = 0; ray < RimRays; ray++)
        {
            float angle = ray * Mathf.PI * 2f / RimRays;
            var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 low = centre + Vector3.up * RimProbeHeight;
            if (Solid(physics, low, outward, rim, out _)) return false;
            if (!Solid(physics, low + outward * rim, Vector3.down, RimProbeHeight + RimTolerance, out RaycastHit edge) ||
                Mathf.Abs(edge.point.y - centre.y) > RimTolerance) return false;
        }
        floor = centre + Vector3.up * FloorGap;
        return true;
    }

    private bool Solid(PhysicsScene physics, Vector3 origin, Vector3 direction, float length, out RaycastHit nearest)
    {
        nearest = default;
        int count = physics.Raycast(origin, direction, hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider collider = hits[i].collider;
            if (hits[i].distance >= best || collider.attachedRigidbody != null || collider is CharacterController ||
                collider.GetComponentInParent<PlayerAvatar>() != null || collider.GetComponentInParent<GrandpaBrain>() != null ||
                collider.GetComponentInParent<GrandpaFood>() != null) continue;
            best = hits[i].distance;
            nearest = hits[i];
        }
        return best < float.PositiveInfinity;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instances.Clear();
}
