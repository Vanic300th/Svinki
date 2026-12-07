using System.Collections.Generic;
using UnityEngine;

/// <summary>Poses the pig rig directly, with planted hooves and room for the head and snout.</summary>
[DisallowMultipleComponent, DefaultExecutionOrder(120)]
public sealed class PigMotion : MonoBehaviour
{
    private sealed class Limb
    {
        public readonly Transform upper, lower, tip;
        public readonly Vector3 neutralTip, soleLocal;
        public float stance, release;
        public bool planted, spent;
        public Vector3 plant;
        public readonly Quaternion neutralRotation;
        public readonly float side;

        public Limb(Transform upper, Transform lower, Transform tip, Transform visual)
        {
            this.upper = upper;
            this.lower = lower;
            this.tip = tip;
            neutralTip = visual.InverseTransformPoint(tip.position);
            neutralRotation = Quaternion.Inverse(visual.rotation) * tip.rotation;
            side = Mathf.Sign(neutralTip.x);
            var sole = new Vector3(neutralTip.x, .006f, neutralTip.z + .052f);
            soleLocal = tip.InverseTransformPoint(visual.TransformPoint(sole));
        }
    }

    private readonly Dictionary<Transform, Pose> rest = new();
    private GrayboxPlayerController motor;
    private NetworkPlayer network;
    private PlayerAvatar avatar;
    private PlayerKnockdown knockdown;
    private PlayerPhotoCamera photo;
    private PlayerMonkeyCarry monkey;
    private Transform visual, hips, spine, head, leftEar, rightEar;
    private PigFaceMotion faceMotion;
    private Quaternion earFrame;
    private bool earFrameReady;
    private float earPitch, earPitchVelocity, earRoll, earRollVelocity, earSpeed;
    private Limb leftArm, rightArm, leftLeg, rightLeg;
    private Limb[] arms;
    private Quaternion headAxes;
    private Vector3 basePosition, baseScale, previousPosition, previousPosePosition;
    private Quaternion baseRotation;
    private Quaternion UprightRotation => visual.parent != null ? visual.parent.rotation * baseRotation : baseRotation;
    private Vector2 travel = Vector2.up;
    private float phase, gait, air, torchWeight, carryWeight;
    private float squash, squashVelocity, lastVertical;
    private float runWeight, belly, bellyVelocity;
    private SkinnedMeshRenderer bellySkin;
    private int bellyCompress = -1, bellyRebound = -1;
    private readonly List<(SkinnedMeshRenderer skin, int compress, int rebound)> bellyClothing = new();

    public bool HasPigRig => leftArm != null && rightArm != null && leftLeg != null && rightLeg != null && hips != null && spine != null && head != null;
    public PigEmote ActiveEmote { get; private set; }
    public const float EmoteDuration = 3f;
    private const float LieDownTime = .88f, SitUpTime = .82f;
    private float emoteStarted;
    private float kneeling, reclining;

    public static bool CanEmote(PlayerAvatar player) => player != null && player.isActiveAndEnabled && CarryRules.FreeHands(player);

    public void PlayEmote(PigEmote kind)
    {
        if (kind > PigEmote.LieBack || kind == PigEmote.Ball) return;
        if (kind == PigEmote.LieBack && ActiveEmote == kind) return;
        ActiveEmote = kind;
        emoteStarted = Time.time - (kind == PigEmote.LieBack ? reclining * LieDownTime : 0f);
    }

