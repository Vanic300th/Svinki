using System;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class GameSelectionScreen : MonoBehaviour
{
    [Header("Heading")]
    [SerializeField] private TMP_Text subtitle;

    [Header("List")]
    [SerializeField, Tooltip("Rows of the list, top to bottom.")] private GameModeEntry[] entries;

    [Header("Preview")]
    [SerializeField] private Image picture;
    [SerializeField] private TMP_Text kicker;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text about;
    [SerializeField] private TMP_Text description;
    [SerializeField, Tooltip("Chips of a game that can be played.")] private GameObject facts;
    [SerializeField] private GameObject timeChip;
    [SerializeField] private TMP_Text time;
    [SerializeField, Tooltip("Three difficulty dots, left to right.")] private ProjectSvinChoice[] difficulty;
    [SerializeField, Tooltip("Shown in place of the chips for a game that is not open yet.")] private GameObject lockedFacts;

    [Header("Footer")]
    [SerializeField] private Button back;
    [SerializeField] private Button choose;
    [SerializeField, Tooltip("Label of the choose button.")] private TMP_Text chooseLabel;
    [SerializeField, FormerlySerializedAs("guestNote"), Tooltip("Shown in place of the choose button on the game this player votes for.")] private GameObject votedNote;
    [SerializeField, FormerlySerializedAs("guestText")] private TMP_Text votedText;
    [SerializeField, Tooltip("Shown in place of the choose button for a game that is not open yet.")] private GameObject lockedNote;

    public event Action<SessionGameMode> Chosen;
    public event Action Back;

    private int previewed = -1;
    private int[] numbers;
    private bool wired;

    private void Wire()
    {
        if (wired) return;
        wired = true;
        back.onClick.AddListener(() => Back?.Invoke());
        choose.onClick.AddListener(() =>
        {
            if (previewed >= 0 && !entries[previewed].Locked) Chosen?.Invoke(entries[previewed].Mode);
        });
        for (int i = 0; i < entries.Length; i++)
        {
            int index = i;
            entries[i].Button.onClick.AddListener(() => Preview(index));
        }
    }

    public void Open(NetworkLobby lobby)
    {
        Wire();
        int vote = lobby.LocalGameVote;
        bool known = vote >= 0 || lobby.GameSelected;
        var current = vote >= 0 ? (SessionGameMode)vote : lobby.SelectedGame;
        int first = -1, chosen = -1;
        numbers ??= new int[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            bool shown = entries[i].Locked || lobby.Offers(entries[i].Mode);
            ScreenView.Show(entries[i].gameObject, shown);
            if (!shown) continue;
            if (!entries[i].Locked)
            {
                numbers[i] = lobby.GameNumber(entries[i].Mode);
                entries[i].Number(numbers[i]);
            }
            if (first < 0) first = i;
            if (known && chosen < 0 && !entries[i].Locked && entries[i].Mode == current) chosen = i;
        }
        previewed = -1;
        Preview(chosen >= 0 ? chosen : first);
        Refresh(lobby);
    }

    public void Refresh(NetworkLobby lobby)
    {
        if (previewed < 0) return;
        bool offline = lobby.Offline;
        bool settled = lobby.GameSelected && (offline || !lobby.GameVoteTied);
        var voters = offline ? Array.Empty<ParticipantSnapshot>() : lobby.GameVoters;
        for (int i = 0; i < entries.Length; i++)
        {
            entries[i].Mark(i == previewed, settled && !entries[i].Locked && entries[i].Mode == lobby.SelectedGame);
            entries[i].ShowVotes(voters);
        }
        GameLanguage.Set(subtitle, offline ? "Choose a game and step into the lift."
            : "Everyone votes. The game with the most votes goes, a tie is decided by lot.");
        bool open = !entries[previewed].Locked;
        bool votedHere = open && !offline && lobby.LocalGameVote == (int)entries[previewed].Mode;
        ScreenView.Show(choose.gameObject, open && !votedHere);
        ScreenView.Show(votedNote, votedHere);
        ScreenView.Show(lockedNote, !open);
        GameLanguage.Set(chooseLabel, offline ? "Choose and go to the lift" : "Vote for this game");
        if (votedHere) GameLanguage.Set(votedText, "You voted for this game");
    }

    private void Preview(int index)
    {
        if (previewed == index) return;
        previewed = index;
        var entry = entries[index];
        picture.sprite = entry.Picture;
        GameLanguage.Set(kicker, entry.Locked ? entry.Kicker : "Game " + numbers[index]);
        GameLanguage.Set(title, entry.Title);
        GameLanguage.Set(about, entry.About);
        GameLanguage.Set(description, entry.Description);
        ScreenView.Show(facts, !entry.Locked);
        ScreenView.Show(lockedFacts, entry.Locked);
        if (entry.Locked) return;
        bool timed = !string.IsNullOrEmpty(entry.Time);
        ScreenView.Show(timeChip, timed);
        if (timed) GameLanguage.Set(time, entry.Time);
        for (int i = 0; i < difficulty.Length; i++) difficulty[i].Select(i < entry.Difficulty);
    }
}
