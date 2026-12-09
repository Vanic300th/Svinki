using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
public sealed class ProjectSvinFit : MonoBehaviour
{
    [SerializeField, Tooltip("Free space kept on each side of the parent, in canvas units.")] private Vector2 margin;
    [SerializeField, Range(.25f, 1), Tooltip("The layout is never drawn smaller than this share of its authored size.")] private float smallest = .5f;
    [SerializeField, Tooltip("After scaling, widen the layout to the whole width of the parent, so items pinned to its sides stay at the screen edges. The authored width is then the narrowest width the layout fits without scaling.")] private bool fillWidth;

    private RectTransform own, frame;
    private Vector2 fitted, authored;

    private void OnEnable()
    {
        own = (RectTransform)transform;
        frame = transform.parent as RectTransform;
        if (authored == Vector2.zero) authored = own.rect.size;
        fitted = Vector2.zero;
        Fit();
    }

    private void LateUpdate() => Fit();

    private void Fit()
    {
        if (frame == null) return;
        Vector2 room = frame.rect.size;
        if (room == fitted) return;
        fitted = room;
        Vector2 space = room - margin * 2;
        float scale = Mathf.Max(smallest, Mathf.Min(1, space.x / Mathf.Max(1, authored.x), space.y / Mathf.Max(1, authored.y)));
        own.localScale = Vector3.one * scale;
        if (fillWidth) own.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(authored.x, space.x / scale));
    }
}
