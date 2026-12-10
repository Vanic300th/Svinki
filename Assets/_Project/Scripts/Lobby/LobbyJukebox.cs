using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

[Serializable]
public struct LobbyTrack
{
    public string Url, Title, Artist, License, Player, PlayerId;
    public int Duration;
}

[RequireComponent(typeof(AudioSource))]
public sealed class LobbyJukebox : LobbyMediaPlayer
{
    [SerializeField, Range(1, 24)] private int maxQueue = 12;
    [SerializeField, Range(1, 6)] private int perPlayerLimit = 3;
    [SerializeField, Min(1)] private float enqueueCooldown = 2;
    [SerializeField, Range(1, 20), Tooltip("How many finished tracks the previous button can bring back.")] private int historySize = 10;
    private readonly SyncList<LobbyTrack> queue = new SyncList<LobbyTrack>();
    private readonly SyncList<LobbyTrack> history = new SyncList<LobbyTrack>();
    private readonly SyncList<string> skipVotes = new SyncList<string>();
    private readonly SyncVar<LobbyTrack> current = new SyncVar<LobbyTrack>();
    private readonly List<LobbyTrack> offlineQueue = new List<LobbyTrack>();
    private readonly List<LobbyTrack> offlineHistory = new List<LobbyTrack>();
    private LobbyTrack offlineCurrent;
    private readonly Dictionary<string, float> nextEnqueue = new Dictionary<string, float>();
    private readonly Dictionary<string, int> resolving = new Dictionary<string, int>();
    public override LobbyMediaKind Kind => LobbyMediaKind.Audio;
    private static bool Offline => NetworkLobby.Instance?.Offline == true;
    public IEnumerable<LobbyTrack> Queue => Waiting;
    public int QueueCount => Count;
    public LobbyTrack QueuedAt(int index) => Waiting[index];

    public bool IsQueued(string url)
    {
        for (int i = 0; i < Count; i++) if (Waiting[i].Url == url) return true;
        return false;
    }

    public LobbyTrack Current => Offline ? offlineCurrent : current.Value;
    public bool HasHistory => Played.Count > 0;
    public int SkipVotes => Offline ? 0 : skipVotes.Count;
    public int SkipNeeded => Offline ? 1 : Math.Max(1, (Listeners + 1) / 2);
    public bool HasVoted(string id) => !Offline && skipVotes.Contains(id);

    public bool HiddenForStreams => MusicSettings.StreamerSafe && !string.IsNullOrEmpty(State.Url)
        && !(LocalCatalogTrack != null && LocalCatalogTrack.Url == State.Url && MusicLicense.FreeForStreams(LocalCatalogTrack.LicenseName));

    protected override bool Silenced => HiddenForStreams;
    private IList<LobbyTrack> Waiting => Offline ? (IList<LobbyTrack>)offlineQueue : queue;
    private IList<LobbyTrack> Played => Offline ? (IList<LobbyTrack>)offlineHistory : history;

    private static int Listeners
    {
        get
        {
            var players = NetworkLobby.Instance?.Snapshot.players;
            if (players == null) return 1;
            int connected = 0;
            for (int i = 0; i < players.Length; i++) if (players[i] != null && players[i].connected) connected++;
            return connected;
        }
    }

    private int Count => Waiting.Count;
    private bool Playing(LobbyTrack track) => !string.IsNullOrEmpty(track.Url) && track.Url == State.Url;
    private int Owned(string id) => (State.PlayerId == id && !string.IsNullOrEmpty(State.Url) ? 1 : 0) + Queue.Count(t => t.PlayerId == id);

    public override void Apply(PlayerAvatar player, LobbyAction action, string text, int index, Vector2[] points)
    {
        if (action == LobbyAction.Skip)
        {
            if (AllowControl(player)) Skip(Identity(player));
            return;
        }
        if (action == LobbyAction.Previous)
        {
            if (AllowControl(player)) Previous();
            return;
        }
        if (action != LobbyAction.Load)
        {
            base.Apply(player, action, text, index, points);
            return;
        }
        string id = Identity(player);
        int pending = resolving.TryGetValue(id, out int n) ? n : 0;
        if (!MediaSourceProvider.TryResolve(text, Kind, out var media))
        {
            Notice(id, "Unsupported audio URL");
            return;
        }
        if (nextEnqueue.TryGetValue(id, out float deadline) && Time.unscaledTime < deadline)
        {
            Notice(id, "Wait a moment before adding another track");
            return;
        }
        if (Count + resolving.Values.Sum() >= maxQueue || Owned(id) + pending >= perPlayerLimit)
        {
            Notice(id, "Queue or player track limit reached");
            return;
        }
        nextEnqueue[id] = Time.unscaledTime + enqueueCooldown;
        if (media.Backend == LobbyMediaBackend.Audius || media.Backend == LobbyMediaBackend.CcMixter)
        {
            resolving[id] = pending + 1;
            Notice(id, "Checking music source…");
            StartCoroutine(ResolveTrack(player, id, media));
        }
        else Enqueue(new LobbyTrack { Url = media.Url, Title = media.Title, Player = Nickname(player), PlayerId = id });
    }

