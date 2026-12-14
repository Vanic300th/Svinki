using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum HouseRoundEnd : byte { None, Escaped, TimeUp, Caught }

public enum PigFate : byte { Escaped, Free, Captive, Dead, Left }

[Serializable]
public struct HouseRoundState
{
    public bool Running;
    public double EndsAt;
    public HouseRoundEnd End;
    public double ResultsUntil;
    public float Quota;
    public float Eaten;
    public double LeavesAt;
    public byte AtBurrow;
    public byte Living;
    public byte Dead;
    public int Points;
    public byte Day;
    public byte Day2;
    public byte Passed;
    public int DaySeed;
    public string DayRoom;
}

public struct HouseEater
{
    public string Id;
    public string Name;
    public float Eaten;
    public byte Title;
    public int Points;
}

public sealed partial class HouseRound : NetworkBehaviour
{
    private const string SoloEater = "solo";
    private const float RosterSeconds = 1f;

    private readonly SyncVar<HouseRoundState> state = new SyncVar<HouseRoundState>();
    private readonly SyncList<HouseEater> eaters = new SyncList<HouseEater>();
    private readonly List<HouseEater> offlineEaters = new List<HouseEater>();
    private readonly List<PlayerAvatar> present = new List<PlayerAvatar>();
    private readonly HashSet<PlayerAvatar> fallen = new HashSet<PlayerAvatar>();
    private HouseRoundState offlineState;
    private bool finished;
    private float nextReturnRequest, nextRoster;
    private int mostPigs;

    private bool OfflineMode => NetworkLobby.Instance == null || NetworkLobby.Instance.Offline;
    private bool Driving => OfflineMode || NetworkObject != null && IsServerInitialized;
    public HouseRoundState State => OfflineMode ? offlineState : state.Value;
    public double Clock => NetworkObject != null && IsSpawned ? TimeManager.TicksToTime(TimeManager.Tick) : Time.timeAsDouble;
    public bool Running => State.Running;
    public HouseRoundEnd End => State.End;
    public bool Ended => State.End != HouseRoundEnd.None;
    public float Quota => State.Quota;
    public float Eaten => State.Eaten;
    public bool QuotaMet => State.Quota > 0f && State.Eaten >= State.Quota;
    public bool Failed => Ended && State.End != HouseRoundEnd.Escaped;
    public bool Succeeded => State.End == HouseRoundEnd.Escaped;
    public int Level => 1;
    public int Dead => State.Dead;

    public const float EscapedShare = 1f, LateShare = 0.7f, DeathPenaltyShare = 0.1f;
    public float ScoreShare
    {
        get
        {
            float share = State.End == HouseRoundEnd.Escaped ? EscapedShare
                : State.End == HouseRoundEnd.TimeUp && QuotaMet ? LateShare : 0f;
            return Mathf.Max(0f, share - DeathPenaltyShare * State.Dead);
        }
    }
    public int Score => State.Points;

    public static float FateShare(PigFate fate)
    {
        switch (fate)
        {
            case PigFate.Escaped:
            case PigFate.Free: return 1f;
            case PigFate.Captive: return 0.5f;
            default: return 0f;
        }
    }

    public PigFate Fate(PlayerAvatar pig)
    {
        if (pig == null) return PigFate.Left;
        if (!pig.IsAlive) return PigFate.Dead;
        var network = pig.GetComponent<NetworkPlayer>();
        if (network != null && network.IsSpawned && !network.Owner.IsValid) return PigFate.Left;
        if (pig.GetComponent<PigCapture>()?.IsHeld == true) return PigFate.Captive;
        return State.End == HouseRoundEnd.Escaped ? PigFate.Escaped : PigFate.Free;
    }

    public int AtBurrow => State.AtBurrow;
    public int Living => State.Living;
    public bool Leaving => Running && State.LeavesAt > 0d;
    public float LeavingRemaining => Leaving ? Mathf.Max(0f, (float)(State.LeavesAt - Clock)) : 0f;
    public float Remaining => Running ? Mathf.Max(0f, (float)(State.EndsAt - Clock)) : Ended ? 0f : GrandpaTuning.Current.levelSeconds;
    public float ResultsRemaining => Ended ? Mathf.Max(0f, (float)(State.ResultsUntil - Clock)) : 0f;
    public int EaterCount => OfflineMode ? offlineEaters.Count : eaters.Count;

