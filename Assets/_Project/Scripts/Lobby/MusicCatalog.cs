using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

public sealed class CatalogTrack
{
    public string Id, Title, Artist, Url, Source;
    public int Duration;
    public string StreamUrl, LicenseUrl, LicenseName, Credit;
}

public interface IMusicCatalogProvider
{
    string Name { get; }
    IEnumerator Search(string query, Action<List<CatalogTrack>, string> result);
    IEnumerator Resolve(ResolvedMedia input, Action<CatalogTrack, string> result);
}

public static class MusicLicense
{
    public static bool FreeForStreams(string name) => name != null && Regex.IsMatch(name, "^CC BY( [1-4]\\.[05])?$");
}

public sealed class AudiusMusicCatalog : IMusicCatalogProvider
{
    private const int Shown = 6, LongestSeconds = 720;
    private readonly bool freeForStreams;
    public AudiusMusicCatalog(bool freeForStreams = false) { this.freeForStreams = freeForStreams; }
    public string Name => "Audius";

    public IEnumerator Search(string query, Action<List<CatalogTrack>, string> result)
    {
        query = query?.Trim() ?? "";
        if (query.Length > 120)
        {
            result(new List<CatalogTrack>(), "Use up to 120 characters");
            yield break;
        }
        if (query.Length == 0 && freeForStreams)
        {
            result(new List<CatalogTrack>(), null);
            yield break;
        }
        string url = query.Length == 0
            ? AudiusMediaProvider.Api + "/tracks/trending?limit=24&app_name=Friendslop"
            : AudiusMediaProvider.Api + "/tracks/search?query=" + Uri.EscapeDataString(query)
                + "&limit=" + (freeForStreams ? 40 : 12) + "&app_name=Friendslop";
        yield return Json(url, (data, error) =>
        {
            var tracks = new List<CatalogTrack>();
            if (data is JArray list)
                foreach (var entry in list)
                {
                    var track = Read(entry);
                    if (track != null && (!freeForStreams || MusicLicense.FreeForStreams(track.LicenseName)) && tracks.Count < Shown)
                        tracks.Add(track);
                }
            result(tracks, error);
        });
    }

    public IEnumerator Resolve(ResolvedMedia input, Action<CatalogTrack, string> result)
    {
        string url = input.Id != null
            ? AudiusMediaProvider.Api + "/tracks/" + input.Id
            : AudiusMediaProvider.Api + "/resolve?url=" + Uri.EscapeDataString(input.Url);
        yield return Json(url, (data, error) =>
        {
            var track = Read(data);
            result(track, error ?? (track == null ? "Track unavailable, paid or longer than 12 minutes" : null));
        });
    }

    private static CatalogTrack Read(JToken token)
    {
        try
        {
            if (!(token is JObject t)
                || t.Value<bool?>("is_streamable") != true
                || t.Value<bool?>("is_delete") == true
                || t.Value<bool?>("is_stream_gated") == true
                || (t["stream_conditions"] != null && t["stream_conditions"].Type != JTokenType.Null))
                return null;
            string id = t.Value<string>("id"),
                title = t.Value<string>("title"),
                artist = t["user"]?.Value<string>("name"),
                permalink = t.Value<string>("permalink");
            int duration = t.Value<int?>("duration") ?? 0;
            if (!AudiusMediaProvider.ValidId(id) || string.IsNullOrWhiteSpace(title) || duration <= 0 || duration > LongestSeconds)
                return null;
            string source = "https://audius.co";
            if (permalink != null && permalink.StartsWith("/") && !permalink.StartsWith("//") && permalink.Length <= 1000)
                source += permalink;
            string license = License(t.Value<string>("license")), stream = AudiusMediaProvider.StreamUrl(id);
            return new CatalogTrack
            {
                Id = id,
                Title = MusicCatalogs.Limit(title, 160),
                Artist = MusicCatalogs.Limit(artist ?? "Unknown artist", 80),
                Url = stream,
                StreamUrl = stream,
                Source = source,
                Duration = duration,
                LicenseName = license,
                LicenseUrl = license == null ? null : "https://creativecommons.org/licenses/" + license.Substring(3).ToLowerInvariant() + "/4.0/"
            };
        }
        catch (Exception) { return null; }
    }

    private static string License(string text)
    {
        var match = text == null ? null : Regex.Match(text, "\\bCC (BY(-(NC|SA|ND)){0,2})$");
        return match != null && match.Success ? "CC " + match.Groups[1].Value : null;
    }

    private static IEnumerator Json(string url, Action<JToken, string> result) => MusicCatalogs.Fetch(url, text => JObject.Parse(text)["data"],
        "Music service unavailable. Try again later.", "Music service returned an invalid response", result);
}
