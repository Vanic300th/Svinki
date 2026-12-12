using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class GameModeEntry : MonoBehaviour
{
    [Header("Game")]
    [SerializeField] private SessionGameMode mode;
    [SerializeField, Tooltip("Announced, but cannot be chosen yet.")] private bool locked;

    [Header("Preview panel")]
    [SerializeField, Tooltip("English source of the small line above the title, for example Game 1. Russian comes from the language table.")] private string kicker;
    [SerializeField, Tooltip("English source.")] private string title;
    [SerializeField, Tooltip("English source of the one-line pitch.")] private string about;
    [SerializeField, TextArea, Tooltip("English source of the longer description.")] private string description;
    [SerializeField, Tooltip("English source of the run length, for example ~10 min. Leave empty to hide the time chip.")] private string time;
    [SerializeField, Range(0, 3), Tooltip("How many of the three difficulty dots are lit.")] private int difficulty;
    [SerializeField, Tooltip("Large picture of the game.")] private Sprite picture;

    [Header("Row")]
    [SerializeField] private Button button;
    [SerializeField, Tooltip("Lit look of the row that is shown in the preview.")] private ProjectSvinChoice choice;
    [SerializeField, Tooltip("The game's number, one label for each look of the row. It follows the order of the games on offer, so a hidden game leaves no gap.")] private TMP_Text[] numberLabels;
    [SerializeField, Tooltip("Shown on the row of the game the group has chosen.")] private GameObject[] chosenMarks;
    [SerializeField, Tooltip("Faces and count of the players who vote for this game, one badge for each look of the row.")] private GameVoteBadge[] voteBadges;

    public SessionGameMode Mode => mode;
    public bool Locked => locked;
    public string Kicker => kicker;
    public string Title => title;
    public string About => about;
    public string Description => description;
    public string Time => time;
    public int Difficulty => difficulty;
    public Sprite Picture => picture;
    public Button Button => button;

    public void Number(int number)
    {
        foreach (TMP_Text label in numberLabels)
            if (label != null) label.text = number.ToString();
    }

    public void Mark(bool previewed, bool chosen)
    {
        choice.Select(previewed);
        foreach (GameObject mark in chosenMarks)
            if (mark != null && mark.activeSelf != chosen) mark.SetActive(chosen);
    }

    public void ShowVotes(ParticipantSnapshot[] voters)
    {
        foreach (GameVoteBadge badge in voteBadges)
            if (badge != null) badge.Show(voters, mode, !locked);
    }
}
