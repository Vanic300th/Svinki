using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class LobbyLiftHud : MonoBehaviour
{
    [Serializable]
    private struct GameLook
    {
        public SessionGameMode mode;
        [Tooltip("Small square picture of the game.")] public Sprite portrait;
        [Tooltip("English source of the line under the title, for example Grandpa's house. Russian comes from the language table.")] public string place;
    }

    [Header("Chosen game card")]
    [SerializeField] private GameObject status;
    [SerializeField, Tooltip("Small line above the title: the number of the chosen game, or that the choice is still open.")] private TMP_Text kicker;
    [SerializeField, Tooltip("Frame with the picture of the chosen game.")] private GameObject picture;
    [SerializeField] private Image portrait;
    [SerializeField, Tooltip("Shown in place of the picture until a game is chosen.")] private GameObject unknown;
    [SerializeField] private TMP_Text game;
    [SerializeField, Tooltip("Line under the title: where the game takes place, or who chooses the game.")] private TMP_Text place;
    [SerializeField, Tooltip("Picture and place of every game.")] private GameLook[] looks;
    [SerializeField, Tooltip("One lamp for each player place. Lit lamps are players already in the lift.")] private ProjectSvinChoice[] lamps;
    [SerializeField, Tooltip("How many players are in the lift, out of how many must be.")] private TMP_Text inside;

    [Header("Departure countdown")]
    [SerializeField] private GameObject countdown;
    [SerializeField] private TMP_Text seconds;
    [SerializeField] private TMP_Text destination;

    private int shownInside = -1, shownRequired = -1, shownSeconds = -1;
    private readonly List<SessionGameMode> leaders = new List<SessionGameMode>();
    private readonly StringBuilder line = new StringBuilder();

    private void Awake()
    {
        ScreenView.Show(status, false);
        ScreenView.Show(countdown, false);
    }

    private void Update()
    {
        var lobby = NetworkLobby.Instance;
        var lift = LobbyFreightElevator.Departure;
        bool visible = lobby != null && lift != null && !lobby.Busy && !lobby.MenuVisible && !lobby.CargoOpen && !lobby.InventoryOpen &&
            lobby.Results == null && (lobby.Offline || lobby.Snapshot.phase == SessionPhase.Lobby);
        var state = visible ? lift.State : default;
        bool leaving = visible && state.Closing;
        ScreenView.Show(status, visible && !leaving && !EmoteWheel.IsOpen);
        ScreenView.Show(countdown, leaving);
        if (!visible) return;

        string title = SessionGameModes.Title(lobby.SelectedGame);
        bool offline = lobby.Offline;
        bool tied = !offline && lobby.GameVoteLeaders(leaders) > 1;
        if (leaving)
        {
            int left = Mathf.Max(1, Mathf.CeilToInt(lift.SecondsLeft));
            if (shownSeconds != left) { shownSeconds = left; seconds.text = left.ToString(); }
            GameLanguage.Set(destination, tied ? "Tie! The lot chose “" + title + "”" : "Everyone is in the lift. Next stop: “" + title + "”");
            return;
        }

        shownSeconds = -1;
        bool selected = lobby.GameSelected;
        string choosers = offline ? null : Choosers(lobby);
        ScreenView.Show(picture, selected && !tied);
        ScreenView.Show(unknown, !selected || tied);
        if (tied)
        {
            line.Clear().Append("Tied: ");
            for (int i = 0; i < leaders.Count; i++) line.Append(i == 0 ? "" : ", ").Append(SessionGameModes.Title(leaders[i]));
            GameLanguage.Set(kicker, "Tie vote");
            GameLanguage.Set(game, "The lot will decide");
            GameLanguage.Set(place, choosers ?? line.ToString());
        }
        else if (selected && lobby.OfferedGameCount == 1)
        {
            // Игра одна: без номеров и голосов, только «все в лифт» и кого ещё ждём.
            GameLook look = LookFor(lobby.SelectedGame);
            if (portrait.sprite != look.portrait) portrait.sprite = look.portrait;
            GameLanguage.Set(kicker, "Everyone into the lift");
            GameLanguage.Set(game, title);
            string missing = offline ? null : Missing(lift);
            GameLanguage.Set(place, missing != null ? "Waiting for: " + missing : look.place);
        }
        else if (selected)
        {
            GameLook look = LookFor(lobby.SelectedGame);
            if (portrait.sprite != look.portrait) portrait.sprite = look.portrait;
            GameLanguage.Set(kicker, offline ? "Chosen · Game " + lobby.GameNumber(lobby.SelectedGame)
                : "Leading · votes " + lobby.GameVotesFor(lobby.SelectedGame) + " / " + lobby.GameVoters.Length);
            GameLanguage.Set(game, title);
            GameLanguage.Set(place, choosers ?? look.place);
        }
        else
        {
            GameLanguage.Set(kicker, "Next game");
            GameLanguage.Set(game, "Not chosen yet");
            GameLanguage.Set(place, choosers ?? (offline ? "Choose a game at the lift panel" : "Vote for a game at the lift panel"));
        }

        if (shownInside == state.Inside && shownRequired == state.Required) return;
        shownInside = state.Inside; shownRequired = state.Required;
        inside.text = state.Inside + " / " + state.Required;
        for (int i = 0; i < lamps.Length; i++)
        {
            ScreenView.Show(lamps[i].gameObject, i < state.Required);
            lamps[i].Select(i < state.Inside);
        }
    }

    // Имена тех, кто ещё не зашёл в лифт.
    private string Missing(LobbyFreightElevator lift)
    {
        line.Clear();
        int count = 0;
        foreach (PlayerAvatar pig in PlayerRegistry.Players)
        {
            if (pig == null || !pig.IsAlive || pig.gameObject.scene != lift.gameObject.scene || lift.Contains(pig.Position)) continue;
            string name = pig.GetComponent<NetworkPlayer>()?.ParticipantName;
            if (string.IsNullOrWhiteSpace(name)) continue;
            line.Append(count == 0 ? "" : ", ").Append(name);
            count++;
        }
        return count > 0 ? line.ToString() : null;
    }

    private string Choosers(NetworkLobby lobby)
    {
        line.Clear();
        int count = 0;
        foreach (ParticipantSnapshot voter in lobby.GameVoters)
        {
            if (!voter.choosingGame) continue;
            line.Append(count == 0 ? "" : ", ").Append(voter.nickname);
            count++;
        }
        if (count == 0) return null;
        return line.Append(count == 1 ? " is choosing a game…" : " are choosing a game…").ToString();
    }

    private GameLook LookFor(SessionGameMode mode)
    {
        foreach (GameLook look in looks)
            if (look.mode == mode) return look;
        return default;
    }
}
