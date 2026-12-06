using System.Collections.Generic;
using UnityEngine;

/// <summary>Retargets the previous generic rig clips onto the pig proportions; standalone previews use a procedural idle.</summary>
[DisallowMultipleComponent, DefaultExecutionOrder(120)]
public sealed class PigMotion : MonoBehaviour
{
    private readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
    private readonly Dictionary<Transform, Pose> rest = new Dictionary<Transform, Pose>();
    [SerializeField] private Animator legacyAnimator;
    private sealed class BoneLink { public Transform Source, Target; public Quaternion SourceRest, TargetRest; }
    private readonly List<BoneLink> links = new List<BoneLink>();
    public bool UsesLegacyClips => legacyAnimator != null && legacyAnimator.enabled && links.Count >= 13;
    public void BindLegacyAnimator(Animator value) => legacyAnimator = value;
    private GrayboxPlayerController motor;
    private NetworkPlayer network;
    private PlayerKnockdown knockdown;
    private Transform visual;
    private Vector3 basePosition, baseScale;
    private Transform leftFoot, rightFoot;
    private float standingFootHeight;
    private float phase, gait, torchWeight;
    private float squash, squashVelocity;
    private float runWeight, belly, bellyVelocity;
    private SkinnedMeshRenderer bellySkin;
    private int bellyCompress = -1, bellyRebound = -1;
    private readonly List<(SkinnedMeshRenderer skin, int compress, int rebound)> bellyClothing = new();
    public PigEmote ActiveEmote { get; private set; }
    public const float EmoteDuration = 3f;
    private float emoteStarted;
    public static bool CanEmote(PlayerAvatar player) => player != null && player.isActiveAndEnabled && CarryRules.FreeHands(player);
    public void PlayEmote(PigEmote kind)
    {
        if (kind < PigEmote.None || kind > PigEmote.Shrug) return;
        ActiveEmote = kind; emoteStarted = Time.time;
    }
    public void ApplyPreviewEmote(PigEmote kind, float age)
    {
        ActiveEmote = kind; emoteStarted = Time.time - Mathf.Max(0, age); ApplyEmote(0);
    }
    private void Gesture(string name, Vector3 angles, float weight)
    {
        if (bones.TryGetValue(name, out var bone))
            bone.localRotation = Quaternion.Slerp(bone.localRotation, rest[bone].rotation * Quaternion.Euler(angles), weight);
    }
    private void ApplyEmote(float speed)
    {
        float t = Time.time - emoteStarted;
        if (ActiveEmote == PigEmote.None) return;
        if (t >= EmoteDuration || speed > .3f || motor != null && !CanEmote(GetComponentInParent<PlayerAvatar>())) { ActiveEmote = PigEmote.None; return; }
        float w = Mathf.SmoothStep(0, 1, Mathf.Min(t / .18f, (EmoteDuration - t) / .35f));
        float beat = Mathf.Sin(t * 6);
        switch (ActiveEmote)
        {
            case PigEmote.Wave:
                Gesture("UpperArm_R", new Vector3(-35, 0, -105), w); Gesture("Forearm_R", new Vector3(0, 0, Mathf.Sin(t * 10) * 25), w); break;
            case PigEmote.Cheer:
                Gesture("UpperArm_L", new Vector3(-15, 0, 145), w); Gesture("UpperArm_R", new Vector3(-15, 0, -145), w);
                Gesture("Forearm_L", new Vector3(0, 0, beat * 18), w); Gesture("Forearm_R", new Vector3(0, 0, -beat * 18), w); Gesture("Head", new Vector3(-8, 0, 0), w); break;
            case PigEmote.Clap:
                float clap = Mathf.Sin(t * 12) * 24;
                Gesture("UpperArm_L", new Vector3(-55, 0, 35), w); Gesture("UpperArm_R", new Vector3(-55, 0, -35), w);
                Gesture("Forearm_L", new Vector3(-15, 0, -55 + clap), w); Gesture("Forearm_R", new Vector3(-15, 0, 55 - clap), w); break;
            case PigEmote.Dance:
                Gesture("Hips", new Vector3(0, beat * 10, beat * 10), w); Gesture("Spine", new Vector3(0, -beat * 10, -beat * 8), w);
                Gesture("UpperArm_L", new Vector3(-20, 0, 65 + beat * 25), w); Gesture("UpperArm_R", new Vector3(-20, 0, -65 - beat * 25), w);
                Gesture("Thigh_L", new Vector3(beat * 12, 0, 0), w); Gesture("Thigh_R", new Vector3(-beat * 12, 0, 0), w); break;
            case PigEmote.Laugh:
                Gesture("Spine", new Vector3(Mathf.Sin(t * 15) * 7, 0, 0), w); Gesture("Head", new Vector3(12 + Mathf.Sin(t * 15) * 8, 0, 0), w);
                Gesture("UpperArm_L", new Vector3(-40, 0, 40), w); Gesture("UpperArm_R", new Vector3(-40, 0, -40), w);
                Gesture("Forearm_L", new Vector3(-55, 0, 30), w); Gesture("Forearm_R", new Vector3(-55, 0, -30), w); break;
            case PigEmote.Shrug:
                Gesture("UpperArm_L", new Vector3(-15, 0, 65), w); Gesture("UpperArm_R", new Vector3(-15, 0, -65), w);
                Gesture("Forearm_L", new Vector3(-50, 0, 25), w); Gesture("Forearm_R", new Vector3(-50, 0, -25), w); Gesture("Head", new Vector3(0, 0, Mathf.Sin(t * 2) * 8), w); break;
        }
    }

