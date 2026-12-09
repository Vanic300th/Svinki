using UnityEngine;

public sealed partial class LobbyPanel
{
    [SerializeField] private GameSelectionScreen games;

    private bool gamesFromMenu;

    public static bool OpenGames(PlayerAvatar owner)
    {
        if (instance == null || owner == null) return false;
        var selector = FindAnyObjectByType<LobbyGameSelector>();
        if (selector == null) return false;
        instance.Show(selector, owner);
        instance.gamesFromMenu = true;
        return true;
    }

    private void WireGameSelection()
    {
        games.Back += LeaveGameSelection;
        games.Chosen += ChooseGame;
    }

    private void OpenGameSelection()
    {
        var lobby = NetworkLobby.Instance;
        if (lobby == null) return;
        Activate(games.gameObject);
        lobby.ChoosingGame(true);
        games.Open(lobby);
    }

    private void RefreshGameSelection()
    {
        var lobby = NetworkLobby.Instance;
        if (lobby != null) games.Refresh(lobby);
    }

    private void ChooseGame(SessionGameMode mode)
    {
        if (!(target is LobbyGameSelector selector)) return;
        bool fromMenu = gamesFromMenu;
        if (fromMenu) NetworkLobby.Instance?.SelectLiftGame(player, mode);
        else selector.Request(player, LobbyAction.SelectGame, index: (int)mode);
        Close();
        if (fromMenu) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
    }

    private void LeaveGameSelection()
    {
        bool fromMenu = gamesFromMenu;
        Close();
        if (fromMenu && NetworkLobby.Instance != null) NetworkLobby.Instance.MenuVisible = true;
    }
}
