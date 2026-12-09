using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-450)]
public sealed class HowToPlay : MonoBehaviour
{
    public static HowToPlay Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.root != null && Instance.root.activeSelf;
    public static bool BlocksInput => IsOpen || dismissedFrame == Time.frameCount;
    public static bool ConsumedEscape => escapeFrame == Time.frameCount;
    private static int dismissedFrame = -1, escapeFrame = -1;

    private const int LobbyPage = 0, ModelPage = 1, GrandpaPage = 2;

    [SerializeField, Tooltip("The darkened screen with the guide window.")] private GameObject root;
    [SerializeField, Tooltip("Tabs in page order: lobby, Become a Model, Grandpa's Fridge.")] private Button[] tabs;
    [SerializeField, Tooltip("Pages in tab order; only the chosen one is shown.")] private GameObject[] pages;
    [SerializeField, Tooltip("The cross in the window corner.")] private Button closeButton;
    [SerializeField, Tooltip("Closes the guide, or goes on to the game when the guide was opened before a start.")] private Button continueButton;
    [SerializeField] private TMP_Text continueLabel;

    private NetworkLobby lobby;
    private Action pending;
    private bool acknowledged;
    private CursorLockMode previousLock;
    private bool previousVisible;
    public int Page { get; private set; }
    public int PageCount => pages.Length;
    public bool Acknowledged => acknowledged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; dismissedFrame = escapeFrame = -1; }

    private void Awake()
    {
        root.SetActive(false);
        if (Instance != null && Instance != this) { enabled = false; return; }
        Instance = this;
    }

    private void Start()
    {
        lobby = GetComponentInParent<NetworkLobby>();
        continueButton.onClick.AddListener(Continue);
        closeButton.onClick.AddListener(Close);
        for (int i = 0; i < tabs.Length; i++)
        {
            int page = i;
            tabs[i].onClick.AddListener(() => SelectPage(page));
        }
        SelectPage(Page);
    }

    public void BeforeStart(Action action) { if (acknowledged) { action(); return; } Show(action); }

    public void Show(Action action = null)
    {
        if (!IsOpen) { previousLock = Cursor.lockState; previousVisible = Cursor.visible; }
        pending = action;
        SelectPage(ContextPage());
        root.SetActive(true);
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        GameLanguage.Set(continueLabel, pending == null ? "Got it" : "Continue");
    }

    public void SelectPage(int index)
    {
        Page = Mathf.Clamp(index, 0, pages.Length - 1);
        for (int i = 0; i < pages.Length; i++) if (pages[i].activeSelf != (i == Page)) pages[i].SetActive(i == Page);
        for (int i = 0; i < tabs.Length; i++) ProjectSvinChoice.Mark(tabs[i], i == Page);
    }

    public void Continue() { acknowledged = true; var action = pending; Close(); action?.Invoke(); }

    public void Close()
    {
        pending = null; root.SetActive(false); dismissedFrame = Time.frameCount;
        bool free = lobby == null || lobby.MenuVisible || lobby.Results != null || !lobby.Offline && !lobby.InSession;
        Cursor.lockState = free ? CursorLockMode.None : previousLock; Cursor.visible = free || previousVisible;
    }

    private void Update()
    {
        var keys = Keyboard.current; if (keys == null || lobby == null) return;
        if (IsOpen)
        {
            if (keys.escapeKey.wasPressedThisFrame) { escapeFrame = Time.frameCount; Close(); }
            else if (keys.f1Key.wasPressedThisFrame) Close();
            else if (keys.rightArrowKey.wasPressedThisFrame) SelectPage((Page + 1) % pages.Length);
            else if (keys.leftArrowKey.wasPressedThisFrame) SelectPage((Page + pages.Length - 1) % pages.Length);
            else if (keys.digit1Key.wasPressedThisFrame) SelectPage(LobbyPage);
            else if (keys.digit2Key.wasPressedThisFrame) SelectPage(ModelPage);
            else if (keys.digit3Key.wasPressedThisFrame) SelectPage(GrandpaPage);
        }
        else if (keys.f1Key.wasPressedThisFrame && !PhotoAlbum.BlocksInput && !PlayerChat.BlocksInput && !EmoteWheel.BlocksInput && !lobby.InventoryOpen && !lobby.CargoOpen) Show();
    }

    private int ContextPage()
    {
        if (lobby != null && (lobby.ChoosingGrandpaRole || lobby.ChoosingGrandpaClass)) return GrandpaPage;
        if (lobby != null && !lobby.Offline && lobby.Snapshot.phase == SessionPhase.Round)
            return lobby.SelectedGame == SessionGameMode.GrandpasFridge ? GrandpaPage : ModelPage;
        foreach (var player in PlayerRegistry.Players)
        {
            if (player == null || !player.IsLocal) continue;
            string scene = player.gameObject.scene.name;
            if (scene == SessionGameModes.GrandpaScene) return GrandpaPage;
            if (SessionGameModes.IsModelScene(scene)) return ModelPage;
        }
        return LobbyPage;
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }
}
