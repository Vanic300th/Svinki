using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.SceneManagement;

public struct FoodState
{
    public byte Stage;
    public bool Moved;
    public Vector3 Position;
    public float Yaw;
    public ushort Spot;
}

public sealed class HouseFood : NetworkBehaviour
{
    private const float SpotGap = 0.03f;
    private const float SameSurface = 0.25f;
    private const float TurnJitter = 20f;
    private const float PigEye = 1.6f;
    private const float SpotLift = 0.15f;
    private const float NoticeDistance = 22f;

    private static readonly List<HouseFood> instances = new List<HouseFood>();

    [SerializeField] private GrandpaFood[] items = new GrandpaFood[0];
    [Tooltip("Where dishes may be laid out. Each level the host spreads the dishes over these at random.")]
    [SerializeField] private FoodSpot[] spots = new FoodSpot[0];

    private readonly SyncList<FoodState> states = new SyncList<FoodState>();
    private readonly List<int> leftovers = new List<int>();
    private readonly List<int> batch = new List<int>();
    private readonly List<PlayerAvatar> pigs = new List<PlayerAvatar>();
    private readonly System.Random random = new System.Random();
    private FoodState[] offline = new FoodState[0];
    private bool[] laid = new bool[0];
    private byte[] start = new byte[0];
    private uint[] heard = new uint[0];
    private HouseTrace[] marks = new HouseTrace[0];
    private GrandpaTuning tuning;
    private uint sequence;
    private float nextSend;

    public int Count => items.Length;
    public bool LaidOut => spots.Length > 0;

    public float LaidFullness
    {
        get
        {
            float total = 0f;
            for (int i = 0; i < items.Length && i < laid.Length; i++)
                if (laid[i] && items[i] != null && items[i].Definition != null) total += items[i].Definition.SatietyFrom(start[i]);
            return total;
        }
    }

    public int LaidCount
    {
        get
        {
            int count = 0;
            foreach (bool on in laid)
                if (on) count++;
            return count;
        }
    }

    private bool OfflineMode => NetworkLobby.Instance == null || NetworkLobby.Instance.Offline;
    private bool Networked => NetworkObject != null && IsServerInitialized;
    private bool Driving => OfflineMode || Networked;

    public static HouseFood ForScene(Scene scene)
    {
        foreach (HouseFood registry in instances)
            if (registry != null && registry.gameObject.scene == scene) return registry;
        return null;
    }

    public GrandpaFood Item(int index) => index >= 0 && index < items.Length ? items[index] : null;

    public FoodSpot SpotOf(int index)
    {
        int spot = State(index).Spot - 1;
        return spot >= 0 && spot < spots.Length ? spots[spot] : null;
    }

    public bool Pose(int index, ref Vector3 position, ref Quaternion rotation)
    {
        if (!LaidOut) return true;
        int spot = State(index).Spot - 1;
        if (spot < 0 || spot >= spots.Length || spots[spot] == null) return false;
        Transform point = spots[spot].transform;
        float turn = Mathf.Repeat(spot * 47.3f + index * 91.7f, TurnJitter * 2f) - TurnJitter;
        position = point.position;
        rotation = point.rotation * Quaternion.Euler(0f, turn, 0f);
        return true;
    }

