using System;
using UnityEngine;

public enum ProjectSvinEase { Linear, Ease, EaseIn, EaseOut, EaseInOut, Bezier, Steps }

[Serializable]
public struct ProjectSvinEasing
{
    public ProjectSvinEase kind;
    [Tooltip("Control points x1, y1, x2, y2 of a custom cubic Bézier, as in CSS cubic-bezier().")] public Vector4 bezier;
    [Tooltip("Number of jumps of a stepped curve, as in CSS steps().")] public int steps;

    public static ProjectSvinEasing Named(ProjectSvinEase kind) => new ProjectSvinEasing { kind = kind, steps = 1 };
    public static ProjectSvinEasing Bezier(float x1, float y1, float x2, float y2) =>
        new ProjectSvinEasing { kind = ProjectSvinEase.Bezier, bezier = new Vector4(x1, y1, x2, y2), steps = 1 };
    public static ProjectSvinEasing Stepped(int count) => new ProjectSvinEasing { kind = ProjectSvinEase.Steps, steps = count };

    public float Evaluate(float progress)
    {
        switch (kind)
        {
            case ProjectSvinEase.Ease: return Cubic(.25f, .1f, .25f, 1, progress);
            case ProjectSvinEase.EaseIn: return Cubic(.42f, 0, 1, 1, progress);
            case ProjectSvinEase.EaseOut: return Cubic(0, 0, .58f, 1, progress);
            case ProjectSvinEase.EaseInOut: return Cubic(.42f, 0, .58f, 1, progress);
            case ProjectSvinEase.Bezier: return Cubic(bezier.x, bezier.y, bezier.z, bezier.w, progress);
            case ProjectSvinEase.Steps:
                int count = Mathf.Max(1, steps);
                return progress >= 1 ? 1 : Mathf.Floor(Mathf.Max(0, progress) * count) / count;
            default: return progress;
        }
    }

    private static float Cubic(float x1, float y1, float x2, float y2, float x)
    {
        if (x <= 0) return 0;
        if (x >= 1) return 1;
        float t = x;
        for (int i = 0; i < 8; i++)
        {
            float error = Curve(x1, x2, t) - x;
            if (Mathf.Abs(error) < 1e-6f) return Curve(y1, y2, t);
            float slope = Slope(x1, x2, t);
            if (Mathf.Abs(slope) < 1e-6f) break;
            t -= error / slope;
        }
        float low = 0, high = 1;
        t = x;
        for (int i = 0; i < 30; i++)
        {
            float value = Curve(x1, x2, t);
            if (Mathf.Abs(value - x) < 1e-6f) break;
            if (value < x) low = t; else high = t;
            t = (low + high) * .5f;
        }
        return Curve(y1, y2, t);
    }

    private static float Curve(float a, float b, float t)
    {
        float u = 1 - t;
        return 3 * u * u * t * a + 3 * u * t * t * b + t * t * t;
    }

    private static float Slope(float a, float b, float t)
    {
        float u = 1 - t;
        return 3 * u * u * a + 6 * u * t * (b - a) + 3 * t * t * (1 - b);
    }
}
