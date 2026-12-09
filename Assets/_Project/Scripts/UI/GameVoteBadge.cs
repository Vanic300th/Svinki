using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class GameVoteBadge : MonoBehaviour
{
    [SerializeField, Tooltip("Faces of the players who vote for the game, left to right.")] private PigPortrait[] faces;
    [SerializeField, Tooltip("How many players vote for the game. Can stay empty.")] private TMP_Text count;
    [SerializeField, Tooltip("Ticks on the faces, in the order of the faces. Shown on the face of a player who made up their mind.")] private GameObject[] ticks;
    [SerializeField, Range(0, 1), Tooltip("Opacity of a face whose player has not made up their mind yet.")] private float undecidedOpacity = .5f;

    private readonly List<ParticipantSnapshot> chosen = new List<ParticipantSnapshot>();
    private int shown = -1;

    public void Show(ParticipantSnapshot[] voters, SessionGameMode mode, bool open)
    {
        chosen.Clear();
        foreach (ParticipantSnapshot voter in voters)
            if (voter.gameVote == (int)mode) chosen.Add(voter);
        Show(chosen, open, null);
    }

    public void Show(List<ParticipantSnapshot> people, bool open, Predicate<ParticipantSnapshot> decided)
    {
        for (int i = 0; i < faces.Length; i++)
        {
            bool used = i < people.Count;
            Show(faces[i].gameObject, used);
            if (!used) continue;
            faces[i].Show(people[i].appearance);
            bool sure = decided == null || decided(people[i]);
            if (ticks != null && i < ticks.Length) Show(ticks[i], decided != null && sure);
            if (faces[i].TryGetComponent(out CanvasGroup group))
            {
                float opacity = sure ? 1 : undecidedOpacity;
                if (!Mathf.Approximately(group.alpha, opacity)) group.alpha = opacity;
            }
        }
        Show(gameObject, open && people.Count > 0);
        if (count == null || shown == people.Count) return;
        shown = people.Count;
        count.text = people.Count.ToString();
    }

    private static void Show(GameObject target, bool visible)
    {
        if (target != null && target.activeSelf != visible) target.SetActive(visible);
    }
}
