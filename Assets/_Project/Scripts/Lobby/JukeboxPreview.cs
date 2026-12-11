using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
public sealed class JukeboxPreview : MonoBehaviour
{
    [SerializeField, Range(0, 1), Tooltip("Volume of a track you listen to on your own, before the music volume setting.")] private float volume = .8f;

    private AudioSource speaker;
    private bool started;

    public string Url { get; private set; }
    public bool Active => Url != null;

    private void Awake()
    {
        speaker = GetComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.loop = false;
        speaker.spatialBlend = 0;
    }

    public void Toggle(LobbyMusicLibrary.Track track)
    {
        bool same = track != null && track.Url == Url;
        Stop();
        if (same || track == null || track.clip == null) return;
        Url = track.Url;
        speaker.clip = track.clip;
        speaker.volume = volume * MusicSettings.Volume;
        speaker.Play();
    }

    public void Stop()
    {
        if (speaker != null) { speaker.Stop(); speaker.clip = null; }
        Url = null;
        started = false;
    }

    private void Update()
    {
        if (speaker == null) return;
        speaker.volume = volume * MusicSettings.Volume;
        if (Url == null) return;
        if (speaker.isPlaying) started = true;
        else if (started) Stop();
    }

    private void OnDisable() => Stop();
}