    public FoodState State(int index)
    {
        if (index < 0 || index >= items.Length) return default;
        if (OfflineMode) return index < offline.Length ? offline[index] : default;
        return index < states.Count ? states[index] : default;
    }

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        offline = OfflineMode ? Layout() : new FoodState[items.Length];
        heard = new uint[items.Length];
        marks = new HouseTrace[items.Length];
        for (int i = 0; i < items.Length; i++)
            if (items[i] != null) items[i].Bind(this, i);
        states.OnChange += OnStateChanged;
    }

    private void OnEnable() { if (!instances.Contains(this)) instances.Add(this); }
    private void OnDisable() => instances.Remove(this);

    public override void OnStartServer()
    {
        base.OnStartServer();
        states.Clear();
        leftovers.Clear();
        foreach (FoodState state in Layout()) states.Add(state);
    }

    private FoodState[] Layout()
    {
        var states = new FoodState[items.Length];
        laid = new bool[items.Length];
        start = new byte[items.Length];
        if (spots.Length == 0)
        {
            for (int i = 0; i < items.Length; i++) laid[i] = true;
            return states;
        }
        float[] space = FreeSpace(states);
        LeaveSnacks(states, space);
        Spread(states, space, 1, null);
        return states;
    }

    public void Admit(int pigCount, bool unseen)
    {
        if (!Driving || !LaidOut || laid.Length != items.Length || !OfflineMode && states.Count != items.Length) return;
        var current = new FoodState[items.Length];
        for (int i = 0; i < items.Length; i++) current[i] = State(i);
        float[] space = FreeSpace(current);
        bool[] usable = null;
        if (unseen)
        {
            PlayerRegistry.GetPlayers(gameObject.scene, pigs);
            usable = new bool[spots.Length];
            for (int spot = 0; spot < spots.Length; spot++) usable[spot] = spots[spot] != null && Unseen(spots[spot].transform.position);
        }
        Spread(current, space, pigCount, usable);
        for (int i = 0; i < items.Length; i++)
            if (current[i].Spot != State(i).Spot) Set(i, current[i]);
    }

    private void Spread(FoodState[] states, float[] space, int pigCount, bool[] usable)
    {
        var order = new List<int>();
        var choices = new int[items.Length];
        var ties = new double[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            if (laid[i] || items[i] == null || items[i].Definition == null || items[i].FromPigs > pigCount) continue;
            for (int spot = 0; spot < spots.Length; spot++)
                if (Usable(usable, spot) && Allowed(items[i].Definition, spot, space)) choices[i]++;
            ties[i] = random.NextDouble();
            order.Add(i);
        }
        order.Sort((a, b) => choices[a] != choices[b] ? choices[a].CompareTo(choices[b]) : ties[a].CompareTo(ties[b]));

        var open = new List<int>();
        foreach (int i in order)
        {
            FoodDefinition dish = items[i].Definition;
            open.Clear();
            for (int spot = 0; spot < spots.Length; spot++)
                if (Usable(usable, spot) && Allowed(dish, spot, space)) open.Add(spot);
            if (open.Count > 0) Lay(states, space, i, open[random.Next(open.Count)]);
        }
    }

    private void LeaveSnacks(FoodState[] states, float[] space)
    {
        Vector2Int range = tuning.grandpaSnacks;
        int wanted = random.Next(Mathf.Max(0, Mathf.Min(range.x, range.y)), Mathf.Max(0, Mathf.Max(range.x, range.y)) + 1);
        var candidates = new List<int>();
        for (int i = 0; i < items.Length; i++)
            if (items[i] != null && items[i].Definition != null && items[i].Definition.GrandpaSnack && items[i].FromPigs <= 1 &&
                items[i].StageCount > 1)
                candidates.Add(i);
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            (candidates[i], candidates[other]) = (candidates[other], candidates[i]);
        }

        var open = new List<int>();
        foreach (int i in candidates)
        {
            if (wanted <= 0) break;
            FoodDefinition dish = items[i].Definition;
            open.Clear();
            for (int spot = 0; spot < spots.Length; spot++)
                if (spots[spot] != null && spots[spot].Grandpas && space[spot] >= 0f && spots[spot].Fits(dish.Radius, dish.Height, space[spot]))
                    open.Add(spot);
            if (open.Count == 0) continue;
            Lay(states, space, i, open[random.Next(open.Count)]);
            states[i].Stage = (byte)random.Next(1, (dish.StageCount + 1) / 2 + 1);
            start[i] = states[i].Stage;
            wanted--;
        }
    }

    private void Lay(FoodState[] states, float[] space, int index, int spot)
    {
        states[index].Spot = (ushort)(spot + 1);
        laid[index] = true;
        Occupy(space, spot, items[index].Definition.Radius);
    }

    private float[] FreeSpace(FoodState[] states)
    {
        var space = new float[spots.Length];
        for (int spot = 0; spot < spots.Length; spot++) space[spot] = spots[spot] != null ? spots[spot].Room : -1f;
        for (int i = 0; i < states.Length; i++)
        {
            int spot = states[i].Spot - 1;
            if (states[i].Moved || spot < 0 || spot >= spots.Length || spots[spot] == null || items[i] == null || items[i].Definition == null)
                continue;
            Occupy(space, spot, items[i].Definition.Radius);
        }
        return space;
    }

    private void Occupy(float[] space, int chosen, float radius)
    {
        Vector3 centre = spots[chosen].transform.position;
        space[chosen] = -1f;
        for (int other = 0; other < spots.Length; other++)
        {
            if (space[other] < 0f) continue;
            Vector3 offset = spots[other].transform.position - centre;
            if (Mathf.Abs(offset.y) > SameSurface) continue;
            offset.y = 0f;
            space[other] = Mathf.Min(space[other], offset.magnitude - radius - SpotGap);
        }
    }

    private bool Unseen(Vector3 spot)
    {
        Vector3 point = spot + Vector3.up * SpotLift;
        foreach (PlayerAvatar pig in pigs)
        {
            if (pig == null) continue;
            Vector3 eye = pig.transform.position + Vector3.up * PigEye;
            if ((point - eye).sqrMagnitude > NoticeDistance * NoticeDistance) continue;
            if (!Physics.Linecast(eye, point, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        }
        return true;
    }

    private static bool Usable(bool[] usable, int spot) => usable == null || usable[spot];

    private bool Allowed(FoodDefinition dish, int spot, float[] space) =>
        spots[spot] != null && space[spot] >= 0f && (spots[spot].Place & dish.Places) != 0 && spots[spot].Fits(dish.Radius, dish.Height, space[spot]);

    public override void OnStartClient()
    {
        base.OnStartClient();
        RefreshAll();
    }

    private void OnStateChanged(SyncListOperation op, int index, FoodState previous, FoodState next, bool asServer)
    {
        if (index >= 0 && index < items.Length) items[index]?.Refresh();
        else RefreshAll();
    }

    private void RefreshAll()
    {
        foreach (GrandpaFood item in items)
            if (item != null) item.Refresh();
    }

    private void Set(int index, FoodState next)
    {
        if (OfflineMode) offline[index] = next;
        else if (index < states.Count) states[index] = next;
        items[index]?.Refresh();
    }

    public void Place(int index, Vector3 position)
    {
        if (!Driving || index < 0 || index >= items.Length) return;
        FoodState next = State(index);
        next.Moved = true;
        next.Position = position;
        next.Yaw = items[index] != null ? items[index].transform.eulerAngles.y : 0f;
        Set(index, next);
        if (next.Stage > 0) Mark(index, position);
    }

    public void Rest(int index, Vector3 position, float yaw)
    {
        if (!Driving || index < 0 || index >= items.Length) return;
        FoodState next = State(index);
        next.Moved = true;
        next.Position = position;
        next.Yaw = yaw;
        Set(index, next);
        if (next.Stage > 0) Mark(index, position);
        if (Networked) RestObserversRpc(++sequence, (ushort)index, position, yaw);
    }

    public void Unmark(int index)
    {
        if (!Driving || index < 0 || index >= marks.Length) return;
        HouseTrace mark = marks[index];
        marks[index] = null;
        if (mark != null && !mark.Noticed) HouseTraces.ForScene(gameObject.scene)?.Forget(mark);
    }

    private void Mark(int index, Vector3 position)
    {
        HouseTraces traces = HouseTraces.ForScene(gameObject.scene);
        if (traces == null) return;
        HouseTrace mark = marks[index];
        if (mark != null && !mark.Noticed) mark.Position = position;
        else marks[index] = traces.Leave(position, TraceKind.Anomaly);
    }

    public bool EatStage(int index, PlayerAvatar eater)
    {
        if (!Driving || index < 0 || index >= items.Length || items[index] == null) return false;
        int count = items[index].StageCount;
        FoodState next = State(index);
        if (next.Stage >= count) return true;
        float fullness = items[index].Definition != null ? items[index].Definition.Satiety(next.Stage) : 0f;
        next.Stage++;
        Set(index, next);
        HouseRound.ForScene(gameObject.scene)?.Credit(eater, fullness);
        if (next.Stage < count) return false;
        Leave(index);
        return true;
    }

    public void Empty(int index, Vector3 position, float yaw)
    {
        if (!Driving || index < 0 || index >= items.Length || items[index] == null) return;
        int count = items[index].StageCount;
        FoodState next = State(index);
        if (next.Stage >= count) return;
        next.Stage = (byte)count;
        next.Moved = true;
        next.Position = position;
        next.Yaw = yaw;
        Set(index, next);
        Unmark(index);
        Leave(index);
    }

    private void Leave(int index)
    {
        leftovers.Add(index);
        while (leftovers.Count > tuning.leftoverLimit)
        {
            int oldest = leftovers[0];
            leftovers.RemoveAt(0);
            FoodState crumbled = State(oldest);
            crumbled.Stage = (byte)(items[oldest].StageCount + 1);
            Set(oldest, crumbled);
            Unmark(oldest);
        }
    }

    private void FixedUpdate()
    {
        if (!Networked || Time.time < nextSend) return;
        nextSend = Time.time + tuning.carrySendInterval;
        batch.Clear();
        for (int i = 0; i < items.Length; i++)
            if (items[i] != null && items[i].Carry != null && items[i].Carry.Moving) batch.Add(i);
        if (batch.Count == 0) return;
        var ids = new ushort[batch.Count];
        var positions = new Vector3[batch.Count];
        var yaws = new float[batch.Count];
        var velocities = new Vector3[batch.Count];
        for (int i = 0; i < batch.Count; i++)
        {
            Rigidbody body = items[batch[i]].Carry.Body;
            ids[i] = (ushort)batch[i];
            positions[i] = body.position;
            yaws[i] = body.rotation.eulerAngles.y;
            velocities[i] = body.linearVelocity;
        }
        PosesObserversRpc(++sequence, ids, positions, yaws, velocities);
    }

    [ObserversRpc(ExcludeServer = true)]
    private void PosesObserversRpc(uint sent, ushort[] ids, Vector3[] positions, float[] yaws, Vector3[] velocities,
        Channel channel = Channel.Unreliable)
    {
        if (IsServerInitialized || ids == null || positions == null || yaws == null || velocities == null) return;
        float roundTrip = TimeManager != null ? TimeManager.RoundTripTime * 0.001f : 0f;
        int count = Mathf.Min(ids.Length, Mathf.Min(positions.Length, Mathf.Min(yaws.Length, velocities.Length)));
        for (int i = 0; i < count; i++) Hear(sent, ids[i], positions[i], yaws[i], velocities[i], false, roundTrip);
    }

    [ObserversRpc(ExcludeServer = true)]
    private void RestObserversRpc(uint sent, ushort id, Vector3 position, float yaw)
    {
        if (!IsServerInitialized) Hear(sent, id, position, yaw, Vector3.zero, true, 0f);
    }

    private void Hear(uint sent, int index, Vector3 position, float yaw, Vector3 velocity, bool rest, float roundTrip)
    {
        if (index < 0 || index >= items.Length || index >= heard.Length || sent <= heard[index]) return;
        SpringCarry carry = items[index] != null ? items[index].Carry : null;
        if (carry == null) return;
        heard[index] = sent;
        carry.Hear(position, yaw, velocity, rest, roundTrip);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instances.Clear();
}
