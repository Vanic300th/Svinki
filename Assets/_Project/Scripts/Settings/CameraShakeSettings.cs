using UnityEngine;

public static class CameraShakeSettings
{
    private const string Key = "svinki.camera.shake";
    private static float? cached;
    public static float Strength => cached ??= Mathf.Clamp01(PlayerPrefs.GetFloat(Key, 1));
    public static void Set(float value)
    {
        cached = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(Key, cached.Value);
        PlayerPrefs.Save();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => cached = null;
}
