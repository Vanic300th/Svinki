using System.Collections.Generic;
using UnityEngine;

/// <summary>Drives the sculpted eye lids, gaze and expressions on each modular face.</summary>
internal sealed class PigFaceMotion
{
    private static readonly string[] ShapeNames =
    {
        "Face_Lid_L_1", "Face_Lid_L_2", "Face_Lid_L_3",
        "Face_Lid_R_1", "Face_Lid_R_2", "Face_Lid_R_3",
        "Face_Look_L", "Face_Look_R", "Face_Look_Up", "Face_Look_Down",
        "Face_Brow_L_Up", "Face_Brow_L_Down", "Face_Brow_R_Up", "Face_Brow_R_Down",
        "Face_Smile", "Face_Concern", "Face_Recess_L", "Face_Recess_R"
    };

    private sealed class Binding
    {
        public readonly SkinnedMeshRenderer renderer;
        public readonly int shape, channel;
        public float applied = -1f;

        public Binding(SkinnedMeshRenderer renderer, int shape, int channel)
        {
            this.renderer = renderer;
            this.shape = shape;
            this.channel = channel;
        }
    }

    private readonly struct Expression
    {
        public readonly Vector2 gaze, lids, brows;
        public readonly float smile, concern;

        public Expression(Vector2 gaze, Vector2 lids, Vector2 brows, float smile, float concern = 0f)
        {
            this.gaze = gaze;
            this.lids = lids;
            this.brows = brows;
            this.smile = smile;
            this.concern = concern;
        }
    }

    private readonly List<Binding> bindings = new();
    private readonly float[] weights = new float[ShapeNames.Length];
    private readonly float seed;
    private Vector2 gaze, lids, brows;
    private float smile, concern;
    private float lastTime = float.NegativeInfinity, nextBlink, blinkStarted = float.NegativeInfinity;
    private int blinkNumber;

