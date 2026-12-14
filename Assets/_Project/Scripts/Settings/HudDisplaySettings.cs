using UnityEngine;

public static class HudDisplaySettings
{
    public const string MinimapKey = "svinki.hud.minimapScale";
    public const string PigKey = "svinki.hud.pigScale";
    public const string InterfaceKey = "svinki.hud.interfaceScale";
    public const float MinimumScale = .5f, MaximumScale = 1.4f;
    public const float InterfaceMinimum = .6f, InterfaceMaximum = 1.2f;
    private static float? minimap, pig, ui;
    public static float MinimapScale => minimap ??= Mathf.Clamp(PlayerPrefs.GetFloat(MinimapKey, .75f), MinimumScale, MaximumScale);
    public static float PigScale => pig ??= Mathf.Clamp(PlayerPrefs.GetFloat(PigKey, 1), MinimumScale, MaximumScale);
    public static float InterfaceScale => ui ??= Mathf.Clamp(PlayerPrefs.GetFloat(InterfaceKey, .8f), InterfaceMinimum, InterfaceMaximum);
    public static void SetMinimap(float value) => Save(ref minimap, MinimapKey, value, MinimumScale, MaximumScale);
    public static void SetPig(float value) => Save(ref pig, PigKey, value, MinimumScale, MaximumScale);
    public static void SetInterface(float value) => Save(ref ui, InterfaceKey, value, InterfaceMinimum, InterfaceMaximum);
    private static void Save(ref float? cache, string key, float value, float minimum, float maximum)
    {
        cache = Mathf.Clamp(value, minimum, maximum);
        PlayerPrefs.SetFloat(key, cache.Value); PlayerPrefs.Save();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { minimap = null; pig = null; ui = null; }
}