    private IEnumerator ResolveTrack(PlayerAvatar player, string id, ResolvedMedia input)
    {
        IMusicCatalogProvider catalog = input.Backend == LobbyMediaBackend.CcMixter ? new CcMixterMusicCatalog() : new AudiusMusicCatalog();
        CatalogTrack track = null;
        string error = null;
        yield return catalog.Resolve(input, (t, e) =>
        {
            track = t;
            error = e;
        });
        if (resolving.TryGetValue(id, out int n))
        {
            if (n <= 1) resolving.Remove(id);
            else resolving[id] = n - 1;
        }
        if (!Authority || player == null || Identity(player) != id || !Validate(player)) yield break;
        if (track == null)
        {
            Notice(id, error ?? "Track unavailable");
            yield break;
        }
        if (!MediaSourceProvider.TryResolve(track.Url, Kind, out var media))
        {
            Notice(id, "Unsupported catalog stream");
            yield break;
        }
        Enqueue(new LobbyTrack
        {
            Url = media.Url,
            Title = track.Title,
            Artist = track.Artist,
            License = track.LicenseName,
            Duration = track.Duration,
            Player = Nickname(player),
            PlayerId = id
        });
    }

    private void Enqueue(LobbyTrack track)
    {
        string id = track.PlayerId;
        if (Count >= maxQueue || Owned(id) >= perPlayerLimit)
        {
            Notice(id, "Queue or player track limit reached");
            return;
        }
        if (track.Url == State.Url || Queue.Any(t => t.Url == track.Url))
        {
            Notice(id, "This track is already queued");
            return;
        }
        Waiting.Add(track);
        Notice(id, "");
        if (string.IsNullOrEmpty(State.Url)) Next();
    }

    private void Notice(string id, string message)
    {
        if (Offline) LocalError = message.Length == 0 ? null : message;
        else NotifyOwner(id, message);
    }

    [ObserversRpc]
    private void NotifyOwner(string id, string message)
    { if (NetworkLobby.Instance?.Identity == id) LocalError = message.Length == 0 ? null : message; }

    private void Skip(string id)
    {
        if (string.IsNullOrEmpty(State.Url) || Offline || id == State.PlayerId || SkipNeeded <= 1)
        {
            Next();
            return;
        }
        if (!skipVotes.Remove(id)) skipVotes.Add(id);
        if (skipVotes.Count >= SkipNeeded) Next();
    }

    private void Previous()
    {
        if (Played.Count == 0) return;
        var track = Played[Played.Count - 1];
        Played.RemoveAt(Played.Count - 1);
        for (int i = Count - 1; i >= 0; i--) if (Waiting[i].Url == track.Url) Waiting.RemoveAt(i);
        if (Playing(Current)) Waiting.Insert(0, Current);
        Play(track);
    }

    private void Next()
    {
        if (!Authority) return;
        if (Playing(Current) && State.Ready)
        {
            Played.Add(Current);
            while (Played.Count > historySize) Played.RemoveAt(0);
        }
        if (Count == 0)
        {
            Silence();
            return;
        }
        var track = Waiting[0];
        Waiting.RemoveAt(0);
        Play(track);
    }

    private void Play(LobbyTrack track)
    {
        if (!Offline) skipVotes.Clear();
        if (!MediaSourceProvider.TryResolve(track.Url, Kind, out var media))
        {
            Silence();
            return;
        }
        media.Title = Caption(track);
        SetCurrent(track);
        Load(media, track.Player, track.PlayerId);
    }

    private void Silence()
    {
        if (!Offline) skipVotes.Clear();
        SetCurrent(default);
        StopMedia();
    }

    private void SetCurrent(LobbyTrack track)
    {
        if (Offline) offlineCurrent = track;
        else current.Value = track;
    }

    private static string Caption(LobbyTrack track) => track.Title
        + (string.IsNullOrEmpty(track.Artist) ? "" : " — " + track.Artist + (string.IsNullOrEmpty(track.License) ? "" : " · " + track.License));

    public override void LobbyTick(float delta)
    {
        base.LobbyTick(delta);
        if (!Authority || Offline || skipVotes.Count == 0) return;
        for (int i = skipVotes.Count - 1; i >= 0; i--) if (!Connected(skipVotes[i])) skipVotes.RemoveAt(i);
        if (skipVotes.Count > 0 && skipVotes.Count >= SkipNeeded && !string.IsNullOrEmpty(State.Url)) Next();
    }

    private static bool Connected(string id)
    {
        var players = NetworkLobby.Instance?.Snapshot.players;
        if (players == null) return false;
        for (int i = 0; i < players.Length; i++) if (players[i] != null && players[i].connected && players[i].id == id) return true;
        return false;
    }

    protected override void Finished() => Next();
}
