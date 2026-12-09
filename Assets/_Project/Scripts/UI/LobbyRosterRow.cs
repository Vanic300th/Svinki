using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class LobbyRosterRow : MonoBehaviour
{
    [SerializeField] private PigPortrait face;
    [SerializeField] private TMP_Text playerName;
    [SerializeField, Tooltip("Ring around the row of the player who is looking at the list.")] private GameObject ownRing;
    [SerializeField] private GameObject hostBadge;
    [SerializeField, Tooltip("Shown while the player's microphone is live.")] private GameObject talkBadge;
    [SerializeField, Tooltip("Shown while the player stands in the lift.")] private GameObject liftBadge;
    [SerializeField, Tooltip("Dims the row of a player who lost the connection.")] private CanvasGroup fade;
    [SerializeField, Range(0, 1)] private float awayOpacity = .45f;

    public void Show(string nickname, long appearance, bool own, bool host, bool talking, bool inLift, bool connected)
    {
        Toggle(gameObject, true);
        face.Show(appearance);
        if (playerName.text != nickname) playerName.text = nickname;
        Toggle(ownRing, own);
        Toggle(hostBadge, host);
        Toggle(talkBadge, talking);
        Toggle(liftBadge, inLift);
        float opacity = connected ? 1f : awayOpacity;
        if (!Mathf.Approximately(fade.alpha, opacity)) fade.alpha = opacity;
    }

    public void Hide()
    {
        Toggle(gameObject, false);
    }

    private static void Toggle(GameObject target, bool visible)
    {
        if (target != null && target.activeSelf != visible) target.SetActive(visible);
    }
}
