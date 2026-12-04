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
    [SerializeField] private HowToPlay guide;
    [SerializeField] private OutfitResultsView resultsView;
    [SerializeField] private OutfitInventoryView inventoryView;
    [SerializeField] private CartCargoView cargoView;

    [Header("In session")]
    [SerializeField] private GameObject sessionRoot;
    [SerializeField] private TMP_Text sessionStatus;
    [SerializeField] private Button cancelConnection;
    [SerializeField] private Button resume;
    [SerializeField] private Button enterLobby;
    [SerializeField] private Button customizeAvatar;
    [SerializeField] private Button returnToLobby;
    [SerializeField] private Button copyCode;
    [SerializeField] private Button admission;
    [SerializeField] private Button leave;
    [SerializeField] private Button openSettings;
    [SerializeField] private Button mainMenu;

    [Header("Players")]
    [SerializeField] private GameObject playersPanel;
    [SerializeField] private TMP_Text playersSummary;
    [SerializeField, Tooltip("One row for each player place, top to bottom.")] private SessionPlayerRow[] playerRows;

    [Header("Lobby code")]
    [SerializeField] private GameObject lobbyCodeRoot;
    [SerializeField] private TMP_Text lobbyCode;

    [Header("Settings")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private Button settingsClose;
    [SerializeField] private SettingsSliderRow mouseSensitivity;
    [SerializeField] private Button mouseReset;
    [SerializeField] private SettingsSliderRow musicVolume;
    [SerializeField] private Button englishLanguage;
    [SerializeField] private Button russianLanguage;
    [SerializeField] private SettingsSliderRow minimapSize;
    [SerializeField] private SettingsSliderRow portraitSize;

    private NetworkLobby lobby;
    private GameObject panel;
    private TMP_Text status, title;
    private TMP_InputField nickname, code;
    private TMP_Text resumeLabel, copyCodeLabel, admissionLabel, leaveLabel;
    private string[] rowIds;
    private string shownCode;
    private string shownSummary;
    private int summaryPlayers = -1, summaryRound = -1;
    private bool summaryClosed;
    private int themeRevision = -1;
    private bool choosingPlay;
    private bool enteringJoinCode;
    private bool appearanceOpen;
    private static SessionMenu activeMenu;
    private static int escapeFrame = -1;
    public static bool ConsumedEscape => escapeFrame == Time.frameCount || activeMenu != null && activeMenu.panel != null && activeMenu.panel.activeInHierarchy &&
        (activeMenu.appearanceOpen || activeMenu.choosingPlay || activeMenu.enteringJoinCode || activeMenu.settingsPanel != null && activeMenu.settingsPanel.activeSelf) &&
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
        resultsView.Bind(lobby);
        inventoryView.Bind(lobby);
        cargoView.Bind(lobby);
        lobbyCodeRoot.SetActive(false);
        settingsPanel.SetActive(false);
        lobby.Changed += Refresh;
        GameLanguage.Changed += RefreshLanguage;
        RefreshLanguage();
    }

    private void WireMainMenu()
    {
        var main = editableMenu.mainButtons;
        if (editableMenu.playButton != null) editableMenu.playButton.onClick.AddListener(() => { choosingPlay = true; Refresh(); });
        if (editableMenu.playBackButton != null) editableMenu.playBackButton.onClick.AddListener(() => { choosingPlay = false; enteringJoinCode = false; Refresh(); });
        if (editableMenu.customizeButton != null) editableMenu.customizeButton.onClick.AddListener(OpenAppearance);
        if (editableMenu.appearanceClose != null) editableMenu.appearanceClose.onClick.AddListener(CloseAppearance);
        if (editableMenu.russianLanguageButton != null) editableMenu.russianLanguageButton.onClick.AddListener(() => GameLanguage.Select("ru"));
        if (editableMenu.englishLanguageButton != null) editableMenu.englishLanguageButton.onClick.AddListener(() => GameLanguage.Select("en"));
        main[0].onClick.AddListener(() => guide.BeforeStart(() => { lobby.Nickname = nickname.text; lobby.CreateOnline(); }));
        main[1].onClick.AddListener(OpenOrSubmitJoinCode);
        main[2].onClick.AddListener(() => guide.BeforeStart(lobby.StartOffline));
        main[3].onClick.AddListener(() => guide.Show());
        main[4].onClick.AddListener(ToggleSettings);
        main[5].onClick.AddListener(QuitGame);
        nickname.onEndEdit.AddListener(value => lobby.Nickname = value);
        code.onValueChanged.AddListener(value => { if (value != value.ToUpperInvariant()) code.SetTextWithoutNotify(value.ToUpperInvariant()); });
        code.onSubmit.AddListener(_ => SubmitJoinCode());
    }

    private void WireSession()
    {
        cancelConnection.onClick.AddListener(lobby.Cancel);
        resume.onClick.AddListener(Resume);
        enterLobby.onClick.AddListener(Resume);
        customizeAvatar.onClick.AddListener(OpenAppearance);
        returnToLobby.onClick.AddListener(lobby.ReturnFromGrandpaPrototype);
        copyCode.onClick.AddListener(CopyCode);
        admission.onClick.AddListener(lobby.ToggleAdmission);
        leave.onClick.AddListener(lobby.Leave);
        openSettings.onClick.AddListener(ToggleSettings);
        mainMenu.onClick.AddListener(lobby.Leave);
        resumeLabel = resume.GetComponentInChildren<TMP_Text>(true);
        copyCodeLabel = copyCode.GetComponentInChildren<TMP_Text>(true);
        admissionLabel = admission.GetComponentInChildren<TMP_Text>(true);
        leaveLabel = leave.GetComponentInChildren<TMP_Text>(true);
        rowIds = new string[playerRows.Length];
        for (int i = 0; i < playerRows.Length; i++)
        {
            int row = i;
            playerRows[i].Kick.onClick.AddListener(() => { if (rowIds[row] != null) lobby.Kick(rowIds[row]); });
        }
    }

    private void WireSettings()
    {
        settingsClose.onClick.AddListener(() => settingsPanel.SetActive(false));
        mouseSensitivity.Bind(.25f, 3f, MouseSettings.Multiplier, MouseSettings.Set);
        mouseReset.onClick.AddListener(() => mouseSensitivity.Slider.value = 1f);
        musicVolume.Bind(0f, 1f, MusicSettings.Volume, MusicSettings.Set);
        minimapSize.Bind(HudDisplaySettings.MinimumScale, HudDisplaySettings.MaximumScale, HudDisplaySettings.MinimapScale, HudDisplaySettings.SetMinimap);
        portraitSize.Bind(HudDisplaySettings.MinimumScale, HudDisplaySettings.MaximumScale, HudDisplaySettings.PigScale, HudDisplaySettings.SetPig);
        englishLanguage.onClick.AddListener(() => GameLanguage.Select("en"));
        russianLanguage.onClick.AddListener(() => GameLanguage.Select("ru"));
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
            if (appearanceOpen) CloseAppearance();
            else if (settingsPanel.activeSelf) settingsPanel.SetActive(false);
            else if (enteringJoinCode) { enteringJoinCode = false; Refresh(); }
            else { choosingPlay = false; Refresh(); }
        }
        bool choosingGrandpaRole = UpdateGrandpaRoleMenu();
        bool codeVisible = !choosingGrandpaRole && lobby.InSession && !lobby.Offline && !string.IsNullOrEmpty(lobby.Snapshot.code);
        if (lobbyCodeRoot.activeSelf != codeVisible) lobbyCodeRoot.SetActive(codeVisible);
        if (codeVisible && lobbyCode.text != lobby.Snapshot.code) lobbyCode.text = lobby.Snapshot.code;
        bool showingResults = lobby.Results != null;
        panel.SetActive(!choosingGrandpaRole && !showingResults && !lobby.InventoryOpen && (lobby.MenuVisible || !lobby.InSession && !lobby.Offline));
        editableMenu.background.SetActive(panel.activeSelf);
        editableMenu.gameObject.SetActive(panel.activeSelf);
        if (!panel.activeSelf && settingsPanel.activeSelf) settingsPanel.SetActive(false);
        var theme = ProjectSvinTheme.Current;
        if (theme != null && themeRevision != theme.revision) { themeRevision = theme.revision; RefreshMenuText(); }
        if (!panel.activeSelf || !lobby.CanCustomizeAppearance) appearanceOpen = false;
        if (editableMenu.appearanceOverlay != null)
        {
            editableMenu.appearanceOverlay.SetActive(panel.activeSelf && appearanceOpen);
            if (appearanceOpen) editableMenu.appearanceOverlay.transform.SetAsLastSibling();
        }
        appearanceMenu.SetVisible(panel.activeSelf && lobby.CanCustomizeAppearance && appearanceOpen);
        resultsView.SetVisible(showingResults);
        bool home = !lobby.InSession && !lobby.Offline && !lobby.Busy;
        bool sessionVisible = panel.activeSelf && !home && !appearanceOpen;
        if (sessionRoot.activeSelf != sessionVisible) sessionRoot.SetActive(sessionVisible);
        if (panel.activeSelf && (lobby.Offline || lobby.Snapshot.phase == SessionPhase.Round)) Refresh();
    }

    private void OpenOrSubmitJoinCode()
    {
        if (enteringJoinCode)
        {
            SubmitJoinCode();
            return;
        }

        enteringJoinCode = true;
        Refresh();
        code.Select();
        code.ActivateInputField();
    }

    private void SubmitJoinCode()
    {
        string roomCode = code.text.Trim();
        if (!enteringJoinCode || lobby.Busy || string.IsNullOrEmpty(roomCode)) return;

        guide.BeforeStart(() =>
        {
            lobby.Nickname = nickname.text;
            lobby.JoinOnline(roomCode);
        });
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
        Show(nickname, modes);
        Show(code, modes && enteringJoinCode);
        Show(status, modes);
#if UNITY_WEBGL
        editableMenu.mainButtons[0].interactable = editableMenu.mainButtons[1].interactable = false;
#endif
        if (home) return;
        RefreshActions(snapshot);
        RefreshPlayers(snapshot);
    }

    private void RefreshActions(SessionSnapshot snapshot)
    {
        bool busy = lobby.Busy;
        bool offline = !busy && lobby.Offline;
        bool online = !busy && !lobby.Offline && lobby.InSession;
        bool lobbyPhase = online && snapshot.phase == SessionPhase.Lobby;
        bool roundPhase = online && snapshot.phase == SessionPhase.Round;
        Show(cancelConnection, busy);
        Show(resume, offline || roundPhase);
        if (offline || roundPhase) GameLanguage.Set(resumeLabel, roundPhase && lobby.IsSpectator ? "Resume Spectating" : "Resume");
        Show(enterLobby, lobbyPhase);
        Show(customizeAvatar, lobby.CanCustomizeAppearance && (offline || lobbyPhase));
        Show(returnToLobby, lobby.InGrandpaPrototype && (offline || roundPhase && lobby.IsHost));
        Show(copyCode, online);
        if (online && shownCode != snapshot.code)
        {
            shownCode = snapshot.code;
            GameLanguage.Set(copyCodeLabel, "Copy Code: " + snapshot.code);
        }
        Show(admission, online && lobby.IsHost);
        if (online && lobby.IsHost) GameLanguage.Set(admissionLabel, snapshot.closed ? "Open Admission" : "Close Admission");
        Show(leave, online);
        if (online) GameLanguage.Set(leaveLabel, lobby.IsHost ? "End Session" : "Leave Session");
        Show(openSettings, offline || online);
        Show(mainMenu, offline);
    }

    private void RefreshPlayers(SessionSnapshot snapshot)
    {
        bool listed = lobby.InSession && !lobby.Offline;
        if (playersPanel.activeSelf != listed) playersPanel.SetActive(listed);
        if (!listed) return;
        var players = snapshot.players;
        for (int i = 0; i < playerRows.Length; i++)
        {
            if (i >= players.Length) { rowIds[i] = null; playerRows[i].Hide(); continue; }
            var player = players[i];
            rowIds[i] = player.id;
            string name = player.id == lobby.Identity ? player.nickname + GameLanguage.Text(" (you)") : player.nickname;
            string state = !player.connected ? "reconnecting" : player.spectator ? "spectator" : player.ready ? "ready" : "not ready";
            playerRows[i].Show(name, state, player.id == snapshot.host, lobby.IsHost && player.id != snapshot.host);
        }
        if (shownSummary != null && summaryPlayers == players.Length && summaryRound == snapshot.round && summaryClosed == snapshot.closed) return;
        summaryPlayers = players.Length; summaryRound = snapshot.round; summaryClosed = snapshot.closed;
        shownSummary = string.Format(GameLanguage.Text("Players: {0}/6  ·  Round {1}{2}"), players.Length, snapshot.round,
            GameLanguage.Text(snapshot.closed ? "  ·  Admission closed" : "  ·  Admission open"));
        playersSummary.text = shownSummary;
    }

    private static void Show(Component control, bool visible)
    {
        if (control.gameObject.activeSelf != visible) control.gameObject.SetActive(visible);
    }

    private void RefreshLanguage()
    {
        shownSummary = null;
        Refresh();
        englishLanguage.targetGraphic.color = ProjectSvinSkin.Selection(GameLanguage.Code == "en");
        russianLanguage.targetGraphic.color = ProjectSvinSkin.Selection(GameLanguage.Code == "ru");
    }

    private void RefreshMenuText()
    {
        var theme = ProjectSvinTheme.Current;
        if (theme == null) return;
        GameLanguage.SetLiteral(editableMenu.projectTitle, theme.projectName);
        GameLanguage.SetLiteral(title, theme.gameName);
        GameLanguage.SetLiteral(editableMenu.appearanceTitle, theme.Label("YOUR PIG"));
        if (editableMenu.playButton != null) GameLanguage.SetLiteral(editableMenu.playButton.GetComponentInChildren<TMP_Text>(true), theme.Label("Play"));
        if (editableMenu.playBackButton != null) GameLanguage.SetLiteral(editableMenu.playBackButton.GetComponentInChildren<TMP_Text>(true), theme.Label("Back"));
        if (editableMenu.customizeButton != null) GameLanguage.SetLiteral(editableMenu.customizeButton.GetComponentInChildren<TMP_Text>(true), theme.Label("Customize"));
        if (editableMenu.appearanceClose != null) GameLanguage.SetLiteral(editableMenu.appearanceClose.GetComponentInChildren<TMP_Text>(true), "×");
        for (int i = 0; i < MainButtonLabels.Length; i++) GameLanguage.SetLiteral(editableMenu.mainButtons[i].GetComponentInChildren<TMP_Text>(true), theme.Label(MainButtonLabels[i]));
        RefreshLanguageButton(editableMenu.russianLanguageButton, "ru", theme);
        RefreshLanguageButton(editableMenu.englishLanguageButton, "en", theme);
    }

    private static void RefreshLanguageButton(Button button, string language, ProjectSvinTheme theme)
    {
        if (button == null) return;
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label == null) return;
        bool selected = GameLanguage.Code == language;
        label.color = selected ? theme.primary : theme.muted;
        label.fontStyle = selected ? FontStyles.Underline : FontStyles.Normal;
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

    private void CopyCode()
    {
        string value = lobby.Snapshot.code;
        GUIUtility.systemCopyBuffer = value;
        lobby.Report("Code copied: " + value);
    }

    private void ToggleSettings()
    {
        settingsPanel.SetActive(!settingsPanel.activeSelf);
        if (settingsPanel.activeSelf) RefreshLanguage();
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Resume()
    {
        settingsPanel.SetActive(false);
        lobby.MenuVisible = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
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
