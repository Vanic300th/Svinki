using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class LobbyPanel
{
    [SerializeField, Tooltip("Window of the jukebox.")] private JukeboxScreen jukeboxScreen;
    [SerializeField, Tooltip("Plays a found track only for this player.")] private JukeboxPreview musicPreview;
    [SerializeField, Min(1), Tooltip("Seconds the add button waits for the host before it can be pressed again.")] private float addPatience = 6;
    private readonly List<LobbyMusicLibrary.Track> foundTracks = new List<LobbyMusicLibrary.Track>();
    private readonly Dictionary<string, float> addedTracks = new Dictionary<string, float>();
    private string searchStatus;

    private void WireJukebox()
    {
        jukeboxScreen.Searched += SubmitMusic;
        jukeboxScreen.Back += Close;
        jukeboxScreen.Listened += index => { if (index < foundTracks.Count) musicPreview.Toggle(foundTracks[index]); };
        jukeboxScreen.Added += AddFoundTrack;
        jukeboxScreen.PageOpened += index => { if (index < foundTracks.Count) OpenPage(foundTracks[index].page); };
        jukeboxScreen.Previous += () => target?.Request(player, LobbyAction.Previous);
        jukeboxScreen.PlayPause += () => target?.Request(player, LobbyAction.PlayPause);
        jukeboxScreen.Skip += () => target?.Request(player, LobbyAction.Skip);
        jukeboxScreen.LicenseOpened += () =>
        {
            if (target is LobbyJukebox box && box.LibraryTrack != null) OpenPage(box.Library.LicenseUrl);
        };
        jukeboxScreen.SourceOpened += () => { if (target is LobbyJukebox box) OpenPage(box.LibraryTrack?.page); };
        jukeboxScreen.VolumeChanged += SetVolume;
        jukeboxScreen.Muted += ToggleMute;
        jukeboxScreen.SpaceToggled += () => { if (target is LobbyJukebox box) jukeboxScreen.ShowSpace(box.Surround = !box.Surround); };
    }

    private static void OpenPage(string url) { if (!string.IsNullOrEmpty(url)) Application.OpenURL(url); }

    private void OpenJukebox(LobbyJukebox box)
    {
        Activate(jukeboxScreen.gameObject);
        jukeboxScreen.Open();
        addedTracks.Clear();
        if (box.LocalVolume > 0) unmutedVolume = box.LocalVolume;
        jukeboxScreen.ShowCatalog(box.Library != null ? box.Library.Credit : "");
        FindMusic(box, "");
    }

    private void RefreshJukebox(LobbyJukebox box)
    {
        var lobby = NetworkLobby.Instance;
        string me = lobby == null || lobby.Offline ? "offline" : lobby.Identity;
        var state = box.State;
        var current = box.Current;
        var playing = box.LibraryTrack;
        bool has = !string.IsNullOrEmpty(state.Url), known = has && current.Url == state.Url, links = has && playing != null;
        jukeboxScreen.ShowNow(new JukeboxNow
        {
            HasTrack = has,
            Playing = state.Playing,
            Loading = box.IsPreparing,
            CanGoBack = box.HasHistory,
            Voted = box.HasVoted(me),
            HasLinks = links,
            Title = known ? current.Title : state.Title,
            Artist = known ? current.Artist : "",
            AddedBy = state.AddedBy,
            License = links ? box.Library.License : null,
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
            var listen = musicPreview.Url == track.Url ? JukeboxListenState.Playing : JukeboxListenState.Idle;
            jukeboxScreen.ShowRow(i, track.title, box.Library.Artist + " · " + track.album, track.Seconds, listen, AddState(box, track.Url));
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
        jukeboxScreen.ShowNotice(mediaInputError ?? box.LocalError);
        jukeboxScreen.ShowVolume(box.LocalVolume);
        jukeboxScreen.ShowSpace(box.Surround);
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

    private void SubmitMusic(string text)
    {
        if (target is LobbyJukebox box) FindMusic(box, text);
    }

    private void FindMusic(LobbyJukebox box, string query)
    {
        mediaInputError = null;
        musicPreview.Stop();
        foundTracks.Clear();
        if (box.Library != null) foundTracks.AddRange(box.Library.Search(query).Take(jukeboxScreen.RowCount));
        searchStatus = foundTracks.Count > 0 ? null : "Nothing found. Try another word.";
    }

    private void AddFoundTrack(int index)
    {
        if (index >= foundTracks.Count || !(target is LobbyJukebox)) return;
        var track = foundTracks[index];
        mediaInputError = null;
        addedTracks[track.Url] = Time.unscaledTime + addPatience;
        target.Request(player, LobbyAction.Load, track.Url);
    }

    private void CloseJukebox()
    {
        foundTracks.Clear();
        addedTracks.Clear();
        searchStatus = null;
        if (musicPreview != null) musicPreview.Stop();
        if (target is LobbyJukebox box) box.Ducked = false;
    }
}