    private void Awake()
    {
        visual = GetComponent<PigAppearance>().ModelRoot;
        motor = GetComponentInParent<GrayboxPlayerController>();
        network = GetComponentInParent<NetworkPlayer>();
        knockdown = GetComponentInParent<PlayerKnockdown>();
        basePosition = visual.localPosition; baseScale = visual.localScale;
        squash = motor != null ? motor.CrouchAmount : 0;
        foreach (Transform part in visual.GetComponentsInChildren<Transform>(true))
        {
            bones[part.name] = part;
            rest[part] = new Pose(part.localPosition, part.localRotation);
        }
        if (bones.TryGetValue("Body", out var body) && body.TryGetComponent(out bellySkin) && bellySkin.sharedMesh != null)
        {
            bellyCompress = bellySkin.sharedMesh.GetBlendShapeIndex("Run_Belly_Compress");
            bellyRebound = bellySkin.sharedMesh.GetBlendShapeIndex("Run_Belly_Rebound");
        }
        if (motor != null && bones.TryGetValue("Foot_L", out leftFoot) && bones.TryGetValue("Foot_R", out rightFoot))
            standingFootHeight = Mathf.Min(motor.transform.InverseTransformPoint(leftFoot.position).y,
                motor.transform.InverseTransformPoint(rightFoot.position).y);
        if (legacyAnimator != null && motor != null)
        {
            var source = new Dictionary<string, Transform>(System.StringComparer.OrdinalIgnoreCase);
            foreach (Transform t in legacyAnimator.GetComponentsInChildren<Transform>(true)) source[t.name] = t;
            string[] oldNames = { "pelvis", "spine_03", "head", "upperarm_l", "lowerarm_l", "hand_l", "upperarm_r", "lowerarm_r", "hand_r", "thigh_l", "calf_l", "foot_l", "thigh_r", "calf_r", "foot_r" };
            string[] newNames = { "Hips", "Spine", "Head", "UpperArm_L", "Forearm_L", "Hand_L", "UpperArm_R", "Forearm_R", "Hand_R", "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R" };
            for (int i = 0; i < oldNames.Length; i++)
                if (source.TryGetValue(oldNames[i], out Transform from) && bones.TryGetValue(newNames[i], out Transform to))
                    links.Add(new BoneLink { Source = from, Target = to, SourceRest = Quaternion.Inverse(motor.transform.rotation) * from.rotation, TargetRest = Quaternion.Inverse(motor.transform.rotation) * to.rotation });
        }
    }

    private void ApplyLegacyPose()
    {
        Quaternion basis = motor.transform.rotation;
        foreach (BoneLink link in links)
        {
            Quaternion source = Quaternion.Inverse(basis) * link.Source.rotation;
            link.Target.rotation = basis * source * Quaternion.Inverse(link.SourceRest) * link.TargetRest;
        }
    }

