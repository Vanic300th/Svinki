using System;
using System.Collections;
using System.Collections.Generic;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;

[Serializable]
public struct LobbyMediaState
{
    public string Url, Title, AddedBy, PlayerId;
    public int Version;
    public bool Playing, Ready;
    public double StartedAt, Position, Duration;
}

public abstract class LobbyMediaPlayer : LobbyInteractable
{
    [SerializeField] protected AudioSource speaker;
    [SerializeField, Range(5, 60)] private float loadTimeout = 20;
    [SerializeField, Range(.2f, 3)] private float driftTolerance = .65f;
    [SerializeField, Range(1, 10)] private float correctionInterval = 3;
    [SerializeField, Min(1)] private float commandCooldown = .6f;
    [SerializeField, Min(1)] private int maxAudioMegabytes = 32;
    [SerializeField, Range(0, 1), Tooltip("Share of the local volume left while this player listens to a track on its own.")] private float duckedVolume = .2f;
    [SerializeField, Min(0), Tooltip("Seconds each music track fades in at its start and out at its end.")] private float trackFadeSeconds = 2;
    protected readonly SyncVar<LobbyMediaState> state = new SyncVar<LobbyMediaState>();
    protected LobbyMediaState offlineState;
    private readonly Dictionary<string, float> nextControl = new Dictionary<string, float>();
    protected VideoPlayer video;
    private Coroutine loading;
    private int appliedVersion = -1;
    private float nextCorrection;
    private AudioClip audioClip;
    private bool audioStarted;
    public abstract LobbyMediaKind Kind { get; }
    public LobbyMediaState State => NetworkLobby.Instance?.Offline == true ? offlineState : state.Value;
    public string LocalError { get; protected set; }
    public virtual Texture LocalPreview => video != null ? video.targetTexture : null;
    public double Clock => NetworkObject != null && IsSpawned ? TimeManager.TicksToTime(TimeManager.Tick) : Time.unscaledTimeAsDouble;
    public bool IsPreparing => !string.IsNullOrEmpty(State.Url) && (loading != null || Kind == LobbyMediaKind.Audio && !State.Ready);
    public double Position => State.Position + (State.Playing && (Kind != LobbyMediaKind.Audio || State.Ready) ? Math.Max(0, Clock - State.StartedAt) : 0);
    private string VolumeKey => "svinki.lobby." + Kind + ".volume";
    private const string SurroundKey = "svinki.lobby.music.surround";
    private float localVolume;
    private bool surround;

    public bool Surround
    {
        get => surround;
        set
        {
            surround = value;
            PlayerPrefs.SetInt(SurroundKey, value ? 1 : 0);
            ApplyMusicSpace();
        }
    }

    public float LocalVolume
    {
        get => localVolume;
        set
        {
            localVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(VolumeKey, localVolume);
            ApplyMusicVolume();
        }
    }

    public bool Ducked { get; set; }
    private void ApplyMusicVolume() => speaker.volume = localVolume * (Ducked ? duckedVolume : 1)
        * (Kind == LobbyMediaKind.Audio ? MusicSettings.Volume * TrackFade() : 1);

    private float TrackFade()
    {
        if (trackFadeSeconds <= 0 || speaker.clip == null) return 1;
        float level = Mathf.Clamp01(Mathf.Min(speaker.time, speaker.clip.length - speaker.time) / trackFadeSeconds);
        return level * level * (3f - 2f * level);
    }

    private void Update() { if (Kind == LobbyMediaKind.Audio) ApplyMusicVolume(); }

    protected virtual void Awake()
    {
        if (Kind == LobbyMediaKind.Audio) SetUpMusicSpeaker();
        else
        {
            speaker.spatialBlend = 1;
            speaker.minDistance = 2;
            speaker.maxDistance = 22;
            speaker.rolloffMode = AudioRolloffMode.Logarithmic;
        }
        speaker.playOnAwake = false;
        localVolume = PlayerPrefs.GetFloat(VolumeKey, .35f);
        ApplyMusicVolume();
        video = GetComponent<VideoPlayer>();
        if (video != null)
        {
            video.playOnAwake = false;
            video.errorReceived += VideoFailed;
            video.loopPointReached += VideoEnded;
        }
    }

    private const float MusicFullVolumeDistance = 8f, MusicMaxDistance = 70f, MusicSpatialBlend = .55f, MusicSpread = 140f;

