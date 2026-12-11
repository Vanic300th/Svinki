using System;
using System.Text.RegularExpressions;

public enum LobbyMediaBackend : byte { Direct, YouTube }

public sealed class YouTubeMediaProvider : IMediaSourceProvider
{
    public static bool IsHost(string host) => host == "youtube.com" || host == "www.youtube.com" || host == "m.youtube.com"
        || host == "youtu.be" || host == "www.youtube-nocookie.com";

    public bool TryResolve(string url, LobbyMediaKind kind, out ResolvedMedia media)
    {
        media = default;
        var uri = new Uri(url);
        if (kind != LobbyMediaKind.Video || !IsHost(uri.Host) || !uri.IsDefaultPort) return false;
        string id = null;
        if (uri.Host == "youtu.be") id = uri.AbsolutePath.Trim('/');
        else if (uri.AbsolutePath == "/watch")
        {
            foreach (var part in uri.Query.TrimStart('?').Split('&'))
            {
                var pair = part.Split('=');
                if (pair.Length == 2 && pair[0] == "v") id = Uri.UnescapeDataString(pair[1]);
            }
        }
        else
        {
            var parts = uri.AbsolutePath.Trim('/').Split('/');
            if (parts.Length == 2 && (parts[0] == "embed" || parts[0] == "shorts" || parts[0] == "live")) id = parts[1];
        }
        if (id == null || !Regex.IsMatch(id, "^[A-Za-z0-9_-]{11}$")) return false;
        media = new ResolvedMedia
        {
            Backend = LobbyMediaBackend.YouTube,
            Id = id,
            Url = "https://www.youtube.com/watch?v=" + id,
            Title = "YouTube · " + id
        };
        return true;
    }
}
