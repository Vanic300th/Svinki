using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class HudPrompt : MonoBehaviour
{
    private const string KeyMark = " — ";
    private static readonly string[] NoteMarks = { " · ", " • " };

    [SerializeField, Tooltip("Key cap in front of the action. Hidden when the prompt starts without a key.")] private GameObject key;
    [SerializeField, Tooltip("Labels that write the key, one for each look. Each keeps the size it was made with for a key of up to three letters.")] private TMP_Text[] keyLabels = new TMP_Text[0];
    [SerializeField, Tooltip("The action, written large.")] private TMP_Text title;
    [SerializeField, Tooltip("Smaller line under the action. Hidden when the prompt has nothing more to say.")] private TMP_Text note;
    [SerializeField, Tooltip("Longest start of a prompt that still counts as a key, such as \"Space / Ctrl\".")] private int longestKey = 14;
    [SerializeField, Tooltip("Size of a longer key, such as \"Space / Ctrl\", as a share of a short one.")] private float longKeyShare = .65f;
    [SerializeField, Tooltip("Held down while the key is in use, such as while eating. Leave empty for a key that never looks pressed.")] private ProjectSvinHoverGroup press;

    private string shownSource, shownLanguage;
    private float[] keySizes;
    private LayoutElement noteBox;
    private float noteLine, noteHeight;

    public void Show(string source, bool pressed = false)
    {
        if (press != null) press.Hold(pressed);
        source ??= "";
        if (noteBox == null) note.TryGetComponent(out noteBox);
        if (source == shownSource && shownLanguage == GameLanguage.Code && NoteFits) return;
        shownSource = source; shownLanguage = GameLanguage.Code;
        Split(GameLanguage.Text(source), out string cap, out string action, out string detail);
        if (key.activeSelf != cap.Length > 0) key.SetActive(cap.Length > 0);
        keySizes ??= Array.ConvertAll(keyLabels, label => label != null ? label.fontSize : 0f);
        for (int i = 0; i < keyLabels.Length; i++)
        {
            if (keyLabels[i] == null) continue;
            keyLabels[i].text = cap;
            keyLabels[i].fontSize = cap.Length <= 3 ? keySizes[i] : keySizes[i] * longKeyShare;
        }
        title.text = action;
        note.text = detail;
        if (note.gameObject.activeSelf != detail.Length > 0) note.gameObject.SetActive(detail.Length > 0);
        FitNote();
    }

    private bool NoteFits => noteBox == null || noteBox.preferredHeight == noteHeight;

    private void FitNote()
    {
        if (noteBox == null) return;
        if (noteBox.preferredHeight != noteHeight) noteLine = noteBox.preferredHeight;
        noteHeight = HudView.FitLines(note, noteBox, noteLine);
    }

    private void Split(string text, out string cap, out string action, out string detail)
    {
        int lineBreak = text.IndexOf('\n');
        string first = lineBreak < 0 ? text : text.Substring(0, lineBreak);
        string below = lineBreak < 0 ? "" : text.Substring(lineBreak + 1);
        string heading = "";
        cap = TakeKey(ref first);
        if (cap.Length == 0 && below.Length > 0)
        {
            int nextBreak = below.IndexOf('\n');
            string second = nextBreak < 0 ? below : below.Substring(0, nextBreak);
            string secondCap = TakeKey(ref second);
            if (secondCap.Length > 0)
            {
                cap = secondCap;
                heading = first;
                first = second;
                below = nextBreak < 0 ? "" : below.Substring(nextBreak + 1);
            }
        }
        int mark = FirstNote(first, out int markLength);
        action = mark < 0 ? first : first.Substring(0, mark);
        string rest = mark < 0 ? "" : first.Substring(mark + markLength);
        detail = Join(heading, Join(rest, below));
        if (cap.Length > 0 && action.Length > 0) action = char.ToUpper(action[0]) + action.Substring(1);
    }

    private string TakeKey(ref string line)
    {
        int dash = line.IndexOf(KeyMark, StringComparison.Ordinal);
        if (dash <= 0 || dash > longestKey || !IsKey(line.Substring(0, dash))) return "";
        string cap = line.Substring(0, dash);
        line = line.Substring(dash + KeyMark.Length);
        return cap;
    }

    private static string Join(string above, string under) => above.Length > 0 && under.Length > 0 ? above + "\n" + under : above + under;

    private static bool IsKey(string text) => text.IndexOf(':') < 0 && text.IndexOf('·') < 0 && text.IndexOf('•') < 0;

    private static int FirstNote(string text, out int length)
    {
        int best = -1; length = 0;
        foreach (string mark in NoteMarks)
        {
            int at = text.IndexOf(mark, StringComparison.Ordinal);
            if (at > 0 && (best < 0 || at < best)) { best = at; length = mark.Length; }
        }
        return best;
    }
}
