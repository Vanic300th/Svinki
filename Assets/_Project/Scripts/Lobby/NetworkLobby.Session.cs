using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FishNet.Connection;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class NetworkLobby
{
    private Coroutine reconnect;
    private int operation;
    private Task connectTask;
    private bool cancelling;
    private float connectionDeadline;
    private bool awaitingHello;

    private void Prepare(bool host, bool useOnline, bool continuing)
    {
        if (cancelling || Busy || manager.ClientManager.Started || manager.ServerManager.Started || Offline)
            throw new InvalidOperationException("Leave the current session first.");
        resume = continuing ? CheckpointStore.Read() : null;
        round = resume?.round ?? 1;
        selectedGame = resume?.scene == SessionGameModes.GrandpaScene ? SessionGameMode.GrandpasFridge : SessionGameMode.BecomeAModel;
        ClearGameVotes();
        hosting = host;
        online = useOnline;
        intentionalStop = false;
        closing = false;
        admissionClosed = false;
        members.Clear();
        connections.Clear();
        banned.Clear();
        Snapshot = new SessionSnapshot();
        phase = SessionPhase.Lobby;
        roundResults = null;
        offlineResults = null;
        InventoryOpen = false;
        CargoOpen = false;
        ResetRoundPhotos();
        Nickname = CleanNickname(Nickname);
        PlayerPrefs.SetString("svinki.nickname", Nickname);
        PlayerPrefs.Save();
        Problem = null;
    }

    public void CreateOnline(bool continuing = false) => BeginOnline(true, null, continuing);
    public void JoinOnline(string roomCode) => BeginOnline(false, roomCode, false);

    private async void BeginOnline(bool host, string roomCode, bool continuing)
    {
        if (Busy || cancelling || closing || InSession || Offline) return;
        connectTask = ConnectOnline(host, roomCode, continuing);
        await connectTask;
        connectTask = null;
    }

    private async Task ConnectOnline(bool host, string roomCode, bool continuing)
    {
        int token = ++operation;
        try
        {
            Prepare(host, true, continuing);
            Busy = true;
            Report("Connecting to EOS…");
            await eos.Authenticate(Nickname);
            if (token != operation)
            {
                await eos.Leave();
                return;
            }
            identity = eos.Identity;
            if (host) await eos.Create();
            else await eos.Join(roomCode);
            if (token != operation)
            {
                await eos.Leave();
                return;
            }
            code = eos.Code;
            hostIdentity = eos.HostIdentity;
#if !UNITY_WEBGL && !EOS_DISABLE
            var transport = multipass.GetTransport<FishNet.Transporting.FishyEOSPlugin.FishyEOS>();
            transport.SocketName = "SvinkiV1";
            transport.RemoteProductUserId = hostIdentity;
            multipass.SetClientTransport(transport);
            if (host && !multipass.StartConnection(true, transport.Index)) throw new InvalidOperationException("Could not start the host.");
#endif
            if (!manager.ClientManager.StartConnection()) throw new InvalidOperationException("Could not start the connection.");
            connectionDeadline = Time.unscaledTime + 25f;
            awaitingHello = true;
            Report("Connecting to the host…");
        }
        catch (Exception error)
        {
            if (token == operation)
            {
                await StopSession();
                Problem = error.Message;
                Report(error.Message);
            }
        }
        finally
        {
            if (token == operation)
            {
                if (!awaitingHello) Busy = false;
                Changed?.Invoke();
            }
        }
    }

    public void DebugHost(bool continuing = false) => StartLocal(true, "127.0.0.1", continuing);
    public void DebugJoin(string address = "127.0.0.1") => StartLocal(false, address, false);

    private void StartLocal(bool host, string address, bool continuing)
    {
        try
        {
            Prepare(host, false, continuing);
            Busy = true;
            identity = DebugIdentity();
            code = host ? "LOCAL1" : "";
            hostIdentity = host ? identity : "";
            var transport = multipass.GetTransport<Tugboat>();
            transport.SetPort(defaultPort);
            multipass.SetClientTransport(transport);
            if (host && !multipass.StartConnection(true, transport.Index))
                throw new InvalidOperationException("The local test port is in use.");
            if (!manager.ClientManager.StartConnection(address, defaultPort))
                throw new InvalidOperationException("The local test could not connect.");
            awaitingHello = true;
            connectionDeadline = Time.unscaledTime + 25f;
            Report("Local test: connecting…");
        }
        catch (Exception error)
        {
            Busy = false;
            EndFromService(error.Message);
        }
    }

    private string DebugIdentity() => LocalProfile.StoredId("svinki.local-id." + LocalProfile.Name(Application.isEditor ? "editor" : "build"));
    private static string CleanNickname(string value) => string.IsNullOrWhiteSpace(value) ? "Pig"
        : new string(value.Trim().Where(c => !char.IsControl(c) && c != '<' && c != '>').Take(24).ToArray());

    private void Send(SessionAction action, bool value = false, string target = null)
    {
        if (manager.ClientManager.Started)
            manager.ClientManager.Broadcast(new SessionRequest
            {
                Version = ProtocolVersion,
                Action = action,
                Identity = identity,
                Nickname = Nickname,
                Value = value,
                Target = target,
                Appearance = SelectedAppearance
            });
    }

    private void OnClientState(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started) Send(SessionAction.Hello);
        if (args.ConnectionState != LocalConnectionState.Stopped || intentionalStop || closing) return;
        MenuVisible = true;
        if (hosting || !InSession)
        {
            EndFromService(awaitingHello && !hosting ? "The host did not respond. Check the code and connection, then try again."
                : "Connection closed. The host keeps the checkpoint.");
            return;
        }
        if (reconnect == null) reconnect = StartCoroutine(Reconnect());
    }

    private IEnumerator Reconnect()
    {
        float deadline = Time.unscaledTime + ReconnectGrace;
        var stale = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (SessionGameModes.IsGameplayScene(scene.name) || scene.name == FriendslopSceneName) stale.Add(scene);
        }
        foreach (Scene scene in stale)
        {
            var unload = SceneManager.UnloadSceneAsync(scene);
            if (unload != null) while (!unload.isDone) yield return null;
        }
        Report("Connection lost. Reconnecting (up to 60 seconds)…");
        while (!intentionalStop && Time.unscaledTime < deadline)
        {
            yield return new WaitForSecondsRealtime(3f);
            if (manager.ClientManager.Started)
            {
                reconnect = null;
                yield break;
            }
            LocalConnectionState state = multipass.GetConnectionState(false);
            if (state == LocalConnectionState.Stopped) manager.ClientManager.StartConnection();
        }
        reconnect = null;
        if (!intentionalStop) EndFromService("Reconnection failed. You can rejoin by code as a spectator.");
    }

    private void OnMessage(SessionMessage message, Channel channel)
    {
        if (!string.IsNullOrEmpty(message.Error)) Report(message.Error);
        if (message.Terminal)
        {
            EndFromService(message.Error);
            return;
        }
        if (string.IsNullOrEmpty(message.Snapshot)) return;
        var previous = Snapshot;
        Snapshot = JsonUtility.FromJson<SessionSnapshot>(message.Snapshot);
        runwayReceivedAt = Time.unscaledTime;
        ReceivePhotoPhase(previous);
        PruneLockerPhotos();
        awaitingHello = false;
        Busy = false;
        bool inRound = Snapshot.phase == SessionPhase.Round;
        if (!inRound && Snapshot.phase != SessionPhase.Lobby) MenuVisible = true;
        if (inRound && IsSpectator) MenuVisible = false;
        if (Snapshot.phase == SessionPhase.Results)
        {
            InventoryOpen = false;
            CargoOpen = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        Report(Snapshot.phase == SessionPhase.ChoosingGrandpaRoles ? "Choose your role."
            : Snapshot.phase == SessionPhase.ChoosingGrandpaClasses ? "Choose your class."
            : Snapshot.phase == SessionPhase.Results ? "Outfit results for round " + Snapshot.round + "."
            : inRound ? IsSpectator ? "Ghost flight · WASD — move · Space / Ctrl — up / down · Shift — faster"
                : "Round " + Snapshot.round + ". Esc — menu."
            : "Friendslop lobby " + Snapshot.code + ". Enter the freight lift together to begin a run.");
    }

    public async void Leave()
    {
        ++operation;
        if (!hosting) Send(SessionAction.Leave);
        else if (manager.ServerManager.Started)
            foreach (NetworkConnection connection in connections.Where(p => p.Value.Id != hostIdentity).Select(p => p.Key).ToArray())
                if (connection.IsActive)
                    manager.ServerManager.Broadcast(connection, new SessionMessage
                    {
                        Terminal = true,
                        Error = "The host ended the session. The host keeps the checkpoint."
                    });
        await Task.Delay(150);
        await StopSession();
        Report("Session ended. The host saved the checkpoint.");
    }

    public async void Cancel()
    {
        cancelling = true;
        ++operation;
        Task pending = connectTask;
        await StopSession();
        if (pending != null)
        {
            Busy = true;
            Report("Cancelling connection…");
            await pending;
        }
        Busy = false;
        cancelling = false;
        Report("Connection cancelled.");
    }

    private async void EndFromService(string message)
    {
        ++operation;
        await StopSession();
        Problem = string.IsNullOrEmpty(message) ? null : message;
        Report(message);
    }

    private async Task StopSession()
    {
        if (closing) return;
        closing = true;
        intentionalStop = true;
        awaitingHello = false;
        offlineGrandpaClassScene = default;
        if (reconnect != null)
        {
            StopCoroutine(reconnect);
            reconnect = null;
        }
        if (Offline)
        {
            Scene scene = SceneManager.GetSceneByName(SelectedGameScene);
            Offline = false;
            if (scene.IsValid()) await UnloadOffline(scene);
        }
        else
        {
            manager.ClientManager.StopConnection();
            if (hosting) manager.ServerManager.StopConnection(true);
        }
        var stale = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (SessionGameModes.IsGameplayScene(scene.name) || scene.name == FriendslopSceneName) stale.Add(scene);
        }
        foreach (Scene scene in stale) if (scene.IsValid() && scene.isLoaded) await UnloadOffline(scene);
        await eos.Leave();
        hosting = false;
        Busy = false;
        MenuVisible = true;
        members.Clear();
        connections.Clear();
        roundScene = default;
        ClearLockerPhotos();
        LastLobbyAnomalyRound = 0;
        LobbyAnomalyChoice = 0;
        selectedGame = SessionGameMode.BecomeAModel;
        ClearGameVotes();
        grandpaSelectionDeadline = 0;
        Snapshot = new SessionSnapshot();
        phase = SessionPhase.Menu;
        closing = false;
        roundResults = null;
        offlineResults = null;
        InventoryOpen = false;
        CargoOpen = false;
        ResetRoundPhotos();
        PhotoAlbum.Instance?.ResetRound();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Changed?.Invoke();
    }

    private static async Task UnloadOffline(Scene scene)
    {
        AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
        if (unload == null) return;
        while (!unload.isDone) await Task.Yield();
    }

    public void StartOffline()
    {
        if (Busy || InSession || Offline) return;
        Offline = true;
        offlineRound = 1;
        selectedGame = SessionGameMode.BecomeAModel;
        ClearGameVotes();
        LoadOfflineWorld(FriendslopSceneName);
    }
}
