using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using TMPro;
using UnityEngine;

[Serializable]
public struct LobbyLiftState
{
    public int Inside, Required;
    public bool Closing;
    public double StartedAt;
}

public sealed class LobbyFreightElevator : NetworkBehaviour
{
    [SerializeField] private Vector3 cabinCenter = new Vector3(0, 1.35f, 0);
    [SerializeField] private Vector3 cabinSize = new Vector3(5.4f, 2.7f, 3.4f);
    [SerializeField, Min(1)] private float closingSeconds = 3;
    [SerializeField] private Transform leftDoor, rightDoor;
    [SerializeField] private Light cabinLight;
    [SerializeField] private TMP_Text sign;
    [SerializeField] private string destinationTitle = "FACTORY RUN";
    [Header("Greeter pig (departure lift only)")]
    [SerializeField, Tooltip("Where the pig that invites players into the lift stands, in the lift's own space (the doors open towards -Z).")]
    private Vector3 greeterPosition = new Vector3(3.55f, 0f, -2.9f);
    [SerializeField, Tooltip("Which way the greeter faces, in the lift's own space: towards the room and a little towards the doors.")]
    private Vector3 greeterFacing = new Vector3(-0.6f, 0f, -1f);
    [SerializeField, Tooltip("Look of the greeter pig, as a saved appearance code.")]
    private long greeterAppearance;
    [Header("Hanging sign (departure lift only)")]
    [SerializeField] private TMP_FontAsset hangingSignFont;
    [SerializeField] private Material hangingSignWood, hangingSignFrame, hangingSignChain;
    private LobbyHangingSign hangingSign;
    private readonly SyncVar<LobbyLiftState> state = new SyncVar<LobbyLiftState>();
    private LobbyLiftState offlineState;
    private Vector3 leftOpen, rightOpen;
    private bool hasGameSelector;
    public LobbyLiftState State => NetworkLobby.Instance?.Offline == true ? offlineState : state.Value;
    public static LobbyFreightElevator Departure { get; private set; }
    public bool CountdownFinished => State.Closing && Clock - State.StartedAt >= closingSeconds;
    public float SecondsLeft => State.Closing ? Mathf.Max(0, closingSeconds - (float)(Clock - State.StartedAt)) : closingSeconds;
    public double Clock => NetworkObject != null && IsSpawned ? TimeManager.TicksToTime(TimeManager.Tick) : Time.unscaledTimeAsDouble;
    public bool Contains(Vector3 feet)
    {
        Vector3 point = transform.InverseTransformPoint(feet) - cabinCenter;
        Vector3 half = cabinSize * .5f;
        return Mathf.Abs(point.x) < half.x && Mathf.Abs(point.z) < half.z && point.y >= -half.y - .15f && point.y < half.y;
    }
    private void Awake()
    {
        hasGameSelector = GetComponentInChildren<LobbyGameSelector>(true) != null;
        if (leftDoor != null) leftOpen = leftDoor.localPosition;
        if (rightDoor != null) rightOpen = rightDoor.localPosition;
        if (hasGameSelector) BuildGreeter();
        if (hasGameSelector && sign != null) BuildHangingSign();
    }

    private void BuildHangingSign()
    {
        hangingSign = new GameObject("Hanging sign").AddComponent<LobbyHangingSign>();
        hangingSign.Build(sign, hangingSignFont, hangingSignWood, hangingSignFrame, hangingSignChain);
    }

    private void ShowHangingSign(LobbyLiftState current)
    {
        var lobby = NetworkLobby.Instance;
        string title, line;
        if (lobby == null) { title = destinationTitle; line = ""; }
        else if (lobby.NoGamesOffered) { title = "No games available"; line = "Lift is closed"; }
        else
        {
            bool tied = !lobby.Offline && lobby.GameVoteTied && !current.Closing;
            title = tied ? "Tie vote" : SessionGameModes.Title(lobby.SelectedGame);
            line = current.Closing ? "Departing…" : !lobby.GameSelected ? (lobby.Offline ? "Choose a game at the panel" : "Vote at the panel") : "Everyone into the lift";
            if (!current.Closing && lobby.GameSelected)
            {
                hangingSign.Show(GameLanguage.Text(title), GameLanguage.Text(line) + "  <color=#FFD05A>" + current.Inside + " / " + current.Required + "</color>");
                return;
            }
        }
        hangingSign.Show(GameLanguage.Text(title), GameLanguage.Text(line));
    }

    private TMPro.TMP_Text[] boards;
    private string shownBoard;