    private void LateUpdate()
    {
        if (knockdown != null && knockdown.IsDown)
        {
            ActiveEmote = PigEmote.None;
            ResetSprint();
            return;
        }
        bool local = network == null || network.IsOwner;
        float speed = motor == null ? 0 : local ? motor.MotionSpeed : network.MotionSpeed;
        bool grounded = motor == null || (local ? motor.Grounded : network.Grounded);
        float crouch = motor != null ? motor.CrouchAmount : 0;
        gait = Mathf.MoveTowards(gait, grounded ? Mathf.Clamp01(speed / 2.5f) : 0, Time.deltaTime * 6);
        phase += Time.deltaTime * (Mathf.Lerp(0, 13, Mathf.Clamp01(speed / 6)) + 3.5f * runWeight);
        float step = Mathf.Sin(phase) * gait;
        foreach (var pair in rest)
        { pair.Key.localPosition = pair.Value.position; pair.Key.localRotation = pair.Value.rotation; }
        visual.localPosition = basePosition + Vector3.up * (.008f * Mathf.Sin(Time.time * 2) +
            .018f * Mathf.Abs(Mathf.Cos(phase)) * gait);
        // Retarget rotations at the original scale, then squash the complete upright pose.
        visual.localScale = baseScale;
        if (UsesLegacyClips)
        {
            ApplyLegacyPose();
            // Keep the supporting foot at the model pivot while changing stance.
            if (crouch > 0 && leftFoot != null && rightFoot != null)
            {
                float footHeight = Mathf.Min(motor.transform.InverseTransformPoint(leftFoot.position).y,
                    motor.transform.InverseTransformPoint(rightFoot.position).y);
                visual.position += motor.transform.TransformVector(Vector3.up * (standingFootHeight - footHeight) * crouch);
            }
        }
        else
        {
            Swing("Thigh_L", step * 25); Swing("Thigh_R", -step * 25);
            Swing("Shin_L", Mathf.Max(0, -step) * 18); Swing("Shin_R", Mathf.Max(0, step) * 18);
            Swing("UpperArm_L", -step * 18); Swing("UpperArm_R", step * 18);
            if (!grounded) { Swing("Thigh_L", -18); Swing("Thigh_R", -18); Swing("Forearm_R", -18); }
        }
        float pitch = network != null && !local ? network.ViewPitch :
            motor != null && Camera.main != null ? Mathf.DeltaAngle(0, Camera.main.transform.eulerAngles.x) : 0;
        float headPitch = Mathf.Clamp(pitch, -35, 35) * .22f;
        if (UsesLegacyClips && bones.TryGetValue("Head", out Transform head))
            head.rotation = Quaternion.AngleAxis(headPitch, visual.right) * head.rotation;
        else Swing("Head", headPitch);
        bool lit = !local && network.FlashlightOn;
        torchWeight = Mathf.MoveTowards(torchWeight, lit ? 1 : 0, Time.deltaTime * 5);
        if (!UsesLegacyClips)
        {
            Swing("UpperArm_L", -step * 18 * (1 - torchWeight) - 65 * torchWeight);
            Swing("Forearm_L", -20 * torchWeight);
        }
        ApplySprint(grounded && crouch < .15f && motor != null ? motor.SprintAnimationWeight(speed) : 0f, lit);
        UpdateSquash(crouch, Time.deltaTime);
        float height = 1 - squash * (squash >= 0 ? .42f : .75f);
        visual.localScale = Vector3.Scale(baseScale, new Vector3(1 + squash * .40f, height, 1 + squash * .28f));
        if (GetComponentInParent<PlayerMonkeyCarry>()?.Held != null)
        {
            Gesture("UpperArm_R", new Vector3(-70, 0, -20), 1);
            Gesture("Forearm_R", new Vector3(-30, 0, 0), 1);
        }
        ApplyEmote(speed);
    }

    public void ResetPose()
    {
        ActiveEmote = PigEmote.None;
        foreach (var pair in rest)
            pair.Key.SetLocalPositionAndRotation(pair.Value.position, pair.Value.rotation);
        visual.localPosition = basePosition;
        visual.localScale = baseScale;
        squash = motor != null ? motor.CrouchAmount : 0;
        squashVelocity = 0;
        ResetSprint();
    }

    private void ApplySprint(float targetWeight, bool torchLit)
    {
        float dt = Time.deltaTime;
        runWeight = Mathf.MoveTowards(runWeight, targetWeight, dt * (targetWeight > runWeight ? 6f : 9f));
        float stride = phase * 2f;
        float drive = runWeight * (.54f * Mathf.Sin(stride - .74f) + .16f * Mathf.Sin(stride * 2f + .3f));
        StepSpring(ref belly, ref bellyVelocity, drive, 32f, 9.5f, dt);
        SetBellyWeights();
        if (runWeight <= .001f) return;

        if (bones.TryGetValue("Spine", out var spine) && bones.TryGetValue("Head", out var head))
        {
            Vector3 chest = head.position - spine.position;
            float clipPitch = Mathf.Atan2(Vector3.Dot(chest, visual.forward), Vector3.Dot(chest, visual.up)) * Mathf.Rad2Deg;
            float sprintPitch = -18f + 3f * Mathf.Sin(stride);
            spine.rotation = Quaternion.AngleAxis((sprintPitch - clipPitch) * runWeight, visual.right) * spine.rotation;
            head.rotation = Quaternion.AngleAxis(7f * runWeight, visual.right) * head.rotation;
        }

        if (!CarryRules.FreeHands(GetComponentInParent<PlayerAvatar>())) return;
        SweepRunArm("L", 1f, -phase, torchLit ? 0f : runWeight);
        SweepRunArm("R", -1f, -phase + Mathf.PI, runWeight);
    }

