using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

[DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
public sealed class JukeboxPreview : MonoBehaviour
{
    [SerializeField, Range(0, 1), Tooltip("Volume of a track you listen to on your own, before the music volume setting.")] private float volume = .8f;
    [SerializeField, Min(1)] private int maxAudioMegabytes = 32;
    [SerializeField, Range(5, 60), Tooltip("Seconds without new data before the download counts as stuck.")] private float loadTimeout = 20;

    private AudioSource speaker;
    private AudioClip clip;
    private Coroutine loading;
    private UnityWebRequest request;
    private bool started;

    public string Url { get; private set; }
    public bool Loading => loading != null;
    public bool Active => Url != null;
    public string Error { get; private set; }

    private void Awake()
    {
        speaker = GetComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.loop = false;
        speaker.spatialBlend = 0;
    }

    public void Toggle(CatalogTrack track)
    {
        bool same = track != null && track.Url == Url;
        Stop();
        Error = null;
        if (same || track == null || string.IsNullOrEmpty(track.StreamUrl)) return;
        Url = track.Url;
        loading = StartCoroutine(Load(track));
    }

    public void Stop()
    {
        if (loading != null) StopCoroutine(loading);
        loading = null;
        if (request != null) { request.Dispose(); request = null; }
        if (speaker != null) { speaker.Stop(); speaker.clip = null; }
        if (clip != null) Destroy(clip);
        clip = null;
        Url = null;
        started = false;
    }

    private IEnumerator Load(CatalogTrack track)
    {
        long limit = (long)maxAudioMegabytes * 1024 * 1024;
        request = UnityWebRequestMultimedia.GetAudioClip(track.StreamUrl, AudioType.MPEG);
        if (!string.IsNullOrEmpty(track.Source)) request.SetRequestHeader("Referer", track.Source);
        var operation = request.SendWebRequest();
        ulong received = 0;
        float stalledAt = Time.unscaledTime + loadTimeout;
        string failure = null;
        while (!operation.isDone)
        {
            if ((long)request.downloadedBytes > limit) { failure = "Audio exceeds size limit"; break; }
            if (request.downloadedBytes != received) { received = request.downloadedBytes; stalledAt = Time.unscaledTime + loadTimeout; }
            else if (Time.unscaledTime > stalledAt) { failure = "Audio timed out"; break; }
            yield return null;
        }
        if (failure == null && request.result != UnityWebRequest.Result.Success)
            failure = "Audio could not load (HTTP " + request.responseCode + "): " + request.error;
        var loaded = failure == null ? DownloadHandlerAudioClip.GetContent(request) : null;
        request.Dispose();
        request = null;
        if (failure != null) { Fail(failure); yield break; }
        if (loaded == null || loaded.loadState == AudioDataLoadState.Failed)
        {
            if (loaded != null) Destroy(loaded);
            Fail("The audio format could not be decoded");
            yield break;
        }
        clip = loaded;
        speaker.clip = clip;
        speaker.volume = volume * MusicSettings.Volume;
        speaker.Play();
        loading = null;
    }

    private void Fail(string error)
    {
        loading = null;
        Stop();
        Error = error;
    }

    private void Update()
    {
        if (speaker == null) return;
        speaker.volume = volume * MusicSettings.Volume;
        if (clip == null || loading != null) return;
        if (speaker.isPlaying) started = true;
        else if (started) Stop();
    }

    private void OnDisable()
    {
        Stop();
        Error = null;
    }
}