    public static HouseRound ForScene(Scene scene) => SceneRegistry<HouseRound>.ForScene(scene);

    public HouseEater Eater(int index)
    {
        if (OfflineMode) return index >= 0 && index < offlineEaters.Count ? offlineEaters[index] : default;
        return index >= 0 && index < eaters.Count ? eaters[index] : default;
    }

    private void OnEnable() => SceneRegistry<HouseRound>.Add(this);
    private void OnDisable()
    {
        StopListening();
        SceneRegistry<HouseRound>.Remove(this);
    }

    private void Set(HouseRoundState next)
    {
        if (OfflineMode) offlineState = next;
        else state.Value = next;
    }

    private void Store(int index, HouseEater eater)
    {
        if (OfflineMode) offlineEaters[index] = eater;
        else eaters[index] = eater;
    }

    public void Credit(PlayerAvatar pig, float fullness)
    {
        if (!Driving || !Running || pig == null || fullness <= 0f) return;
        HouseRoundState next = State;
        next.Eaten += fullness;
        Set(next);
        int index = Entry(pig);
        HouseEater eater = Eater(index);
        eater.Eaten += fullness;
        Store(index, eater);
        NoteSelfish(pig, fullness);
    }

    private int Entry(PlayerAvatar pig)
    {
        var network = pig.GetComponent<NetworkPlayer>();
        bool named = network != null && !string.IsNullOrEmpty(network.ParticipantId);
        string id = named ? network.ParticipantId : SoloEater;
        string label = named && !string.IsNullOrEmpty(network.ParticipantName) ? network.ParticipantName
            : OfflineMode && NetworkLobby.Instance != null ? NetworkLobby.Instance.Nickname : pig.name;
        for (int i = 0; i < EaterCount; i++)
        {
            HouseEater known = Eater(i);
            if (known.Id != id) continue;
            if (known.Name != label)
            {
                known.Name = label;
                Store(i, known);
            }
            return i;
        }
        var fresh = new HouseEater { Id = id, Name = label };
        if (OfflineMode) offlineEaters.Add(fresh);
        else eaters.Add(fresh);
        return EaterCount - 1;
    }

    private void Roster()
    {
        foreach (PlayerAvatar pig in present)
        {
            if (pig == null) continue;
            var network = pig.GetComponent<NetworkPlayer>();
            if (OfflineMode || network != null && !string.IsNullOrEmpty(network.ParticipantId)) Entry(pig);
        }
    }

    public void Fail() => Finish(HouseRoundEnd.Caught);

    private void Finish(HouseRoundEnd end)
    {
        if (!Driving || finished || !Running) return;
        Bury();
        finished = true;
        float seconds = GrandpaTuning.Current.resultsSeconds;
        HouseRoundState next = State;
        next.Running = false;
        next.End = end;
        next.LeavesAt = 0d;
        next.ResultsUntil = Clock + seconds;
        Set(next);
        Award(end);
        if (end == HouseRoundEnd.Escaped) HouseDays.Survived();
        nextReturnRequest = Time.unscaledTime + seconds;
    }

    private void Update()
    {
        if (!Driving) return;
        NetworkLobby lobby = NetworkLobby.Instance;
        bool playing = lobby == null || lobby.InGrandpaPrototype;
        PlayerRegistry.GetPlayers(gameObject.scene, present);
        int pigs = present.Count;
        if (!Running && !finished && playing && pigs > 0) Begin(pigs);
        if (Running)
        {
            Bury();
            Watch(Time.deltaTime);
            TickProps();
            if (pigs > mostPigs) Raise(pigs);
            if (Time.unscaledTime >= nextRoster)
            {
                nextRoster = Time.unscaledTime + RosterSeconds;
                Roster();
            }
            if (Clock >= State.EndsAt) Finish(HouseRoundEnd.TimeUp);
            else Gather();
        }
        if (finished && lobby != null && lobby.InGrandpaPrototype && Time.unscaledTime >= nextReturnRequest)
        {
            nextReturnRequest = Time.unscaledTime + 1f;
            lobby.ReturnFromGrandpaPrototype();
        }
    }

