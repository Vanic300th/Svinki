using System;
using UnityEngine;

public enum ProjectSvinFill { None, Backwards, Forwards, Both }

[DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
public sealed class ProjectSvinMotion : MonoBehaviour
{
    public interface IKey { float At { get; } }
    [Serializable] public struct VectorKey : IKey { [Range(0, 1)] public float at; public Vector2 value; public float At => at; }
    [Serializable] public struct NumberKey : IKey { [Range(0, 1)] public float at; public float value; public float At => at; }

    [Header("Timing")]
    [SerializeField, Min(.01f)] private float duration = 1;
    [SerializeField, Tooltip("Seconds before the first cycle. A negative delay starts partway through the cycle.")] private float delay;
    [SerializeField, Min(0), Tooltip("How many cycles to play. 0 plays forever.")] private int repeats;
    [SerializeField, Tooltip("Every second cycle plays backwards.")] private bool alternate;
    [SerializeField, Tooltip("Backwards holds the first frame during the delay; Forwards holds the last frame after the end.")] private ProjectSvinFill fill;
    [SerializeField, Tooltip("Applied to every step between two keys.")] private ProjectSvinEasing easing;
    [SerializeField, Tooltip("Plays from the start each time the pointer enters this group and stops when it leaves. Leave empty to play whenever the object is shown.")] private ProjectSvinHoverGroup hover;

    [Header("Keys: changes to the pose set in the prefab")]
    [SerializeField, Tooltip("Offset of the position, in canvas units.")] private VectorKey[] move = new VectorKey[0];
    [SerializeField, Tooltip("Added rotation in degrees.")] private NumberKey[] turn = new NumberKey[0];
    [SerializeField, Tooltip("Multiplies the scale.")] private NumberKey[] scale = new NumberKey[0];
    [SerializeField, Tooltip("Multiplies the width and the height of the scale each on its own.")] private VectorKey[] stretch = new VectorKey[0];
    [SerializeField, Tooltip("Opacity of the CanvasGroup on this object.")] private NumberKey[] alpha = new NumberKey[0];
    [SerializeField, Tooltip("Brightness (0–1) of the picture and of what lies behind it, so half-transparent frames look as in the design. Zero keeps opacity as it is.")] private Vector2 tone;

    private RectTransform rect;
    private CanvasGroup group;
    private Vector2 restPosition;
    private Vector3 restScale = Vector3.one;
    private float restTurn, restAlpha = 1, started;
    private bool rested, playing, wasHovered;

    private void Awake() => Rest();

    private void Rest()
    {
        if (rested) return;
        rect = (RectTransform)transform;
        group = GetComponent<CanvasGroup>();
        restPosition = rect.anchoredPosition;
        restTurn = rect.localEulerAngles.z;
        restScale = rect.localScale;
        if (group != null) restAlpha = group.alpha;
        rested = true;
    }

    private void OnEnable()
    {
        Rest();
        wasHovered = false;
        playing = hover == null;
        started = Time.unscaledTime;
        Pose(Sample(0));
    }

    private void OnDisable()
    {
        if (rested) Pose(null);
    }

    private void LateUpdate()
    {
        if (hover != null)
        {
            bool hovered = hover.Hovered;
            if (hovered && !wasHovered) { started = Time.unscaledTime; playing = true; }
            if (!hovered) playing = false;
            wasHovered = hovered;
        }
        Pose(Sample(Time.unscaledTime - started));
    }

    private float? Sample(float elapsed)
    {
        if (!playing) return null;
        float local = elapsed - delay;
        bool holdsStart = fill == ProjectSvinFill.Backwards || fill == ProjectSvinFill.Both;
        bool holdsEnd = fill == ProjectSvinFill.Forwards || fill == ProjectSvinFill.Both;
        if (local < 0) return holdsStart ? 0 : (float?)null;
        if (repeats > 0 && local >= duration * repeats)
        {
            if (!holdsEnd) return null;
            return alternate && repeats % 2 == 0 ? 0 : 1;
        }
        float cycles = local / duration;
        int cycle = Mathf.FloorToInt(cycles);
        float progress = cycles - cycle;
        return alternate && cycle % 2 == 1 ? 1 - progress : progress;
    }

    private void Pose(float? progress)
    {
        bool live = progress.HasValue;
        float at = progress.GetValueOrDefault();
        if (move.Length > 0) rect.anchoredPosition = restPosition + (live ? Track(move, at, Vector2.zero) : Vector2.zero);
        if (turn.Length > 0) rect.localEulerAngles = new Vector3(0, 0, restTurn + (live ? Track(turn, at, 0) : 0));
        if (scale.Length > 0 || stretch.Length > 0)
        {
            float size = live && scale.Length > 0 ? Track(scale, at, 1) : 1;
            Vector2 shape = live && stretch.Length > 0 ? Track(stretch, at, Vector2.one) : Vector2.one;
            rect.localScale = Vector3.Scale(restScale * size, new Vector3(shape.x, shape.y, 1));
        }
        if (alpha.Length > 0 && group != null) group.alpha = live ? Compensate(Mathf.Clamp01(Track(alpha, at, 1)), tone) : restAlpha;
    }

    private Vector2 Track(VectorKey[] keys, float progress, Vector2 rest)
    {
        float local = Segment(keys, progress, out int start, out int end);
        Vector2 from = start >= 0 ? keys[start].value : rest;
        if (local < 0) return from;
        Vector2 to = end >= 0 ? keys[end].value : rest;
        return Vector2.LerpUnclamped(from, to, easing.Evaluate(local));
    }

    private float Track(NumberKey[] keys, float progress, float rest)
    {
        float local = Segment(keys, progress, out int start, out int end);
        float from = start >= 0 ? keys[start].value : rest;
        if (local < 0) return from;
        float to = end >= 0 ? keys[end].value : rest;
        return Mathf.LerpUnclamped(from, to, easing.Evaluate(local));
    }

    private static float Segment<T>(T[] keys, float progress, out int start, out int end) where T : struct, IKey
    {
        start = end = -1;
        float startAt = 0, endAt = 1;
        for (int i = 0; i < keys.Length; i++)
        {
            float at = keys[i].At;
            if (at <= progress) { if (start < 0 || at >= startAt) { start = i; startAt = at; } }
            else if (end < 0 || at < endAt) { end = i; endAt = at; }
        }
        if (start < 0) startAt = 0;
        if (end < 0)
        {
            if (start >= 0 && startAt >= 1) return -1;
            endAt = 1;
        }
        float span = endAt - startAt;
        return span > 0 ? Mathf.Clamp01((progress - startAt) / span) : 1;
    }

    public static float Compensate(float opacity, Vector2 tone)
    {
        if (tone == Vector2.zero) return opacity;
        float fore = Linear(tone.x), back = Linear(tone.y);
        if (Mathf.Abs(fore - back) < 1e-4f) return opacity;
        float blended = Linear(opacity * tone.x + (1 - opacity) * tone.y);
        return Mathf.Clamp01((blended - back) / (fore - back));
    }

    private static float Linear(float value) => value <= .04045f ? value / 12.92f : Mathf.Pow((value + .055f) / 1.055f, 2.4f);
}