    public PigFaceMotion(Transform model, int instance)
    {
        seed = (instance & 1023) * .0173f;
        foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mesh = renderer.sharedMesh;
            if (mesh == null || mesh.blendShapeCount == 0) continue;
            for (int channel = 0; channel < ShapeNames.Length; channel++)
            {
                int index = mesh.GetBlendShapeIndex(ShapeNames[channel]);
                if (index >= 0) bindings.Add(new Binding(renderer, index, channel));
            }
        }
    }

    public void Apply(PigEmote emote, float age, float time, float dt, float turning, float effort, float fear = 0f)
    {
        if (bindings.Count == 0) return;
        if (float.IsNegativeInfinity(lastTime) || time < lastTime)
        {
            nextBlink = time + Mathf.Lerp(1.15f, 3.4f, Noise(seed + .92f));
            blinkStarted = float.NegativeInfinity;
        }
        lastTime = time;
        if (time >= nextBlink)
        {
            blinkStarted = time;
            nextBlink = time + Mathf.Lerp(2.2f, 5.3f, Noise(seed + ++blinkNumber * .73f));
        }

        float focus = (time + seed) * .53f;
        float glance = Mathf.Floor(focus);
        float shift = Mathf.SmoothStep(0f, 1f, (focus - glance) * 7f);
        Vector2 restingGaze = Vector2.Lerp(RestGaze(glance - 1f), RestGaze(glance), shift);
        restingGaze.x = Mathf.Clamp(restingGaze.x + turning * .32f, -.8f, .8f);
        var restingLids = new Vector2(.022f + effort * .14f, .028f + effort * .12f);
        Expression expression = ForEmote(emote, age);
        float strength = emote == PigEmote.None ? 0f : Mathf.SmoothStep(0f, 1f,
            Mathf.Min(age / .23f, (PigMotion.Duration(emote) - age) / .37f));
        float blend = 1f - Mathf.Exp(-Mathf.Max(0f, dt) * 17f);
        float scared = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fear)) * (1f - strength);
        float dart = Mathf.Floor((time + seed) * 2.7f);
        var scaredGaze = new Vector2((Noise(dart + seed) - .5f) * 1.15f, (Noise(dart + seed + 5.3f) - .5f) * .35f + .08f);
        gaze = Vector2.Lerp(gaze, Vector2.Lerp(Vector2.Lerp(restingGaze, expression.gaze, strength), scaredGaze, scared), blend);
        lids = Vector2.Lerp(lids, Vector2.Lerp(Vector2.Lerp(restingLids, expression.lids, strength), Vector2.zero, scared), blend);
        brows = Vector2.Lerp(brows, expression.brows * strength + new Vector2(.62f, .66f) * scared, blend);
        smile = Mathf.Lerp(smile, expression.smile * strength * (1f - scared), blend);
        concern = Mathf.Lerp(concern, Mathf.Lerp(expression.concern * strength, .86f, scared), blend);

        float elapsed = time - blinkStarted;
        float stagger = (blinkNumber & 1) == 0 ? .012f : -.012f;
        float closureLeft = Mathf.Max(lids.x, Blink(elapsed - Mathf.Max(0f, -stagger)));
        float closureRight = Mathf.Max(lids.y, Blink(elapsed - Mathf.Max(0f, stagger)));
        SetLid(0, closureLeft);
        SetLid(3, closureRight);
        weights[16] = Mathf.SmoothStep(0f, 1f, (closureLeft - .72f) / .22f);
        weights[17] = Mathf.SmoothStep(0f, 1f, (closureRight - .72f) / .22f);
        SetPair(6, -gaze.x);
        SetPair(8, gaze.y);
        SetPair(10, brows.x);
        SetPair(12, brows.y);
        weights[14] = smile;
        weights[15] = concern;
        WriteWeights();
    }

    public void Reset()
    {
        gaze = lids = brows = Vector2.zero;
        smile = concern = 0f;
        lastTime = float.NegativeInfinity;
        System.Array.Clear(weights, 0, weights.Length);
        WriteWeights();
    }

    private Vector2 RestGaze(float glance) => new Vector2(
        (Noise(glance + seed) - .5f) * .44f, (Noise(glance + seed + 17.4f) - .5f) * .24f);

    private static float Noise(float value) => Mathf.Repeat(Mathf.Sin(value * 73.841f + 6.29f) * 1589.729f, 1f);

    private static float Blink(float time)
    {
        if (time < 0f || time > .175f) return 0f;
        return time < .063f ? Mathf.SmoothStep(0f, 1f, time / .063f) :
            Mathf.SmoothStep(1f, 0f, (time - .063f) / .112f);
    }

    private static Expression ForEmote(PigEmote emote, float age)
    {
        float rhythm = Mathf.Sin(age * 8f);
        switch (emote)
        {
            case PigEmote.Wave:
                return new Expression(new Vector2(.61f, .36f), new Vector2(.07f, .06f),
                    new Vector2(.24f, .71f), .59f);
            case PigEmote.Cheer:
                return new Expression(new Vector2(.08f, .25f + .12f * rhythm), new Vector2(.19f, .21f),
                    new Vector2(.82f, .91f), 1.62f);
            case PigEmote.Clap:
                return new Expression(new Vector2(.04f, -.58f), new Vector2(.12f + .12f * Mathf.Abs(rhythm), .12f),
                    new Vector2(.38f, .48f), .57f);
            case PigEmote.Dance:
                return new Expression(new Vector2(.59f * rhythm, .13f * Mathf.Cos(age * 6f)),
                    new Vector2(.23f + .18f * rhythm, .23f - .18f * rhythm),
                    new Vector2(.31f + .38f * rhythm, .29f - .38f * rhythm), .73f);
            case PigEmote.Laugh:
                float laugh = .5f + .5f * Mathf.Sin(age * 11f);
                return new Expression(new Vector2(.06f * rhythm, .19f - .14f * laugh),
                    new Vector2(.64f + .24f * laugh, .66f + .22f * laugh),
                    new Vector2(.29f + .21f * laugh, .32f + .17f * laugh), .97f + .18f * laugh);
            case PigEmote.Shrug:
                return new Expression(new Vector2(-.66f, .36f), new Vector2(.31f, .12f),
                    new Vector2(.83f, -.42f), .12f, .46f);
            case PigEmote.Kneel:
                return new Expression(new Vector2(.12f * Mathf.Sin(age * 3f),
                    Mathf.Lerp(-.54f, .48f, Mathf.SmoothStep(0f, 1f, (age - .50f) * 1.45f))),
                    new Vector2(.22f, .24f), new Vector2(.70f, .61f), 0f, .61f);
            case PigEmote.LieBack:
                return new Expression(new Vector2(.16f * Mathf.Sin(age * 2f), .19f),
                    new Vector2(.48f, .51f), new Vector2(.05f, .13f), .50f);
            case PigEmote.Ball:
                return new Expression(new Vector2(.045f, -.27f), new Vector2(.32f, .29f),
                    new Vector2(-.49f, -.54f), .10f);
            default:
                return default;
        }
    }

    private void SetLid(int start, float amount)
    {
        float turn = Mathf.Clamp01(amount) * 3f;
        for (int i = 0; i < 3; i++)
            weights[start + i] = Mathf.Clamp01(1f - Mathf.Abs(turn - (i + 1f)));
    }

    private void SetPair(int start, float amount)
    {
        weights[start] = Mathf.Clamp01(amount);
        weights[start + 1] = Mathf.Clamp01(-amount);
    }

    private void WriteWeights()
    {
        foreach (var binding in bindings)
        {
            if (binding.renderer == null || !binding.renderer.enabled || !binding.renderer.gameObject.activeInHierarchy) continue;
            float weight = weights[binding.channel] * 100f;
            if (Mathf.Abs(weight - binding.applied) < .045f) continue;
            binding.renderer.SetBlendShapeWeight(binding.shape, weight);
            binding.applied = weight;
        }
    }
}