    private void Gather()
    {
        HouseBurrow burrow = QuotaMet ? HouseBurrow.ForScene(gameObject.scene) : null;
        int living = 0;
        int inside = burrow != null ? burrow.Gather(out living) : 0;
        if (burrow != null) Arrivals(burrow);
        bool gathered = living > 0 && inside >= living;
        HouseRoundState current = State;
        HouseRoundState next = current;
        next.AtBurrow = (byte)Mathf.Min(inside, byte.MaxValue);
        next.Living = (byte)Mathf.Min(living, byte.MaxValue);
        if (!gathered) next.LeavesAt = 0d;
        else if (next.LeavesAt <= 0d) next.LeavesAt = Clock + GrandpaTuning.Current.escapeHoldSeconds;
        if (next.AtBurrow != current.AtBurrow || next.Living != current.Living || next.LeavesAt != current.LeavesAt) Set(next);
        if (gathered && Clock >= next.LeavesAt) Finish(HouseRoundEnd.Escaped);
    }

    private void Bury()
    {
        foreach (PlayerAvatar pig in PlayerRegistry.Players)
        {
            if (pig == null || pig.IsAlive || pig.gameObject.scene != gameObject.scene || !fallen.Add(pig)) continue;
            int index = Entry(pig);
            HouseEater eater = Eater(index);
            HouseRoundState next = State;
            next.Eaten = Mathf.Max(0f, next.Eaten - eater.Eaten);
            next.Dead = (byte)Mathf.Min(next.Dead + 1, byte.MaxValue);
            if (present.Count > 0) next.Quota = Mathf.Min(next.Quota, QuotaFor(present.Count, Has(HouseDay.Invasion)));
            Set(next);
            eater.Eaten = 0f;
            Store(index, eater);
        }
    }

    private void Begin(int pigs)
    {
        mostPigs = pigs;
        fallen.Clear();
        ForgetFeats();
        HouseDays.Pick(HouseDays.Passed, out HouseDay day, out HouseDay extra);
        bool invasion = day == HouseDay.Invasion || extra == HouseDay.Invasion;
        int crowd = invasion ? pigs + HouseDays.InvasionExtraPigs : pigs;
        HouseFood food = HouseFood.ForScene(gameObject.scene);
        food?.Admit(crowd, false);
        string room = (day == HouseDay.Dinner || extra == HouseDay.Dinner) && food != null ? food.Feast(crowd) : null;
        Set(new HouseRoundState
        {
            Running = true, EndsAt = Clock + GrandpaTuning.Current.levelSeconds, Quota = QuotaFor(pigs, invasion),
            Day = (byte)day, Day2 = (byte)extra, Passed = (byte)HouseDays.Passed,
            DaySeed = UnityEngine.Random.Range(1, int.MaxValue), DayRoom = room ?? ""
        });
        LayProps();
        Roster();
    }

    private void Raise(int pigs)
    {
        mostPigs = pigs;
        HouseFood.ForScene(gameObject.scene)?.Admit(Crowd(pigs), true);
        HouseRoundState next = State;
        next.Quota = Mathf.Max(next.Quota, QuotaFor(pigs, Has(HouseDay.Invasion)));
        Set(next);
    }

    private float QuotaFor(int pigs, bool invasion)
    {
        GrandpaTuning tuning = GrandpaTuning.Current;
        HouseFood food = HouseFood.ForScene(gameObject.scene);
        float laid = food != null ? food.LaidFullness : 0f;
        float extra = invasion ? HouseDays.InvasionQuotaShare : 0f;
        float share = Mathf.Min(tuning.quotaShareMost + extra, tuning.quotaShareSolo + tuning.quotaSharePerPig * Mathf.Max(0, pigs - 1) + extra);
        float step = Mathf.Max(1f, tuning.quotaStep);
        return Mathf.Max(step, Mathf.Round(laid * share / step) * step);
    }

#if UNITY_EDITOR || DEBUG
    public void ForceQuota(float quota)
    {
        if (!Driving || !Running) return;
        HouseRoundState next = State;
        next.Quota = Mathf.Max(1f, quota);
        Set(next);
    }

    public void ForcePigs(int pigs)
    {
        if (!Driving || !Running || pigs <= mostPigs) return;
        Raise(pigs);
    }

    public void ForceRemaining(float seconds)
    {
        if (!Driving || !Running) return;
        HouseRoundState next = State;
        next.EndsAt = Clock + Mathf.Max(0f, seconds);
        Set(next);
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => SceneRegistry<HouseRound>.Clear();
}
