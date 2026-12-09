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

    private void WireMainMenu()
    {
        var main = editableMenu.mainButtons;
        if (editableMenu.playButton != null) editableMenu.playButton.onClick.AddListener(() => { choosingPlay = true; Refresh(); });
        if (editableMenu.playBackButton != null) editableMenu.playBackButton.onClick.AddListener(() => { choosingPlay = false; enteringJoinCode = false; Refresh(); });
        if (editableMenu.customizeButton != null) editableMenu.customizeButton.onClick.AddListener(OpenAppearance);
        if (editableMenu.appearanceClose != null) editableMenu.appearanceClose.onClick.AddListener(CloseAppearance);
        if (appearanceDone != null) appearanceDone.onClick.AddListener(CloseAppearance);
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
        chooseGame.onClick.AddListener(OpenGames);
        customizeAvatar.onClick.AddListener(OpenAppearance);
        howToPlay.onClick.AddListener(() => guide.Show());
        returnToLobby.onClick.AddListener(lobby.ReturnFromGrandpaPrototype);
        copyCode.onClick.AddListener(CopyCode);
        admission.onClick.AddListener(lobby.ToggleAdmission);
        leave.onClick.AddListener(lobby.Leave);
        openSettings.onClick.AddListener(ToggleSettings);
        mainMenu.onClick.AddListener(lobby.Leave);
        quit.onClick.AddListener(QuitGame);
        resumeLabel = resume.GetComponentInChildren<TMP_Text>(true);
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
        if (settingsDone != null) settingsDone.onClick.AddListener(() => settingsPanel.SetActive(false));
        mouseSensitivity.Bind(.25f, 3f, MouseSettings.Multiplier, MouseSettings.Set);
        mouseReset.onClick.AddListener(() => mouseSensitivity.Slider.value = 1f);
        musicVolume.Bind(0f, 1f, MusicSettings.Volume, MusicSettings.Set);
        if (streamerMusic != null)
        {
            streamerMusicSwitch.Select(MusicSettings.StreamerSafe);
            streamerMusic.onClick.AddListener(() =>
            {
                MusicSettings.SetStreamerSafe(!MusicSettings.StreamerSafe);
                streamerMusicSwitch.Select(MusicSettings.StreamerSafe);
            });
        }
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
    }

    private void OpenOrSubmitJoinCode()
    {
        if (editableMenu.joinCodeAlwaysShown && !string.IsNullOrWhiteSpace(code.text)) enteringJoinCode = true;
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
        if (!enteringJoinCode && !editableMenu.joinCodeAlwaysShown || lobby.Busy || string.IsNullOrEmpty(roomCode)) return;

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
        if (editableMenu.homeOnly != null)
            foreach (GameObject part in editableMenu.homeOnly) if (part != null && part.activeSelf != home) part.SetActive(home);
        Show(nickname, modes);
        Show(code, modes && (enteringJoinCode || editableMenu.joinCodeAlwaysShown));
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
        bool inLobby = LobbyFreightElevator.Departure != null;
        GameLanguage.Set(sessionTitle, inLobby && (offline || lobbyPhase) ? "Lobby menu" : "Menu");
        Show(sessionNote, offline || online);
        if (offline || online) GameLanguage.Set(sessionNote, offline ? "The game is not paused" : "The game is not paused: friends can see you");
        Show(cancelConnection, busy);
        Show(sessionStatus, busy);
        Show(resume, offline || roundPhase);
        if (offline || roundPhase) GameLanguage.Set(resumeLabel, roundPhase && lobby.IsSpectator ? "Resume Spectating" : "Resume");
        Show(enterLobby, lobbyPhase);
        Show(chooseGame, inLobby && (offline || lobbyPhase && lobby.IsHost));
        Show(customizeAvatar, lobby.CanCustomizeAppearance && (offline || lobbyPhase));
        Show(howToPlay, offline || online);
        Show(returnToLobby, lobby.InGrandpaPrototype && (offline || roundPhase && lobby.IsHost));
        Show(copyCode, online);
        if (online) menuCode.Show(snapshot.code);
        Show(admission, online && lobby.IsHost);
        if (online && lobby.IsHost)
        {
            GameLanguage.Set(admissionLabel, snapshot.closed ? "Entry closed" : "Entry open");
            admissionSwitch.Select(!snapshot.closed);
        }
        Show(leave, online);
        if (online) GameLanguage.Set(leaveLabel, lobby.IsHost ? "End the game for everyone" : "Exit to main menu");
        Show(openSettings, offline || online);
        Show(mainMenu, offline);
#if UNITY_WEBGL
        Show(quit, false);
#else
        Show(quit, offline || online);
#endif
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
            string state = !player.connected ? "reconnecting" : player.spectator ? "spectator" : "";
            playerRows[i].Show(player.id, player.nickname, player.appearance, state, player.id == snapshot.host, player.id == lobby.Identity, lobby.IsHost && player.id != snapshot.host);
        }
        if (volumeCaption.activeSelf != players.Length > 1) volumeCaption.SetActive(players.Length > 1);
        if (shownSummary != null && summaryPlayers == players.Length && summaryRound == snapshot.round) return;
        summaryPlayers = players.Length; summaryRound = snapshot.round;
        shownSummary = players.Length + " / " + playerRows.Length + "  ·  " + GameLanguage.Text("Round ") + snapshot.round;
        playersSummary.text = shownSummary;
    }

    private void OpenGames()
    {
        PlayerAvatar local = null;
        foreach (PlayerAvatar player in PlayerRegistry.Players)
            if (player != null && player.IsLocal) { local = player; break; }
        if (local == null) return;
        settingsPanel.SetActive(false);
        lobby.MenuVisible = false;
        if (!LobbyPanel.OpenGames(local)) lobby.MenuVisible = true;
    }

    private static void Show(Component control, bool visible)
    {
        if (control.gameObject.activeSelf != visible) control.gameObject.SetActive(visible);
    }

    private void RefreshLanguage()
    {
        shownSummary = null;
        Refresh();
        ShowChoice(englishLanguage, GameLanguage.Code == "en");
        ShowChoice(russianLanguage, GameLanguage.Code == "ru");
    }

    private static void ShowChoice(Button button, bool selected)
    {
        ProjectSvinChoice.Mark(button, selected);
    }

    private ProjectSvinTheme MenuTheme()
    {
        var scope = editableMenu.GetComponentInChildren<ProjectSvinThemeScope>(true);
        return scope != null && scope.theme != null ? scope.theme : ProjectSvinTheme.Current;
    }

    private void RefreshMenuText()
    {
        var theme = MenuTheme();
        if (theme == null) return;
        if (editableMenu.projectTitle != null) GameLanguage.SetLiteral(editableMenu.projectTitle, theme.projectName);
        if (title != null) GameLanguage.SetLiteral(title, theme.gameName);
        if (editableMenu.appearanceTitle != null) GameLanguage.SetLiteral(editableMenu.appearanceTitle, theme.Label("YOUR PIG"));
        if (editableMenu.playButton != null) GameLanguage.SetLiteral(editableMenu.playButton.GetComponentInChildren<TMP_Text>(true), theme.Label("Play"));
        if (editableMenu.playBackButton != null) GameLanguage.SetLiteral(editableMenu.playBackButton.GetComponentInChildren<TMP_Text>(true), theme.Label("Back"));
        if (editableMenu.customizeButton != null) GameLanguage.SetLiteral(editableMenu.customizeButton.GetComponentInChildren<TMP_Text>(true), theme.Label("Customize"));
        if (editableMenu.appearanceClose != null && editableMenu.appearanceClose.GetComponentInChildren<TMP_Text>(true) is TMP_Text closeLabel) GameLanguage.SetLiteral(closeLabel, "×");
        for (int i = 0; i < MainButtonLabels.Length; i++) GameLanguage.SetLiteral(editableMenu.mainButtons[i].GetComponentInChildren<TMP_Text>(true), theme.Label(MainButtonLabels[i]));
        RefreshLanguageButton(editableMenu.russianLanguageButton, "ru", theme);
        RefreshLanguageButton(editableMenu.englishLanguageButton, "en", theme);
    }

    private static void RefreshLanguageButton(Button button, string language, ProjectSvinTheme theme)
    {
        if (button == null) return;
        if (button.TryGetComponent(out ProjectSvinChoice choice)) { choice.Select(GameLanguage.Code == language); return; }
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
        GUIUtility.systemCopyBuffer = lobby.Snapshot.code;
        if (copyCode.TryGetComponent(out CopyCodeFeedback feedback)) feedback.Play();
    }

    private void ToggleSettings()
    {
        settingsPanel.SetActive(!settingsPanel.activeSelf);
        if (!settingsPanel.activeSelf) return;
        RefreshLanguage();
        if (streamerMusicSwitch != null && streamerMusicSwitch.Selected != MusicSettings.StreamerSafe) streamerMusicSwitch.Select(MusicSettings.StreamerSafe);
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