    private void SweepRunArm(string side, float sideSign, float beat, float weight)
    {
        if (weight <= .001f || !bones.TryGetValue("UpperArm_" + side, out var upper) ||
            !bones.TryGetValue("Forearm_" + side, out var forearm) ||
            !bones.TryGetValue("Hand_" + side, out var hand)) return;

        Vector3 outside = Vector3.Dot(upper.position - visual.position, visual.right) >= 0f
            ? visual.right : -visual.right;
        float flutter = Mathf.Sin(beat);
        AimAlongChild(upper, forearm, outside * (.42f + .08f * flutter)
            - visual.up * (.43f + .09f * Mathf.Cos(beat)) - visual.forward * .88f, weight);
        AimAlongChild(forearm, hand, outside * (.20f + .10f * Mathf.Sin(beat - .8f))
            - visual.up * (.24f + .15f * Mathf.Cos(beat - .8f)) - visual.forward, weight);
        hand.rotation = Quaternion.AngleAxis(13f * Mathf.Sin(beat - 1.35f) * sideSign * weight, visual.forward)
            * hand.rotation;
    }

    private static void AimAlongChild(Transform bone, Transform child, Vector3 direction, float weight)
    {
        Quaternion aimed = Quaternion.FromToRotation(child.position - bone.position, direction) * bone.rotation;
        bone.rotation = Quaternion.Slerp(bone.rotation, aimed, weight);
    }

    private void SetBellyWeights()
    {
        if (bellySkin == null) return;
        float compress = Mathf.Clamp01(belly) * 100f, rebound = Mathf.Clamp01(-belly) * 100f;
        if (bellyCompress >= 0) bellySkin.SetBlendShapeWeight(bellyCompress, compress);
        if (bellyRebound >= 0) bellySkin.SetBlendShapeWeight(bellyRebound, rebound);
        for (int i = bellyClothing.Count - 1; i >= 0; i--)
        {
            var clothing = bellyClothing[i];
            if (clothing.skin == null) { bellyClothing.RemoveAt(i); continue; }
            clothing.skin.SetBlendShapeWeight(clothing.compress, compress);
            clothing.skin.SetBlendShapeWeight(clothing.rebound, rebound);
        }
    }

    public void FollowBelly(SkinnedMeshRenderer garment)
    {
        var mesh = garment.sharedMesh;
        if (mesh == null) return;
        int compress = mesh.GetBlendShapeIndex("Run_Belly_Compress");
        int rebound = mesh.GetBlendShapeIndex("Run_Belly_Rebound");
        if (compress < 0 || rebound < 0) return;
        bellyClothing.Add((garment, compress, rebound));
        garment.SetBlendShapeWeight(compress, Mathf.Clamp01(belly) * 100f);
        garment.SetBlendShapeWeight(rebound, Mathf.Clamp01(-belly) * 100f);
    }

    private void ResetSprint()
    {
        runWeight = belly = bellyVelocity = 0f;
        SetBellyWeights();
    }

    private void UpdateSquash(float target, float deltaTime)
    {
        // A damped spring gives the pose a soft overshoot even at low frame rates.
        StepSpring(ref squash, ref squashVelocity, target, 22f, 8f, deltaTime);
        float bounded = Mathf.Clamp(squash, -.25f, 1.18f);
        if (bounded != squash) squashVelocity = 0;
        squash = bounded;
        if (Mathf.Abs(squash - target) < .001f && Mathf.Abs(squashVelocity) < .01f)
        { squash = target; squashVelocity = 0; }
    }

    private static void StepSpring(ref float value, ref float velocity, float target, float frequency, float damping, float deltaTime)
    {
        float omega = Mathf.Sqrt(frequency * frequency - damping * damping);
        float offset = value - target;
        float decay = Mathf.Exp(-damping * deltaTime);
        float sine = Mathf.Sin(omega * deltaTime), cosine = Mathf.Cos(omega * deltaTime);
        value = target + decay * (offset * cosine + (velocity + damping * offset) / omega * sine);
        velocity = decay * (velocity * cosine - (damping * velocity + frequency * frequency * offset) / omega * sine);
    }

    private void Swing(string name, float degrees)
    {
        if (!bones.TryGetValue(name, out Transform bone)) return;
        Quaternion neutral = bone.parent.rotation * rest[bone].rotation;
        bone.rotation = Quaternion.AngleAxis(degrees, visual.right) * neutral;
    }
}
