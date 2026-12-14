using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class HudView
{
    public static void Fill(RectTransform bar, float share)
    {
        if (bar == null) return;
        var end = new Vector2(Mathf.Clamp01(share), 1f);
        if (bar.anchorMin == Vector2.zero && bar.anchorMax == end &&
            bar.offsetMin == Vector2.zero && bar.offsetMax == Vector2.zero) return;
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = end;
        bar.offsetMin = bar.offsetMax = Vector2.zero;
    }

    public static void Write(TMP_Text label, string text)
    {
        if (label != null && label.text != text) GameLanguage.SetLiteral(label, text);
    }

    public static float FitLines(TMP_Text label, LayoutElement box, float line)
    {
        int breaks = label.text.Split('\n').Length - 1;
        float advance = breaks > 0 ? label.GetPreferredValues("A\nA").y - label.GetPreferredValues("A").y : 0f;
        return box.minHeight = box.preferredHeight = line + breaks * advance;
    }
}
