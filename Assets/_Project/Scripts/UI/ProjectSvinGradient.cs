using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent, RequireComponent(typeof(Graphic))]
public sealed class ProjectSvinGradient : BaseMeshEffect
{
    public enum Axis { Vertical, Horizontal }

    [SerializeField] private Axis axis;
    [SerializeField, Range(0, 1), Tooltip("Opacity at the top or at the left edge.")] private float start = 1f;
    [SerializeField, Range(0, 1), Tooltip("Opacity at the bottom or at the right edge.")] private float end;

    private static readonly List<UIVertex> Vertices = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper helper)
    {
        if (!IsActive() || helper.currentVertCount == 0) return;
        helper.GetUIVertexStream(Vertices);
        Rect rect = graphic.rectTransform.rect;
        for (int i = 0; i < Vertices.Count; i++)
        {
            UIVertex vertex = Vertices[i];
            float along = axis == Axis.Vertical
                ? (rect.yMax - vertex.position.y) / Mathf.Max(.001f, rect.height)
                : (vertex.position.x - rect.xMin) / Mathf.Max(.001f, rect.width);
            Color32 tint = vertex.color;
            tint.a = (byte)Mathf.RoundToInt(tint.a * Mathf.Lerp(start, end, Mathf.Clamp01(along)));
            vertex.color = tint;
            Vertices[i] = vertex;
        }
        helper.Clear();
        helper.AddUIVertexTriangleStream(Vertices);
    }
}
