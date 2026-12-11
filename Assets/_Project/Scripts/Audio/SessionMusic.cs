using UnityEngine;

public enum SessionMusicMoment : byte { MainMenu, OutfitResults }

[RequireComponent(typeof(AudioSource))]
public sealed class SessionMusic : MonoBehaviour
{
    [SerializeField, Tooltip("Main menu: before a session starts. Outfit results: while the photo show and outfit results are on screen.")] private SessionMusicMoment plays;
    [SerializeField, Min(.05f), Tooltip("Seconds to fade in and out.")] private float fadeSeconds = 2.5f;
    private AudioSource source;
    private float baseVolume, level;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        baseVolume = source.volume;
        source.volume = 0;
    }

    private void Update()
    {
        bool on = Playing(NetworkLobby.Instance);
        level = MusicFade.Step(level, on, fadeSeconds);
        source.volume = MusicFade.Volume(baseVolume, level);
        if (on && !source.isPlaying) source.Play();
        else if (!on && source.isPlaying && level <= 0) source.Stop();
    }

    private bool Playing(NetworkLobby lobby)
    {
        if (lobby == null) return false;
        return plays == SessionMusicMoment.MainMenu ? !lobby.InSession && !lobby.Offline : lobby.Results != null;
    }
}
