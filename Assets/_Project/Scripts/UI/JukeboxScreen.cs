using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public struct JukeboxNow
{
    public bool HasTrack, Playing, Loading, CanGoBack, Voted, HasLinks, Hidden;
    public string Title, Artist, AddedBy, License;
    public double Position, Duration;
    public int Votes, Needed;
}

[DisallowMultipleComponent]
public sealed class JukeboxScreen : MonoBehaviour
{
    [Header("Search")]
    [SerializeField] private TMP_InputField search;
    [SerializeField, Tooltip("The magnifier in the search field. Starts the search like Enter.")] private Button searchButton;
    [SerializeField, Tooltip("Says where the search looks for music: all of Audius, or only music free for streams.")] private TMP_Text catalogNote;
    [SerializeField, Tooltip("Rows for found tracks, top to bottom.")] private JukeboxTrackRow[] rows;
    [SerializeField, Tooltip("Shown in place of the rows while searching or when nothing is found.")] private TMP_Text listStatus;
    [SerializeField, Tooltip("Problem with the music, shown in place of the help line.")] private GameObject notice;
    [SerializeField] private TMP_Text noticeText;
    [SerializeField, Tooltip("Shown while there is no problem to report.")] private GameObject help;
    [SerializeField, Tooltip("Opens a YouTube search for the typed words in the browser.")] private Button youtube;

    [Header("Now playing")]
    [SerializeField, Tooltip("Record that turns while the music plays.")] private ProjectSvinSpin disc;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text artist;
    [SerializeField] private TMP_Text addedBy;
    [SerializeField, Tooltip("License and source buttons of a track from the catalog.")] private GameObject links;
    [SerializeField] private Button license;
    [SerializeField] private TMP_Text licenseText;
    [SerializeField] private Button source;
    [SerializeField, Tooltip("Filled part of the progress bar. Its right anchor follows the track.")] private RectTransform progress;
    [SerializeField] private TMP_Text elapsed;
    [SerializeField] private TMP_Text length;
    [SerializeField] private Button previous;
    [SerializeField] private Button playPause;
    [SerializeField] private GameObject playIcon;
    [SerializeField] private GameObject pauseIcon;
    [SerializeField] private Button skip;
    [SerializeField, Tooltip("Ring around the skip button after you voted to skip.")] private GameObject voted;
    [SerializeField] private TMP_Text votes;

    [Header("Volume")]
    [SerializeField, Tooltip("Volume of the music only for you.")] private Slider volume;
    [SerializeField] private Button mute;
    [SerializeField] private GameObject soundIcon;
    [SerializeField] private GameObject mutedIcon;
    [SerializeField] private TMP_Text volumeValue;

    [Header("Queue")]
    [SerializeField, Tooltip("Rows of the queue, top to bottom.")] private JukeboxQueueRow[] queue;
    [SerializeField, Tooltip("Says that the queue is empty or how many more tracks wait.")] private TMP_Text queueStatus;

    [Header("Footer")]
    [SerializeField] private Button back;

    public event Action<string> Searched;
    public event Action Back;
    public event Action YouTube;
    public event Action<int> Listened;
    public event Action<int> Added;
    public event Action<int> PageOpened;
    public event Action Previous;
    public event Action PlayPause;
    public event Action Skip;
    public event Action LicenseOpened;
    public event Action SourceOpened;
    public event Action<float> VolumeChanged;
    public event Action Muted;

    private bool wired;
    private string shownOwner;
    private int shownElapsed = -2, shownLength = -2, shownVotes = -1, shownNeeded = -1, shownPercent = -1, shownHidden = -2;

    public string Query => search.text;
    public int RowCount => rows.Length;
    public int QueueCount => queue.Length;

    private void Wire()
    {
        if (wired) return;
        wired = true;
        search.onSubmit.AddListener(text => Searched?.Invoke(text));
        search.onValueChanged.AddListener(text => Enable(youtube, !string.IsNullOrWhiteSpace(text)));
        searchButton.onClick.AddListener(() => Searched?.Invoke(search.text));
        youtube.onClick.AddListener(() => YouTube?.Invoke());
        for (int i = 0; i < rows.Length; i++)
        {
            int index = i;
            rows[i].Listen += () => Listened?.Invoke(index);
            rows[i].Add += () => Added?.Invoke(index);
            rows[i].Open += () => PageOpened?.Invoke(index);
        }
        previous.onClick.AddListener(() => Previous?.Invoke());
        playPause.onClick.AddListener(() => PlayPause?.Invoke());
        skip.onClick.AddListener(() => Skip?.Invoke());
        license.onClick.AddListener(() => LicenseOpened?.Invoke());
        source.onClick.AddListener(() => SourceOpened?.Invoke());
        volume.onValueChanged.AddListener(value => VolumeChanged?.Invoke(value));
        mute.onClick.AddListener(() => Muted?.Invoke());
        back.onClick.AddListener(() => Back?.Invoke());
    }