    private void Awake()
    {
        motor = GetComponentInParent<GrayboxPlayerController>();
        network = GetComponentInParent<NetworkPlayer>();
        avatar = GetComponentInParent<PlayerAvatar>();
        knockdown = GetComponentInParent<PlayerKnockdown>();
        photo = GetComponentInParent<PlayerPhotoCamera>();
        monkey = GetComponentInParent<PlayerMonkeyCarry>();
        visual = GetComponent<PigAppearance>().ModelRoot;
        if (visual == null) return;
        basePosition = visual.localPosition;
        baseRotation = visual.localRotation;
        baseScale = visual.localScale;
        previousPosition = previousPosePosition = transform.position;
        squash = motor != null ? motor.CrouchAmount : 0;

        var bones = new Dictionary<string, Transform>();
        foreach (var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.name == "Body") bellySkin = skin;
            foreach (Transform bone in skin.bones)
            {
                if (bone == null || !bones.TryAdd(bone.name, bone)) continue;
                rest[bone] = new Pose(bone.localPosition, bone.localRotation);
            }
        }
        bones.TryGetValue("Hips", out hips);
        bones.TryGetValue("Spine", out spine);
        bones.TryGetValue("Head", out head);
        bones.TryGetValue("EarHinge_L", out leftEar);
        bones.TryGetValue("EarHinge_R", out rightEar);
        faceMotion = new PigFaceMotion(visual, GetHashCode());
        leftArm = ReadLimb("UpperArm_L", "Forearm_L", "Hand_L");
        rightArm = ReadLimb("UpperArm_R", "Forearm_R", "Hand_R");
        arms = new[] { leftArm, rightArm };
        leftLeg = ReadLimb("Thigh_L", "Shin_L", "Foot_L");
        rightLeg = ReadLimb("Thigh_R", "Shin_R", "Foot_R");
        if (head != null) headAxes = Quaternion.Inverse(head.rotation) * visual.rotation;
        if (bellySkin != null && bellySkin.sharedMesh != null)
        {
            bellyCompress = bellySkin.sharedMesh.GetBlendShapeIndex("Run_Belly_Compress");
            bellyRebound = bellySkin.sharedMesh.GetBlendShapeIndex("Run_Belly_Rebound");
        }

