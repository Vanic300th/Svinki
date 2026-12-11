using TMPro;
using UnityEngine;

public sealed partial class SessionMenu
{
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

    private void CopyCode()
    {
        GUIUtility.systemCopyBuffer = lobby.Snapshot.code;
        if (copyCode.TryGetComponent(out CopyCodeFeedback feedback)) feedback.Play();
    }

    private void Resume()
    {
        settingsPanel.SetActive(false);
        lobby.MenuVisible = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
    }
}
