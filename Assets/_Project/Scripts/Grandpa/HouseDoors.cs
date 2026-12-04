using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class HouseDoors : NetworkBehaviour
{
    private const float GrandpaSearchInterval = 1f;
    private const float BumpInterval = 0.2f;
    private const float BumpReach = 0.35f;
    private const float BumpHeight = 2.5f;
    private const float SwingStep = 0.01f;
    private const float SwingRest = 0.001f;

    private static readonly List<HouseDoors> instances = new List<HouseDoors>();

    [SerializeField] private HouseDoor[] leaves = new HouseDoor[0];

    private readonly List<PlayerAvatar> pigs = new List<PlayerAvatar>();
    private GrandpaTuning tuning;
    private GrandpaBrain grandpa;
    private int[][] members = new int[0][];
    private bool[] open = new bool[0];
    private float[] shares = new float[0];
    private float[] speeds = new float[0];
    private bool[] heavy = new bool[0];
    private float[] busyUntil = new float[0];
    private float nextGrandpaSearch;
    private float nextBump;

    public int Count => open.Length;

    private bool OfflineMode => NetworkLobby.Instance == null || NetworkLobby.Instance.Offline;
    private bool Networked => NetworkObject != null && IsServerInitialized;
    private bool Driving => OfflineMode || Networked;

    public static HouseDoors ForScene(Scene scene)
    {
        foreach (HouseDoors registry in instances)
            if (registry != null && registry.gameObject.scene == scene) return registry;
        return null;
    }

    public bool IsOpen(HouseDoor leaf) => leaf != null && leaf.Set >= 0 && leaf.Set < open.Length && open[leaf.Set];

    public bool IsOpen(int set) => set >= 0 && set < open.Length && open[set];

    public string Prompt(HouseDoor leaf)
    {
        bool russian = GameLanguage.Code == "ru";
        bool lid = leaf != null && leaf.Lid;
        bool house = leaf != null && leaf.Heavy;
        if (IsOpen(leaf))
        {
            if (lid) return russian ? "E — закрыть крышку" : "E — close the lid";
            if (house) return russian ? "E — закрыть дверь" : "E — close the door";
            return russian ? "E — закрыть дверцу" : "E — close the door";
        }
        if (lid) return russian ? "E — открыть крышку" : "E — open the lid";
        if (house) return russian ? "E — открыть дверь" : "E — open the door";
        return russian ? "E — открыть дверцу" : "E — open the door";
    }

    public void Use(HouseDoor leaf, PlayerAvatar player)
    {
        if (leaf == null || player == null || leaf.Set < 0 || leaf.Set >= open.Length) return;
        if (Driving) Toggle(leaf.Set, player);
        else ToggleServerRpc((ushort)leaf.Set);
    }

    public void Open(HidingSpot spot)
    {
        if (!Driving || spot == null) return;
        foreach (HouseDoor leaf in spot.Doors)
            if (leaf != null) Apply(leaf.Set, true, null);
    }

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        int count = 0;
        foreach (HouseDoor leaf in leaves)
            if (leaf != null) count = Mathf.Max(count, leaf.Set + 1);
        var groups = new List<int>[count];
        for (int i = 0; i < leaves.Length; i++)
        {
            if (leaves[i] == null) continue;
            int set = leaves[i].Set;
            if (groups[set] == null) groups[set] = new List<int>();
            groups[set].Add(i);
        }
        members = new int[count][];
        open = new bool[count];
        shares = new float[count];
        speeds = new float[count];
        heavy = new bool[count];
        busyUntil = new float[count];
        for (int set = 0; set < count; set++)
        {
            members[set] = groups[set] != null ? groups[set].ToArray() : new int[0];
            foreach (int index in members[set])
            {
                open[set] |= leaves[index].StartsOpen;
                heavy[set] |= leaves[index].Heavy;
            }
            shares[set] = open[set] ? 1f : 0f;
            Turn(set);
        }
    }

    private void OnEnable() { if (!instances.Contains(this)) instances.Add(this); }
    private void OnDisable() => instances.Remove(this);

    public override void OnSpawnServer(NetworkConnection connection)
    {
        base.OnSpawnServer(connection);
        StatesTargetRpc(connection, open);
    }

    private void Update()
    {
        float step = Time.deltaTime / Mathf.Max(0.05f, tuning.doorSeconds);
        for (int set = 0; set < open.Length; set++)
        {
            float wanted = open[set] ? 1f : 0f;
            if (heavy[set])
            {
                if (Swing(set, wanted)) Turn(set);
                continue;
            }
            if (Mathf.Approximately(shares[set], wanted)) continue;
            shares[set] = Mathf.MoveTowards(shares[set], wanted, step);
            Turn(set);
        }
        if (Driving && Time.time >= nextBump)
        {
            nextBump = Time.time + BumpInterval;
            Bump();
        }
    }

    private bool Swing(int set, float wanted)
    {
        float share = shares[set];
        float speed = speeds[set];
        if (Mathf.Abs(share - wanted) < SwingRest && Mathf.Abs(speed) < SwingRest)
        {
            if (share == wanted && speed == 0f) return false;
            shares[set] = wanted;
            speeds[set] = 0f;
            return true;
        }
        int steps = Mathf.Max(1, Mathf.CeilToInt(Time.deltaTime / SwingStep));
        float delta = Time.deltaTime / steps;
        for (int i = 0; i < steps; i++)
        {
            speed += (tuning.heavyDoorStiffness * (wanted - share) - tuning.heavyDoorDamping * speed) * delta;
            share += speed * delta;
            if (share < 0f)
            {
                share = 0f;
                speed = -speed * tuning.heavyDoorBounce;
            }
        }
        shares[set] = share;
        speeds[set] = speed;
        return true;
    }

    private void Turn(int set)
    {
        float eased = heavy[set] ? shares[set] : Mathf.SmoothStep(0f, 1f, shares[set]);
        foreach (int index in members[set]) leaves[index].Turn(eased);
    }

    private void Bump()
    {
        if (grandpa == null && Time.unscaledTime >= nextGrandpaSearch)
        {
            nextGrandpaSearch = Time.unscaledTime + GrandpaSearchInterval;
            foreach (GrandpaBrain candidate in FindObjectsByType<GrandpaBrain>())
            {
                if (candidate.gameObject.scene != gameObject.scene) continue;
                grandpa = candidate;
                break;
            }
        }
        if (grandpa == null || grandpa.State == GrandpaState.CheckHide) return;
        Vector3 feet = grandpa.transform.position;
        for (int set = 0; set < open.Length; set++)
        {
            if (!open[set] || Time.time < busyUntil[set]) continue;
            foreach (int index in members[set])
            {
                Collider shape = leaves[index].Shape;
                if (shape == null) continue;
                Bounds reach = shape.bounds;
                if (feet.y > reach.max.y || feet.y + BumpHeight < reach.min.y) continue;
                reach.Expand(new Vector3(BumpReach * 2f, 0f, BumpReach * 2f));
                if (feet.x < reach.min.x || feet.x > reach.max.x || feet.z < reach.min.z || feet.z > reach.max.z) continue;
                Apply(set, false, null);
                break;
            }
        }
    }

    private void Toggle(int set, PlayerAvatar player)
    {
        if (Time.time < busyUntil[set] || !Allowed(set, player)) return;
        Apply(set, !open[set], player);
    }

    private bool Allowed(int set, PlayerAvatar player)
    {
        if (!player.IsAlive || player.gameObject.scene != gameObject.scene) return false;
        var knockdown = player.GetComponent<PlayerKnockdown>();
        if (knockdown != null && knockdown.IsDown) return false;
        var capture = player.GetComponent<PigCapture>();
        if (capture != null && capture.IsHeld) return false;
        Vector3 eye = player.EyePosition;
        float reach = tuning.doorReach * tuning.doorReach;
        foreach (int index in members[set])
        {
            Collider shape = leaves[index].Shape;
            Vector3 point = shape != null ? shape.ClosestPoint(eye) : leaves[index].transform.position;
            if ((point - eye).sqrMagnitude <= reach) return true;
        }
        return false;
    }

    private void Apply(int set, bool value, PlayerAvatar source)
    {
        if (set < 0 || set >= open.Length || open[set] == value) return;
        open[set] = value;
        busyUntil[set] = Time.time + (heavy[set] ? tuning.heavyDoorSeconds : tuning.doorSeconds);
        if (source != null && members[set].Length > 0)
        {
            HouseNoise noise = HouseNoise.ForScene(gameObject.scene);
            float loudness = heavy[set] ? tuning.heavyDoorLoudness : tuning.doorLoudness;
            if (noise != null) noise.Emit(leaves[members[set][0]].transform.position, loudness, NoiseKind.Other, source);
        }
        if (Networked) StateObserversRpc((ushort)set, value);
    }

    private PlayerAvatar Sender(NetworkConnection sender)
    {
        if (sender == null) return null;
        PlayerRegistry.GetPlayers(gameObject.scene, pigs);
        foreach (PlayerAvatar pig in pigs)
        {
            if (pig == null) continue;
            var network = pig.GetComponent<NetworkPlayer>();
            if (network != null && network.Owner == sender) return pig;
        }
        return null;
    }

    [ServerRpc(RequireOwnership = false)]
    private void ToggleServerRpc(ushort set, NetworkConnection sender = null)
    {
        PlayerAvatar player = Sender(sender);
        if (player != null && set < open.Length) Toggle(set, player);
    }

    [ObserversRpc(ExcludeServer = true)]
    private void StateObserversRpc(ushort set, bool value)
    {
        if (!IsServerInitialized && set < open.Length) open[set] = value;
    }

    [TargetRpc]
    private void StatesTargetRpc(NetworkConnection connection, bool[] states)
    {
        if (IsServerInitialized || states == null) return;
        for (int set = 0; set < open.Length && set < states.Length; set++)
        {
            open[set] = states[set];
            shares[set] = open[set] ? 1f : 0f;
            speeds[set] = 0f;
            Turn(set);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instances.Clear();
}
