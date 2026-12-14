using System;
using System.Collections.Generic;
using System.Linq;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting.Multipass;
using FishNet.Transporting.Tugboat;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(NetworkManager))]
public sealed partial class NetworkLobby : MonoBehaviour
{
    private sealed class Member
    {
        public string Id, Name;
        public bool Ready, Spectator, FinishReady, Eliminated;
        public bool WantsGrandpa;
        public GrandpaRole GrandpaRole;
        public string PigClassId = PigClassPreset.DefaultId;
        public string ClassPreviewId;
        public bool GrandpaClassReady;
        public int GameVote = -1;
        public bool ChoosingGame;
        public float NextRunwayControl;
        public NetworkConnection Connection;
        public NetworkObject Avatar;
        public float ReservedUntil;
        public float NextReaction;
        public long Appearance;
        public int ColorSlot;
    }

    public const int Capacity = 6;
    public int LastLobbyAnomalyRound { get; set; }
    public int LobbyAnomalyChoice { get; set; }
    public const float ReconnectGrace = 60f;
    public const int ProtocolVersion = 56;
    public static NetworkLobby Instance { get; private set; }
    [SerializeField] private NetworkObject playerPrefab;
    [SerializeField] private GameObject offlinePlayerPrefab;
    [SerializeField] private ushort defaultPort = 7770;
    public SessionSnapshot Snapshot { get; private set; } = new SessionSnapshot();
    public string Status { get; private set; } = "Create a lobby or join with a friend's code.";
    public string Problem { get; private set; }

    public void DismissProblem()
    {
        if (Problem == null) return;
        Problem = null;
        Changed?.Invoke();
    }

    public string Nickname { get; set; } = "Pig";
    public bool Busy { get; private set; }
    public bool Offline { get; private set; }
    private OutfitRoundResults roundResults, offlineResults;

    public OutfitRoundResults Results => Offline ? (offlineResults != null && offlineResults.round > 0 ? offlineResults : null) :
        Snapshot.phase == SessionPhase.Results || Snapshot.phase == SessionPhase.Returning ? Snapshot.results : null;

    public bool MenuVisible { get; set; } = true;
    public bool InventoryOpen { get; set; }
    public bool CargoOpen { get; set; }
    public bool InSession => Snapshot.phase != SessionPhase.Menu;
    public bool IsHost => hosting;

    public bool IsEliminated => Offline ? PlayerRegistry.Players.Any(p => p != null && p.IsLocal && !p.IsAlive) :
        Snapshot.players.Any(p => p.id == identity && p.eliminated);

