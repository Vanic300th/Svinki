using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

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
    private PlayerBallForm ball;
    private PigCapture capture;
    private Quaternion earFrame;
    private bool earFrameReady;
    private float earPitch, earPitchVelocity, earRoll, earRollVelocity, earSpeed;
    private Limb leftArm, rightArm, leftLeg, rightLeg;
    private Limb[] arms, legs;
    private Quaternion headAxes, hipsAxes, spineAxes;
    private Vector3 hipsRest, spineRest;
    private Vector3 basePosition, baseScale, previousPosition, previousPosePosition;
    private Quaternion baseRotation;
    private Quaternion UprightRotation => visual.parent != null ? visual.parent.rotation * baseRotation : baseRotation;
    private Vector2 travel = Vector2.up;
    private float phase, gait, air, torchWeight, carryWeight;
    private float squash, squashVelocity, lastVertical;
    private float runWeight, belly, bellyVelocity, jiggle, jiggleVelocity, lurch, lurchVelocity;
    private float runPose, runPoseVelocity, airArms, airArmsVelocity, carryVelocity, torchVelocity, kneelVelocity, reclineVelocity;
    private float poseVertical, poseVerticalVelocity, emoteFade, fadingAge, gestureFade = 1f;
    private PigEmote fadingEmote;
    private SkinnedMeshRenderer bellySkin;
    private int bellyCompress = -1, bellyRebound = -1;
    private readonly List<(SkinnedMeshRenderer skin, int compress, int rebound)> bellyClothing = new();
    private static readonly PigAnimationSet.Life DefaultLife = new PigAnimationSet.Life();
    private PigClipLayer clipLayer;
    private float earFlapL, earFlapVelocityL, earFlapR, earFlapVelocityR, headNod, headNodVelocity, lean, leanVelocity;
    private float lifeSpeed, lifeHeight, lifeLift, lifeYaw, leftEarSide = -1f, rightEarSide = 1f;
    private bool lifeReady;
    private PigAnimationSet.Life Life => clipLayer != null && clipLayer.Animations != null ? clipLayer.Animations.life : DefaultLife;
    private float ArmTwistLimit => clipLayer != null && clipLayer.Animations != null ? clipLayer.Animations.armTwistLimit : 70f;
    private float Heft => motor != null ? Mathf.Clamp(motor.PigScale / StandardScale, .6f, 1.3f) : 1f;
    private const float StandardScale = .65f, BellyStretch = 1.7f;
    private static readonly Vector3 HeadCenter = new Vector3(0f, .319f, .039f);
    private static readonly Vector3 BellyCenter = new Vector3(0f, .6f, .1f), BellySize = new Vector3(.628f, .55f, .58f);
    private static readonly Vector3 ChestCenter = new Vector3(0f, 1f, .07f), ChestSize = new Vector3(.49f, .3f, .44f);
    private const float ArmThickness = .07f, BellyBulge = .065f;

    public bool HasPigRig => leftArm != null && rightArm != null && leftLeg != null && rightLeg != null && hips != null && spine != null && head != null;
    public Quaternion RestRotation(Transform bone) => bone != null && rest.TryGetValue(bone, out var pose) ? pose.rotation : bone != null ? bone.localRotation : Quaternion.identity;
    public PigEmote ActiveEmote { get; private set; }
    public const float EmoteDuration = 3f;
    private const float LieDownTime = 1.24f, SitUpTime = 1.02f;
    public static float Duration(PigEmote emote) => emote == PigEmote.LieBack ? 4.4f : emote == PigEmote.Clap ? 3.35f : EmoteDuration;
    public float ReclineAmount => reclining;
    public float StepPhase => phase;
    public float StepAmount => gait * (1f - air);
    public float RunAmount => runPose;
    public Vector3 ReclineCenter => visual != null ? visual.TransformPoint(new Vector3(0f, .84f, .04f)) : transform.position;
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
        ball = GetComponentInParent<PlayerBallForm>();
        capture = GetComponentInParent<PigCapture>();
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
        clipLayer = GetComponent<PigClipLayer>();
        if (leftEar != null) leftEarSide = Mathf.Sign(visual.InverseTransformPoint(leftEar.position).x);
        if (rightEar != null) rightEarSide = Mathf.Sign(visual.InverseTransformPoint(rightEar.position).x);
        faceMotion = new PigFaceMotion(visual, GetHashCode());
        leftArm = ReadLimb("UpperArm_L", "Forearm_L", "Hand_L");
        rightArm = ReadLimb("UpperArm_R", "Forearm_R", "Hand_R");
        arms = new[] { leftArm, rightArm };
        leftLeg = ReadLimb("Thigh_L", "Shin_L", "Foot_L");
        rightLeg = ReadLimb("Thigh_R", "Shin_R", "Foot_R");
        legs = new[] { leftLeg, rightLeg };
        if (head != null) headAxes = Quaternion.Inverse(head.rotation) * visual.rotation;
        if (hips != null)
        {
            hipsAxes = Quaternion.Inverse(hips.rotation) * visual.rotation;
            hipsRest = visual.InverseTransformPoint(hips.position);
        }
        if (spine != null)
        {
            spineAxes = Quaternion.Inverse(spine.rotation) * visual.rotation;
            spineRest = visual.InverseTransformPoint(spine.position);
        }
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
        if (capture != null && capture.IsHeld) return;
        if (knockdown != null && knockdown.IsDown)
        {
            ActiveEmote = PigEmote.None;
            kneeling = reclining = 0;
            earFrameReady = lifeReady = false;
            ResetFoot(leftLeg);
            ResetFoot(rightLeg);
            ResetSprint();
            return;
        }

        if (ball != null && ball.IsBall)
        {
            if (ball.FoldProgress < 1f) CurlForBall(ball.FoldProgress, Time.deltaTime);
            return;
        }

        bool local = network == null || network.IsOwner;
        float speed = motor == null ? 0 : local ? motor.MotionSpeed : network.MotionSpeed;
        bool grounded = motor == null || (local ? motor.Grounded : network.Grounded);
        float vertical = motor == null ? 0 : local ? motor.VerticalVelocity : network.VerticalSpeed;
        float crouch = motor != null ? motor.CrouchAmount : 0;
        float sprint = grounded && crouch < .15f && motor != null ? motor.SprintAnimationWeight(speed) : 0;
        float pitch = !local ? network.ViewPitch : Camera.main != null &&
            Camera.main.TryGetComponent<GrayboxFirstPersonCamera>(out var cameraView) ? cameraView.LookPitch : 0f;
        bool free = avatar == null || CarryRules.FreeHands(avatar);
        bool torch = !local && network.FlashlightOn;
        bool camera = photo != null && photo.Equipped;
        bool oneHand = monkey != null && monkey.Held != null;
        if (!grounded || crouch > .2f || speed > .3f || !free) ActiveEmote = PigEmote.None;
        float age = Time.time - emoteStarted;
        if (age >= Duration(ActiveEmote)) ActiveEmote = PigEmote.None;

        Vector3 direction = Quaternion.Inverse(UprightRotation) * delta;
        if (delta.sqrMagnitude > 1f || delta.sqrMagnitude < .0000001f) direction = Vector3.zero;
        float dt = Time.deltaTime;
        Release(ref torchWeight, ref torchVelocity, torch && free ? 1f : 0f, 6f, 1f, dt);
        Release(ref carryWeight, ref carryVelocity, free ? 0f : 1f, 7f, 1f, dt);
        RenderPose(speed, direction, crouch, grounded, vertical, sprint, pitch, camera, oneHand, ActiveEmote, age, dt, Time.time);
    }

    public void ApplyRunwayPose(float speed, Vector3 direction, float crouch, bool grounded, float vertical, PigEmote emote, float age,
        float deltaTime, float time)
    {
        if (!HasPigRig) return;
        if (!grounded || crouch > .2f || speed > .3f || age >= Duration(emote)) emote = PigEmote.None;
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
        Release(ref runPose, ref runPoseVelocity, runWeight, float.PositiveInfinity, 1f, dt);
        Release(ref airArms, ref airArmsVelocity, air, float.PositiveInfinity, 1f, dt);
        if (grounded) poseVertical = Mathf.SmoothDamp(poseVertical, 0f, ref poseVerticalVelocity, ReleaseSmoothing(1f), Mathf.Infinity, dt);
        else { poseVertical = vertical; poseVerticalVelocity = 0f; }
        phase = Mathf.Repeat(phase + dt * Mathf.Lerp(4.5f, 14.5f, Mathf.InverseLerp(0, 10, speed)) * gait, 2f * Mathf.PI);
        float swing = Mathf.Sin(phase), contact = Mathf.Cos(2f * phase);
        float breath = Mathf.Sin(time * 2.6f);
        var life = Life;
        float heft = Heft;
        float bellyAmount = life.bellyJiggle * heft;
        if (grounded && lastVertical < -2.7f && squash < crouch + .16f)
            squashVelocity += Mathf.Min(4.5f, -lastVertical * .4f);
        if (grounded && lastVertical < -1.5f)
            jiggleVelocity += Mathf.Min(-lastVertical, 12f) * 5f * bellyAmount;
        else if (!grounded && lastVertical == 0f && vertical > 1f)
            jiggleVelocity += Mathf.Min(vertical, 12f) * 2f * bellyAmount;
        lastVertical = grounded ? 0 : vertical;
        UpdateSquash(crouch, dt);
        float walking = gait * (1f - runPose);
        float waddle = life.waddle * heft * walking;
        float leanBack = life.runLeanBack * heft * runPose;
        float settle = .5f + .5f * contact;
        float load = (.023f + .008f * runPose + .020f * settle) * gait + .02f * waddle * settle;
        MoveHips(new Vector3(leftLeg.side * ((.025f - .011f * runPose) * gait + .04f * waddle) * swing,
            -.004f - load + .004f * breath * (1f - gait), -.012f * runPose + .03f * leanBack));
        Rotate(hips, 2.3f * gait * along.z - 4f * leanBack, 7f * swing * gait, (5f * gait + 10f * waddle) * swing);
        Rotate(spine, Mathf.Lerp(4f * gait, -18f + 2.5f * contact, runPose) - 9f * leanBack + 10f * crouch + 1.5f * breath * (1f - gait),
            -10f * swing * gait, (-6.5f * gait + 4.5f * waddle) * swing);
        Rotate(head, Mathf.Clamp(pitch, -35f, 35f) * .22f - 3f * gait + 7f * runPose - 15f * leanBack + 4f * leanBack * contact,
            3f * swing * gait, (3f * gait - 6f * waddle) * swing);

        Step(leftLeg, phase / (2f * Mathf.PI), along, crouch, vertical);
        Step(rightLeg, phase / (2f * Mathf.PI) + .5f, along, crouch, vertical);
        float armCounterSwing = Mathf.Cos(phase - .23f);
        MoveArm(leftArm, -armCounterSwing, contact, along.z, crouch);
        MoveArm(rightArm, armCounterSwing, contact, along.z, crouch);
        PoseArmsForItems(camera, oneHand);
        AddLife(speed, swing, poseVertical, emote, dt, time);

        if (emote == PigEmote.Kneel)
        {
            kneeling = Mathf.SmoothStep(0f, 1f, age / .55f) * Mathf.SmoothStep(0f, 1f, (EmoteDuration - age) / .55f);
            kneelVelocity = 0f;
        }
        else
            Release(ref kneeling, ref kneelVelocity, 0f, 0f, 1.2f, dt);
        if (emote == PigEmote.LieBack)
        {
            reclining = Mathf.Clamp01(Mathf.Min(age / LieDownTime, (Duration(emote) - age) / SitUpTime));
            reclineVelocity = 0f;
        }
        else
            Release(ref reclining, ref reclineVelocity, 0f, 0f, 1.5f, dt);

        if (emote != PigEmote.None)
        {
            fadingEmote = emote == PigEmote.Kneel || emote == PigEmote.LieBack || emote == PigEmote.Ball ? PigEmote.None : emote;
            fadingAge = age;
            emoteFade = 1f;
        }
        else if (emoteFade > 0f)
        {
            fadingAge += dt;
            emoteFade = Mathf.MoveTowards(emoteFade, 0f, dt / Mathf.Max(.05f, life.releaseTime));
        }

        PigEmote shown = emote != PigEmote.None ? emote : emoteFade > 0f ? fadingEmote : PigEmote.None;
        float shownAge = emote != PigEmote.None ? age : fadingAge;
        gestureFade = emote != PigEmote.None ? 1f : Mathf.SmoothStep(0f, 1f, emoteFade);
        if (kneeling > 0f) Kneel(kneeling * (1f - reclining), age);
        if (reclining > 0f) LieBack(reclining, time);
        else if (shown != PigEmote.None && shown != PigEmote.Kneel && shown != PigEmote.Ball)
            Gesture(shown, shownAge);

        KeepArmClear(leftArm, 1f);
        KeepArmClear(rightArm, 1f);
        float compression = squash * (1f - kneeling) * (1f - reclining);
        visual.localScale = Vector3.Scale(baseScale, new Vector3(1f + compression * .40f,
            1f - compression * (compression >= 0f ? .42f : .75f), 1f + compression * .28f));
        if (reclining > 0f) PlaceOnBack(reclining);
        else if (kneeling > 0f) visual.localPosition += baseRotation * Vector3.up * (.045f * kneeling);
        RefineFootContact(leftLeg, plantedGait, dt);
        RefineFootContact(rightLeg, plantedGait, dt);
        MoveEars(speed, dt);
        JiggleEars(vertical, dt);
        PoseEmoteEars(shown, shownAge);
        faceMotion?.Apply(emote, age, time, dt, travel.x * gait, runPose, clipLayer != null ? clipLayer.Fear : 0f);
        float wobble = runPose * (.54f * Mathf.Sin(2f * phase - .74f) + .16f * Mathf.Sin(4f * phase + .3f))
            + walking * (.13f + .2f * life.waddle * heft) * Mathf.Sin(2f * phase - .9f);
        StepSpring(ref belly, ref bellyVelocity, wobble, 32f, 9.5f, dt);
        StepSpring(ref jiggle, ref jiggleVelocity, -.45f * air * bellyAmount, 15f, 2.6f, dt);
        jiggle = Mathf.Clamp(jiggle, -BellyStretch, BellyStretch);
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
            runPose * (-3.4f - 14f * Life.runLeanBack + 2.9f * Mathf.Sin(2f * phase - .84f));
        float roll = Mathf.Clamp(Mathf.DeltaAngle(0f, lag.z), -12f, 12f) * .72f;
        StepSpring(ref earPitch, ref earPitchVelocity, pitch, 26f, 8f, dt);
        StepSpring(ref earRoll, ref earRollVelocity, roll, 23f, 8f, dt);
        float yaw = Mathf.Clamp(Mathf.DeltaAngle(0f, lag.y) * .42f, -7f, 7f);
        Rotate(leftEar, earPitch, yaw, earRoll + runPose * (1.1f + 1.8f * Mathf.Sin(phase - .64f)));
        Rotate(rightEar, earPitch * .83f, yaw * .88f, earRoll - runPose * (1.5f + 1.3f * Mathf.Sin(phase - 1.04f)));
    }

    private void AddLife(float speed, float swing, float vertical, PigEmote emote, float dt, float time)
    {
        var life = Life;
        float height = hips.position.y;
        float yaw = visual.eulerAngles.y;
        if (!lifeReady || dt <= 0f || dt > .1f || Mathf.Abs(height - lifeHeight) > .5f)
        {
            lifeReady = true;
            lifeHeight = height;
            lifeLift = 0f;
            lifeSpeed = speed;
            lifeYaw = yaw;
            return;
        }

        float lift = (height - lifeHeight) / dt;
        float kick = Mathf.Clamp(lift - lifeLift, -8f, 8f);
        float accel = Mathf.Clamp((speed - lifeSpeed) / dt, -14f, 14f);
        float drop = Mathf.Min(Mathf.Max(0f, lifeSpeed - speed), 12f);
        float heft = Heft;
        float turn = Mathf.Clamp(Mathf.DeltaAngle(lifeYaw, yaw) / dt, -360f, 360f);
        lifeHeight = height;
        lifeLift = lift;
        lifeSpeed = speed;
        lifeYaw = yaw;

        earFlapVelocityL -= kick * 260f * life.earBounce;
        earFlapVelocityR -= kick * 240f * life.earBounce;
        headNodVelocity += kick * 55f * life.headBob;
        StepSpring(ref headNod, ref headNodVelocity, 0f, 20f, 6f, dt);
        headNod = Mathf.Clamp(headNod, -14f, 14f);
        float braking = accel < 0f ? Mathf.Clamp01(1f - life.stopLurch) : 1f;
        StepSpring(ref lean, ref leanVelocity, accel * .9f * life.bodyLean * braking, 11f, 6f, dt);
        lean = Mathf.Clamp(lean, -10f, 10f);
        lurchVelocity += drop * 30f * life.stopLurch * heft * travel.y;
        jiggleVelocity += drop * .9f * life.bellyJiggle * heft;
        StepSpring(ref lurch, ref lurchVelocity, 0f, 7f, 2.6f, dt);
        lurch = Mathf.Clamp(lurch, -20f, 28f);

        float free = emote == PigEmote.None ? 1f : 0f;
        float bob = Mathf.Sin(2f * phase - 1.1f) * gait;
        Rotate(spine, (lean + lurch) * free, 0f, Mathf.Clamp(turn * .018f, -7f, 7f) * gait * life.bodyLean);
        Rotate(head, headNod - .3f * lurch * free + 2.2f * bob * (1f + runPose) * life.headBob,
            Mathf.Clamp(turn * .03f, -12f, 12f) * gait * life.headBob, -2.5f * swing * gait * life.headBob);

        float hands = (1f - carryWeight) * life.handFlop * gait * free;
        float flop = Mathf.Cos(phase - 1.35f);
        float leftHand = hands * (1f - torchWeight);
        Rotate(leftArm.tip, -14f * flop * leftHand, 0f, 6f * leftArm.side * flop * leftHand);
        Rotate(rightArm.tip, 14f * flop * hands, 0f, -6f * rightArm.side * flop * hands);

        float airy = airArms * life.airPose * (1f - carryWeight) * free;
        if (airy <= .01f) return;
        float rising = Mathf.Clamp01(vertical / 4f), falling = Mathf.Clamp01(-vertical / 6f);
        float flail = Mathf.Sin(time * 17f) * falling;
        float reach = airy * (.55f + .45f * Mathf.Max(rising, falling));
        Arm(rightArm, new Vector3(.78f, .30f + .25f * rising - .10f * falling, -.05f), new Vector3(.70f, .55f + .30f * flail, .05f), reach);
        Arm(leftArm, new Vector3(.78f, .30f + .25f * rising - .10f * falling, -.05f), new Vector3(.70f, .55f + .30f * flail, .05f), reach * (1f - torchWeight));
        Rotate(spine, (-7f * rising + 6f * falling) * airy, 0f, 0f);
        Rotate(head, (-9f * rising + 7f * falling) * airy, 0f, 0f);
    }

    private void JiggleEars(float vertical, float dt)
    {
        if (leftEar == null || rightEar == null || dt <= 0f) return;
        var life = Life;
        float walk = gait * (1f - runPose);
        float rest = life.earRunFlap * (runPose * 10f * Mathf.Sin(2f * phase - 1.4f) + walk * 4f * Mathf.Sin(2f * phase - 1.2f)) +
            air * Mathf.Clamp(-vertical * 5f, -28f, 34f) * life.earBounce;
        float frequency = Mathf.Max(5f, life.earSpringFrequency);
        float damping = Mathf.Clamp(life.earSpringDamping, .5f, frequency * .8f);
        StepSpring(ref earFlapL, ref earFlapVelocityL, rest, frequency, damping, dt);
        StepSpring(ref earFlapR, ref earFlapVelocityR, rest * .9f, frequency * 1.12f, damping * 1.1f, dt);
        ClampEar(ref earFlapL, ref earFlapVelocityL);
        ClampEar(ref earFlapR, ref earFlapVelocityR);
        float back = -runPose * 12f * life.earRunFlap;
        Rotate(leftEar, back, 0f, -leftEarSide * earFlapL);
        Rotate(rightEar, back * .9f, 0f, -rightEarSide * earFlapR);
    }

    private static void ClampEar(ref float flap, ref float velocity)
    {
        float bounded = Mathf.Clamp(flap, -50f, 40f);
        if (bounded == flap) return;
        flap = bounded;
        velocity *= -.3f;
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
        float fling = Life.runLeanBack;
        upper = Vector3.Lerp(upper, new Vector3(.51f + .12f * fling, -.38f + .16f * fling, -.89f + .12f * stride * (1f + fling)), runPose);
        lower = Vector3.Lerp(lower, new Vector3(.35f + .1f * fling, -.31f + .12f * fling + .15f * stride * (1f + fling), -.98f + .17f * contact), runPose);
        upper.y += .14f * crouch;
        lower.y += .13f * crouch;
        upper = Vector3.Lerp(upper, new Vector3(.85f, -.34f, -.06f), airArms * .75f);
        lower = Vector3.Lerp(lower, new Vector3(.82f, -.41f, .44f), airArms * .75f);
        Arm(arm, upper, lower, 1f);
        Rotate(arm.tip, -8f * stride, 12f * arm.side * stride * runPose, 8f * arm.side * stride);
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
        float weight = GestureWeight(emote, age);
        float beat = Mathf.Sin(age * 8f);
        switch (emote)
        {
            case PigEmote.Wave:
                ShiftStance(-rightArm.side * .024f, .012f, 4f * rightArm.side, weight);
                Rotate(spine, -2f * weight, -6f * rightArm.side * weight, 5f * rightArm.side * weight);
                Rotate(head, 3f * weight, 7f * rightArm.side * weight, -4f * rightArm.side * weight);
                Arm(rightArm, new Vector3(.94f, .24f, .27f), new Vector3(.19f + beat * .33f, .91f, .37f), weight);
                Rotate(rightArm.tip, 6f * weight * beat, 0f, 15f * rightArm.side * weight * beat);
                Arm(leftArm, new Vector3(.73f, -.69f, .16f), new Vector3(.47f, -.61f, .62f), weight * .6f);
                break;
            case PigEmote.Cheer:
                float pump = Mathf.Sin(age * 7.7f);
                ShiftStance(.024f * pump, .016f - .025f * pump, 5f * pump, weight);
                Rotate(spine, (-6f - 6f * pump) * weight, 5f * pump * weight, -4f * pump * weight);
                Rotate(head, (-4f - 4f * pump) * weight, -3f * pump * weight, 3f * beat * weight);
                foreach (Limb arm in arms)
                {
                    float lift = Mathf.Sin(age * 7.7f + arm.side * .36f);
                    Arm(arm, new Vector3(.88f, .46f + .25f * lift, .25f), new Vector3(.26f, .91f, .22f - .13f * lift), weight);
                    Rotate(arm.tip, -15f * lift * weight, -6f * arm.side * weight, 7f * arm.side * weight);
                }
                break;
            case PigEmote.Clap:
                // Three evenly paced claps, with a round approach and a gentle recoil from contact.
                float clap = Mathf.Clamp01((age - .25f) / 2.65f);
                float open = .5f + .5f * Mathf.Cos(clap * 6f * Mathf.PI);
                float closeness = 1f - open;
                ShiftStance(.011f * Mathf.Sin(age * 2.8f), .015f + .020f * closeness, 2f, weight);
                Rotate(spine, (3f + 6f * closeness) * weight, 0f, 0f);
                Rotate(head, (-2f + 5f * closeness) * weight, 0f, 0f);
                foreach (Limb arm in arms)
                {
                    arm.upper.position += visual.TransformVector(new Vector3(-arm.side * .044f, -.045f, .140f) * weight);
                    float reach = weight * Mathf.Lerp(.25f, .08f, open);
                    arm.lower.position += (arm.lower.position - arm.upper.position) * reach;
                    arm.tip.position += (arm.tip.position - arm.lower.position) * reach;
                    var palms = new Vector3(arm.side * Mathf.Lerp(.062f, .31f, open), Mathf.Lerp(.917f, .884f, open), .573f);
                    BendTo(arm, palms, new Vector3(arm.side, -.33f, .05f), weight);
                    Rotate(arm.tip, -12f * closeness * weight, arm.side * 22f * closeness * weight, -arm.side * 8f * weight);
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
                float shake = Mathf.Sin(age * 11f);
                ShiftStance(.016f * beat, .024f + .014f * shake, -3.4f * beat, weight);
                Rotate(spine, (7f + 5f * shake) * weight, -3f * beat * weight, 4f * beat * weight);
                Rotate(head, (1f - 6f * shake) * weight, 3f * beat * weight, -3f * beat * weight);
                foreach (Limb arm in arms)
                {
                    Arm(arm, new Vector3(.36f, -.78f, .48f), new Vector3(-.48f, -.30f + .13f * shake, .79f), weight);
                    Rotate(arm.tip, 9f * shake * weight, -arm.side * 14f * weight, arm.side * 8f * weight);
                }
                break;
            case PigEmote.Shrug:
                float sided = Mathf.Sin(age * 2.9f);
                ShiftStance(.032f * sided, .012f, -5f * sided, weight);
                Rotate(spine, -3f * weight, 3f * sided * weight, 5f * sided * weight);
                Rotate(head, 2f * weight, -8f * sided * weight, (8f - 4f * sided) * weight);
                foreach (Limb arm in arms)
                {
                    float lift = .09f + .08f * arm.side * sided;
                    arm.upper.position += visual.TransformVector(new Vector3(0f, lift, 0f) * weight);
                    Arm(arm, new Vector3(.90f, -.18f, .22f), new Vector3(.78f, .39f, .30f), weight);
                    Rotate(arm.tip, 14f * weight, arm.side * 7f * weight, -arm.side * 14f * weight);
                }
                break;
        }
    }

    private float GestureWeight(PigEmote emote, float age) =>
        gestureFade * Mathf.SmoothStep(0f, 1f, Mathf.Min(age / .27f, (Duration(emote) - age) / .40f));

    private void ShiftStance(float sway, float dip, float twist, float weight)
    {
        MoveHips(new Vector3(sway, -dip, 0f) * weight);
        Rotate(hips, dip * 100f * weight, twist * weight, -sway * 150f * weight);
        foreach (var leg in legs)
        {
            float planted = weight * (1f - Mathf.Max(gait, air));
            BendTo(leg, leg.neutralTip, Vector3.forward + Vector3.right * (leg.side * .16f), planted);
            Rotate(leg.tip, Mathf.Max(0f, -dip * 450f) * planted, leg.side * twist * planted, 0f);
        }
    }

    private void PoseEmoteEars(PigEmote emote, float age)
    {
        if (leftEar == null || rightEar == null || emote == PigEmote.None) return;
        float weight = GestureWeight(emote, age);
        float tempo = emote == PigEmote.Laugh ? 11f : emote == PigEmote.Cheer ? 7.7f : 4.2f;
        float flick = Mathf.Sin(age * tempo - .38f) * weight;
        float bend = (emote == PigEmote.Kneel ? 9f : emote == PigEmote.LieBack ? -3f : 2f) * weight;
        Rotate(leftEar, bend + 4f * flick, 0f, -5f * flick);
        Rotate(rightEar, bend + 3f * Mathf.Sin(age * tempo - .71f) * weight, 0f, 6f * flick);
    }

    private void CurlForBall(float progress, float dt)
    {
        if (!HasPigRig) return;
        RestoreRig();
        float gather = Mathf.SmoothStep(0f, 1f, progress);
        MoveHips(new Vector3(0f, -.159f, .044f) * gather);
        Rotate(hips, -19f * gather, 0f, 0f);
        Rotate(spine, 39f * gather, 0f, 0f);
        Rotate(head, 31f * gather, 0f, 0f);
        foreach (var arm in arms)
        {
            Arm(arm, new Vector3(.41f, -.66f, .64f), new Vector3(-.48f, -.33f, .82f), gather);
            Rotate(arm.tip, 22f * gather, -arm.side * 30f * gather, 0f);
            KeepArmClear(arm, 1f);
        }
        FoldLeg(leftLeg, gather);
        FoldLeg(rightLeg, gather);
        if (leftEar != null && rightEar != null)
        {
            Rotate(leftEar, 15f * gather, 0f, -21f * gather);
            Rotate(rightEar, 17f * gather, 0f, 21f * gather);
        }
        visual.localScale = Vector3.Scale(baseScale, new Vector3(1f - .11f * gather, 1f - .34f * gather, 1f + .025f * gather));
        faceMotion?.Apply(PigEmote.Ball, .7f + progress, Time.time, dt, 0f, 0f);
    }

    private void DanceStep(Limb leg, float beat, float weight)
    {
        Vector3 ankle = visual.InverseTransformPoint(leg.tip.position);
        BendTo(leg, ankle + new Vector3(leg.side * .026f, Mathf.Max(0f, beat) * .042f, beat * .023f) * weight,
            Vector3.forward + Vector3.right * leg.side * .13f);
    }

    private void Kneel(float weight, float age)
    {
        float bow = Mathf.SmoothStep(0f, 1f, (age - .51f) / .64f);
        float lean = Mathf.Sin(weight * Mathf.PI);
        float inhale = 1.8f * Mathf.Sin(age * 2.7f);
        MoveHips(new Vector3(leftLeg.side * .044f * lean, -.103f * weight, -.027f * weight));
        Rotate(hips, (-4f + 4f * bow) * weight, leftLeg.side * 10f * lean, -leftLeg.side * 7f * lean);
        Rotate(spine, (17f - 8f * bow + inhale) * weight, 0f, 4f * lean);
        Rotate(head, (14f - 33f * bow - inhale) * weight, 5f * bow * weight, -3f * bow * weight);
        FoldLeg(leftLeg, Mathf.SmoothStep(0f, 1f, weight * 1.15f));
        FoldLeg(rightLeg, Mathf.SmoothStep(0f, 1f, (weight - .16f) / .84f));
        foreach (var arm in arms)
        {
            Vector3 hoof = new Vector3(arm.side * (.310f + .032f * (1f - bow)), .62f + .034f * bow, .45f);
            BendTo(arm, hoof, new Vector3(arm.side, -.42f, -.05f), weight);
            Rotate(arm.tip, -23f * weight, arm.side * 15f * weight, 0f);
        }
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
        Vector3 nape = head.position + headFrame * (new Vector3(arm.side * .309f, .222f, -.352f) * visual.lossyScale.x);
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
        if (motor != null && motor.Grounded)
        {
            float scale = motor.PigScale;
            Vector3 nearBack = transform.position + UprightRotation * Vector3.forward * (.32f * scale * tilt);
            var physics = gameObject.scene.GetPhysicsScene();
            if (physics.SphereCast(nearBack + Vector3.up * (.22f * scale), .035f * scale, Vector3.down,
                    out var hit, .55f * scale, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.normal.y > .55f && !hit.collider.transform.IsChildOf(transform.root))
                floor += Mathf.Clamp((hit.point.y - transform.position.y) / scale, -.16f, .16f) * Mathf.SmoothStep(0f, 1f, progress * 2.3f);
        }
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

    internal void SitInOven(float time, float weight, float hoofSpread)
    {
        if (!HasPigRig) return;

        // Both hooves rest under bent knees. Use the rest position each frame
        // because the legacy struggle only writes joint rotations.
        hips.localPosition = rest[hips].position + hips.parent.InverseTransformVector(
            visual.TransformVector(new Vector3(0f, -.135f, -.035f) * weight));
        foreach (Limb leg in legs)
        {
            var ankle = new Vector3(leg.side * hoofSpread, .091f, .168f);
            BendTo(leg, ankle, new Vector3(leg.side * .34f, .45f, 1f), weight);
            leg.tip.rotation = Quaternion.Slerp(leg.tip.rotation, visual.rotation * leg.neutralRotation, weight);
        }

        foreach (Limb arm in arms)
        {
            float shift = Mathf.Sin(2f * Mathf.PI * time / 2f + arm.side * .85f);
            var hoof = new Vector3(arm.side * .471f, .650f + .022f * shift, .387f + .016f * shift);
            BendTo(arm, hoof, new Vector3(arm.side, -.21f, -.10f), weight);
        }
    }

    internal void KeepCapturedArmsClear() => KeepClipArmsClear(1f, 1f);

    internal void KeepClipArmsClear(float weight, float bodyWeight)
    {
        if (!HasPigRig) return;
        foreach (Limb arm in arms)
        {
            if (weight > 0f)
            {
                LimitTwist(arm.upper, arm.lower, weight);
                LimitTwist(arm.lower, arm.tip, weight);
                KeepArmClear(arm, weight);
            }
            if (bodyWeight > 0f) KeepArmClear(arm, bodyWeight, true);
        }
    }

    private void KeepArmClear(Limb arm, float weight, bool body = false)
    {
        if (!ArmInside(arm, body, out Vector3 probe)) return;
        Quaternion start = arm.upper.rotation;
        Vector3 shoulder = arm.upper.position;
        Vector3 reach = probe - shoulder;
        Vector3 away = Vector3.ProjectOnPlane(body ? BodyAway(probe) :
            probe - (head.position + head.rotation * headAxes * (HeadCenter * Mathf.Max(.001f, visual.lossyScale.x))), reach);
        if (away.sqrMagnitude < 1e-8f) away = Vector3.ProjectOnPlane(visual.right * arm.side, reach);
        Vector3 axis = Vector3.Cross(reach, away);
        if (axis.sqrMagnitude < 1e-10f)
        {
            Arm(arm, new Vector3(.94f, -.33f, .10f), new Vector3(.80f, -.56f, .26f), weight);
            return;
        }
        axis.Normalize();
        float inside = 0f, clear = -1f;
        for (float angle = 8f; angle <= 120f; angle += 8f)
        {
            arm.upper.rotation = Quaternion.AngleAxis(angle, axis) * start;
            if (!ArmInside(arm, body, out _)) { clear = angle; break; }
            inside = angle;
        }
        if (clear < 0f)
        {
            arm.upper.rotation = start;
            Arm(arm, new Vector3(.94f, -.33f, .10f), new Vector3(.80f, -.56f, .26f), weight);
            return;
        }
        for (int i = 0; i < 4; i++)
        {
            float middle = (inside + clear) * .5f;
            arm.upper.rotation = Quaternion.AngleAxis(middle, axis) * start;
            if (ArmInside(arm, body, out _)) inside = middle;
            else clear = middle;
        }
        arm.upper.rotation = Quaternion.AngleAxis(clear * weight, axis) * start;
    }

    private bool ArmInside(Limb arm, bool body, out Vector3 probe)
    {
        Vector3 elbow = arm.lower.position, wrist = arm.tip.position;
        probe = elbow;
        if (!Clear(probe, body)) return true;
        probe = Vector3.Lerp(elbow, wrist, .5f);
        if (!Clear(probe, body)) return true;
        probe = wrist;
        if (!Clear(probe, body)) return true;
        probe = wrist + (wrist - elbow).normalized * (.085f * Mathf.Max(.001f, visual.lossyScale.x));
        return !Clear(probe, body);
    }

    private bool Clear(Vector3 point, bool body)
    {
        if (body) return BodyClearance(point);
        return HeadClearance(Quaternion.Inverse(head.rotation * headAxes) * (point - head.position) / Mathf.Max(.001f, visual.lossyScale.x));
    }

    private bool BodyClearance(Vector3 point)
    {
        float bulge = BellyBulge * Mathf.Min(Mathf.Abs(belly + jiggle), BellyStretch);
        return Outside(BodyPoint(hips, hipsAxes, hipsRest, point) - BellyCenter, BellySize + new Vector3(0f, 0f, bulge)) &&
            Outside(BodyPoint(spine, spineAxes, spineRest, point) - ChestCenter, ChestSize);
    }

    private Vector3 BodyPoint(Transform bone, Quaternion axes, Vector3 restPosition, Vector3 point)
    {
        Vector3 scale = visual.lossyScale;
        Vector3 local = Quaternion.Inverse(bone.rotation * axes) * (point - bone.position);
        return restPosition + new Vector3(local.x / Mathf.Max(.001f, scale.x), local.y / Mathf.Max(.001f, scale.y), local.z / Mathf.Max(.001f, scale.z));
    }

    private Vector3 BodyAway(Vector3 point)
    {
        Quaternion frame = spine.rotation * spineAxes;
        Vector3 center = spine.position + frame * Vector3.Scale(ChestCenter - spineRest, visual.lossyScale);
        return Vector3.ProjectOnPlane(point - center, frame * Vector3.up);
    }

    private static bool Outside(Vector3 offset, Vector3 size)
    {
        size += Vector3.one * ArmThickness;
        return new Vector3(offset.x / size.x, offset.y / size.y, offset.z / size.z).sqrMagnitude >= 1f;
    }

    private void LimitTwist(Transform bone, Transform child, float weight)
    {
        Vector3 length = child.localPosition;
        if (length.sqrMagnitude < 1e-10f) return;
        Quaternion restRotation = RestRotation(bone);
        Quaternion delta = Quaternion.Inverse(restRotation) * bone.localRotation;
        Vector3 part = Vector3.Project(new Vector3(delta.x, delta.y, delta.z), length.normalized);
        var twist = new Quaternion(part.x, part.y, part.z, delta.w);
        float size = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
        if (size < 1e-6f) return;
        twist = new Quaternion(twist.x / size, twist.y / size, twist.z / size, twist.w / size);
        twist.ToAngleAxis(out float angle, out Vector3 twistAxis);
        if (angle > 180f) angle -= 360f;
        float limit = ArmTwistLimit;
        if (Mathf.Abs(angle) <= limit) return;
        Quaternion swing = delta * Quaternion.Inverse(twist);
        Quaternion limited = restRotation * swing * Quaternion.AngleAxis(Mathf.Sign(angle) * limit, twistAxis);
        bone.localRotation = Quaternion.Slerp(bone.localRotation, limited, weight);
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
        lifeReady = false;
        earFlapL = earFlapVelocityL = earFlapR = earFlapVelocityR = headNod = headNodVelocity = lean = leanVelocity = 0f;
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
        float compress = BellyWeight(belly + jiggle), rebound = BellyWeight(-belly - jiggle);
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
        garment.SetBlendShapeWeight(compress, BellyWeight(belly + jiggle));
        garment.SetBlendShapeWeight(rebound, BellyWeight(-belly - jiggle));
    }

    private static float BellyWeight(float amount) => Mathf.Clamp(amount, 0f, BellyStretch) * 100f;

    private void ResetSprint()
    {
        runWeight = belly = bellyVelocity = jiggle = jiggleVelocity = lurch = lurchVelocity = 0f;
        runPose = runPoseVelocity = airArms = airArmsVelocity = carryVelocity = torchVelocity = kneelVelocity = reclineVelocity = 0f;
        poseVertical = poseVerticalVelocity = emoteFade = 0f;
        SetBellyWeights();
    }

    private float ReleaseSmoothing(float scale) => Mathf.Max(.02f, Life.releaseTime * scale * .42f);

    private void Release(ref float value, ref float velocity, float target, float rise, float scale, float dt)
    {
        if (target >= value)
        {
            value = float.IsPositiveInfinity(rise) ? target : Mathf.MoveTowards(value, target, rise * dt);
            velocity = 0f;
            return;
        }

        value = Mathf.SmoothDamp(value, target, ref velocity, ReleaseSmoothing(scale), Mathf.Infinity, dt);
        if (value - target < .001f)
        {
            value = target;
            velocity = 0f;
        }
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
