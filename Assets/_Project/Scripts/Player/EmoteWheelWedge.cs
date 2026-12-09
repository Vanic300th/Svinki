using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class EmoteWheelWedge : MaskableGraphic
{
    private const int Rows = 4;

    [Tooltip("Place of this sector, clockwise from the top.")] public int Index;
    [Min(1), Tooltip("How many sectors share the wheel. One draws a whole ring or disc.")] public int Count = 6;
    [Tooltip("Inner and outer edge of the sector, in canvas units from the centre of the wheel. An inner edge of zero draws a disc.")] public Vector2 radius = new Vector2(106, 245);
    [Min(0), Tooltip("Width of the gap between neighbouring sectors, in canvas units. Stays the same from the inner to the outer edge.")] public float gap = 8;
    [Range(0, 1), Tooltip("How much darker the inner edge is than the outer edge.")] public float shading = .25f;
    [Min(0), Tooltip("Width of the soft border that smooths the edges, in canvas units.")] public float softness = 1;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float segment = 360f / Mathf.Max(1, Count);
        float middle = 90 - Index * segment;
        int steps = Mathf.Max(4, Mathf.CeilToInt(segment * .5f));
        float side = gap > 0 && Count > 1 ? softness : 0;
        float[] distances = { Mathf.Max(0, radius.x - softness), Mathf.Max(0, radius.x), radius.y, radius.y + softness };
        Color outer = color, inner = Color.Lerp(color, new Color(0, 0, 0, color.a), shading);
        int columns = steps + 3;
        for (int column = 0; column < columns; column++)
        {
            bool edge = column == 0 || column == columns - 1;
            float t = edge ? (column == 0 ? -1 : 1) : (float)(column - 1) / steps * 2 - 1;
            for (int row = 0; row < Rows; row++)
            {
                float distance = distances[row];
                float reach = segment * .5f - Margin(distance, segment) + (edge ? side / Mathf.Max(1, distance) * Mathf.Rad2Deg : 0);
                float angle = (middle + t * reach) * Mathf.Deg2Rad;
                Color tint = row < 2 ? inner : outer;
                if (row == 0 || row == Rows - 1 || edge && side > 0) tint.a = 0;
                mesh.AddVert(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance, tint, Vector2.zero);
            }
        }
        for (int column = 0; column < columns - 1; column++)
            for (int row = 0; row < Rows - 1; row++)
            {
                int a = column * Rows + row, b = a + Rows;
                mesh.AddTriangle(a, a + 1, b);
                mesh.AddTriangle(b, a + 1, b + 1);
            }
    }

    private float Margin(float distance, float segment) => Mathf.Min(gap * .5f / Mathf.Max(1, distance) * Mathf.Rad2Deg, segment * .45f);
}
