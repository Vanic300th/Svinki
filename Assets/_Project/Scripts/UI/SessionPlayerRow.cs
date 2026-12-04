using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SessionPlayerRow : MonoBehaviour
{
    [SerializeField] private TMP_Text playerName;
    [SerializeField, Tooltip("Ready, not ready, spectator or reconnecting.")] private TMP_Text state;
    [SerializeField] private GameObject hostBadge;
    [SerializeField, Tooltip("Shown to the host for every other player.")] private Button kick;

    public Button Kick => kick;

    public void Show(string nickname, string stateSource, bool host, bool canKick)
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (playerName.text != nickname) playerName.text = nickname;
        GameLanguage.Set(state, stateSource);
        if (hostBadge != null && hostBadge.activeSelf != host) hostBadge.SetActive(host);
        if (kick.gameObject.activeSelf != canKick) kick.gameObject.SetActive(canKick);
    }

    public void Hide()
    {
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }
}
