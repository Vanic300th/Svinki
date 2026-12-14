using System;
using System.Collections.Generic;
using UnityEngine;

public static class FrameRateSettings
{
    private const string Key = "svinki.graphics.frameRate";
    public const int Unlimited = -1;
    private static readonly int[] Limits = { 30, 60, 90, 120, 144, Unlimited };
    public static IReadOnlyList<int> Options => Limits;
    private static int? selected;

    public static int Selected => selected ??= Validate(PlayerPrefs.GetInt(Key, Unlimited));

    private static int Validate(int value) => Array.IndexOf(Limits, value) >= 0 ? value : Unlimited;

    public static void Set(int value)
    {
        int next = Validate(value);
        if (next == Selected) return;
        selected = next;
        PlayerPrefs.SetInt(Key, next);
        PlayerPrefs.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => selected = null;
}