    private void UpdateBoards(LobbyLiftState current)
    {
        var lobby = NetworkLobby.Instance;
        if (!hasGameSelector || lobby == null) return;
        if (boards == null)
        {
            var found = new System.Collections.Generic.List<TMPro.TMP_Text>();
            foreach (var label in GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (label != null && label != sign && label.text != null &&
                    label.text.StartsWith("CHOOSE GAME", StringComparison.OrdinalIgnoreCase)) found.Add(label);
            boards = found.ToArray();
        }
        if (boards.Length == 0) return;
        string text;
        if (lobby.NoGamesOffered) text = "NO GAMES AVAILABLE";
        else if (lobby.OfferedGameCount == 1)
            text = SessionGameModes.Title(lobby.SelectedGame).ToUpperInvariant() + "\n\nEVERYONE INTO THE LIFT\n" + current.Inside + " / " + current.Required;
        else
        {
            var lines = new System.Text.StringBuilder("CHOOSE GAME\n");
            foreach (SessionGameMode mode in SessionGameModes.All)
                if (lobby.Offers(mode)) lines.Append('\n').Append(lobby.GameNumber(mode).ToString("00")).Append("  ").Append(SessionGameModes.Title(mode));
            text = lines.Append("\n\n[E] OPEN PANEL").ToString();
        }
        if (text == shownBoard) return;
        shownBoard = text;
        foreach (var board in boards) if (board != null) board.text = text;
    }

    private void BuildGreeter()
    {
        var holder = new GameObject("Lift greeter");
        holder.layer = gameObject.layer;
        holder.transform.SetParent(transform, false);
        holder.transform.localPosition = greeterPosition;
        Vector3 facing = greeterFacing.sqrMagnitude > 0.001f ? greeterFacing.normalized : Vector3.back;
        holder.transform.localRotation = Quaternion.LookRotation(facing, Vector3.up);
        holder.AddComponent<LobbyGreeterPig>().Build(greeterAppearance);
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Departure = null;
    private void OnEnable() { if (hasGameSelector) Departure = this; }
    private void OnDisable() { if (Departure == this) Departure = null; }
    public bool Step(int inside, int required, bool eligible)
    {
        bool offline = NetworkLobby.Instance?.Offline == true;
        if (!offline && !IsServerInitialized) return false;
        var next = State;
        bool all = eligible && required > 0 && inside == required;
        if (all && !next.Closing) { next.Closing = true; next.StartedAt = Clock; }
        if (!all) { next.Closing = false; next.StartedAt = 0; }
        next.Inside = inside; next.Required = required;
        if (offline) offlineState = next;
        else if (next.Inside != State.Inside || next.Required != State.Required || next.Closing != State.Closing || next.StartedAt != State.StartedAt) state.Value = next;
        return all && Clock - next.StartedAt >= closingSeconds;
    }
    private void Update()
    {
        var current = State;
        float amount = current.Closing ? Mathf.Clamp01((float)(Clock - current.StartedAt) / closingSeconds) : 0;
        float target = amount * 2.75f;
        if (leftDoor != null) leftDoor.localPosition = Vector3.Lerp(leftDoor.localPosition, leftOpen + Vector3.right * target, Time.unscaledDeltaTime * 8);
        if (rightDoor != null) rightDoor.localPosition = Vector3.Lerp(rightDoor.localPosition, rightOpen + Vector3.left * target, Time.unscaledDeltaTime * 8);
        if (cabinLight != null) cabinLight.intensity = current.Closing && amount > .65f && Mathf.Sin(amount * 80) > .35f ? .3f : 2;
        UpdateBoards(current);
        if (hangingSign != null) ShowHangingSign(current);
        else if (sign != null)
        {
            var lobby = NetworkLobby.Instance;
            bool selector = hasGameSelector && lobby != null;
            bool tied = selector && !lobby.Offline && lobby.GameVoteTied && !current.Closing;
            string title = selector ? (tied ? "TIE VOTE" : SessionGameModes.Title(lobby.SelectedGame).ToUpperInvariant()) : destinationTitle;
            if (selector && lobby.NoGamesOffered) { sign.text = "NO GAMES AVAILABLE\nLIFT IS CLOSED"; return; }
            string instruction = selector && !lobby.GameSelected ? (lobby.Offline ? "CHOOSE GAME AT PANEL" : "VOTE AT PANEL") : "ENTER TOGETHER";
            sign.text = current.Closing ? title + "\nDEPARTING…" : title + "\n" + instruction + "  " + current.Inside + " / " + current.Required;
        }
    }
}
