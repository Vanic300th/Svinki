using System;
using UnityEngine;

public static class LocalProfile
{
    public static string ArchiveId => StoredId("svinki.photos.profile." + Name("default"));

    public static string Name(string fallback)
    {
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "--profile");
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : fallback;
    }

    public static string StoredId(string key)
    {
        string id = PlayerPrefs.GetString(key, "");
        if (id.Length == 0)
        {
            id = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(key, id);
            PlayerPrefs.Save();
        }
        return id;
    }
}
