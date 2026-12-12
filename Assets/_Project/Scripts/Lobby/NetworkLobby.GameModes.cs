using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class NetworkLobby
{
    [SerializeField, Tooltip("Which games players can see and choose.")] private GameModeList modes;
    private SessionGameMode selectedGame;
    private bool gameSelected;
    private bool offlineChoosingGame;
    private readonly ParticipantSnapshot[] offlineVoter = { new ParticipantSnapshot() };
    public SessionGameMode SelectedGame => Offline || hosting ? selectedGame : Snapshot.gameMode;
    public bool GameSelected => Offline || hosting ? gameSelected : Snapshot.gameSelected;
    public string SelectedGameScene => SessionGameModes.SceneName(SelectedGame);
    public bool InGrandpaPrototype => Offline
        ? PlayerRegistry.Players.Any(p => p != null && p.IsLocal && p.gameObject.scene.name == SessionGameModes.GrandpaScene)
        : Snapshot.phase == SessionPhase.Round && SelectedGame == SessionGameMode.GrandpasFridge;

    public bool Offers(SessionGameMode mode) => SessionGameModes.IsValid(mode) && modes.Offers(mode);
    public int OfferedGameCount => SessionGameModes.All.Count(Offers);
    public bool NoGamesOffered => OfferedGameCount == 0;

    // Единственный доступный режим выбирается сам: голосовать не за что.
    private bool SoleOfferedGame(out SessionGameMode mode)
    {
        mode = SessionGameModes.All.FirstOrDefault(Offers);
        return OfferedGameCount == 1;
    }

    private void SelectSoleGame()
    {
        gameSelected = SoleOfferedGame(out SessionGameMode only);
        if (gameSelected) selectedGame = only;
    }

    public int GameNumber(SessionGameMode mode)
    {
        int number = 0;
        foreach (SessionGameMode offered in SessionGameModes.All)
        {
            if (!Offers(offered)) continue;
            number++;
            if (offered == mode) break;
        }
        return number;
    }

    private SessionGameMode StartingGame(string resumedScene)
    {
        var resumed = resumedScene == SessionGameModes.GrandpaScene ? SessionGameMode.GrandpasFridge : SessionGameMode.BecomeAModel;
        return Offers(resumed) ? resumed : SessionGameModes.All.FirstOrDefault(Offers);
    }

    public ParticipantSnapshot[] GameVoters
    {
        get
        {
            if (!Offline) return Snapshot.players ?? System.Array.Empty<ParticipantSnapshot>();
            var self = offlineVoter[0];
            self.id = identity; self.nickname = Nickname; self.appearance = SelectedAppearance; self.connected = true;
            self.gameVote = gameSelected ? (int)selectedGame : -1;
            self.choosingGame = offlineChoosingGame;
            return offlineVoter;
        }
    }

    public int GameVotesFor(SessionGameMode mode)
    {
        int votes = 0;
        foreach (var voter in GameVoters) if (voter.gameVote == (int)mode) votes++;
        return votes;
    }

    public int LocalGameVote
    {
        get
        {
            foreach (var voter in GameVoters) if (voter.id == identity) return voter.gameVote;
            return -1;
        }
    }

    public bool GameVoteTied => GameVoteLeaders(null) > 1;

    public int GameVoteLeaders(List<SessionGameMode> leaders)
    {
        leaders?.Clear();
        int most = 0, count = 0;
        foreach (SessionGameMode mode in SessionGameModes.All)
        {
            int votes = GameVotesFor(mode);
            if (votes == 0 || votes < most) continue;
            if (votes > most) { most = votes; count = 0; leaders?.Clear(); }
            count++;
            leaders?.Add(mode);
        }
        return count;
    }

    public void ChoosingGame(bool open)
    {
        if (Offline) offlineChoosingGame = open;
        else Send(SessionAction.ChoosingGame, open);
    }

    public bool SelectLiftGame(PlayerAvatar player, SessionGameMode mode)
    {
        if (!Offers(mode) || player == null || !player.IsAlive ||
            player.gameObject.scene.name != FriendslopSceneName || Busy || offlineChangingScene) return false;
        Member voter = null;
        if (!Offline && (!hosting || phase != SessionPhase.Lobby ||
            !members.TryGetValue(player.GetComponent<NetworkPlayer>()?.ParticipantId ?? "", out voter) || !InLobbyRoom(voter))) return false;
        if (Offline) { selectedGame = mode; gameSelected = true; }
        else { voter.GameVote = (int)mode; TallyGameVotes(); }
        var lift = Offline
            ? player.gameObject.scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LobbyFreightElevator>(true)).FirstOrDefault()
            : StartLift;
        lift?.Step(0, 0, false);
        if (Offline) Changed?.Invoke();
        else Publish();
        return true;
    }

    private bool InLobbyRoom(Member member) => phase == SessionPhase.Lobby && member.Avatar != null &&
        roundScene.IsValid() && roundScene.name == FriendslopSceneName && member.Avatar.gameObject.scene == roundScene;

    private Dictionary<int, int> MemberVotes()
    {
        var counts = new Dictionary<int, int>();
        foreach (var member in members.Values)
            if (member.GameVote >= 0) counts[member.GameVote] = counts.TryGetValue(member.GameVote, out int votes) ? votes + 1 : 1;
        return counts;
    }

    private void TallyGameVotes()
    {
        if (phase != SessionPhase.Lobby) return;
        var counts = MemberVotes();
        if (counts.Count == 0) { SelectSoleGame(); return; }
        gameSelected = true;
        int most = counts.Values.Max();
        if (counts.TryGetValue((int)selectedGame, out int current) && current == most) return;
        selectedGame = (SessionGameMode)counts.First(pair => pair.Value == most).Key;
    }

    private void DrawTiedGame()
    {
        var counts = MemberVotes();
        if (counts.Count < 2) return;
        int most = counts.Values.Max();
        var tied = counts.Where(pair => pair.Value == most).Select(pair => (SessionGameMode)pair.Key).ToArray();
        if (tied.Length < 2) return;
        selectedGame = tied[Random.Range(0, tied.Length)];
        Publish();
    }

    private void ClearGameVotes()
    {
        offlineChoosingGame = false;
        foreach (var member in members.Values) { member.GameVote = -1; member.ChoosingGame = false; }
        SelectSoleGame();
    }

    public void ReturnFromGrandpaPrototype()
    {
        if (!InGrandpaPrototype || Busy) return;
        if (Offline) { ClearGameVotes(); offlineRound++; LoadOfflineWorld(FriendslopSceneName); }
        else Send(SessionAction.ReturnToLobby);
    }
}
