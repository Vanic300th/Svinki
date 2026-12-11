using System;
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
    [SerializeField, Tooltip("Tracks of the jukebox. While nobody has queued a track, it plays them in random order.")] private LobbyMusicLibrary library;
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
    private readonly List<string> shuffle = new List<string>();
    private string lastRadio;
    private bool radioOff;
    public override LobbyMediaKind Kind => LobbyMediaKind.Audio;
    public LobbyMusicLibrary Library => library;
    public LobbyMusicLibrary.Track LibraryTrack => library != null ? library.Find(State.Url) : null;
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
    public int SkipNeeded => Offline || string.IsNullOrEmpty(State.PlayerId) ? 1 : Math.Max(1, (Listeners + 1) / 2);
    public bool HasVoted(string id) => !Offline && skipVotes.Contains(id);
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
    protected override AudioClip LocalClip(string url) => library != null ? library.Find(url)?.clip : null;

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
        if (action == LobbyAction.Stop)
        {
            if (AllowControl(player))
            {
                radioOff = true;
                Silence();
            }
            return;
        }
        if (action == LobbyAction.PlayPause && string.IsNullOrEmpty(State.Url))
        {
            if (AllowControl(player)) radioOff = false;
            return;
        }
        if (action != LobbyAction.Load)
        {
            base.Apply(player, action, text, index, points);
            return;
        }
        string id = Identity(player);
        var track = library != null ? library.Find(text) : null;
        if (track == null)
        {
            Notice(id, "Track unavailable");
            return;
        }
        if (nextEnqueue.TryGetValue(id, out float deadline) && Time.unscaledTime < deadline)
        {
            Notice(id, "Wait a moment before adding another track");
            return;
        }
        if (Count >= maxQueue || Owned(id) >= perPlayerLimit)
        {
            Notice(id, "Queue or player track limit reached");
            return;
        }
        nextEnqueue[id] = Time.unscaledTime + enqueueCooldown;
        radioOff = false;
        Enqueue(Entry(track, Nickname(player), id));
    }

    private LobbyTrack Entry(LobbyMusicLibrary.Track track, string player, string id) =>
     new LobbyTrack
     {
         Url = track.Url,
         Title = track.title,
         Artist = library.Artist,
         License = library.License,
         Duration = track.Seconds,
         Player = player,
         PlayerId = id
     };

    private void Enqueue(LobbyTrack track)
    {
        string id = track.PlayerId;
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
        if (string.IsNullOrEmpty(State.Url) || Offline || string.IsNullOrEmpty(State.PlayerId) || id == State.PlayerId || SkipNeeded <= 1)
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
        if (Playing(Current))
        {
            if (string.IsNullOrEmpty(Current.PlayerId)) shuffle.Add(Current.Url);
            else Waiting.Insert(0, Current);
        }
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
            var radio = Radio();
            if (radio != null) Play(Entry(radio, "", ""));
            else Silence();
            return;
        }
        var track = Waiting[0];
        Waiting.RemoveAt(0);
        Play(track);
    }

    private LobbyMusicLibrary.Track Radio()
    {
        if (radioOff || library == null) return null;
        if (shuffle.Count == 0) Shuffle();
        while (shuffle.Count > 0)
        {
            var track = library.Find(shuffle[shuffle.Count - 1]);
            shuffle.RemoveAt(shuffle.Count - 1);
            if (track != null)
            {
                lastRadio = track.Url;
                return track;
            }
        }
        return null;
    }

    private void Shuffle()
    {
        foreach (var track in library.Playable) shuffle.Add(track.Url);
        for (int i = shuffle.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (shuffle[i], shuffle[j]) = (shuffle[j], shuffle[i]);
        }
        int last = shuffle.Count - 1;
        if (last > 0 && shuffle[last] == lastRadio) (shuffle[0], shuffle[last]) = (shuffle[last], shuffle[0]);
    }

    private void Play(LobbyTrack track)
    {
        if (!Offline) skipVotes.Clear();
        if (LocalClip(track.Url) == null)
        {
            Silence();
            return;
        }
        SetCurrent(track);
        Load(new ResolvedMedia { Url = track.Url, Title = Caption(track) }, track.Player, track.PlayerId);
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
        if (!Authority) return;
        if (string.IsNullOrEmpty(State.Url) && Count == 0)
        {
            var radio = Radio();
            if (radio != null) Play(Entry(radio, "", ""));
        }
        if (Offline || skipVotes.Count == 0) return;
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
