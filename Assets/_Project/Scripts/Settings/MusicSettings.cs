using UnityEngine;

public static class MusicSettings
{
    private const string Key = "svinki.music.volume";
    private const string StreamerKey = "svinki.music.streamerSafe";
    private static bool? streamerSafe;
    public static float Volume => Mathf.Clamp01(PlayerPrefs.GetFloat(Key, 1));
    public static bool StreamerSafe => streamerSafe ??= PlayerPrefs.GetInt(StreamerKey, 0) == 1;
    public static void Set(float value)
    {
        PlayerPrefs.SetFloat(Key, Mathf.Clamp01(value));
        PlayerPrefs.Save();
    }
    public static void SetStreamerSafe(bool value)
    {
        streamerSafe = value;
        PlayerPrefs.SetInt(StreamerKey, value ? 1 : 0);
        PlayerPrefs.Save();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => streamerSafe = null;
}
