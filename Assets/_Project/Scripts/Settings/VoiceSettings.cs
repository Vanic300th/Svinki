using UnityEngine;

public static class VoiceSettings
{
    private const string Key = "svinki.voice.activation";
    private static bool? activation;

    public static bool Activation => activation ??= PlayerPrefs.GetInt(Key, 0) == 1;

    public static void SetActivation(bool value)
    {
        activation = value;
        PlayerPrefs.SetInt(Key, value ? 1 : 0);
        PlayerPrefs.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => activation = null;
}
