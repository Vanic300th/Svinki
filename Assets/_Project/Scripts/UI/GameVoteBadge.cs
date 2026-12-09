using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class GameVoteBadge : MonoBehaviour
{
    [SerializeField, Tooltip("Faces of the players who vote for the game, left to right.")] private PigPortrait[] faces;
    [SerializeField, Tooltip("How many players vote for the game.")] private TMP_Text count;

    private int shown = -1;

    public void Show(ParticipantSnapshot[] voters, SessionGameMode mode, bool open)
    {
        int votes = 0;
        foreach (ParticipantSnapshot voter in voters)
        {
            if (voter.gameVote != (int)mode) continue;
            if (votes < faces.Length)
            {
                Show(faces[votes].gameObject, true);
                faces[votes].Show(voter.appearance);
            }
            votes++;
        }
        for (int i = votes; i < faces.Length; i++) Show(faces[i].gameObject, false);
        Show(gameObject, open && votes > 0);
        if (shown == votes) return;
        shown = votes;
        count.text = votes.ToString();
    }

    private static void Show(GameObject target, bool visible)
    {
        if (target != null && target.activeSelf != visible) target.SetActive(visible);
    }
}
