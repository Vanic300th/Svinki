using UnityEngine;

public static class ClockDial
{
    public static void Point(RectTransform hand, float progress)
    {
        if (hand != null) hand.localEulerAngles = new Vector3(0f, 0f, -360f * Mathf.Clamp01(progress));
    }
}