    public bool IsSpectator => IsEliminated || Snapshot.players.Any(p => p.id == identity && p.spectator);
    public bool InputAllowed => !HowToPlay.BlocksInput && !PhotoAlbum.BlocksInput && !EmoteWheel.BlocksInput && Results == null
        && !MenuVisible && !InventoryOpen && !CargoOpen && !IsSpectator
        && (Offline || Snapshot.phase == SessionPhase.Round || Snapshot.phase == SessionPhase.Lobby);
    public bool IsFinishReady => Snapshot.players.Any(p => p.id == identity && p.finishReady);
    public bool NearFinish => PlayerRegistry.Players.Any(p => p != null && p.IsLocal && RoundFinishStation.ForScene(p.gameObject.scene)?.Contains(p) == true);
    public string Identity => identity;
    public event Action Changed;
    private readonly Dictionary<string, Member> members = new Dictionary<string, Member>();
    private readonly Dictionary<NetworkConnection, Member> connections = new Dictionary<NetworkConnection, Member>();
    private readonly HashSet<string> banned = new HashSet<string>();
    private NetworkManager manager;
    private EosSession eos;
    private Multipass multipass;
    private Scene roundScene;
    private SessionPhase phase;
    private int round = 1;
    private bool hosting, online, intentionalStop, closing, admissionClosed;
    private string identity, code, hostIdentity;
    private SessionCheckpoint resume;
    private float nextFinishCheck;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        manager = GetComponent<NetworkManager>();
        multipass = GetComponent<Multipass>();
        multipass.SetClientTransport<Tugboat>();
        eos = GetComponent<EosSession>();
        eos.SessionClosed += EndFromService;
        Nickname = PlayerPrefs.GetString("svinki.nickname", "Pig");
        manager.ServerManager.RegisterBroadcast<SessionRequest>(OnRequest);
        manager.ClientManager.RegisterBroadcast<SessionMessage>(OnMessage);
        RegisterRoundPhotos();
        RegisterLockerPhotos();
        manager.ServerManager.OnRemoteConnectionState += OnRemoteState;
        manager.ClientManager.OnClientConnectionState += OnClientState;
        manager.SceneManager.OnLoadEnd += OnLoadEnd;
        manager.SceneManager.OnUnloadEnd += OnUnloadEnd;
        manager.SceneManager.OnClientPresenceChangeEnd += OnPresence;
#if UNITY_EDITOR || DEBUG
        gameObject.AddComponent<SessionDevelopmentDriver>();
#endif
    }

    private void Start()
    {
        string[] args = Environment.GetCommandLineArgs();
        string Value(string key)
        {
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
        if (ushort.TryParse(Value("--port"), out ushort port)) defaultPort = port;
        if (!string.IsNullOrEmpty(Value("--nickname"))) Nickname = Value("--nickname");
        if (args.Contains("--local-host")) DebugHost();
        else if (args.Contains("--local-join")) DebugJoin(Value("--address") ?? "127.0.0.1");
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        RestoreFrameRate();
        Instance = null;
        intentionalStop = true;
        closing = true;
        manager.ServerManager.UnregisterBroadcast<SessionRequest>(OnRequest);
        manager.ClientManager.UnregisterBroadcast<SessionMessage>(OnMessage);
        DisposeRoundPhotos();
        DisposeLockerPhotos();
        manager.ServerManager.OnRemoteConnectionState -= OnRemoteState;
        manager.ClientManager.OnClientConnectionState -= OnClientState;
        manager.SceneManager.OnLoadEnd -= OnLoadEnd;
        manager.SceneManager.OnUnloadEnd -= OnUnloadEnd;
        manager.SceneManager.OnClientPresenceChangeEnd -= OnPresence;
    }

    private void OnApplicationQuit()
    {
        intentionalStop = true;
        closing = true;
        if (!hosting || manager == null || !manager.ServerManager.Started) return;
        foreach (NetworkConnection connection in connections.Where(p => p.Value.Id != hostIdentity).Select(p => p.Key).ToArray())
            if (connection.IsActive)
                manager.ServerManager.Broadcast(connection, new SessionMessage
                {
                    Terminal = true,
                    Error = "The host ended the game. The host keeps the checkpoint."
                });
        manager.ServerManager.StopConnection(true);
    }

    public void SetPlaying(bool value)
    {
        if (value) MenuVisible = false;
        Changed?.Invoke();
    }

    public void Report(string message)
    {
        Status = message;
        Changed?.Invoke();
    }

    private void Publish()
    {
        if (!hosting) return;
        var snapshot = new SessionSnapshot
        {
            phase = phase,
            code = code,
            host = hostIdentity,
            round = round,
            closed = admissionClosed,
            gameMode = selectedGame,
            gameSelected = gameSelected,
            grandpaSelectionDeadline = grandpaSelectionDeadline,
            grandpaSoloChoice = phase == SessionPhase.ChoosingGrandpaClasses && grandpaSoloChoice,
            results = roundResults,
            runwayReaction = runwayReaction,
            runwayReactionSequence = runwayReactionSequence,
            runwayElapsed = phase == SessionPhase.Results ? ServerRunwayElapsed : 0,
            players = members.Values.Select(p => new ParticipantSnapshot
            {
                id = p.Id,
                nickname = p.Name,
                colorSlot = p.ColorSlot,
                wantsGrandpa = p.WantsGrandpa,
                grandpaClassReady = p.GrandpaClassReady,
                grandpaRole = p.GrandpaRole,
                pigClassId = p.PigClassId,
                classPreviewId = p.ClassPreviewId,
                connected = p.Connection != null,
                ready = p.Ready,
                spectator = p.Spectator,
                appearance = p.Appearance,
                finishReady = p.FinishReady,
                eliminated = p.Eliminated,
                gameVote = p.GameVote,
                choosingGame = p.ChoosingGame
            }).ToArray()
        };
        string json = JsonUtility.ToJson(snapshot);
        foreach (NetworkConnection connection in connections.Keys)
            if (connection.IsActive)
                manager.ServerManager.Broadcast(connection, new SessionMessage { Snapshot = json });
    }

    private int? frameRateBeforeLimit;

    private void RestoreFrameRate()
    {
        if (!frameRateBeforeLimit.HasValue) return;
        Application.targetFrameRate = frameRateBeforeLimit.Value;
        frameRateBeforeLimit = null;
    }

    private void UpdateFrameRate()
    {
        if (Application.isBatchMode || QualitySettings.vSyncCount != 0)
        {
            RestoreFrameRate();
            return;
        }
        int limit = FrameRateSettings.Selected;
        bool mainMenu = !InSession && !Offline && MenuVisible;
        int ceiling = !Application.isFocused && (!InSession || Offline) ? 30 : mainMenu ? 60 : 0;
        if (ceiling > 0 && (limit == FrameRateSettings.Unlimited || limit > ceiling)) limit = ceiling;
        if (limit == FrameRateSettings.Unlimited)
        {
            RestoreFrameRate();
            return;
        }
        frameRateBeforeLimit ??= Application.targetFrameRate;
        if (Application.targetFrameRate != limit) Application.targetFrameRate = limit;
    }

    private void Update()
    {
        UpdateFrameRate();
        TickRunwayClock();
        TickGrandpaSelection();
        if (Offline && !Busy && IsEliminated && Results == null && selectedGame == SessionGameMode.BecomeAModel) PresentOfflineOutfit();
        TickStartLift();
        if (Offline && !Busy && Results == null && Time.unscaledTime >= nextFinishCheck)
        {
            nextFinishCheck = Time.unscaledTime + .2f;
            var avatar = PlayerRegistry.Players.FirstOrDefault(p => p != null && p.IsLocal);
            var station = avatar != null ? RoundFinishStation.ForScene(avatar.gameObject.scene) : null;
            if (station?.Elevator != null && station.Elevator.Step(station.Contains(avatar) ? 1 : 0, 1, avatar.IsAlive))
                PresentOfflineOutfit();
        }
        if (hosting && phase == SessionPhase.Round && Time.unscaledTime >= nextFinishCheck)
        {
            nextFinishCheck = Time.unscaledTime + .2f;
            bool changed = false;
            var station = RoundFinishStation.ForScene(roundScene);
            PlayerBodyCarry.ReviveInLift(station);
            foreach (Member member in members.Values)
            {
                bool inside = !member.Spectator && !member.Eliminated && member.Connection != null && member.Avatar != null
                    && station?.Contains(member.Avatar.GetComponent<PlayerAvatar>()) == true;
                if (member.FinishReady != inside)
                {
                    member.FinishReady = inside;
                    changed = true;
                }
            }
            if (changed) Publish();
            TryFinishRound();
        }
        if (hosting && members.Values.Any(p => p.Connection == null && p.ReservedUntil > 0 && p.ReservedUntil <= Time.unscaledTime))
        {
            foreach (Member p in members.Values.Where(p => p.Connection == null && p.ReservedUntil > 0 && p.ReservedUntil <= Time.unscaledTime).ToArray())
                RemoveMember(p);
            Publish();
        }
        if (awaitingHello && Time.unscaledTime > connectionDeadline)
        {
            awaitingHello = false;
            EndFromService("The host did not respond. Check the code and connection, then try again.");
        }
        if (Results == null && !ChoosingGrandpaRole && !ChoosingGrandpaClass && !SessionMenu.ConsumedEscape && !WindowInput.EscapeConsumed
            && !InventoryOpen && !CargoOpen && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true
            && (Snapshot.phase == SessionPhase.Round || Snapshot.phase == SessionPhase.Lobby || Offline))
        {
            MenuVisible = !MenuVisible;
            Cursor.lockState = MenuVisible ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = MenuVisible;
            Changed?.Invoke();
        }
    }
}
