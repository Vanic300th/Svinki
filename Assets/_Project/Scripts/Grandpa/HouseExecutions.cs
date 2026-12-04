using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class HouseExecutions : NetworkBehaviour
{
    private const float GrandpaSearchInterval = 1f;
    private const float MissInterval = 0.25f;

    private static readonly List<HouseExecutions> instances = new List<HouseExecutions>();

    [SerializeField] private ExecutionPoint[] points = new ExecutionPoint[0];
    [SerializeField] private HousePepper[] peppers = new HousePepper[0];

    private readonly SyncVar<uint> takenPeppers = new SyncVar<uint>();
    private readonly Dictionary<PigCapture, PlayerAvatar> rescuers = new Dictionary<PigCapture, PlayerAvatar>();
    private readonly Dictionary<PigCapture, float> nextRescueNoise = new Dictionary<PigCapture, float>();
    private readonly Dictionary<PigCapture, float> nextMiss = new Dictionary<PigCapture, float>();
    private readonly List<PigCapture> pigs = new List<PigCapture>();
    private GrandpaTuning tuning;
    private HouseRound round;
    private HouseNoise noise;
    private GrandpaBrain grandpa;
    private float nextGrandpaSearch;
    private uint offlineTaken;

    public int Count => points.Length;
    public int PepperCount => peppers.Length;

    private bool OfflineMode => NetworkLobby.Instance == null || NetworkLobby.Instance.Offline;
    private bool Networked => NetworkObject != null && IsServerInitialized;
    private bool Driving => OfflineMode || Networked;
    private uint Taken => OfflineMode ? offlineTaken : takenPeppers.Value;

    public static HouseExecutions ForScene(Scene scene)
    {
        foreach (HouseExecutions registry in instances)
            if (registry != null && registry.gameObject.scene == scene) return registry;
        return null;
    }

    public ExecutionPoint Point(int index) => index >= 0 && index < points.Length ? points[index] : null;

    public int IndexOf(ExecutionPoint point) => System.Array.IndexOf(points, point);

    public HousePepper Pepper(int index) => index >= 0 && index < peppers.Length ? peppers[index] : null;

    public bool PepperTaken(int index) => index < 0 || index >= 32 || (Taken & (1u << index)) != 0;

    public float StageSeconds(CaptureStage stage)
    {
        int index = stage == CaptureStage.First ? 0 : 1;
        if (index >= tuning.executionSeconds.Length) return 0f;
        int level = round != null ? round.Level : 1;
        float seconds = tuning.executionSeconds[index] * Mathf.Pow(tuning.executionLevelShare, Mathf.Max(0, level - 1));
        float least = index < tuning.executionMinimumSeconds.Length ? tuning.executionMinimumSeconds[index] : 0f;
        return Mathf.Max(least, seconds);
    }

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        for (int i = 0; i < peppers.Length; i++)
            if (peppers[i] != null) peppers[i].Bind(this, i);
    }

    private void OnEnable() { if (!instances.Contains(this)) instances.Add(this); }
    private void OnDisable() => instances.Remove(this);

    private void Update()
    {
        if (!Driving) return;
        if (round == null) round = HouseRound.ForScene(gameObject.scene);
        if (noise == null) noise = HouseNoise.ForScene(gameObject.scene);
        if (round != null && !round.Running) return;

        pigs.Clear();
        int living = 0;
        foreach (PlayerAvatar pig in PlayerRegistry.Players)
        {
            if (pig == null || pig.gameObject.scene != gameObject.scene) continue;
            var capture = pig.GetComponent<PigCapture>();
            if (capture == null) continue;
            pigs.Add(capture);
            if (Present(pig)) living++;
        }
        if (pigs.Count == 0) return;

        bool anyAlive = false;
        foreach (PigCapture capture in pigs)
        {
            var pig = capture.GetComponent<PlayerAvatar>();
            anyAlive |= pig.IsAlive;
            if (!capture.IsCaptive) continue;
            TickRescue(capture);
            if (!capture.IsCaptive) continue;
            bool alone = living <= 1 && Present(pig);
            if (alone && capture.Game == EscapeGame.None)
                capture.SetGame((EscapeGame)Random.Range((int)EscapeGame.Arrow, (int)EscapeGame.Rock + 1));
            else if (!alone && capture.Game != EscapeGame.None) capture.SetGame(EscapeGame.None);
            if (capture.Clock >= capture.State.EndsAt) capture.Advance(this);
        }
        if (!anyAlive && round != null) round.Fail();
    }

    private static bool Present(PlayerAvatar pig)
    {
        if (pig == null || !pig.isActiveAndEnabled || !pig.IsAlive) return false;
        var player = pig.GetComponent<NetworkPlayer>();
        return player == null || !player.IsSpawned || player.Owner.IsValid;
    }

    private GrandpaBrain Grandpa()
    {
        if (grandpa == null && Time.unscaledTime >= nextGrandpaSearch)
        {
            nextGrandpaSearch = Time.unscaledTime + GrandpaSearchInterval;
            foreach (GrandpaBrain candidate in FindObjectsByType<GrandpaBrain>())
                if (candidate.gameObject.scene == gameObject.scene) { grandpa = candidate; break; }
        }
        return grandpa;
    }

    private bool CanRescue(PlayerAvatar rescuer, PigCapture captive)
    {
        if (rescuer == null || captive == null || !captive.IsCaptive || captive.Place == null) return false;
        if (!Present(rescuer) || rescuer.gameObject.scene != gameObject.scene || rescuer.gameObject == captive.gameObject) return false;
        if (rescuer.GetComponent<PlayerKnockdown>()?.IsDown == true || rescuer.GetComponent<PigCapture>()?.IsHeld == true) return false;
        Transform slot = captive.Place.Slot(captive.Slot);
        return slot != null && (slot.position - rescuer.EyePosition).sqrMagnitude <= tuning.rescueReach * tuning.rescueReach;
    }

    public void Rescue(PlayerAvatar rescuer, int point, int slot, bool holding)
    {
        if (!Driving || rescuer == null) return;
        if (!holding)
        {
            PigCapture mine = null;
            foreach (KeyValuePair<PigCapture, PlayerAvatar> pair in rescuers)
                if (pair.Value == rescuer) { mine = pair.Key; break; }
            if (mine != null) StopRescue(mine);
            return;
        }
        ExecutionPoint place = Point(point);
        PigCapture captive = place != null ? place.Occupant(slot) : null;
        if (captive == null || rescuers.ContainsKey(captive) || rescuers.ContainsValue(rescuer) || !CanRescue(rescuer, captive)) return;
        rescuers[captive] = rescuer;
        nextRescueNoise[captive] = 0f;
        captive.SetRescue(true);
    }

    private void StopRescue(PigCapture captive)
    {
        rescuers.Remove(captive);
        nextRescueNoise.Remove(captive);
        if (captive != null) captive.SetRescue(false);
    }

    private void TickRescue(PigCapture captive)
    {
        if (!rescuers.TryGetValue(captive, out PlayerAvatar rescuer))
        {
            if (captive.BeingRescued) captive.SetRescue(false);
            return;
        }
        if (!CanRescue(rescuer, captive)) { StopRescue(captive); return; }
        if (!captive.BeingRescued) captive.SetRescue(true);
        if (noise != null && Time.time >= nextRescueNoise[captive])
        {
            nextRescueNoise[captive] = Time.time + tuning.rescueNoiseInterval;
            noise.Emit(captive.transform.position, tuning.rescueLoudness, NoiseKind.Other, rescuer);
        }
        if (captive.RescueShare >= 1f) Free(captive);
    }

    private void Free(PigCapture captive)
    {
        ExecutionPoint place = captive.Place;
        int slot = captive.Slot;
        var pig = captive.GetComponent<PlayerAvatar>();
        rescuers.Remove(captive);
        nextRescueNoise.Remove(captive);
        nextMiss.Remove(captive);
        captive.Release(place != null ? place.Exit(slot) : captive.transform.position);
        Grandpa()?.LeaveAlone(pig, tuning.rescueImmunitySeconds);
    }

    public void Escape(PlayerAvatar pig, byte gameRound, bool won)
    {
        if (!Driving || pig == null) return;
        var capture = pig.GetComponent<PigCapture>();
        if (capture == null || capture.Game == EscapeGame.None || capture.GameRound != gameRound) return;
        if (!won)
        {
            if (!capture.IsCaptive || nextMiss.TryGetValue(capture, out float allowed) && Time.time < allowed) return;
            nextMiss[capture] = Time.time + MissInterval;
            capture.Penalize(tuning.escapeMissPenaltySeconds);
            return;
        }
        if (capture.GameSeconds < tuning.escapeMinimumSeconds) return;
        if (capture.IsCaptive) { Free(capture); return; }
        if (!capture.InHands || capture.Holder == null) return;
        var brain = capture.Holder.GetComponent<GrandpaBrain>();
        if (brain != null) brain.LoseCarried(false);
    }

    public void TakePepper(PlayerAvatar pig, int index)
    {
        if (!Driving || pig == null || index < 0 || index >= peppers.Length || peppers[index] == null || PepperTaken(index)) return;
        var capture = pig.GetComponent<PigCapture>();
        if (capture == null || capture.HasPepper || capture.IsHeld || !Present(pig) || pig.gameObject.scene != gameObject.scene) return;
        if (pig.GetComponent<PlayerKnockdown>()?.IsDown == true) return;
        if ((peppers[index].transform.position - pig.EyePosition).sqrMagnitude > tuning.pepperReach * tuning.pepperReach) return;
        if (OfflineMode) offlineTaken |= 1u << index;
        else takenPeppers.Value |= 1u << index;
        capture.SetPepper(true);
    }

    public void ThrowPepper(PlayerAvatar pig)
    {
        if (!Driving || pig == null) return;
        var capture = pig.GetComponent<PigCapture>();
        if (capture == null || !capture.HasPepper || !capture.InHands || capture.Holder == null) return;
        var brain = capture.Holder.GetComponent<GrandpaBrain>();
        if (brain == null) return;
        capture.SetPepper(false);
        brain.LoseCarried(true);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instances.Clear();
}
