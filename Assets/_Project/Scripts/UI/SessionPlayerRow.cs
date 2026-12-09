using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SessionPlayerRow : MonoBehaviour
{
    [SerializeField] private PigPortrait face;
    [SerializeField] private TMP_Text playerName;
    [SerializeField, Tooltip("Reconnecting or spectator. Hidden for a player who is simply in the game.")] private TMP_Text state;
    [SerializeField] private GameObject hostBadge;

    [Header("Own row")]
    [SerializeField, Tooltip("Ring around the row of the player who is looking at the list.")] private GameObject ownRing;
    [SerializeField, Tooltip("Shown in place of the voice controls on the player's own row.")] private GameObject ownNote;

    [Header("Voice of another player")]
    [SerializeField] private GameObject voice;
    [SerializeField, Tooltip("Whole numbers from 0 to 100.")] private Slider volume;
    [SerializeField] private TMP_Text volumeValue;
    [SerializeField, Tooltip("Dimmed while the player is muted.")] private CanvasGroup volumeGroup;
    [SerializeField, Range(0, 1)] private float mutedOpacity = .4f;
    [SerializeField] private Button mute;
    [SerializeField, Tooltip("Selected while the player is muted.")] private ProjectSvinChoice muteLook;

    [Header("Host only")]
    [SerializeField, Tooltip("Shown to the host for every other player.")] private Button kick;

    public Button Kick => kick;

    private string shown;
    private bool wired;

    public void Show(string id, string nickname, long appearance, string stateSource, bool host, bool own, bool canKick)
    {
        Wire();
        Toggle(gameObject, true);
        face.Show(appearance);
        if (playerName.text != nickname) playerName.text = nickname;
        bool stated = !string.IsNullOrEmpty(stateSource);
        Toggle(state.gameObject, stated);
        if (stated) GameLanguage.Set(state, stateSource);
        Toggle(hostBadge, host);
        Toggle(ownRing, own);
        Toggle(ownNote, own);
        Toggle(voice, !own);
        Toggle(kick.gameObject, canKick);
        if (shown == id) return;
        shown = id;
        volume.SetValueWithoutNotify(Mathf.Round(PlayerVoiceVolume.Level(id) * 100f));
        ShowVoice();
    }

    public void Hide()
    {
        Toggle(gameObject, false);
    }

    private void Wire()
    {
        if (wired) return;
        wired = true;
        volume.onValueChanged.AddListener(SetVolume);
        mute.onClick.AddListener(ToggleMute);
    }

    private void SetVolume(float value)
    {
        PlayerVoiceVolume.SetLevel(shown, value / 100f);
        if (value > 0) PlayerVoiceVolume.SetMuted(shown, false);
        ShowVoice();
    }

    private void ToggleMute()
    {
        PlayerVoiceVolume.SetMuted(shown, !PlayerVoiceVolume.Muted(shown));
        ShowVoice();
    }

    private void ShowVoice()
    {
        bool muted = PlayerVoiceVolume.Muted(shown);
        volumeValue.text = Mathf.RoundToInt(volume.value).ToString();
        volumeGroup.alpha = muted ? mutedOpacity : 1f;
        muteLook.Select(muted);
    }

    private static void Toggle(GameObject target, bool visible)
    {
        if (target != null && target.activeSelf != visible) target.SetActive(visible);
    }
}
