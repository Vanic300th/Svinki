using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class LobbyPanel
{
    [SerializeField, Tooltip("Window of the jukebox.")] private JukeboxScreen jukeboxScreen;
    [SerializeField, Tooltip("Plays a found track only for this player.")] private JukeboxPreview musicPreview;
    [SerializeField, Min(1), Tooltip("Seconds the add button waits for the host before it can be pressed again.")] private float addPatience = 6;
    private readonly IMusicCatalogProvider audius = new AudiusMusicCatalog();
    private readonly IMusicCatalogProvider freeAudius = new AudiusMusicCatalog(true);
    private readonly IMusicCatalogProvider ccMixter = new CcMixterMusicCatalog();
    private readonly List<CatalogTrack> foundTracks = new List<CatalogTrack>();
    private readonly Dictionary<string, float> addedTracks = new Dictionary<string, float>();
    private Coroutine musicSearch;
    private bool searching;
    private float nextSearch;
    private int searchRevision;
    private string searchStatus;

    private void WireJukebox()
    {
        jukeboxScreen.Searched += SubmitMusic;
        jukeboxScreen.Back += Close;
        jukeboxScreen.YouTube += () => Application.OpenURL(MediaSourceProvider.YouTubeSearchUrl(jukeboxScreen.Query));
        jukeboxScreen.Listened += index => { if (index < foundTracks.Count) musicPreview.Toggle(foundTracks[index]); };
        jukeboxScreen.Added += AddFoundTrack;
        jukeboxScreen.PageOpened += index => { if (index < foundTracks.Count) Application.OpenURL(foundTracks[index].Source); };
        jukeboxScreen.Previous += () => target?.Request(player, LobbyAction.Previous);
        jukeboxScreen.PlayPause += () => target?.Request(player, LobbyAction.PlayPause);
        jukeboxScreen.Skip += () => target?.Request(player, LobbyAction.Skip);
        jukeboxScreen.LicenseOpened += () =>
        {
            var track = PlayingCatalogTrack();
            if (track != null) Application.OpenURL(track.LicenseUrl);
        };
        jukeboxScreen.SourceOpened += () =>
        {
            var track = PlayingCatalogTrack();
            if (track != null) Application.OpenURL(track.Source);
        };
        jukeboxScreen.VolumeChanged += SetVolume;
        jukeboxScreen.Muted += ToggleMute;
    }

    private void OpenJukebox(LobbyJukebox box)
    {
        Activate(jukeboxScreen.gameObject);
        jukeboxScreen.Open();
        searching = true;
        nextSearch = 0;
        addedTracks.Clear();
        if (box.LocalVolume > 0) unmutedVolume = box.LocalVolume;
        jukeboxScreen.ShowCatalog(MusicSettings.StreamerSafe);
        BeginMusicSearch("");
    }

    private void RefreshJukebox(LobbyJukebox box)
    {
        var lobby = NetworkLobby.Instance;
        string me = lobby == null || lobby.Offline ? "offline" : lobby.Identity;
        var state = box.State;
        var current = box.Current;
        var catalog = box.LocalCatalogTrack;
        bool has = !string.IsNullOrEmpty(state.Url),
            known = has && current.Url == state.Url,
            links = has && catalog != null && catalog.Url == state.Url && !string.IsNullOrEmpty(catalog.LicenseUrl);
        jukeboxScreen.ShowNow(new JukeboxNow
        {
            HasTrack = has,
            Playing = state.Playing,
            Loading = box.IsPreparing,
            CanGoBack = box.HasHistory,
            Voted = box.HasVoted(me),
            HasLinks = links,
            Hidden = has && box.HiddenForStreams,
            Title = known ? current.Title : state.Title,
            Artist = known ? current.Artist : "",
            AddedBy = state.AddedBy,
            License = links ? catalog.LicenseName : null,
            Position = box.Position,
            Duration = state.Duration > 0 ? state.Duration : known ? current.Duration : 0,
            Votes = box.SkipVotes,
            Needed = box.SkipNeeded
        });
        for (int i = 0; i < jukeboxScreen.RowCount; i++)
        {
            if (i >= foundTracks.Count)
            {
                jukeboxScreen.HideRow(i);
                continue;
            }
            var track = foundTracks[i];
            var listen = musicPreview.Url != track.Url ? JukeboxListenState.Idle
                : musicPreview.Loading ? JukeboxListenState.Loading
                : JukeboxListenState.Playing;
            jukeboxScreen.ShowRow(i, track.Title, track.Artist, track.Duration, listen, AddState(box, track.Url));
        }
        jukeboxScreen.ShowListStatus(foundTracks.Count == 0 ? searchStatus : null);
        int waiting = box.QueueCount;
        for (int i = 0; i < jukeboxScreen.QueueCount; i++)
        {
            if (i >= waiting)
            {
                jukeboxScreen.HideQueue(i);
                continue;
            }
            var track = box.QueuedAt(i);
            jukeboxScreen.ShowQueue(i, track.Title, track.Player, Appearance(track.PlayerId), track.Duration);
        }
        jukeboxScreen.ShowQueueStatus(waiting);
        jukeboxScreen.ShowNotice(mediaInputError ?? box.LocalError ?? musicPreview.Error);
        jukeboxScreen.ShowVolume(box.LocalVolume);
        box.Ducked = musicPreview.Active;
    }

    private JukeboxAddState AddState(LobbyJukebox box, string url)
    {
        if (box.State.Url == url)
        {
            addedTracks.Remove(url);
            return JukeboxAddState.Playing;
        }
        if (box.IsQueued(url))
        {
            addedTracks.Remove(url);
            return JukeboxAddState.Queued;
        }
        return addedTracks.TryGetValue(url, out float until) && Time.unscaledTime < until ? JukeboxAddState.Pending : JukeboxAddState.Ready;
    }

    private static long Appearance(string id)
    {
        var lobby = NetworkLobby.Instance;
        if (lobby == null) return 0;
        if (lobby.Offline) return lobby.SelectedAppearance;
        foreach (var member in lobby.Snapshot.players) if (member != null && member.id == id) return member.appearance;
        return 0;
    }

    private CatalogTrack PlayingCatalogTrack()
    {
        if (!(target is LobbyJukebox box)) return null;
        var track = box.LocalCatalogTrack;
        return track != null && track.Url == box.State.Url ? track : null;
    }

    private void SubmitMusic(string text)
    {
        text = text?.Trim() ?? "";
        mediaInputError = null;
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            AddMusicLink(text);
            return;
        }
        BeginMusicSearch(text);
    }

    private void AddMusicLink(string link)
    {
        if (!(target is LobbyJukebox box)) return;
        if (!MediaSourceProvider.TryResolve(link, box.Kind, out _))
        {
            mediaInputError = "Use an Audius or ccMixter link, or a direct link to an audio file";
            return;
        }
        target.Request(player, LobbyAction.Load, link);
        jukeboxScreen.ClearQuery();
    }

    private void AddFoundTrack(int index)
    {
        if (index >= foundTracks.Count || !(target is LobbyJukebox)) return;
        var track = foundTracks[index];
        mediaInputError = null;
        addedTracks[track.Url] = Time.unscaledTime + addPatience;
        target.Request(player, LobbyAction.Load, track.Url);
    }

    private void BeginMusicSearch(string query)
    {
        if (!searching) return;
        int revision = ++searchRevision;
        if (musicSearch != null) StopCoroutine(musicSearch);
        musicPreview.Stop();
        foundTracks.Clear();
        searchStatus = "Searching music…";
        musicSearch = StartCoroutine(SearchMusic(query, revision));
    }

    private IEnumerator SearchMusic(string query, int revision)
    {
        if (Time.unscaledTime < nextSearch) yield return new WaitForSecondsRealtime(nextSearch - Time.unscaledTime);
        nextSearch = Time.unscaledTime + 2;
        bool free = MusicSettings.StreamerSafe;
        var sources = free ? new[] { freeAudius, ccMixter } : new[] { audius };
        var found = new List<CatalogTrack>[sources.Length];
        var errors = new string[sources.Length];
        int waiting = sources.Length;
        for (int i = 0; i < sources.Length; i++)
        {
            int slot = i;
            StartCoroutine(sources[i].Search(query, (tracks, error) =>
            {
                found[slot] = tracks;
                errors[slot] = error;
                waiting--;
            }));
        }
        while (waiting > 0) yield return null;
        if (revision != searchRevision) yield break;
        musicSearch = null;
        if (!searching) yield break;
        foundTracks.Clear();
        foreach (var tracks in found) if (tracks != null) foundTracks.AddRange(tracks.Take(jukeboxScreen.RowCount - foundTracks.Count));
        searchStatus = foundTracks.Count > 0
            ? null
            : errors.FirstOrDefault(error => error != null)
                ?? (free ? "No free music for streams found. Try another word." : "Nothing found. Try another word.");
    }

    private void CloseJukebox()
    {
        searchRevision++;
        if (musicSearch != null) StopCoroutine(musicSearch);
        musicSearch = null;
        searching = false;
        foundTracks.Clear();
        addedTracks.Clear();
        searchStatus = null;
        if (musicPreview != null) musicPreview.Stop();
        if (target is LobbyJukebox box) box.Ducked = false;
    }
}
