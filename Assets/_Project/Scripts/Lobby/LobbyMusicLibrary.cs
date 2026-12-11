using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Svinki/Lobby Music Library", fileName = "LobbyMusicLibrary")]
public sealed class LobbyMusicLibrary : ScriptableObject
{
    public const string Scheme = "library:";

    [Serializable]
    public sealed class Track
    {
        [Tooltip("Name the host sends to the players. Keep it when the title or the file changes.")] public string id;
        public string title;
        public string album;
        [Tooltip("Page of the album that opens in the browser.")] public string page;
        public AudioClip clip;
        public string Url => Scheme + id;
        public int Seconds => clip != null ? Mathf.RoundToInt(clip.length) : 0;
    }

    [SerializeField] private string artist = "Purrple Cat";
    [SerializeField] private string license = "CC BY 4.0";
    [SerializeField] private string licenseUrl = "https://creativecommons.org/licenses/by/4.0/";
    [SerializeField, Tooltip("Tracks of the jukebox. With an empty queue it plays them in random order.")] private Track[] tracks = new Track[0];

    public string Artist => artist;
    public string License => license;
    public string LicenseUrl => licenseUrl;
    public string Credit => artist + " · " + license;

    public IEnumerable<Track> Playable
    {
        get { foreach (var track in tracks) if (track != null && track.clip != null && !string.IsNullOrEmpty(track.id)) yield return track; }
    }

    public Track Find(string url)
    {
        if (string.IsNullOrEmpty(url) || !url.StartsWith(Scheme, StringComparison.Ordinal)) return null;
        string id = url.Substring(Scheme.Length);
        foreach (var track in Playable) if (track.id == id) return track;
        return null;
    }

    public IEnumerable<Track> Search(string query)
    {
        query = query?.Trim() ?? "";
        foreach (var track in Playable)
            if (query.Length == 0 || Contains(track.title, query) || Contains(track.album, query) || Contains(artist, query)) yield return track;
    }

    private static bool Contains(string text, string part) => text != null && text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
}
