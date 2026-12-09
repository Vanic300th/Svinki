using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum PigEmote : byte { None, Wave, Cheer, Clap, Dance, Laugh, Shrug, Ball, Kneel, LieBack }

[DefaultExecutionOrder(-300)]
public sealed class EmoteWheel : MonoBehaviour
{
    public static EmoteWheel Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panel != null && Instance.panel.activeSelf;
    public static bool Available => Instance != null && Instance.available;
    public static bool BlocksInput => IsOpen || dismissedFrame == Time.frameCount;
    public static bool ConsumedEscape => escapeFrame == Time.frameCount;
    private static int dismissedFrame = -1, escapeFrame = -1;
    private static readonly string[] Names = { "Wave", "Cheer", "Clap", "Dance", "Laugh", "Shrug", "Ball", "Kneel", "Lie Back" };

    [SerializeField, Tooltip("The darkened screen with the wheel, shown while V is held.")] private GameObject panel;
    [SerializeField] private RectTransform wheel;
    [SerializeField, Tooltip("Sectors in emote order, clockwise from the top. Each one shows its lit parts while its emote is chosen.")] private ProjectSvinChoice[] sectors;
    [SerializeField, Tooltip("Name of the chosen emote in the middle of the wheel.")] private TMP_Text center;
    [SerializeField, Tooltip("Picture in the middle of the wheel. Shows the chosen emote.")] private Image centerIcon;
    [SerializeField, Tooltip("Pictures of the emotes, in the same order as the sectors.")] private Sprite[] icons;
    [SerializeField, Tooltip("Picture in the middle while no emote is chosen.")] private Sprite idleIcon;
    [SerializeField, Tooltip("Shortcut reminder shown while emotes are available. May stay empty when a shared key hint row shows it.")] private TMP_Text hint;
    [SerializeField, Tooltip("Distance from the centre, in wheel units, where no emote is chosen.")] private float deadZone = 100f;

    private PlayerAvatar actor;
    private int selection = -1;
    private CursorLockMode oldLock;
    private bool oldVisible, available;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; dismissedFrame = escapeFrame = -1; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        panel.SetActive(false);
        if (hint != null) hint.gameObject.SetActive(false);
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
            available = can;
            if (hint != null && hint.gameObject.activeSelf != can) hint.gameObject.SetActive(can);
            if (can && keys?.vKey.wasPressedThisFrame == true)
            {
                actor = player; oldLock = Cursor.lockState; oldVisible = Cursor.visible;
                panel.SetActive(true); selection = -1; Paint();
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                mouse?.WarpCursorPosition(new Vector2(Screen.width * .5f, Screen.height * .5f));
            }
            return;
        }
        available = false;
        if (hint != null && hint.gameObject.activeSelf) hint.gameObject.SetActive(false);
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
        for (int i = 0; i < sectors.Length; i++) if (sectors[i].Selected != (i == selection)) sectors[i].Select(i == selection);
        GameLanguage.Set(center, selection < 0 ? "Emotes" : Names[selection]);
        if (centerIcon != null) centerIcon.sprite = selection >= 0 && selection < icons.Length ? icons[selection] : idleIcon;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        if (IsOpen) Close(false);
        Instance = null;
    }
}
