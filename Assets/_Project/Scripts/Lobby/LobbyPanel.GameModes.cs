using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LobbyPanel
{
    [Serializable] private sealed class GameView
    {
        public GameObject root;
        public TMP_Text title, status, help;
        public Button model, grandpa, close;
        public TMP_Text modelAbout, grandpaAbout;
    }

    [SerializeField] private GameView games;

    private void WireGameSelection()
    {
        games.close.onClick.AddListener(Close);
        games.model.onClick.AddListener(() => ChooseGame(SessionGameMode.BecomeAModel));
        games.grandpa.onClick.AddListener(() => ChooseGame(SessionGameMode.GrandpasFridge));
    }

    private void ChooseGame(SessionGameMode mode)
    {
        if (!(target is LobbyGameSelector selector)) return;
        selector.Request(player, LobbyAction.SelectGame, index: (int)mode);
        Close();
    }

    private void OpenGameSelection()
    {
        Activate(games.root, games.title, games.status);
        bool ru = GameLanguage.Code == "ru";
        GameLanguage.SetLiteral(games.modelAbout, ru ? "Собирайте одежду и станьте звездой подиума." : "Find your outfit. Own the runway.");
        GameLanguage.SetLiteral(games.grandpaAbout, ru ? "Объешьте деда и не попадитесь!" : "Raid Grandpa's food. Don't get caught!");
        RefreshGameSelection();
    }

    private static string ModeTitle(SessionGameMode mode) => mode == SessionGameMode.GrandpasFridge
        ? MusicText(SessionGameModes.Title(mode), "Холодильник деда") : MusicText(SessionGameModes.Title(mode), "Стань моделью");

    private void RefreshGameSelection()
    {
        var lobby = NetworkLobby.Instance;
        if (lobby == null) return;
        bool ru = GameLanguage.Code == "ru";
        bool canChoose = lobby.Offline || lobby.IsHost;
        games.model.interactable = canChoose;
        games.grandpa.interactable = canChoose;
        games.model.targetGraphic.color = ProjectSvinSkin.Selection(lobby.GameSelected && lobby.SelectedGame == SessionGameMode.BecomeAModel);
        games.grandpa.targetGraphic.color = ProjectSvinSkin.Selection(lobby.GameSelected && lobby.SelectedGame == SessionGameMode.GrandpasFridge);
        GameLanguage.SetLiteral(status, lobby.GameSelected
            ? (ru ? "ВЫБРАНО: " : "SELECTED: ") + ModeTitle(lobby.SelectedGame)
            : ru ? "ВЫБЕРИТЕ ИГРУ ДЛЯ ВАШЕЙ ГРУППЫ" : "CHOOSE YOUR GROUP'S GAME");
        GameLanguage.SetLiteral(games.help, (canChoose
            ? ru ? "Выберите игру, затем соберитесь в лифте." : "Choose a game, then gather everyone in the lift."
            : ru ? "Игру выбирает хост. Выбор общий для всей группы." : "The host chooses the game for the whole group.") + "\n" +
            (ru ? "Все играют за свиней. Дед бродит по дому сам." : "Everyone plays a pig. Grandpa roams the house on his own."));
    }
}
