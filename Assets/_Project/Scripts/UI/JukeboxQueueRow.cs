using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class JukeboxQueueRow : MonoBehaviour
{
    [SerializeField, Tooltip("Pig of the player who added the track.")] private PigPortrait face;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text addedBy;
    [SerializeField] private TMP_Text duration;

    private bool shown;
    private string shownTitle, shownPlayer;
    private long shownAppearance;
    private int shownSeconds;

    public void Show(string trackTitle, string player, long appearance, int seconds)
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (shown && trackTitle == shownTitle && player == shownPlayer && appearance == shownAppearance && seconds == shownSeconds) return;
        shown = true;
        shownTitle = trackTitle; shownPlayer = player; shownAppearance = appearance; shownSeconds = seconds;
        face.Show(appearance);
        JukeboxScreen.Literal(title, trackTitle);
        GameLanguage.Set(addedBy, "added by " + player);
        JukeboxScreen.Literal(duration, JukeboxScreen.Clock(seconds));
    }

    public void Hide()
    {
        shown = false;
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }
}
