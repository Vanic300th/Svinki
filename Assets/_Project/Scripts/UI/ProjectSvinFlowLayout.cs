using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class ProjectSvinFlowLayout : LayoutGroup
{
    [SerializeField, Tooltip("Space between items in a row (x) and between rows (y).")] private Vector2 spacing;
    [SerializeField, Min(0), Tooltip("0 fills each row and wraps the rest to the next one. More places the items in a grid with this many columns spread across the whole width, row by row.")] private int columns;

    private readonly List<Vector4> places = new List<Vector4>();
    private readonly List<float> widths = new List<float>();
    private float contentHeight;

    private int Columns => Mathf.Max(1, Mathf.Min(columns, rectChildren.Count));

    public override void CalculateLayoutInputHorizontal()
    {
        base.CalculateLayoutInputHorizontal();
        float min = 0, preferred = 0;
        if (columns > 0)
        {
            ColumnWidths();
            foreach (float width in widths) preferred += width;
            preferred += spacing.x * Mathf.Max(0, widths.Count - 1);
            min = preferred;
        }
        else
        {
            for (int i = 0; i < rectChildren.Count; i++)
            {
                float width = LayoutUtility.GetPreferredSize(rectChildren[i], 0);
                min = Mathf.Max(min, width);
                preferred += width + (i > 0 ? spacing.x : 0);
            }
        }
        SetLayoutInputForAxis(min + padding.horizontal, float.PositiveInfinity, preferred + padding.horizontal, -1, 0);
    }

    public override void CalculateLayoutInputVertical()
    {
        Arrange();
        SetLayoutInputForAxis(contentHeight + padding.vertical, float.PositiveInfinity, contentHeight + padding.vertical, -1, 1);
    }

    public override void SetLayoutHorizontal()
    {
        Arrange();
        for (int i = 0; i < rectChildren.Count; i++) SetChildAlongAxis(rectChildren[i], 0, places[i].x, places[i].z);
    }

    public override void SetLayoutVertical()
    {
        Arrange();
        float top = GetStartOffset(1, contentHeight);
        for (int i = 0; i < rectChildren.Count; i++) SetChildAlongAxis(rectChildren[i], 1, top + places[i].y, places[i].w);
    }

    private void ColumnWidths()
    {
        widths.Clear();
        int count = Columns;
        for (int c = 0; c < count; c++) widths.Add(0);
        for (int i = 0; i < rectChildren.Count; i++)
            widths[i % count] = Mathf.Max(widths[i % count], LayoutUtility.GetPreferredSize(rectChildren[i], 0));
    }

    private void Arrange()
    {
        places.Clear();
        contentHeight = 0;
        int count = rectChildren.Count;
        if (count == 0) return;
        float room = rectTransform.rect.width - padding.horizontal;
        if (columns > 0) Grid(room); else Wrap(room);
    }

    private void Grid(float room)
    {
        ColumnWidths();
        int count = Columns;
        float used = 0;
        foreach (float width in widths) used += width;
        float gap = count > 1 ? Mathf.Max(spacing.x, (room - used) / (count - 1)) : 0;
        var lefts = new float[count];
        float x = padding.left;
        for (int c = 0; c < count; c++) { lefts[c] = x; x += widths[c] + gap; }
        float y = 0;
        for (int start = 0; start < rectChildren.Count; start += count)
        {
            int end = Mathf.Min(start + count, rectChildren.Count);
            float rowHeight = RowHeight(start, end);
            for (int i = start; i < end; i++)
            {
                float height = LayoutUtility.GetPreferredSize(rectChildren[i], 1);
                places.Add(new Vector4(lefts[i - start], y + (rowHeight - height) * .5f, LayoutUtility.GetPreferredSize(rectChildren[i], 0), height));
            }
            y += rowHeight + spacing.y;
        }
        contentHeight = Mathf.Max(0, y - spacing.y);
    }

    private void Wrap(float room)
    {
        float y = 0;
        int start = 0;
        while (start < rectChildren.Count)
        {
            int end = start;
            float rowWidth = 0;
            while (end < rectChildren.Count)
            {
                float width = LayoutUtility.GetPreferredSize(rectChildren[end], 0);
                float next = rowWidth + (end > start ? spacing.x : 0) + width;
                if (end > start && next > room + .01f) break;
                rowWidth = next;
                end++;
            }
            float rowHeight = RowHeight(start, end);
            float x = GetStartOffset(0, rowWidth);
            for (int i = start; i < end; i++)
            {
                float width = LayoutUtility.GetPreferredSize(rectChildren[i], 0);
                float height = LayoutUtility.GetPreferredSize(rectChildren[i], 1);
                places.Add(new Vector4(x, y + (rowHeight - height) * .5f, width, height));
                x += width + spacing.x;
            }
            y += rowHeight + spacing.y;
            start = end;
        }
        contentHeight = Mathf.Max(0, y - spacing.y);
    }

    private float RowHeight(int start, int end)
    {
        float height = 0;
        for (int i = start; i < end; i++) height = Mathf.Max(height, LayoutUtility.GetPreferredSize(rectChildren[i], 1));
        return height;
    }
}
