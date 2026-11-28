using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public struct HouseRoundState
{
    public bool Running;
    public double EndsAt;
}

public sealed class HouseRound : NetworkBehaviour
{
    private static readonly List<HouseRound> rounds = new List<HouseRound>();

    private readonly SyncVar<HouseRoundState> state = new SyncVar<HouseRoundState>();
    private HouseRoundState offlineState;
    private bool finished;
    private float nextReturnRequest;

    private bool OfflineMode => NetworkLobby.Instance == null || NetworkLobby.Instance.Offline;
    private bool Driving => OfflineMode || NetworkObject != null && IsServerInitialized;
    public HouseRoundState State => OfflineMode ? offlineState : state.Value;
    public double Clock => NetworkObject != null && IsSpawned ? TimeManager.TicksToTime(TimeManager.Tick) : Time.timeAsDouble;
    public bool Running => State.Running;
    public float Remaining => Running ? Mathf.Max(0f, (float)(State.EndsAt - Clock)) : GrandpaTuning.Current.levelSeconds;

    public static HouseRound ForScene(Scene scene)
    {
        foreach (HouseRound round in rounds)
            if (round != null && round.gameObject.scene == scene) return round;
        return null;
    }

    private void OnEnable() { if (!rounds.Contains(this)) rounds.Add(this); }
    private void OnDisable() => rounds.Remove(this);

    private void Set(HouseRoundState next)
    {
        if (OfflineMode) offlineState = next;
        else state.Value = next;
    }

    private void Update()
    {
        if (!Driving) return;
        NetworkLobby lobby = NetworkLobby.Instance;
        bool playing = lobby == null || lobby.InGrandpaPrototype;
        if (!Running && !finished && playing && PigsPresent())
            Set(new HouseRoundState { Running = true, EndsAt = Clock + GrandpaTuning.Current.levelSeconds });
        if (Running && Clock >= State.EndsAt)
        {
            finished = true;
            Set(default);
        }
        if (finished && lobby != null && lobby.InGrandpaPrototype && Time.unscaledTime >= nextReturnRequest)
        {
            nextReturnRequest = Time.unscaledTime + 1f;
            lobby.ReturnFromGrandpaPrototype();
        }
    }

    private bool PigsPresent()
    {
        foreach (PlayerAvatar player in PlayerRegistry.Players)
            if (player != null && player.gameObject.scene == gameObject.scene) return true;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => rounds.Clear();
}
