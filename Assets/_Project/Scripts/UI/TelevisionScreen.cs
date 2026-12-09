using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public struct TelevisionNow
{
    public bool HasVideo, Playing, Loading;
    public string Title, AddedBy;
    public double Position, Duration;
}

[DisallowMultipleComponent]
public sealed class TelevisionScreen : MonoBehaviour
{
    public const int SeekStep = 10;

    [Header("Screen")]
    [SerializeField, Tooltip("Picture of the video. Clicks on it reach the YouTube player.")] private RawImage picture;
    [SerializeField, Tooltip("Shown on the screen while nothing is on.")] private GameObject idle;
    [SerializeField, Tooltip("Shown over the picture while the video loads.")] private GameObject loading;

    [Header("Now showing")]
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text addedBy;
    [SerializeField, Tooltip("Filled part of the progress bar. Its right anchor follows the video.")] private RectTransform progress;
    [SerializeField] private TMP_Text elapsed;
    [SerializeField] private TMP_Text length;
    [SerializeField] private Button stop;
    [SerializeField] private Button playPause;
    [SerializeField] private GameObject playIcon;
    [SerializeField] private GameObject pauseIcon;
    [SerializeField, Tooltip("Jumps ten seconds ahead.")] private Button forward;

    [Header("Volume")]
    [SerializeField, Tooltip("Volume of the TV only for you.")] private Slider volume;
    [SerializeField] private Button mute;
    [SerializeField] private GameObject soundIcon;
    [SerializeField] private GameObject mutedIcon;
    [SerializeField] private TMP_Text volumeValue;

    [Header("Link")]
    [SerializeField, Tooltip("Link to a YouTube video or a video file.")] private TMP_InputField link;
    [SerializeField, Tooltip("Puts the linked video on the TV for everyone.")] private Button show;
    [SerializeField, Tooltip("Shown while there is no problem to report.")] private GameObject help;
    [SerializeField, Tooltip("Problem with the video, shown in place of the help.")] private GameObject notice;
    [SerializeField] private TMP_Text noticeText;

    [Header("Footer")]
    [SerializeField] private Button back;

    public event Action Back;
    public event Action<string> Shown;
    public event Action Stop;
    public event Action PlayPause;
    public event Action Forward;
    public event Action<float> VolumeChanged;
    public event Action Muted;

    private bool wired, shownVideo, shownLoading;
    private string shownTitle, shownOwner;
    private int shownElapsed = -2, shownLength = -2, shownPercent = -1;

    public RawImage Picture => picture;

    private void Wire()
    {
        if (wired) return;
        wired = true;
        link.onValueChanged.AddListener(text => ScreenView.Enable(show, !string.IsNullOrWhiteSpace(text)));
        link.onSubmit.AddListener(text => { if (!string.IsNullOrWhiteSpace(text)) Shown?.Invoke(text); });
        show.onClick.AddListener(() => Shown?.Invoke(link.text));
        stop.onClick.AddListener(() => Stop?.Invoke());
        playPause.onClick.AddListener(() => PlayPause?.Invoke());
        forward.onClick.AddListener(() => Forward?.Invoke());
        volume.onValueChanged.AddListener(value => VolumeChanged?.Invoke(value));
        mute.onClick.AddListener(() => Muted?.Invoke());
        back.onClick.AddListener(() => Back?.Invoke());
    }

    public void Open()
    {
        Wire();
        ClearLink();
        ShowNotice(null);
        shownTitle = shownOwner = null;
        shownElapsed = shownLength = -2;
        shownVideo = shownLoading = false;
        GameLanguage.Set(title, "Nothing on the TV yet");
    }

    public void ClearLink()
    {
        link.SetTextWithoutNotify("");
        ScreenView.Enable(show, false);
    }

    public void ShowNotice(string text)
    {
        bool visible = !string.IsNullOrEmpty(text);
        ScreenView.Show(notice, visible);
        ScreenView.Show(help, !visible);
        if (visible) GameLanguage.Set(noticeText, text);
    }

    public void ShowNow(TelevisionNow now, Texture frame)
    {
        if (picture.texture != frame) picture.texture = frame;
        ScreenView.Show(picture.gameObject, now.HasVideo && frame != null);
        ScreenView.Show(idle, !now.HasVideo);
        ScreenView.Show(loading, now.HasVideo && now.Loading);

        string name = now.HasVideo ? now.Title ?? "" : null;
        if (now.HasVideo != shownVideo || name != shownTitle)
        {
            if (!now.HasVideo) GameLanguage.Set(title, "Nothing on the TV yet");
            else if (name.Length == 0) GameLanguage.Set(title, "Video");
            else ScreenView.Literal(title, name);
            shownTitle = name; shownVideo = now.HasVideo;
        }
        string owner = now.HasVideo && !string.IsNullOrEmpty(now.AddedBy) ? now.AddedBy : null;
        ScreenView.Show(addedBy.gameObject, owner != null);
        if (owner != null && owner != shownOwner) GameLanguage.Set(addedBy, "added by " + owner);
        shownOwner = owner;

        ScreenView.Fill(progress, now.HasVideo ? now.Position : 0, now.HasVideo ? now.Duration : 0);
        int second = !now.HasVideo ? 0 : now.Loading ? -1 : ScreenView.Seconds(now.Position);
        if (second != shownElapsed || now.Loading != shownLoading)
        {
            shownElapsed = second; shownLoading = now.Loading;
            if (second < 0) GameLanguage.Set(elapsed, "loading…");
            else ScreenView.Literal(elapsed, second > 0 ? ScreenView.Clock(second) : "0:00");
        }
        int total = now.HasVideo ? ScreenView.Seconds(now.Duration) : 0;
        if (total != shownLength)
        {
            shownLength = total;
            ScreenView.Literal(length, total > 0 ? ScreenView.Clock(total) : "0:00");
        }

        ScreenView.Enable(stop, now.HasVideo);
        ScreenView.Enable(playPause, now.HasVideo);
        ScreenView.Show(playIcon, !(now.HasVideo && now.Playing));
        ScreenView.Show(pauseIcon, now.HasVideo && now.Playing);
        ScreenView.Enable(forward, now.HasVideo && now.Duration > 0 && now.Position + SeekStep <= now.Duration);
    }

    public void ShowVolume(float value)
    {
        if (!Mathf.Approximately(volume.value, value)) volume.SetValueWithoutNotify(value);
        ScreenView.Show(soundIcon, value > 0);
        ScreenView.Show(mutedIcon, value <= 0);
        int percent = Mathf.RoundToInt(value * 100);
        if (percent == shownPercent) return;
        shownPercent = percent;
        ScreenView.Literal(volumeValue, percent + "%");
    }
}
