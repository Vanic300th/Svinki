using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class ScreenView
{
    public static void Show(GameObject target, bool visible)
    {
        if (target != null && target.activeSelf != visible) target.SetActive(visible);
    }

    public static void Enable(Selectable control, bool live)
    {
        if (control != null && control.interactable != live) control.interactable = live;
    }

    public static void Literal(TMP_Text label, string value) => GameLanguage.SetLiteral(label, value ?? "");

    public static string Clock(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0) return "";
        int whole = (int)seconds;
        return whole / 60 + ":" + (whole % 60).ToString("00");
    }

    public static int Seconds(double value) => double.IsNaN(value) || double.IsInfinity(value) || value <= 0 ? 0 : (int)value;

    public static void Fill(RectTransform bar, double position, double duration)
    {
        double fraction = duration > 0 ? System.Math.Max(0, System.Math.Min(1, position / duration)) : 0;
        Show(bar.gameObject, fraction > 0);
        var anchor = new Vector2((float)fraction, 1);
        if (bar.anchorMax != anchor) bar.anchorMax = anchor;
    }
}
