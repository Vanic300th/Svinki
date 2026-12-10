using System;
using System.Collections;
using UnityEngine.Networking;

public static class MusicCatalogs
{
    private const int TimeoutSeconds = 12, Redirects = 3, LargestResponse = 512 * 1024;

    public static string Limit(string text, int size) => text.Length > size ? text.Substring(0, size) : text;

    public static IEnumerator Fetch<T>(string url, Func<string, T> parse, string unavailable, string invalid, Action<T, string> result)
        where T : class
    {
        using (var request = UnityWebRequest.Get(url))
        {
            request.timeout = TimeoutSeconds;
            request.redirectLimit = Redirects;
            request.SetRequestHeader("Accept", "application/json");
            var operation = request.SendWebRequest();
            while (!operation.isDone)
            {
                if (request.downloadedBytes > LargestResponse)
                {
                    request.Abort();
                    break;
                }
                yield return null;
            }
            if (request.result != UnityWebRequest.Result.Success || request.downloadedBytes > LargestResponse)
            {
                result(null, unavailable);
                yield break;
            }
            T data = null;
            string error = null;
            try { data = parse(request.downloadHandler.text); }
            catch (Exception) { error = invalid; }
            result(data, error);
        }
    }
}
