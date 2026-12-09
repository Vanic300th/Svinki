using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Shared input UI; messages belong to the avatar and travel through its owned RPC.
[DefaultExecutionOrder(-200)]
public sealed class PlayerChat : MonoBehaviour
{
    public const int MessageLimit = 160;
    public static PlayerChat Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panel != null && Instance.panel.activeSelf;
    public static bool Available => Instance != null && Instance.CanChat;
    public static bool BlocksInput => IsOpen || dismissedFrame == Time.frameCount;
    public static bool ConsumedEscape => dismissedFrame == Time.frameCount;
    private static int dismissedFrame = -1;

    [SerializeField, Tooltip("The message panel shown while typing.")] private GameObject panel;
    [SerializeField] private TMP_InputField input;
    [SerializeField, Tooltip("Shown above a pig for every message it sends.")] private PlayerChatBubble bubblePrefab;
    [SerializeField, Tooltip("Font for screens that their own scripts still build, used when the theme has no body font.")] private TMP_FontAsset fallbackFont;

    private PlayerAvatar speaker;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;

    public PlayerChatBubble BubblePrefab => bubblePrefab;
    public TMP_FontAsset Font => ProjectSvinTheme.Current?.bodyFont != null ? ProjectSvinTheme.Current.bodyFont : fallbackFont;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; dismissedFrame = -1; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        panel.SetActive(false);
    }

    private bool CanChat => !HowToPlay.BlocksInput && !PhotoAlbum.BlocksInput && !EmoteWheel.BlocksInput && (NetworkLobby.Instance == null ||
        !NetworkLobby.Instance.MenuVisible && !NetworkLobby.Instance.InventoryOpen && !NetworkLobby.Instance.CargoOpen && (NetworkLobby.Instance.Offline ||
        (NetworkLobby.Instance.Snapshot.phase == SessionPhase.Round || NetworkLobby.Instance.Snapshot.phase == SessionPhase.Lobby) && !NetworkLobby.Instance.IsSpectator));

    private PlayerAvatar LocalPlayer()
    {
        foreach (var player in PlayerRegistry.Players)
        {
            if (player == null || !player.isActiveAndEnabled || !player.IsLocal) continue;
            var network = player.GetComponent<NetworkPlayer>();
            if (network == null || network.IsClientStarted && network.IsOwner) return player;
        }
        return null;
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (IsOpen)
        {
            if (!CanChat || speaker == null || !speaker.isActiveAndEnabled || !speaker.IsLocal)
            { Close(); return; }
            if (keyboard == null) return;
            if (keyboard.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                string message = CleanMessage(input.text);
                if (message.Length > 0)
                {
                    var network = speaker.GetComponent<NetworkPlayer>();
                    if (network != null) network.SendChat(message);
                    else PlayerChatBubble.Show(speaker.gameObject, message);
                }
                Close();
            }
        }
        else if (CanChat && keyboard != null &&
            (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
        {
            speaker = LocalPlayer();
            if (speaker == null) return;
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            panel.SetActive(true);
            input.SetTextWithoutNotify("");
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            // The opening Enter must not reach the newly focused input field.
            StartCoroutine(FocusInput());
        }
    }

    private IEnumerator FocusInput()
    {
        yield return null;
        if (!IsOpen) yield break;
        EventSystem.current?.SetSelectedGameObject(input.gameObject);
        input.ActivateInputField();
    }

    private void Close()
    {
        if (!IsOpen) return;
        dismissedFrame = Time.frameCount;
        input.DeactivateInputField();
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == input.gameObject)
            EventSystem.current.SetSelectedGameObject(null);
        panel.SetActive(false);
        speaker = null;
        bool menu = NetworkLobby.Instance != null && NetworkLobby.Instance.MenuVisible;
        Cursor.lockState = menu ? CursorLockMode.None : previousCursorLock;
        Cursor.visible = menu || previousCursorVisible;
    }

    public static string CleanMessage(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var result = new StringBuilder(MessageLimit);
        foreach (char c in value)
        {
            if (char.IsControl(c)) continue;
            if (result.Length == MessageLimit) break;
            result.Append(c);
        }
        // Do not leave a half surrogate pair at the length limit.
        if (result.Length > 0 && char.IsHighSurrogate(result[result.Length - 1])) result.Length--;
        return result.ToString().Trim();
    }

    private void OnDisable() { if (Instance == this) Close(); }
    private void OnDestroy() { if (Instance == this) Instance = null; }
}
