using UnityEngine;

public static class MusicFade
{
    public static float Step(float level, bool on, float seconds) =>
        Mathf.MoveTowards(level, on ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(.05f, seconds));

    public static float Volume(float baseVolume, float level) =>
        baseVolume * MusicSettings.Volume * level * level * (3f - 2f * level);
}
