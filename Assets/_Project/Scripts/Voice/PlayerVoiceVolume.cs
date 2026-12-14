using System.Collections.Generic;
using UnityEngine;

public static class PlayerVoiceVolume
{
    public const float Loudest = 2f;

    private static readonly Dictionary<string, float> levels = new Dictionary<string, float>();
    private static readonly HashSet<string> silenced = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        levels.Clear();
        silenced.Clear();
    }

    public static float Level(string player) => !string.IsNullOrEmpty(player) && levels.TryGetValue(player, out float level) ? level : 1f;

    public static bool Muted(string player) => !string.IsNullOrEmpty(player) && silenced.Contains(player);

    public static float Gain(string player) => Muted(player) ? 0f : Level(player);

    public static void SetLevel(string player, float level)
    {
        if (!string.IsNullOrEmpty(player)) levels[player] = Mathf.Clamp(level, 0f, Loudest);
    }

    public static void SetMuted(string player, bool muted)
    {
        if (string.IsNullOrEmpty(player)) return;
        if (muted) silenced.Add(player);
        else silenced.Remove(player);
    }
}
