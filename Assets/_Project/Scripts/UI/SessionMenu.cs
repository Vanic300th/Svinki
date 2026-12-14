using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class SessionMenu : MonoBehaviour
{
    private static readonly string[] MainButtonLabels = { "Create Lobby", "Join by Code", "Play Solo", "How to Play", "Settings", "Exit" };

    [Header("Base")]
    [SerializeField] private EventSystem sessionEvents;
    [SerializeField] private ProjectSvinMenuLayout editableMenu;
    [SerializeField] private PigAppearanceMenu appearanceMenu;
    [SerializeField, Tooltip("Second button that closes the pig editor, at the bottom of its window.")] private Button appearanceDone;
    [SerializeField] private HowToPlay guide;
    [SerializeField, Tooltip("Full screen with tips, shown while the game connects or loads a place.")] private LoadingScreen loading;
    [SerializeField, Tooltip("Window that explains why a connection failed or a game ended on its own.")] private SessionProblemWindow problemWindow;
    [SerializeField] private OutfitResultsView resultsView;
    [SerializeField] private OutfitInventoryView inventoryView;
    [SerializeField] private CartCargoView cargoView;

    [Header("In session")]
    [SerializeField] private GameObject sessionRoot;
    [SerializeField, Tooltip("Lobby menu in the lobby, Menu in a round.")] private TMP_Text sessionTitle;
    [SerializeField, Tooltip("Reminds that the game goes on while the menu is open.")] private TMP_Text sessionNote;
    [SerializeField, Tooltip("Connection progress. Shown only while connecting or loading, never in the Esc menu of a running game.")] private TMP_Text sessionStatus;
    [SerializeField] private Button cancelConnection;
    [SerializeField] private Button resume;
    [SerializeField] private Button enterLobby;
    [SerializeField, Tooltip("Opens the list of games for whoever may choose one.")] private Button chooseGame;
    [SerializeField] private Button customizeAvatar;
    [SerializeField] private Button howToPlay;
    [SerializeField] private Button returnToLobby;
    [SerializeField] private Button copyCode;
    [SerializeField] private Button admission;
    [SerializeField, Tooltip("Selected while new players may join.")] private ProjectSvinChoice admissionSwitch;
    [SerializeField] private Button leave;
    [SerializeField] private Button openSettings;
    [SerializeField] private Button mainMenu;
    [SerializeField] private Button quit;

    [Header("Players")]
    [SerializeField] private GameObject playersPanel;
    [SerializeField, Tooltip("How many players are in the session, and the round number.")] private TMP_Text playersSummary;
    [SerializeField, Tooltip("Caption above the voice sliders. Hidden while the player is alone.")] private GameObject volumeCaption;
    [SerializeField, Tooltip("One row for each player place, top to bottom.")] private SessionPlayerRow[] playerRows;

    [Header("Lobby code")]
    [SerializeField] private GameObject lobbyCodeRoot;
    [SerializeField] private SessionCodeTiles lobbyCode;
    [SerializeField, Tooltip("The same code inside the Esc menu, next to the copy button.")] private SessionCodeTiles menuCode;

    [Header("Settings")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private Button settingsClose;
    [SerializeField, Tooltip("Second way to close the settings, next to the cross.")] private Button settingsDone;
    [SerializeField] private SettingsSliderRow mouseSensitivity;
    [SerializeField] private Button mouseReset;
    [SerializeField] private SettingsSliderRow cameraShake;
    [SerializeField] private SettingsSliderRow musicVolume;
    [SerializeField, Tooltip("Turns music for streamers on and off: the radio then finds and plays only music free for streams.")] private Button streamerMusic;
    [SerializeField, Tooltip("Selected while music for streamers is on.")] private ProjectSvinChoice streamerMusicSwitch;
    [SerializeField] private Button englishLanguage;
    [SerializeField] private Button russianLanguage;
    [SerializeField] private SettingsSliderRow minimapSize;
    [SerializeField] private SettingsSliderRow portraitSize;

    private NetworkLobby lobby;
    private GameObject panel;
    private TMP_Text status, title;
    private TMP_InputField nickname, code;
    private TMP_Text resumeLabel, admissionLabel, leaveLabel;
    private string[] rowIds;
    private string shownSummary;
    private int summaryPlayers = -1, summaryRound = -1;
    private int themeRevision = -1;
    private bool choosingPlay;
    private bool enteringJoinCode;
    private bool appearanceOpen;
    private bool sawSession, problemAfterSession;
    private static SessionMenu activeMenu;
    private static int escapeFrame = -1;
    public static bool ConsumedEscape => escapeFrame == Time.frameCount || activeMenu != null && activeMenu.panel != null && activeMenu.panel.activeInHierarchy &&
        (activeMenu.appearanceOpen || activeMenu.choosingPlay || activeMenu.enteringJoinCode || activeMenu.settingsPanel != null && activeMenu.settingsPanel.activeSelf ||
        activeMenu.problemWindow != null && activeMenu.problemWindow.IsOpen) &&
        UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true;

    private void Start()
    {
        lobby = GetComponentInParent<NetworkLobby>();
        if (lobby == null || NetworkLobby.Instance != lobby) { enabled = false; return; }
        activeMenu = this;
        if (editableMenu == null) editableMenu = GetComponentInChildren<ProjectSvinMenuLayout>(true);
        DisableOtherEventSystems();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        panel = editableMenu.menuPanel; title = editableMenu.gameTitle; status = editableMenu.status;
        nickname = editableMenu.nickname; code = editableMenu.joinCode; nickname.text = lobby.Nickname;
        WireMainMenu();
        WireSession();
        WireSettings();
        WireGrandpaSelection();
        CreatePigCard();
        resultsView.Bind(lobby);
        inventoryView.Bind(lobby);
        cargoView.Bind(lobby);
        if (loading != null) loading.Cancelled += lobby.Cancel;
        if (problemWindow != null) problemWindow.Dismissed += lobby.DismissProblem;
        lobbyCodeRoot.SetActive(false);
        settingsPanel.SetActive(false);
        lobby.Changed += Refresh;
        GameLanguage.Changed += RefreshLanguage;
        RefreshLanguage();
    }

    private void OnDestroy()
    {
        if (activeMenu == this) { activeMenu = null; escapeFrame = -1; }
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        if (lobby != null) lobby.Changed -= Refresh;
        GameLanguage.Changed -= RefreshLanguage;
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => DisableOtherEventSystems();

    private void DisableOtherEventSystems()
    {
        foreach (EventSystem events in FindObjectsByType<EventSystem>())
            if (events != sessionEvents) { events.enabled = false; foreach (var module in events.GetComponents<BaseInputModule>()) module.enabled = false; }
    }

    private void Update()
    {
        if (ConsumedEscape)
        {
            escapeFrame = Time.frameCount;
            if (problemWindow != null && problemWindow.IsOpen) lobby.DismissProblem();
            else if (appearanceOpen) CloseAppearance();
            else if (settingsPanel.activeSelf) settingsPanel.SetActive(false);
            else if (enteringJoinCode) { enteringJoinCode = false; Refresh(); }
            else { choosingPlay = false; Refresh(); }
        }
        bool choosingGrandpaRole = UpdateGrandpaRoleMenu();
        bool codeVisible = !choosingGrandpaRole && !lobby.MenuVisible && lobby.InSession && !lobby.Offline && !string.IsNullOrEmpty(lobby.Snapshot.code)
            && !GrandpaRoundHud.ClockShown && !GrandpaRoundHud.ResultsShown;
        if (lobbyCodeRoot.activeSelf != codeVisible) lobbyCodeRoot.SetActive(codeVisible);
        if (codeVisible) lobbyCode.Show(lobby.Snapshot.code);
        bool showingResults = lobby.Results != null;
        bool menuOpen = !choosingGrandpaRole && !showingResults && !lobby.InventoryOpen && (lobby.MenuVisible || !lobby.InSession && !lobby.Offline);
        bool underGuide = HowToPlay.IsOpen;
        panel.SetActive(menuOpen && !underGuide);
        editableMenu.background.SetActive(menuOpen && (appearanceOpen || lobby.Busy || !lobby.InSession && !lobby.Offline));
        editableMenu.gameObject.SetActive(menuOpen);
        if (!menuOpen && settingsPanel.activeSelf) settingsPanel.SetActive(false);
        var theme = ProjectSvinTheme.Current;
        if (theme != null && themeRevision != theme.revision) { themeRevision = theme.revision; RefreshMenuText(); }
        if (!menuOpen || !lobby.CanCustomizeAppearance) appearanceOpen = false;
        if (editableMenu.appearanceOverlay != null)
        {
            editableMenu.appearanceOverlay.SetActive(menuOpen && appearanceOpen);
            if (appearanceOpen) editableMenu.appearanceOverlay.transform.SetAsLastSibling();
        }
        appearanceMenu.SetVisible(menuOpen && lobby.CanCustomizeAppearance && appearanceOpen);
        resultsView.SetVisible(showingResults);
        bool home = !lobby.InSession && !lobby.Offline && !lobby.Busy;
        bool loadingVisible = loading != null && lobby.Busy && !showingResults;
        if (loading != null) loading.Show(loadingVisible, lobby.Status, !lobby.Offline);
        if (lobby.Busy && !lobby.InSession && !lobby.Offline) sawSession = false;
        else if (lobby.InSession) sawSession = true;
        bool problemVisible = problemWindow != null && home && lobby.Problem != null && !underGuide && !appearanceOpen;
        if (problemVisible && !problemWindow.IsOpen) problemAfterSession = sawSession;
        if (problemWindow != null) problemWindow.Show(problemVisible, problemAfterSession, lobby.Problem);
        bool sessionVisible = menuOpen && !home && !appearanceOpen && !underGuide && !loadingVisible;
        if (sessionRoot.activeSelf != sessionVisible) sessionRoot.SetActive(sessionVisible);
        if (menuOpen && (lobby.Offline || lobby.Snapshot.phase == SessionPhase.Round)) Refresh();
        ShowPigPortrait();
    }

    private void Refresh()
    {
        if (panel == null) return;
        var snapshot = lobby.Snapshot;
        bool home = !lobby.InSession && !lobby.Offline && !lobby.Busy;
        if (!home) { enteringJoinCode = false; choosingPlay = false; }
        RefreshMenuText();
        GameLanguage.Set(status, lobby.Status);
        GameLanguage.Set(sessionStatus, lobby.Status);
        bool compactMenu = editableMenu.playButton != null;
        bool modes = home && (!compactMenu || choosingPlay);
        for (int i = 0; i < editableMenu.mainButtons.Length; i++)
            Show(editableMenu.mainButtons[i], home && (i < 3 ? modes : !compactMenu || !choosingPlay));
        if (editableMenu.customizeButton != null) Show(editableMenu.customizeButton, home && !choosingPlay);
        if (compactMenu)
        {
            Show(editableMenu.playButton, home && !choosingPlay);
            Show(editableMenu.playBackButton, modes);
            editableMenu.playOptionsPanel.SetActive(modes);
        }
        if (editableMenu.homeOnly != null)
            foreach (GameObject part in editableMenu.homeOnly) if (part != null && part.activeSelf != home) part.SetActive(home);
        ShowPigCard(home && !appearanceOpen);
        Show(code, modes && (enteringJoinCode || editableMenu.joinCodeAlwaysShown));
        Show(status, modes);
#if UNITY_WEBGL
        editableMenu.mainButtons[0].interactable = editableMenu.mainButtons[1].interactable = false;
#endif
        if (home) return;
        RefreshActions(snapshot);
        RefreshPlayers(snapshot);
    }

    private static void Show(Component control, bool visible)
    {
        if (control.gameObject.activeSelf != visible) control.gameObject.SetActive(visible);
    }

    private void OpenAppearance()
    {
        appearanceOpen = true;
        Refresh();
    }

    private void CloseAppearance()
    {
        appearanceOpen = false;
        sessionEvents.SetSelectedGameObject(null);
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

#if UNITY_EDITOR || DEBUG
    private void LateUpdate()
    {
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard == null || lobby == null || lobby.InSession || lobby.Busy) return;
        if (keyboard.f8Key.wasPressedThisFrame) lobby.DebugHost();
        if (keyboard.f9Key.wasPressedThisFrame) lobby.DebugJoin();
    }
#endif
}
