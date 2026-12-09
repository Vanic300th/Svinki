using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(TMP_Text))]
public sealed class ProjectSvinPrettyWrap : MonoBehaviour
{
    const char Space = ' ';
    const char Glue = ' ';
    const char Hyphen = '-';
    const char Break = '\n';
    const int TailLines = 4;
    const float ShortLastLine = 1f / 3;
    const float ShortLastLineWeight = 4;
    const float Slack = .05f;

    struct Piece
    {
        public int start, cut, line;
        public float width, gap;
        public bool spaced;
    }

    readonly List<Piece> pieces = new List<Piece>();
    TMP_Text label;
    string source, shown;
    bool stale = true;

    TMP_Text Label => label != null ? label : label = GetComponent<TMP_Text>();

    void OnRectTransformDimensionsChange() => stale = true;

    void LateUpdate()
    {
        if (stale || Label.text != shown) Settle();
    }

    public void Settle()
    {
        stale = false;
        if (Label.text != shown) source = label.text;
        shown = Wrap(source);
        label.text = shown;
    }

    string Wrap(string text)
    {
        if (string.IsNullOrEmpty(text) || label.textWrappingMode != TextWrappingModes.Normal || label.enableAutoSizing) return text;
        if (text.IndexOf(Break) >= 0 || (label.richText && text.IndexOf('<') >= 0)) return text;
        string glued = GlueShortWords(text);
        label.text = glued;
        label.ForceMeshUpdate(true, true);
        int lines = label.textInfo.lineCount;
        float width = label.rectTransform.rect.width - label.margin.x - label.margin.z;
        if (lines < 2 || !Measure(glued, label.textInfo)) return glued;
        string arranged = Arrange(glued, lines, width);
        if (arranged == glued) return glued;
        label.text = arranged;
        label.ForceMeshUpdate(true, true);
        return label.textInfo.lineCount == lines ? arranged : glued;
    }

    static string GlueShortWords(string text)
    {
        var characters = text.ToCharArray();
        for (int i = 1; i < characters.Length; i++)
            if (characters[i] == Space && Binds(characters[i - 1]) && (i == 1 || IsGap(characters[i - 2])))
                characters[i] = Glue;
        return new string(characters);
    }

    static bool Binds(char character) => char.IsDigit(character) || (char.IsLetter(character) && character >= 'Ѐ' && character <= 'ӿ');

    static bool IsGap(char character) => character == Space || character == Glue;

    bool Measure(string text, TMP_TextInfo info)
    {
        pieces.Clear();
        var at = new int[text.Length];
        for (int i = 0; i < at.Length; i++) at[i] = -1;
        for (int k = 0; k < info.characterCount; k++)
        {
            int index = info.characterInfo[k].index;
            if (index >= 0 && index < at.Length) at[index] = k;
        }
        int start = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            bool end = i == text.Length;
            if (!end && text[i] != Space && text[i] != Hyphen) continue;
            bool spaced = !end && text[i] == Space;
            int last = spaced || end ? i - 1 : i;
            if (last < start || at[start] < 0 || at[last] < 0) return false;
            var head = info.characterInfo[at[start]];
            var tail = info.characterInfo[at[last]];
            if (head.lineNumber != tail.lineNumber) return false;
            float gap = 0;
            if (spaced)
            {
                if (at[i] < 0) return false;
                var space = info.characterInfo[at[i]];
                gap = space.xAdvance - space.origin;
            }
            pieces.Add(new Piece { start = start, cut = i, line = head.lineNumber, width = tail.xAdvance - head.origin, gap = gap, spaced = spaced });
            start = i + 1;
        }
        return pieces.Count > 1;
    }

    float Span(int begin, int end)
    {
        float used = 0;
        for (int i = begin; i < end; i++) used += pieces[i].width + (i < end - 1 ? pieces[i].gap : 0);
        return used;
    }

    string Arrange(string text, int lines, float width)
    {
        int ending = pieces.Count - 1;
        while (ending > 0 && pieces[ending - 1].line == lines - 1) ending--;
        if (Span(ending, pieces.Count) >= width * ShortLastLine) return text;
        int tail = Mathf.Min(lines, TailLines);
        int first = 0;
        while (first < pieces.Count && pieces[first].line < lines - tail) first++;
        int span = pieces.Count - first;
        if (span < tail) return text;
        var cost = new float[tail + 1, span + 1];
        var from = new int[tail + 1, span + 1];
        for (int k = 0; k <= tail; k++)
            for (int j = 0; j <= span; j++) cost[k, j] = float.PositiveInfinity;
        cost[0, 0] = 0;
        for (int k = 1; k <= tail; k++)
            for (int j = 1; j <= span; j++)
            {
                bool closing = j == span;
                if ((k == tail) != closing) continue;
                float used = 0;
                for (int i = j - 1; i >= 0; i--)
                {
                    var piece = pieces[first + i];
                    used += piece.width + (i < j - 1 ? piece.gap : 0);
                    if (used > width - Slack) break;
                    if (float.IsPositiveInfinity(cost[k - 1, i])) continue;
                    float score = cost[k - 1, i] + (closing ? ShortPenalty(used, width) : Square(width - used));
                    if (score < cost[k, j]) { cost[k, j] = score; from[k, j] = i; }
                }
            }
        if (float.IsPositiveInfinity(cost[tail, span])) return text;
        var builder = new StringBuilder(text);
        for (int k = tail, end = span; k > 1; k--)
        {
            int begin = from[k, end];
            var piece = pieces[first + begin - 1];
            if (piece.spaced) builder[piece.cut] = Break; else builder.Insert(piece.cut + 1, Break);
            end = begin;
        }
        return builder.ToString();
    }

    static float ShortPenalty(float used, float width) => ShortLastLineWeight * Square(Mathf.Max(0, width * ShortLastLine - used));

    static float Square(float value) => value * value;
}