    private void SetUpMusicSpeaker()
    {
        speaker.spread = MusicSpread;
        speaker.dopplerLevel = 0f;
        speaker.minDistance = MusicFullVolumeDistance;
        speaker.maxDistance = MusicMaxDistance;
        speaker.rolloffMode = AudioRolloffMode.Custom;
        var curve = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(MusicFullVolumeDistance / MusicMaxDistance, 1f),
            new Keyframe(.5f, .55f), new Keyframe(1f, .2f));
        speaker.SetCustomCurve(AudioSourceCurveType.CustomRolloff, curve);
        surround = PlayerPrefs.GetInt(SurroundKey, 0) == 1;
        ApplyMusicSpace();
        foreach (var filter in GetComponents<AudioLowPassFilter>()) filter.enabled = false;
        foreach (var filter in GetComponents<AudioReverbFilter>()) filter.enabled = false;
        foreach (var filter in GetComponents<AudioDistortionFilter>()) filter.enabled = false;
    }

    private void ApplyMusicSpace()
    {
        float blend = surround ? MusicSpatialBlend : 0f;
        speaker.spatialBlend = blend;
        speaker.SetCustomCurve(AudioSourceCurveType.SpatialBlend, AnimationCurve.Constant(0f, 1f, blend));
    }

    public override string Prompt(PlayerAvatar player) => "E — "
        + (Kind == LobbyMediaKind.Video ? "TV · YouTube / video URL" : "jukebox · music search / audio URL");
    public override void Interact(PlayerAvatar player) => LobbyPanel.Open(this, player);

    protected void SetState(LobbyMediaState next)
    {
        if (NetworkLobby.Instance?.Offline == true) offlineState = next;
        else state.Value = next;
    }

    protected void Load(ResolvedMedia media, string player, string id)
    {
        SetState(new LobbyMediaState
        {
            Url = media.Url,
            Title = media.Title,
            PlayerId = id,
            AddedBy = player,
            Version = State.Version + 1,
            Playing = true,
            Ready = Kind != LobbyMediaKind.Audio,
            StartedAt = Clock
        });
    }

    protected bool AllowControl(PlayerAvatar player)
    {
        string id = Identity(player);
        if (nextControl.TryGetValue(id, out float deadline) && Time.unscaledTime < deadline) return false;
        nextControl[id] = Time.unscaledTime + commandCooldown;
        return true;
    }

    public override void Apply(PlayerAvatar player, LobbyAction action, string text, int index, Vector2[] points)
    {
        if (!AllowControl(player)) return;
        var current = State;
        if (action == LobbyAction.Load)
        {
            if (MediaSourceProvider.TryResolve(text, Kind, out var media)) Load(media, Nickname(player), Identity(player));
        }
        else if (action == LobbyAction.PlayPause && !string.IsNullOrEmpty(current.Url))
        {
            current.Position = Position;
            current.StartedAt = Clock;
            current.Playing = !current.Playing;
            SetState(current);
        }
        else if (action == LobbyAction.Seek && current.Duration > 0 && index >= 0 && index <= current.Duration)
        {
            current.Position = index;
            current.StartedAt = Clock;
            SetState(current);
        }
        else if (action == LobbyAction.Stop) StopMedia();
    }

    protected void StopMedia() => SetState(new LobbyMediaState { Version = State.Version + 1 });
    protected virtual void Finished() { if (Authority) StopMedia(); }
    private bool CurrentVideo(VideoPlayer player) => MediaSourceProvider.TryResolve(State.Url, Kind, out var media)
        && media.Backend == LobbyMediaBackend.Direct && player.url == media.Url;

    private void VideoFailed(VideoPlayer player, string error)
    {
        if (!CurrentVideo(player)) return;
        LocalError = "Video could not load: " + error;
        if (Authority) Finished();
    }

    private void VideoEnded(VideoPlayer player) { if (CurrentVideo(player) && Authority) Finished(); }

    public override void LobbyTick(float delta)
    {
        ApplyMusicVolume();
        if (ExternalTick(delta)) return;
        if (State.Version != appliedVersion)
        {
            ResetLocalPlayback();
            loading = !string.IsNullOrEmpty(State.Url) ? StartCoroutine(Prepare(State.Version)) : null;
        }
        if (loading != null || string.IsNullOrEmpty(State.Url)) return;
        bool prepared = video != null ? video.isPrepared : speaker.clip != null;
        if (!prepared || Kind == LobbyMediaKind.Audio && !State.Ready) return;
        if (State.Playing && Clock < State.StartedAt) return;
        double duration = video != null ? video.length : speaker.clip.length;
        if (Authority && State.Duration == 0 && double.IsFinite(duration) && duration > 0)
        {
            var current = State;
            current.Duration = duration;
            SetState(current);
        }
        if (Authority && State.Playing && duration > 0 && Position >= duration)
        {
            Finished();
            return;
        }
        double desired = Math.Max(0, Math.Min(Position, Math.Max(0, duration - .05)));
        double actual = video != null ? video.time : speaker.time;
        bool playing = video != null ? video.isPlaying : speaker.isPlaying;
        if (Time.unscaledTime >= nextCorrection || State.Playing != playing)
        {
            nextCorrection = Time.unscaledTime + correctionInterval;
            if (Math.Abs(actual - desired) > driftTolerance)
            {
                if (video != null && video.canSetTime) video.time = desired;
                else if (video == null) speaker.time = (float)desired;
            }
        }
        if (video != null)
        {
            if (State.Playing && !video.isPlaying) video.Play();
            else if (!State.Playing && video.isPlaying) video.Pause();
        }
        else
        {
            if (State.Playing && !speaker.isPlaying)
            {
                if (!audioStarted)
                {
                    speaker.Play();
                    speaker.time = (float)desired;
                    audioStarted = true;
                }
                else
                {
                    speaker.UnPause();
                    speaker.time = (float)desired;
                }
            }
            else if (!State.Playing && speaker.isPlaying) speaker.Pause();
        }
    }

    protected void ResetLocalPlayback()
    {
        appliedVersion = State.Version;
        if (!string.IsNullOrEmpty(State.Url)) LocalError = null;
        audioStarted = false;
        if (loading != null) StopCoroutine(loading);
        loading = null;
        if (video != null) video.Stop();
        speaker.Stop();
        if (audioClip != null) Destroy(audioClip);
        audioClip = null;
        speaker.clip = null;
    }

    protected virtual bool ExternalTick(float delta) => false;
    protected virtual AudioClip LocalClip(string url) => null;

    protected void SetDuration(double duration)
    {
        if (Authority && double.IsFinite(duration) && duration > 0 && duration <= 86400 && State.Duration != duration)
        {
            var current = State;
            current.Duration = duration;
            SetState(current);
        }
    }

    private IEnumerator Prepare(int version)
    {
        yield return null;
        var local = LocalClip(State.Url);
        if (local != null)
        {
            if (local.loadState == AudioDataLoadState.Unloaded) local.LoadAudioData();
            float deadline = Time.unscaledTime + loadTimeout;
            while (local.loadState == AudioDataLoadState.Loading && Time.unscaledTime < deadline && State.Version == version)
                yield return null;
            if (State.Version != version) yield break;
            if (local.loadState != AudioDataLoadState.Loaded)
            {
                LocalError = "The audio format could not be decoded";
                loading = null;
                if (Authority) Finished();
                yield break;
            }
            speaker.clip = local;
            if (Authority)
            {
                var current = State;
                current.Ready = true;
                current.StartedAt = Clock + .35;
                SetState(current);
            }
            loading = null;
            nextCorrection = 0;
            yield break;
        }
        if (!MediaSourceProvider.TryResolve(State.Url, Kind, out var media))
        {
            LocalError = "Unsupported direct media URL";
            loading = null;
            yield break;
        }
        if (video != null)
        {
            video.source = VideoSource.Url;
            video.url = media.Url;
            video.Prepare();
            float deadline = Time.unscaledTime + loadTimeout;
            while (!video.isPrepared && LocalError == null && Time.unscaledTime < deadline && State.Version == version) yield return null;
            if (!video.isPrepared && State.Version == version)
            {
                LocalError = "Video timed out or the codec is unsupported";
                if (Authority) Finished();
            }
        }
        else
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                using (var request = UnityWebRequestMultimedia.GetAudioClip(media.Url, media.AudioType))
                {
                    var operation = request.SendWebRequest();
                    ulong received = 0;
                    float stalledAt = Time.unscaledTime + loadTimeout;
                    bool stalled = false;
                    while (!operation.isDone)
                    {
                        if (request.downloadedBytes > (ulong)maxAudioMegabytes * 1024 * 1024)
                        {
                            request.Abort();
                            break;
                        }
                        if (request.downloadedBytes != received)
                        {
                            received = request.downloadedBytes;
                            stalledAt = Time.unscaledTime + loadTimeout;
                        }
                        else if (Time.unscaledTime > stalledAt)
                        {
                            stalled = true;
                            request.Abort();
                            break;
                        }
                        yield return null;
                    }
                    if (State.Version != version) yield break;
                    bool oversized = request.downloadedBytes > (ulong)maxAudioMegabytes * 1024 * 1024;
                    if (request.result != UnityWebRequest.Result.Success || oversized || stalled)
                    {
                        bool transient = !oversized && (stalled || request.responseCode == 0 || request.responseCode == 408
                            || request.responseCode == 429 || request.responseCode >= 500);
                        if (attempt == 0 && transient)
                        {
                            yield return new WaitForSecondsRealtime(1);
                            continue;
                        }
                        LocalError = oversized ? "Audio exceeds size limit"
                            : stalled ? "Audio timed out"
                            : "Audio could not load (HTTP " + request.responseCode + "): " + request.error;
                        if (Authority) Finished();
                        break;
                    }
                    audioClip = DownloadHandlerAudioClip.GetContent(request);
                    if (audioClip == null || audioClip.loadState == AudioDataLoadState.Failed)
                    {
                        LocalError = "The audio format could not be decoded";
                        if (Authority) Finished();
                        break;
                    }
                    speaker.clip = audioClip;
                    if (Authority)
                    {
                        var current = State;
                        current.Ready = true;
                        current.StartedAt = Clock + .35;
                        SetState(current);
                    }
                    break;
                }
            }
        }
        loading = null;
        nextCorrection = 0;
    }

    protected virtual void OnDestroy()
    {
        if (video != null)
        {
            video.errorReceived -= VideoFailed;
            video.loopPointReached -= VideoEnded;
        }
        if (audioClip != null) Destroy(audioClip);
    }
}
