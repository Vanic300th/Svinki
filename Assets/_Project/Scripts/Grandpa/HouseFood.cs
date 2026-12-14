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
    private const float TurnJitter = 20f;
    private const float PigEye = 1.6f;
    private const float SpotLift = 0.15f;
    private const float NoticeDistance = 22f;
    private const float LooseReach = 0.2f;
    private const FoodPlace Tucked = FoodPlace.Stash | FoodPlace.Fridge;
    private const double FeastPull = 60d;
    private static readonly string[] FeastRooms = { "Kitchen", "Dining room", "Living room" };

    [SerializeField] private GrandpaFood[] items = new GrandpaFood[0];
    [Tooltip("Where dishes may be laid out. Each level the host spreads the dishes over these at random.")]
    [SerializeField] private FoodSpot[] spots = new FoodSpot[0];

    private readonly SyncList<FoodState> states = new SyncList<FoodState>();
    private readonly List<int> leftovers = new List<int>();
    private readonly List<int> batch = new List<int>();
    private readonly List<PlayerAvatar> pigs = new List<PlayerAvatar>();
    private readonly List<double> weights = new List<double>();
    private readonly System.Random random = new System.Random();
    private readonly HashSet<int> starters = new HashSet<int>();
    private string feast;
    private FoodState[] offline = new FoodState[0];
    private bool[] laid = new bool[0];
    private byte[] start = new byte[0];
    private uint[] heard = new uint[0];
    private Vector3[] points = new Vector3[0];
    private int[][] nearby = new int[0][];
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

    public static HouseFood ForScene(Scene scene) => SceneRegistry<HouseFood>.ForScene(scene);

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
        position = spots[spot].transform.position;
        rotation = Facing(index, spot);
        return true;
    }

    private Quaternion Facing(int index, int spot) =>
        spots[spot].transform.rotation * Quaternion.Euler(0f, Mathf.Repeat(spot * 47.3f + index * 91.7f, TurnJitter * 2f) - TurnJitter, 0f);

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

    private void Start()
    {
        var hint = new GameObject("Starter hint");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hint, gameObject.scene);
        hint.AddComponent<HouseStarterHint>();
    }

    private void OnEnable() => SceneRegistry<HouseFood>.Add(this);
    private void OnDisable() => SceneRegistry<HouseFood>.Remove(this);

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
        starters.Clear();
        feast = null;
        if (spots.Length == 0)
        {
            for (int i = 0; i < items.Length; i++) laid[i] = true;
            return states;
        }
        int[] taken = Occupants(states);
        LeaveSnacks(states, taken);
        LayStarter(states, taken);
        Spread(states, taken, 1, null);
        return states;
    }

    public const float StarterReach = 15f;

    public static bool StarterCandidate(GrandpaFood food) =>
        food != null && food.Definition != null && !food.Definition.Heavy && food.FromPigs <= 1;

    public static bool LooksLikeApple(GrandpaFood food) =>
        food != null && food.Definition != null && food.Definition.name.IndexOf("apple", System.StringComparison.OrdinalIgnoreCase) >= 0;

    private void LayStarter(FoodState[] states, int[] taken)
    {
        int count = HouseLayout.PigSpawnCount(gameObject.scene);
        for (int slot = 0; slot < count; slot++) LayStarter(states, taken, HouseLayout.PigSpawn(gameObject.scene, slot));
    }

    private void LayStarter(FoodState[] states, int[] taken, Vector3 spawn)
    {
        int best = -1;
        for (int i = 0; i < items.Length; i++)
        {
            if (laid[i] || !StarterCandidate(items[i])) continue;
            if (best < 0 || LooksLikeApple(items[i]) && !LooksLikeApple(items[best]) ||
                LooksLikeApple(items[i]) == LooksLikeApple(items[best]) && items[i].StageCount < items[best].StageCount)
                best = i;
        }
        if (best < 0) return;
        starters.Add(best);
        int nearest = -1;
        float nearestDistance = StarterReach * StarterReach;
        for (int spot = 0; spot < spots.Length; spot++)
        {
            if (spots[spot] == null || !Clear(best, spot, taken)) continue;
            float distance = (spots[spot].transform.position - spawn).sqrMagnitude;
            if (distance < nearestDistance) { nearestDistance = distance; nearest = spot; }
        }
        if (nearest >= 0) Lay(states, taken, best, nearest);
    }

    public void Admit(int pigCount, bool unseen)
    {
        if (!Driving || !LaidOut || laid.Length != items.Length || !OfflineMode && states.Count != items.Length) return;
        var current = new FoodState[items.Length];
        for (int i = 0; i < items.Length; i++) current[i] = State(i);
        int[] taken = Occupants(current);
        bool[] usable = null;
        if (unseen)
        {
            PlayerRegistry.GetPlayers(gameObject.scene, pigs);
            usable = new bool[spots.Length];
            for (int spot = 0; spot < spots.Length; spot++) usable[spot] = spots[spot] != null && Unseen(spots[spot].transform.position);
        }
        Spread(current, taken, pigCount, usable);
        for (int i = 0; i < items.Length; i++)
            if (current[i].Spot != State(i).Spot) Set(i, current[i]);
    }

    public string Feast(int pigCount)
    {
        if (!Driving || !LaidOut || laid.Length != items.Length || !OfflineMode && states.Count != items.Length) return null;
        feast = FeastArea();
        if (feast == null) return null;
        var current = new FoodState[items.Length];
        for (int i = 0; i < items.Length; i++) current[i] = State(i);
        PlayerRegistry.GetPlayers(gameObject.scene, pigs);
        var usable = new bool[spots.Length];
        for (int spot = 0; spot < spots.Length; spot++) usable[spot] = spots[spot] != null && Unseen(spots[spot].transform.position);
        for (int i = 0; i < items.Length; i++)
        {
            int spot = current[i].Spot - 1;
            if (!laid[i] || starters.Contains(i) || start[i] > 0 || current[i].Moved || current[i].Stage > 0) continue;
            if (spot < 0 || spot >= spots.Length || spots[spot] == null || spots[spot].Area == feast || !usable[spot]) continue;
            laid[i] = false;
            current[i].Spot = 0;
        }
        Spread(current, Occupants(current), pigCount, usable);
        for (int i = 0; i < items.Length; i++)
            if (current[i].Spot != State(i).Spot) Set(i, current[i]);
        return feast;
    }

    private string FeastArea()
    {
        var counts = new Dictionary<string, int>();
        foreach (FoodSpot spot in spots)
            if (spot != null) counts[spot.Area] = counts.TryGetValue(spot.Area, out int seen) ? seen + 1 : 1;
        var rooms = new List<string>();
        foreach (string area in counts.Keys)
            foreach (string room in FeastRooms)
                if (area.EndsWith(room, System.StringComparison.OrdinalIgnoreCase)) rooms.Add(area);
        if (rooms.Count > 0)
        {
            rooms.Sort(System.StringComparer.Ordinal);
            return rooms[random.Next(rooms.Count)];
        }
        string most = null;
        foreach (KeyValuePair<string, int> area in counts)
            if (most == null || area.Value > counts[most]) most = area.Key;
        return most;
    }

    private void Spread(FoodState[] states, int[] taken, int pigCount, bool[] usable)
    {
        var order = new List<int>();
        var choices = new int[items.Length];
        var ties = new double[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            if (laid[i] || items[i] == null || items[i].Definition == null || items[i].FromPigs > pigCount) continue;
            for (int spot = 0; spot < spots.Length; spot++)
                if (Usable(usable, spot) && Allowed(i, spot, taken)) choices[i]++;
            ties[i] = random.NextDouble();
            order.Add(i);
        }
        order.Sort((a, b) => choices[a] != choices[b] ? choices[a].CompareTo(choices[b]) : ties[a].CompareTo(ties[b]));

        Dictionary<string, int> filled = Filled(states);
        if (feast == null) Cover(states, taken, order, usable, filled);
        var open = new List<int>();
        foreach (int i in order)
        {
            if (laid[i]) continue;
            open.Clear();
            for (int spot = 0; spot < spots.Length; spot++)
                if (Usable(usable, spot) && Allowed(i, spot, taken)) open.Add(spot);
            if (open.Count > 0) Put(states, taken, i, Pick(open, filled), filled);
        }
    }

    private void Cover(FoodState[] states, int[] taken, List<int> order, bool[] usable, Dictionary<string, int> filled)
    {
        var empty = new List<string>();
        foreach (KeyValuePair<string, int> area in filled)
            if (area.Value == 0) empty.Add(area.Key);
        var fitting = new Dictionary<string, int>();
        var ties = new Dictionary<string, double>();
        foreach (string area in empty)
        {
            int count = 0;
            foreach (int i in order)
                for (int spot = 0; spot < spots.Length; spot++)
                    if (Usable(usable, spot) && spots[spot] != null && spots[spot].Area == area && Allowed(i, spot, taken))
                    {
                        count++;
                        break;
                    }
            fitting[area] = count;
            ties[area] = random.NextDouble();
        }
        empty.Sort((a, b) => fitting[a] != fitting[b] ? fitting[a].CompareTo(fitting[b]) : ties[a].CompareTo(ties[b]));

        var open = new List<int>();
        foreach (string area in empty)
            if (!CoverArea(states, taken, order, usable, filled, area, true, open))
                CoverArea(states, taken, order, usable, filled, area, false, open);
    }

    private bool CoverArea(FoodState[] states, int[] taken, List<int> order, bool[] usable, Dictionary<string, int> filled, string area,
        bool exposedOnly, List<int> open)
    {
        foreach (int i in order)
        {
            if (laid[i]) continue;
            open.Clear();
            for (int spot = 0; spot < spots.Length; spot++)
                if (Usable(usable, spot) && spots[spot] != null && spots[spot].Area == area && (!exposedOnly || Exposed(spot)) &&
                    Allowed(i, spot, taken))
                    open.Add(spot);
            if (open.Count == 0) continue;
            Put(states, taken, i, Pick(open, filled), filled);
            return true;
        }
        return false;
    }

    private bool Exposed(int spot) => (spots[spot].Place & Tucked) == 0;

    private Dictionary<string, int> Filled(FoodState[] states)
    {
        var filled = new Dictionary<string, int>();
        foreach (FoodSpot spot in spots)
            if (spot != null) filled[spot.Area] = 0;
        for (int i = 0; i < states.Length; i++)
        {
            int spot = states[i].Spot - 1;
            if (!states[i].Moved && spot >= 0 && spot < spots.Length && spots[spot] != null) filled[spots[spot].Area]++;
        }
        return filled;
    }

    private int Pick(List<int> open, Dictionary<string, int> filled)
    {
        weights.Clear();
        double total = 0d;
        foreach (int spot in open)
        {
            float lean = Exposed(spot) && spots[spot].Height <= tuning.lowSpotHeight ? tuning.lowSpotWeight : 1f;
            double weight = feast == null ? lean / (1d + filled[spots[spot].Area]) : spots[spot].Area == feast ? lean * FeastPull : lean;
            weights.Add(weight);
            total += weight;
        }
        double roll = random.NextDouble() * total;
        for (int k = 0; k < open.Count; k++)
        {
            roll -= weights[k];
            if (roll <= 0d) return open[k];
        }
        return open[open.Count - 1];
    }

    private void Put(FoodState[] states, int[] taken, int index, int spot, Dictionary<string, int> filled)
    {
        Lay(states, taken, index, spot);
        filled[spots[spot].Area]++;
    }

    private void LeaveSnacks(FoodState[] states, int[] taken)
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
                if (spots[spot] != null && spots[spot].Grandpas && Clear(i, spot, taken)) open.Add(spot);
            if (open.Count == 0) continue;
            Lay(states, taken, i, open[random.Next(open.Count)]);
            states[i].Stage = (byte)random.Next(1, (dish.StageCount + 1) / 2 + 1);
            start[i] = states[i].Stage;
            wanted--;
        }
    }

    private void Lay(FoodState[] states, int[] taken, int index, int spot)
    {
        states[index].Spot = (ushort)(spot + 1);
        laid[index] = true;
        taken[spot] = index;
    }

    private int[] Occupants(FoodState[] states)
    {
        var taken = new int[spots.Length];
        for (int spot = 0; spot < spots.Length; spot++) taken[spot] = -1;
        Survey();
        for (int i = 0; i < states.Length; i++)
        {
            int spot = states[i].Spot - 1;
            if (states[i].Moved || spot < 0 || spot >= spots.Length || spots[spot] == null || items[i] == null || items[i].Definition == null)
                continue;
            taken[spot] = i;
        }
        return taken;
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

    private void Survey()
    {
        if (points.Length != spots.Length) points = new Vector3[spots.Length];
        for (int spot = 0; spot < spots.Length; spot++)
            if (spots[spot] != null) points[spot] = spots[spot].transform.position;
        float widest = 0f;
        foreach (GrandpaFood item in items)
            if (item != null && item.Definition != null) widest = Mathf.Max(widest, Reach(item.Definition.Footprint));
        float limit = widest * 2f + SpotGap;
        nearby = new int[spots.Length][];
        var close = new List<int>();
        for (int spot = 0; spot < spots.Length; spot++)
        {
            close.Clear();
            for (int other = 0; other < spots.Length; other++)
                if (other != spot && spots[spot] != null && spots[other] != null &&
                    new Vector2(points[other].x - points[spot].x, points[other].z - points[spot].z).magnitude < limit)
                    close.Add(other);
            nearby[spot] = close.ToArray();
        }
    }

    private bool Allowed(int index, int spot, int[] taken) =>
        spots[spot] != null && (spots[spot].Place & items[index].Definition.Places) != 0 && Clear(index, spot, taken);

    private bool Clear(int index, int spot, int[] taken)
    {
        FoodDefinition dish = items[index].Definition;
        if (taken[spot] >= 0 || !spots[spot].Fits(dish.Radius, dish.Height)) return false;
        foreach (int other in nearby[spot])
            if (taken[other] >= 0 && Touch(index, spot, taken[other], other)) return false;
        return true;
    }

    private bool Touch(int first, int firstSpot, int second, int secondSpot)
    {
        Vector3 from = points[firstSpot];
        Vector3 to = points[secondSpot];
        Bounds a = items[first].Definition.Footprint;
        Bounds b = items[second].Definition.Footprint;
        if (new Vector2(to.x - from.x, to.z - from.z).magnitude >= Reach(a) + Reach(b) + SpotGap) return false;
        if (from.y + a.max.y <= to.y + b.min.y || to.y + b.max.y <= from.y + a.min.y) return false;
        Quaternion turnA = Facing(first, firstSpot);
        Quaternion turnB = Facing(second, secondSpot);
        return Overlap(turnA * Vector3.right, from, turnA, a, to, turnB, b) && Overlap(turnA * Vector3.forward, from, turnA, a, to, turnB, b) &&
               Overlap(turnB * Vector3.right, from, turnA, a, to, turnB, b) && Overlap(turnB * Vector3.forward, from, turnA, a, to, turnB, b);
    }

    private static float Reach(Bounds box) =>
        new Vector2(Mathf.Max(-box.min.x, box.max.x), Mathf.Max(-box.min.z, box.max.z)).magnitude;

    private static bool Overlap(Vector3 axis, Vector3 from, Quaternion turnA, Bounds a, Vector3 to, Quaternion turnB, Bounds b)
    {
        var flat = new Vector2(axis.x, axis.z);
        if (flat.sqrMagnitude < 1e-6f) return true;
        flat.Normalize();
        Span(flat, from, turnA, a, out float lowA, out float highA);
        Span(flat, to, turnB, b, out float lowB, out float highB);
        return highA + SpotGap > lowB && highB + SpotGap > lowA;
    }

    private static void Span(Vector2 axis, Vector3 centre, Quaternion turn, Bounds box, out float low, out float high)
    {
        low = float.MaxValue;
        high = float.MinValue;
        for (int corner = 0; corner < 4; corner++)
        {
            Vector3 point = centre + turn * new Vector3((corner & 1) == 0 ? box.min.x : box.max.x, 0f, (corner & 2) == 0 ? box.min.z : box.max.z);
            float along = axis.x * point.x + axis.y * point.z;
            low = Mathf.Min(low, along);
            high = Mathf.Max(high, along);
        }
    }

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

    public void LoosenOn(HouseThing thing)
    {
        if (!Driving) return;
        Bounds area = thing.Bounds;
        area.Expand(LooseReach);
        foreach (GrandpaFood item in items)
            if (item != null) item.LoosenIn(area);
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
        if (Networked) RestObserversRpc(++sequence, (ushort)index, position, yaw);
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
    private static void ResetStatics() => SceneRegistry<HouseFood>.Clear();
}