    public void Open()
    {
        Wire();
        ClearQuery();
        foreach (var row in rows) row.Hide();
        foreach (var row in queue) row.Hide();
        ShowListStatus(null);
        ShowNotice(null);
    }

    public void ClearQuery()
    {
        search.SetTextWithoutNotify("");
        Enable(youtube, false);
    }

    public void ShowCatalog(bool freeForStreams) => GameLanguage.Set(catalogNote, freeForStreams ? "for streams: CC BY only" : "music from Audius");

    public void ShowRow(int index, string trackTitle, string trackArtist, int seconds, JukeboxListenState listen, JukeboxAddState adding) =>
        rows[index].Show(trackTitle, trackArtist, seconds, listen, adding);

    public void HideRow(int index) => rows[index].Hide();

    public void ShowListStatus(string text)
    {
        bool visible = !string.IsNullOrEmpty(text);
        Toggle(listStatus.gameObject, visible);
        if (visible) GameLanguage.Set(listStatus, text);
    }

    public void ShowNotice(string text)
    {
        bool visible = !string.IsNullOrEmpty(text);
        Toggle(notice, visible);
        Toggle(help, !visible);
        if (visible) GameLanguage.Set(noticeText, text);
    }

    public void ShowNow(JukeboxNow now)
    {
        if (now.HasTrack)
        {
            Literal(title, now.Title);
            if (now.Hidden) GameLanguage.Set(artist, "Muted for you: streamer music is on");
            else Literal(artist, now.Artist);
        }
        else
        {
            GameLanguage.Set(title, "Nothing playing yet");
            GameLanguage.Set(artist, "Find a track and add it to the queue");
        }
        string owner = now.HasTrack && !string.IsNullOrEmpty(now.AddedBy) ? now.AddedBy : null;
        Toggle(addedBy.gameObject, owner != null);
        if (owner != null && owner != shownOwner) GameLanguage.Set(addedBy, "added by " + owner);
        shownOwner = owner;
        Toggle(links, now.HasTrack && now.HasLinks);
        if (now.HasTrack && now.HasLinks) Literal(licenseText, now.License);

        bool turning = now.HasTrack && now.Playing && !now.Loading;
        if (disc.enabled != turning) disc.enabled = turning;
        ScreenView.Fill(progress, now.HasTrack ? now.Position : 0, now.HasTrack ? now.Duration : 0);
        int second = !now.HasTrack ? 0 : now.Loading ? -1 : Seconds(now.Position);
        if (second != shownElapsed)
        {
            shownElapsed = second;
            if (second < 0) GameLanguage.Set(elapsed, "loading…");
            else Literal(elapsed, second > 0 ? Clock(second) : "0:00");
        }
        int total = now.HasTrack ? Seconds(now.Duration) : 0;
        if (total != shownLength)
        {
            shownLength = total;
            Literal(length, total > 0 ? Clock(total) : "0:00");
        }

        Enable(previous, now.CanGoBack);
        Enable(playPause, now.HasTrack);
        Toggle(playIcon, !(now.HasTrack && now.Playing));
        Toggle(pauseIcon, now.HasTrack && now.Playing);
        Enable(skip, now.HasTrack);
        Toggle(voted, now.HasTrack && now.Voted);
        bool counting = now.HasTrack && now.Needed > 1;
        Toggle(votes.gameObject, counting);
        if (counting && (now.Votes != shownVotes || now.Needed != shownNeeded))
        {
            shownVotes = now.Votes; shownNeeded = now.Needed;
            GameLanguage.Set(votes, "Skip: " + now.Votes + " of " + now.Needed);
        }
    }

    public void ShowVolume(float value)
    {
        if (!Mathf.Approximately(volume.value, value)) volume.SetValueWithoutNotify(value);
        Toggle(soundIcon, value > 0);
        Toggle(mutedIcon, value <= 0);
        int percent = Mathf.RoundToInt(value * 100);
        if (percent == shownPercent) return;
        shownPercent = percent;
        Literal(volumeValue, percent + "%");
    }

    private static int Seconds(double value) => ScreenView.Seconds(value);

    public void ShowQueue(int index, string trackTitle, string player, long appearance, int seconds) =>
        queue[index].Show(trackTitle, player, appearance, seconds);

    public void HideQueue(int index) => queue[index].Hide();

    public void ShowQueueStatus(int waiting)
    {
        int hidden = waiting - queue.Length;
        bool visible = waiting == 0 || hidden > 0;
        Toggle(queueStatus.gameObject, visible);
        int shown = visible ? Math.Max(0, hidden) : -1;
        if (shown == shownHidden) return;
        shownHidden = shown;
        if (visible) GameLanguage.Set(queueStatus, waiting == 0 ? "The queue is empty" : hidden + " more in the queue");
    }

    public static string Clock(double seconds) => ScreenView.Clock(seconds);

    public static void Literal(TMP_Text label, string value) => ScreenView.Literal(label, value);

    private static void Enable(Selectable control, bool live) => ScreenView.Enable(control, live);

    private static void Toggle(GameObject target, bool visible) => ScreenView.Show(target, visible);
}