        Limb ReadLimb(string upper, string lower, string tip) =>
            bones.TryGetValue(upper, out var a) && bones.TryGetValue(lower, out var b) && bones.TryGetValue(tip, out var c)
                ? new Limb(a, b, c, visual) : null;
    }

    private void LateUpdate()
    {
        if (!HasPigRig) return;
        Vector3 here = transform.position;
        Vector3 delta = here - previousPosition;
        previousPosition = here;
        if (knockdown != null && knockdown.IsDown)
        {
            ActiveEmote = PigEmote.None;
            kneeling = reclining = 0;
            earFrameReady = false;
            ResetFoot(leftLeg);
            ResetFoot(rightLeg);
            ResetSprint();
            return;
        }

        bool local = network == null || network.IsOwner;
        float speed = motor == null ? 0 : local ? motor.MotionSpeed : network.MotionSpeed;
        bool grounded = motor == null || (local ? motor.Grounded : network.Grounded);
        float vertical = motor == null ? 0 : local ? motor.VerticalVelocity : network.VerticalSpeed;
        float crouch = motor != null ? motor.CrouchAmount : 0;
        float sprint = grounded && crouch < .15f && motor != null ? motor.SprintAnimationWeight(speed) : 0;
        float pitch = !local ? network.ViewPitch : motor != null && Camera.main != null
            ? Mathf.DeltaAngle(0, Camera.main.transform.eulerAngles.x) : 0;
        bool free = avatar == null || CarryRules.FreeHands(avatar);
        bool torch = !local && network.FlashlightOn;
        bool camera = photo != null && photo.Equipped;
        bool oneHand = monkey != null && monkey.Held != null;
        if (!grounded || crouch > .2f || speed > .3f || !free) ActiveEmote = PigEmote.None;
        float age = Time.time - emoteStarted;
        if (age >= EmoteDuration) ActiveEmote = PigEmote.None;

        Vector3 direction = Quaternion.Inverse(UprightRotation) * delta;
        if (delta.sqrMagnitude > 1f || delta.sqrMagnitude < .0000001f) direction = Vector3.zero;
        float dt = Time.deltaTime;
        torchWeight = Mathf.MoveTowards(torchWeight, torch && free ? 1f : 0f, dt * 6f);
        carryWeight = Mathf.MoveTowards(carryWeight, free ? 0f : 1f, dt * 7f);
        RenderPose(speed, direction, crouch, grounded, vertical, sprint, pitch, camera, oneHand, ActiveEmote, age, dt, Time.time);
    }

    public void ApplyRunwayPose(float speed, Vector3 direction, float crouch, bool grounded, float vertical, PigEmote emote, float age,
        float deltaTime, float time)
    {
        if (!HasPigRig) return;
        if (!grounded || crouch > .2f || speed > .3f || age >= EmoteDuration) emote = PigEmote.None;
        RenderPose(speed, Quaternion.Inverse(UprightRotation) * direction, crouch, grounded, vertical,
            0, 0, false, false, emote, age, deltaTime, time);
    }

    private void RenderPose(float speed, Vector3 direction, float crouch, bool grounded, float vertical, float sprint, float pitch,
        bool camera, bool oneHand, PigEmote emote, float age, float dt, float time)
    {
        Vector3 displacement = transform.position - previousPosePosition;
        previousPosePosition = transform.position;
        bool plantedGait = grounded && emote == PigEmote.None && kneeling < .04f && reclining < .04f &&
            speed > .17f && displacement.sqrMagnitude < 1f && air < .14f;
        RestoreRig();
        var heading = new Vector2(direction.x, direction.z);
        if (heading.sqrMagnitude > .0000001f)
            travel = Vector2.Lerp(travel, heading.normalized, 1f - Mathf.Exp(-dt * 13f));
        Vector3 along = new Vector3(travel.x, 0, travel.y);
        float walk = grounded ? Mathf.InverseLerp(.08f, 3f, speed) : 0f;
        gait = Mathf.MoveTowards(gait, walk, dt * 6f);
        runWeight = Mathf.MoveTowards(runWeight, sprint, dt * 7f);
        air = Mathf.MoveTowards(air, grounded ? 0f : 1f, dt * 12f);
        phase = Mathf.Repeat(phase + dt * Mathf.Lerp(4.5f, 14.5f, Mathf.InverseLerp(0, 10, speed)) * gait, 2f * Mathf.PI);
        float swing = Mathf.Sin(phase), contact = Mathf.Cos(2f * phase);
        float breath = Mathf.Sin(time * 2.6f);
        if (grounded && lastVertical < -2.7f && squash < crouch + .16f)
            squashVelocity += Mathf.Min(4.5f, -lastVertical * .4f);
        lastVertical = grounded ? 0 : vertical;
        UpdateSquash(crouch, dt);
        float settle = .5f + .5f * contact;
        float load = (.023f + .008f * runWeight + .020f * settle) * gait;
        MoveHips(new Vector3(leftLeg.side * (.025f - .011f * runWeight) * swing * gait, -.004f - load + .004f * breath * (1f - gait),
            -.012f * runWeight));
        Rotate(hips, 2.3f * gait * along.z, 7f * swing * gait, 5f * swing * gait);
        Rotate(spine, Mathf.Lerp(4f * gait, -18f + 2.5f * contact, runWeight) + 10f * crouch + 1.5f * breath * (1f - gait),
            -10f * swing * gait, -6.5f * swing * gait);
        Rotate(head, Mathf.Clamp(pitch, -35f, 35f) * .22f - 3f * gait + 7f * runWeight, 3f * swing * gait, 3f * swing * gait);

        Step(leftLeg, phase / (2f * Mathf.PI), along, crouch, vertical);
        Step(rightLeg, phase / (2f * Mathf.PI) + .5f, along, crouch, vertical);
        float armCounterSwing = Mathf.Cos(phase - .23f);
        MoveArm(leftArm, -armCounterSwing, contact, along.z, crouch);
        MoveArm(rightArm, armCounterSwing, contact, along.z, crouch);
        PoseArmsForItems(camera, oneHand);

        if (emote == PigEmote.Kneel)
            kneeling = Mathf.SmoothStep(0f, 1f, age / .55f) * Mathf.SmoothStep(0f, 1f, (EmoteDuration - age) / .55f);
        else
            kneeling = Mathf.MoveTowards(kneeling, 0f, dt * 5f);
        if (emote == PigEmote.LieBack)
            reclining = Mathf.Clamp01(Mathf.Min(age / LieDownTime, (EmoteDuration - age) / SitUpTime));
        else
            reclining = Mathf.MoveTowards(reclining, 0f, dt * 3.2f);

        if (kneeling > 0f) Kneel(kneeling * (1f - reclining), age);
        if (reclining > 0f) LieBack(reclining, time);
        else if (emote != PigEmote.None && emote != PigEmote.Kneel && emote != PigEmote.Ball)
            Gesture(emote, age);

        KeepArmClear(leftArm);
        KeepArmClear(rightArm);
        float compression = squash * (1f - kneeling) * (1f - reclining);
        visual.localScale = Vector3.Scale(baseScale, new Vector3(1f + compression * .40f,
            1f - compression * (compression >= 0f ? .42f : .75f), 1f + compression * .28f));
        if (reclining > 0f) PlaceOnBack(reclining);
        RefineFootContact(leftLeg, plantedGait, dt);
        RefineFootContact(rightLeg, plantedGait, dt);
        MoveEars(speed, dt);
        faceMotion?.Apply(emote, age, time, dt, travel.x * gait, runWeight);
        float wobble = runWeight * (.54f * Mathf.Sin(2f * phase - .74f) + .16f * Mathf.Sin(4f * phase + .3f))
            + gait * (1f - runWeight) * .13f * Mathf.Sin(2f * phase - .9f);
        StepSpring(ref belly, ref bellyVelocity, wobble, 32f, 9.5f, dt);
        SetBellyWeights();
    }

    private void Step(Limb leg, float cycle, Vector3 along, float crouch, float vertical)
    {
        cycle = Mathf.Repeat(cycle, 1f);
        float stance = Mathf.Lerp(.64f, .52f, runWeight);
        float progress = leg.stance = Mathf.InverseLerp(0, stance, cycle);
        float arc = Mathf.InverseLerp(stance, 1f, cycle);
        float lift = Mathf.Sin(arc * Mathf.PI);
        float sweep = cycle < stance ? 1f - 2f * progress : Mathf.SmoothStep(-1f, 1f, arc);
        float stride = gait * Mathf.Lerp(.086f, .144f, runWeight) * (1f - crouch * .36f);
        Vector3 ankle = leg.neutralTip + (along * (sweep * stride));
        float pushOff = Mathf.SmoothStep(0f, 1f, (progress - .38f) / .62f) * (1f - arc);
        ankle.y += gait * (lift * Mathf.Lerp(.052f, .110f, runWeight) + .032f * pushOff);
        float airborne = Mathf.InverseLerp(-5f, 4f, vertical);
        Vector3 tucked = leg.neutralTip + new Vector3(leg.side * .036f, .032f + airborne * .064f, Mathf.Lerp(.060f, -.024f, airborne));
        ankle = Vector3.Lerp(ankle, tucked, air);
        BendTo(leg, ankle, Vector3.forward + Vector3.right * (leg.side * .13f));
        float roll = Mathf.Lerp(18f * pushOff - 25f * lift, -22f + 41f * airborne, air);
        leg.tip.rotation = Quaternion.AngleAxis(roll * Mathf.Max(gait, air), visual.right) * visual.rotation * leg.neutralRotation;
    }

    private void RefineFootContact(Limb leg, bool allowed, float dt)
    {
        if (!allowed)
        {
            ResetFoot(leg);
            return;
        }

        Vector3 sole = leg.tip.TransformPoint(leg.soleLocal);
        Vector3 upper = leg.upper.position;
        float reach = Vector3.Distance(upper, leg.lower.position) + Vector3.Distance(leg.lower.position, leg.tip.position);
        if (!leg.spent && !leg.planted && leg.stance < .40f && gait > .28f &&
            Vector3.Distance(upper, leg.tip.position) < reach - .010f)
        {
            leg.plant = sole;
            leg.planted = true;
        }

        if (leg.planted)
        {
            // Release before the short leg runs out of reach, then hand off to the swing arc.
            Vector3 anchoredTip = leg.tip.position + leg.plant - sole;
            if (leg.stance > .83f || Vector3.Distance(upper, anchoredTip) > reach - .008f)
            {
                leg.planted = false;
                leg.spent = true;
                leg.release = .073f;
            }
        }

        if (leg.planted || leg.release > 0f)
        {
            float hold = leg.planted ? 1f : Mathf.SmoothStep(0f, 1f, leg.release / .073f);
            Vector3 target = Vector3.Lerp(sole, leg.plant, hold);
            if (!leg.planted) target += visual.up * (.044f * Mathf.Sin(Mathf.PI * hold) * gait);
            Quaternion roll = leg.tip.rotation;
            Vector3 ankle = leg.tip.position + target - sole;
            BendTo(leg, visual.InverseTransformPoint(ankle), Vector3.forward + Vector3.right * (leg.side * .13f));
            leg.tip.rotation = roll;
            leg.release = Mathf.Max(0f, leg.release - dt);
        }

        if (leg.stance >= 1f && leg.release <= 0f) leg.spent = false;
    }

    private static void ResetFoot(Limb leg)
    {
        leg.spent = leg.planted = false;
        leg.release = 0f;
    }

    private void MoveEars(float speed, float dt)
    {
        if (leftEar == null || rightEar == null) return;
        Quaternion parent = head.rotation * headAxes;
        if (!earFrameReady || dt > .18f)
        {
            earFrameReady = true;
            earFrame = parent;
            earSpeed = speed;
        }
        earFrame = Quaternion.Slerp(earFrame, parent, 1f - Mathf.Exp(-dt * 13f));
        Vector3 lag = (Quaternion.Inverse(parent) * earFrame).eulerAngles;
        float acceleration = Mathf.Clamp((speed - earSpeed) / Mathf.Max(dt, .016f), -15f, 15f);
        earSpeed = speed;
        float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, lag.x), -14f, 14f) * .68f - .22f * acceleration +
            runWeight * (-3.4f + 2.9f * Mathf.Sin(2f * phase - .84f));
        float roll = Mathf.Clamp(Mathf.DeltaAngle(0f, lag.z), -12f, 12f) * .72f;
        StepSpring(ref earPitch, ref earPitchVelocity, pitch, 26f, 8f, dt);
        StepSpring(ref earRoll, ref earRollVelocity, roll, 23f, 8f, dt);
        float yaw = Mathf.Clamp(Mathf.DeltaAngle(0f, lag.y) * .42f, -7f, 7f);
        Rotate(leftEar, earPitch, yaw, earRoll + runWeight * (1.1f + 1.8f * Mathf.Sin(phase - .64f)));
        Rotate(rightEar, earPitch * .83f, yaw * .88f, earRoll - runWeight * (1.5f + 1.3f * Mathf.Sin(phase - 1.04f)));
    }

    private void BendTo(Limb limb, Vector3 target, Vector3 bend, float weight = 1f)
    {
        Vector3 first = limb.upper.position;
        Vector3 toTip = visual.TransformPoint(target) - first;
        float lengthA = Vector3.Distance(first, limb.lower.position);
        float lengthB = Vector3.Distance(limb.lower.position, limb.tip.position);
        float distance = Mathf.Clamp(toTip.magnitude, Mathf.Abs(lengthA - lengthB) + .001f, lengthA + lengthB - .001f);
        Vector3 axis = toTip.normalized;
        Vector3 pole = Vector3.ProjectOnPlane(visual.TransformDirection(bend), axis).normalized;
        float along = (lengthA * lengthA - lengthB * lengthB + distance * distance) / (2f * distance);
        Vector3 joint = first + axis * along + pole * Mathf.Sqrt(Mathf.Max(0f, lengthA * lengthA - along * along));
        Aim(limb.upper, limb.lower, joint - first, weight);
        Aim(limb.lower, limb.tip, first + axis * distance - limb.lower.position, weight);
    }

    private void MoveArm(Limb arm, float swing, float contact, float forward, float crouch)
    {
        float stride = swing * gait;
        float sweep = stride * Mathf.Lerp(.46f, .69f, Mathf.Abs(forward));
        Vector3 upper = new Vector3(.80f, -.56f + .09f * contact * gait, .12f + sweep);
        Vector3 lower = new Vector3(.74f, -.69f + .12f * stride, .22f + sweep * 1.4f);
        upper = Vector3.Lerp(upper, new Vector3(.51f, -.38f, -.89f + .12f * stride), runWeight);
        lower = Vector3.Lerp(lower, new Vector3(.35f, -.31f + .15f * stride, -.98f + .17f * contact), runWeight);
        upper.y += .14f * crouch;
        lower.y += .13f * crouch;
        upper = Vector3.Lerp(upper, new Vector3(.85f, -.34f, -.06f), air * .75f);
        lower = Vector3.Lerp(lower, new Vector3(.82f, -.41f, .44f), air * .75f);
        Arm(arm, upper, lower, 1f);
        Rotate(arm.tip, -8f * stride, 12f * arm.side * stride * runWeight, 8f * arm.side * stride);
    }

    private void PoseArmsForItems(bool camera, bool oneHand)
    {
        Arm(leftArm, new Vector3(.44f, -.63f, .67f), new Vector3(-.32f, .24f, .97f), torchWeight);
        if (carryWeight <= 0f) return;
        float lift = camera ? .26f : -.22f;
        if (!oneHand) Arm(leftArm, new Vector3(.60f, -.65f, .57f), new Vector3(-.32f, lift, 1f), carryWeight);
        Arm(rightArm, new Vector3(.60f, -.65f, .57f), new Vector3(-.32f, lift, 1f), carryWeight);
    }

    private void Gesture(PigEmote emote, float age)
    {
        float weight = Mathf.SmoothStep(0, 1, Mathf.Min(age / .23f, (EmoteDuration - age) / .38f));
        float beat = Mathf.Sin(age * 8f);
        switch (emote)
        {
            case PigEmote.Wave:
                Rotate(spine, -2f * weight, -6f * rightArm.side * weight, 5f * rightArm.side * weight);
                Rotate(head, 3f * weight, 7f * rightArm.side * weight, -4f * rightArm.side * weight);
                Arm(rightArm, new Vector3(.94f, .24f, .27f), new Vector3(.19f + beat * .33f, .91f, .37f), weight);
                Rotate(rightArm.tip, 6f * weight * beat, 0f, 15f * rightArm.side * weight * beat);
                break;
            case PigEmote.Cheer:
                float pump = Mathf.Sin(age * 10f);
                MoveHips(Vector3.up * (.014f + .012f * pump) * weight);
                Rotate(head, -9f * weight, 0f, 4f * beat * weight);
                foreach (Limb arm in arms)
                    Arm(arm, new Vector3(.82f, .46f - .17f * pump, .12f), new Vector3(.29f, .85f + .16f * pump, .37f), weight);
                break;
            case PigEmote.Clap:
                float open = .5f + .5f * Mathf.Cos(age * 12.5f);
                Rotate(spine, (5f + 3f * open) * weight, 0f, 0f);
                foreach (Limb arm in arms)
                {
                    arm.upper.position += visual.TransformVector(new Vector3(-arm.side * .030f, -.015f, .145f) * weight);
                    float reach = weight * Mathf.Lerp(.21f, .08f, open);
                    arm.lower.position += (arm.lower.position - arm.upper.position) * reach;
                    arm.tip.position += (arm.tip.position - arm.lower.position) * reach;
                    var palms = new Vector3(arm.side * Mathf.Lerp(.094f, .31f, open), Mathf.Lerp(1.098f, 1.035f, open), .588f);
                    BendTo(arm, palms, new Vector3(arm.side, -.19f, .05f), weight);
                }
                break;
            case PigEmote.Dance:
                MoveHips(new Vector3(.038f * beat, -.019f + .014f * Mathf.Cos(age * 16f), 0f) * weight);
                Rotate(hips, 0f, 15f * beat * weight, 7f * beat * weight);
                Rotate(spine, 2f * weight, -19f * beat * weight, -10f * beat * weight);
                Rotate(head, 4f * weight, 5f * beat * weight, 4f * beat * weight);
                DanceStep(leftLeg, beat, weight);
                DanceStep(rightLeg, -beat, weight);
                foreach (Limb arm in arms)
                    Arm(arm, new Vector3(.91f, -.19f + .35f * beat * arm.side, .23f),
                        new Vector3(.71f, .37f + .31f * beat * arm.side, .49f), weight);
                break;
            case PigEmote.Laugh:
                float shake = Mathf.Sin(age * 16f);
                Rotate(spine, (10f + 5f * shake) * weight, 0f, 2f * beat * weight);
                Rotate(head, (10f + 7f * shake) * weight, 0f, 0f);
                foreach (Limb arm in arms)
                    Arm(arm, new Vector3(.14f, -.79f, .61f), new Vector3(-.58f, -.24f, .77f), weight);
                break;
            case PigEmote.Shrug:
                Rotate(head, 2f * weight, 0f, 9f * weight);
                foreach (Limb arm in arms)
                    Arm(arm, new Vector3(.90f, -.12f, .33f), new Vector3(.78f, .39f, .30f), weight);
                break;
        }
    }

    private void DanceStep(Limb leg, float beat, float weight)
    {
        Vector3 ankle = visual.InverseTransformPoint(leg.tip.position);
        BendTo(leg, ankle + new Vector3(leg.side * .026f, Mathf.Max(0f, beat) * .042f, beat * .023f) * weight,
            Vector3.forward + Vector3.right * leg.side * .13f);
    }

    private void Kneel(float weight, float age)
    {
        MoveHips(new Vector3(0f, -.101f, -.042f) * weight);
        Rotate(hips, -5f * weight, 0f, 0f);
        Rotate(spine, (13f + 2.4f * Mathf.Sin(age * 3f)) * weight, 0f, 0f);
        Rotate(head, (15f + 4f * Mathf.Sin(age * 3f)) * weight, 0f, 0f);
        FoldLeg(leftLeg, weight);
        FoldLeg(rightLeg, weight);
        Arm(leftArm, new Vector3(.76f, -.59f, .34f), new Vector3(.46f, -.70f, .57f), weight);
        Arm(rightArm, new Vector3(.76f, -.59f, .34f), new Vector3(.46f, -.70f, .57f), weight);
    }

    private void LieBack(float progress, float time)
    {
        float seat = Mathf.SmoothStep(0f, 1f, (progress - .04f) / .49f);
        float restWeight = Mathf.SmoothStep(0f, 1f, (progress - .36f) / .57f);
        MoveHips(new Vector3(0f, -.104f * seat + .033f * restWeight, -.014f * seat));
        Rotate(spine, 9f * seat - 15f * restWeight, 0f, 0f);
        Rotate(head, (10f + 1.4f * Mathf.Sin(time * 2.8f)) * restWeight, 2.5f * restWeight, 0f);
        SetRestingLeg(leftLeg, seat, restWeight);
        SetRestingLeg(rightLeg, seat, restWeight);
        foreach (Limb arm in arms) SetRestingArm(arm, progress);
    }

    private void SetRestingLeg(Limb leg, float seat, float restWeight)
    {
        Vector3 ankle = visual.InverseTransformPoint(leg.tip.position);
        ankle = Vector3.Lerp(ankle, leg.neutralTip + new Vector3(leg.side * .036f, .080f, .018f), seat);
        bool bent = leg.side < 0f;
        var settledAnkle = new Vector3(leg.side * .108f, bent ? .039f : -.047f, bent ? .185f : .062f);
        ankle = Vector3.Lerp(ankle, leg.neutralTip + settledAnkle, restWeight);
        leg.upper.position += visual.TransformVector(new Vector3(leg.side * .044f, -.024f, .023f) * restWeight);
        BendTo(leg, ankle, Vector3.forward + Vector3.right * (leg.side * .45f));
        Rotate(leg.tip, -15f * restWeight, leg.side * 17f * restWeight, 0f);
    }

    private void SetRestingArm(Limb arm, float progress)
    {
        float open = Mathf.SmoothStep(0f, 1f, (progress - .10f) / .45f);
        float fold = Mathf.SmoothStep(0f, 1f, (progress - .32f) / .58f);
        Vector3 target = Vector3.Lerp(visual.InverseTransformPoint(arm.tip.position),
            new Vector3(arm.side * .728f, 1.04f, -.115f), open);
        Quaternion headFrame = head.rotation * headAxes;
        Vector3 nape = head.position + headFrame * new Vector3(arm.side * .309f, .222f, -.352f);
        target = Vector3.Lerp(target, visual.InverseTransformPoint(nape), fold);

        arm.upper.position += visual.TransformVector(new Vector3(arm.side * .016f, .090f, -.090f) * fold);
        arm.lower.position += (arm.lower.position - arm.upper.position) * (.17f * fold);
        arm.tip.position += (arm.tip.position - arm.lower.position) * (.20f * fold);
        BendTo(arm, target, new Vector3(arm.side, .27f, .26f));
        Rotate(arm.tip, -17f * fold, arm.side * 19f * fold, 0f);
    }

    private void PlaceOnBack(float progress)
    {
        float tilt = Mathf.SmoothStep(0f, 1f, (progress - .19f) / .78f);
        float pitch = 87f * tilt;
        float z = .88f * tilt;
        // Lift slightly as the legs fold, then follow the round back as it rolls onto the floor.
        float seatSupport = .043f * Mathf.SmoothStep(0f, 1f, (progress - .043f) / .173f) *
            Mathf.SmoothStep(1f, 0f, (progress - .247f) / .145f);
        float backSupport = Mathf.SmoothStep(0f, .473f, (progress - .391f) / .576f);
        float floor = seatSupport + backSupport;
        visual.SetLocalPositionAndRotation(basePosition + baseRotation * new Vector3(0f, floor, z),
            baseRotation * Quaternion.AngleAxis(-pitch, Vector3.right));
    }

    private void FoldLeg(Limb leg, float weight)
    {
        // The short thighs slide out of the low belly so the knees can take its weight.
        leg.upper.position += visual.TransformVector(new Vector3(leg.side * .041f, -.008f, .097f) * weight);
        Aim(leg.upper, leg.lower, visual.TransformDirection(new Vector3(leg.side * .41f, -.86f, .70f)), weight);
        Aim(leg.lower, leg.tip, visual.TransformDirection(new Vector3(leg.side * .53f, -.047f, -1f)), weight);
        leg.tip.position += visual.TransformVector(new Vector3(leg.side * .022f, -.003f, -.050f) * weight);
        var folded = Quaternion.AngleAxis(leg.side * 16f, visual.up) * Quaternion.AngleAxis(-64f, visual.right) *
            visual.rotation * leg.neutralRotation;
        leg.tip.rotation = Quaternion.Slerp(leg.tip.rotation, folded, weight);
    }

    private void Arm(Limb arm, Vector3 upper, Vector3 lower, float weight)
    {
        upper.x *= arm.side;
        lower.x *= arm.side;
        Aim(arm.upper, arm.lower, visual.TransformDirection(upper), weight);
        Aim(arm.lower, arm.tip, visual.TransformDirection(lower), weight);
    }

    private void KeepArmClear(Limb arm)
    {
        // Test the foreleg and the hoof, including the volume beyond its wrist pivot.
        Quaternion axes = Quaternion.Inverse(head.rotation * headAxes);
        Vector3 elbow = axes * (arm.lower.position - head.position);
        Vector3 wrist = axes * (arm.tip.position - head.position);
        Vector3 hoof = wrist + (wrist - elbow).normalized * .085f;
        if (HeadClearance(elbow) && HeadClearance(Vector3.Lerp(elbow, wrist, .5f)) &&
            HeadClearance(wrist) && HeadClearance(hoof)) return;
        Arm(arm, new Vector3(.94f, -.33f, .10f), new Vector3(.80f, -.56f, .26f), 1f);
    }

    private static bool HeadClearance(Vector3 point)
    {
        var head = new Vector3(point.x / .498f, (point.y - .319f) / .390f, (point.z - .039f) / .463f);
        var snout = new Vector3(point.x / .305f, (point.y - .188f) / .204f, (point.z - .544f) / .185f);
        return head.sqrMagnitude >= 1f && snout.sqrMagnitude >= 1f;
    }

    private static void Aim(Transform bone, Transform child, Vector3 direction, float weight)
    {
        if (weight <= 0f) return;
        var aimed = Quaternion.FromToRotation(child.position - bone.position, direction) * bone.rotation;
        bone.rotation = Quaternion.Slerp(bone.rotation, aimed, weight);
    }

    private void Rotate(Transform bone, float pitch, float yaw, float roll)
    {
        bone.rotation = Quaternion.AngleAxis(yaw, visual.up) * Quaternion.AngleAxis(roll, visual.forward) *
            Quaternion.AngleAxis(pitch, visual.right) * bone.rotation;
    }

    private void MoveHips(Vector3 delta) => hips.position += visual.TransformVector(delta);

    private void RestoreRig()
    {
        foreach (var pair in rest)
            pair.Key.SetLocalPositionAndRotation(pair.Value.position, pair.Value.rotation);
        visual.SetLocalPositionAndRotation(basePosition, baseRotation);
        visual.localScale = baseScale;
    }

    public void ResetPose()
    {
        ActiveEmote = PigEmote.None;
        if (!HasPigRig) return;
        RestoreRig();
        previousPosition = previousPosePosition = transform.position;
        earFrameReady = false;
        earPitch = earPitchVelocity = earRoll = earRollVelocity = 0f;
        ResetFoot(leftLeg);
        ResetFoot(rightLeg);
        faceMotion?.Reset();
        travel = Vector2.up;
        phase = gait = air = torchWeight = carryWeight = kneeling = reclining = lastVertical = 0f;
        squash = motor != null ? motor.CrouchAmount : 0;
        squashVelocity = 0;
        ResetSprint();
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

}
