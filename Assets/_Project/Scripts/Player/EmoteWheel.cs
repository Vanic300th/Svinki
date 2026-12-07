using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public enum PigEmote : byte { None, Wave, Cheer, Clap, Dance, Laugh, Shrug, Ball, Kneel, LieBack }

[DefaultExecutionOrder(-300)]
public sealed class EmoteWheel : MonoBehaviour
{
    public static EmoteWheel Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panel != null && Instance.panel.activeSelf;
    public static bool BlocksInput => IsOpen || dismissedFrame == Time.frameCount;
    public static bool ConsumedEscape => escapeFrame == Time.frameCount;
    private static int dismissedFrame = -1, escapeFrame = -1;
    private static readonly string[] Names = { "Wave", "Cheer", "Clap", "Dance", "Laugh", "Shrug", "Ball", "Kneel", "Lie Back" };

    [SerializeField, Tooltip("The darkened screen with the wheel, shown while V is held.")] private GameObject panel;
    [SerializeField] private RectTransform wheel;
    [SerializeField, Tooltip("Sectors in emote order, clockwise from the top.")] private EmoteWheelWedge[] wedges;
    [SerializeField] private TMP_Text center;
    [SerializeField, Tooltip("Shortcut reminder shown while emotes are available.")] private TMP_Text hint;
    [SerializeField] private Color wedgeColor = new Color(.075f, .18f, .21f, .96f);
    [SerializeField] private Color selectedColor = new Color(1f, .40f, .32f, .96f);
    [SerializeField, Tooltip("Distance from the centre, in wheel units, where no emote is chosen.")] private float deadZone = 100f;

    private PlayerAvatar actor;
    private int selection = -1;
    private CursorLockMode oldLock;
    private bool oldVisible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; dismissedFrame = escapeFrame = -1; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        panel.SetActive(false);
        hint.gameObject.SetActive(false);
        Paint();
    }

    private PlayerAvatar LocalPlayer()
    {
        foreach (var player in PlayerRegistry.Players)
            if (player != null && player.IsLocal && player.isActiveAndEnabled) return player;
        return null;
    }

    private bool CanOpen(PlayerAvatar player)
    {
        var lobby = NetworkLobby.Instance;
        if (FinalRunwayView.Active?.OwnControl == true) return !HowToPlay.BlocksInput && !PhotoAlbum.BlocksInput && !PlayerChat.BlocksInput;
        return !HowToPlay.BlocksInput && !PhotoAlbum.BlocksInput && PigMotion.CanEmote(player) && !PlayerChat.BlocksInput && (lobby == null ||
            lobby.Results == null && !lobby.MenuVisible && !lobby.InventoryOpen && !lobby.CargoOpen && !lobby.IsSpectator &&
            (lobby.Offline || lobby.Snapshot.phase == SessionPhase.Round || lobby.Snapshot.phase == SessionPhase.Lobby));
    }

    private void Update()
    {
        var keys = Keyboard.current; var mouse = Mouse.current;
        if (!IsOpen)
        {
            var player = LocalPlayer(); bool can = CanOpen(player);
            if (hint.gameObject.activeSelf != can) hint.gameObject.SetActive(can);
            if (can && keys?.vKey.wasPressedThisFrame == true)
            {
                actor = player; oldLock = Cursor.lockState; oldVisible = Cursor.visible;
                panel.SetActive(true); selection = -1; Paint();
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                mouse?.WarpCursorPosition(new Vector2(Screen.width * .5f, Screen.height * .5f));
            }
            return;
        }
        if (hint.gameObject.activeSelf) hint.gameObject.SetActive(false);
        if (!CanOpen(actor) || keys == null) { Close(false); return; }
        if (keys.escapeKey.wasPressedThisFrame || mouse?.rightButton.wasPressedThisFrame == true)
        { if (keys.escapeKey.wasPressedThisFrame) escapeFrame = Time.frameCount; Close(false); return; }
        if (mouse != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(wheel, mouse.position.ReadValue(), null, out var point))
        {
            float segment = 360f / Names.Length;
            int next = point.magnitude < deadZone ? -1 : Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(point.x, point.y) * Mathf.Rad2Deg + segment * .5f, 360) / segment);
            if (next != selection) { selection = next; Paint(); }
        }
        if (keys.vKey.wasReleasedThisFrame) Close(true);
    }

    private void Close(bool perform)
    {
        var player = actor; int chosen = selection;
        panel.SetActive(false); actor = null; dismissedFrame = Time.frameCount;
        var lobby = NetworkLobby.Instance;
        bool menu = lobby != null && (lobby.MenuVisible || lobby.Results != null);
        Cursor.lockState = menu ? CursorLockMode.None : oldLock; Cursor.visible = menu || oldVisible;
        if (!perform || chosen < 0 || !CanOpen(player)) return;
        var kind = (PigEmote)(chosen + 1);
        if (FinalRunwayView.Active?.OwnControl == true) { FinalRunwayView.Active.Emote(kind); return; }
        var network = player.GetComponent<NetworkPlayer>();
        if (network != null) network.RequestEmote(kind);
        else if (kind == PigEmote.Ball) player.GetComponent<PlayerBallForm>()?.Enter();
        else player.GetComponentInChildren<PigMotion>()?.PlayEmote(kind);
    }

    private void Paint()
    {
        for (int i = 0; i < wedges.Length; i++) wedges[i].color = i == selection ? selectedColor : wedgeColor;
        GameLanguage.Set(center, selection < 0 ? "EMOTES\n<size=19>Move to choose</size>" : Names[selection].ToUpperInvariant() + "\n<size=19>Release V</size>");
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        if (IsOpen) Close(false);
        Instance = null;
    }
}
