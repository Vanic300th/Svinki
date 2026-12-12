using FishNet.Object;
using UnityEngine;

public enum CaptureStage : byte { Free = 0, Hands = 1, First = 2, Second = 3, Dead = 4 }

public enum EscapeGame : byte { None = 0, Arrow = 1, Mash = 2, Rock = 3 }

[DisallowMultipleComponent, DefaultExecutionOrder(165)]
public sealed class PigCapture : MonoBehaviour
{
    private const float AttachSeconds = 0.26f;
    private const float PalmClearance = 0.023f;
    private const float GripSettleSeconds = 0.072f;
    private const float OvenSettleSeconds = 0.52f;
    private const float OvenGrateHeight = 0.073f;
    private const float OvenGrateSpacing = 0.12f;
    private const float SpitBodyCenter = 0.75f;

    private static readonly Vector3 CarrySide = new Vector3(-.599f, .733f, .074f);
    private static readonly Vector3 MiniCarrySide = new Vector3(-.507f, .733f, .074f);
    private static readonly Vector3 CatchCheek = new Vector3(.468f, 1.414f, .08f);
    private static readonly Vector3 AuthoredCarryPalm = new Vector3(-.385f, .768f, .075f);
    private const float DeadPoseTime = 0.2f;

    private PlayerAvatar avatar;
    private NetworkPlayer network;
    private CharacterController controller;
    private GrandpaTuning tuning;
    private PigAppearance appearance;
    private PigMotion motion;
    private PigClipLayer clips;
    private Transform visual, headBone, spineBone;
    private Vector3 visualRestPosition, visualRestScale;
    private Quaternion visualRestRotation;
    private PigCaptureState state;
    private GrandpaAnimator holder;
    private ExecutionPoint place;
    private HouseRound round;
    private float pinnedSince, poseTime, gameSince;
    private Vector3 grabPosition, grabScale;
    private Quaternion grabRotation;
    private Vector3 gripOffset, gripVelocity;
    private bool gripReady;

    public PigCaptureState State => state;
    public CaptureStage Stage => state.Stage;
    public bool IsHeld => state.Stage != CaptureStage.Free;
    public bool InHands => state.Stage == CaptureStage.Hands;
    public bool IsCaptive => state.Stage == CaptureStage.First || state.Stage == CaptureStage.Second;
    public bool IsExecuted => state.Stage == CaptureStage.Dead;
    public GrandpaAnimator Holder => holder;
    internal Vector3 HeldBodyPosition => spineBone != null ? spineBone.position
        : visual != null ? visual.position : transform.position;
    public ExecutionPoint Place => place;
    public int Slot => state.Slot;
    public int Placements => state.Placements;
    // Сколько раз дед поймал эту свинку за раунд, включая ту поимку, что идёт сейчас.
    public int Catches => state.Placements + (InHands ? 1 : 0);
    // Чем чаще ловят, тем сложнее мини-игра: 0 при первой поимке.
    public int ExtraCatches => Mathf.Max(0, Catches - 1);
    public bool HasPepper => state.Pepper;
    public EscapeGame Game => (EscapeGame)state.Game;
    public byte GameRound => state.Round;
    public float GameSeconds => Time.time - gameSince;
    public bool BeingRescued => IsCaptive && state.RescueSince > 0d;
    public bool Authority => network == null || network.IsServerInitialized;
    public bool Mine => Avatar != null && Avatar.IsLocal;
    public Vector3 EyePosition => headBone != null ? headBone.position + Vector3.up * 0.15f : transform.position + Vector3.up;

    public double Clock
    {
        get
        {
            if (round == null) round = HouseRound.ForScene(gameObject.scene);
            return round != null ? round.Clock : Time.timeAsDouble;
        }
    }

    public float Remaining => IsCaptive ? Mathf.Max(0f, (float)(state.EndsAt - Clock)) : 0f;

    public float RescueShare => BeingRescued
        ? Mathf.Clamp01((float)(Clock - state.RescueSince) / Mathf.Max(0.01f, tuning.rescueHoldSeconds)) : 0f;

    private PlayerAvatar Avatar
    {
        get
        {
            if (avatar == null) avatar = GetComponent<PlayerAvatar>();
            return avatar;
        }
    }

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        network = GetComponent<NetworkPlayer>();
        controller = GetComponent<CharacterController>();
        appearance = GetComponentInChildren<PigAppearance>(true);
        if (appearance == null) return;
        motion = appearance.GetComponent<PigMotion>();
        clips = appearance.GetComponent<PigClipLayer>();
        SkinnedMeshRenderer body = null;
        foreach (SkinnedMeshRenderer skin in appearance.ModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (skin.name == "Body") { body = skin; break; }
        Transform rig = null;
        if (body != null)
            foreach (Transform bone in body.bones)
            {
                if (bone == null) continue;
                if (bone.name == "Head") headBone = bone;
                if (bone.name == "Spine") spineBone = bone;
                if (rig == null)
                    for (Transform parent = bone; parent != null && parent != transform; parent = parent.parent)
                        if (parent.name == "Pig_Rig") { rig = parent; break; }
            }
        visual = rig != null && rig.parent != null ? rig.parent : appearance.ModelRoot;
        visualRestPosition = visual.localPosition;
        visualRestRotation = visual.localRotation;
        visualRestScale = visual.localScale;
    }

    public bool TryHold(GrandpaAnimator by)
    {
        if (!Authority || IsHeld || by == null || Avatar == null || !Avatar.IsAlive) return false;
        PigCaptureState next = state;
        next.Stage = CaptureStage.Hands;
        next.Holder = by.GetComponent<NetworkObject>();
        next.Place = 0;
        next.Slot = 0;
        next.EndsAt = 0d;
        next.RescueSince = 0d;
        next.Game = (byte)Random.Range((int)EscapeGame.Arrow, (int)EscapeGame.Rock + 1);
        next.Round++;
        if (network != null) return network.ServerSetCapture(next);
        GetComponent<PlayerBallForm>()?.Exit(true);
        GetComponent<PlayerKnockdown>()?.SetDown(false, Vector3.zero);
        GrandpaFood.HeldBy(Avatar)?.TryDrop(Avatar);
        Apply(next);
        holder = by;
        return true;
    }

    public void Release(Vector3 floorPoint)
    {
        if (!Authority || !IsHeld || IsExecuted) return;
        PigCaptureState next = state;
        next.Stage = CaptureStage.Free;
        next.Holder = null;
        next.Place = 0;
        next.Slot = 0;
        next.EndsAt = 0d;
        next.RescueSince = 0d;
        next.Game = 0;
        next.ReleasePosition = floorPoint;
        Commit(next);
    }

    public void PutOn(HouseExecutions executions, ExecutionPoint point, int slot)
    {
        if (!Authority || !InHands || executions == null || point == null) return;
        int index = executions.IndexOf(point);
        if (index < 0) return;
        PigCaptureState next = state;
        next.Holder = null;
        next.Place = (byte)(index + 1);
        next.Slot = (byte)slot;
        next.RescueSince = 0d;
        next.Game = 0;
        next.Placements++;
        next.Stage = next.Placements <= 1 ? CaptureStage.First
            : next.Placements <= tuning.executionSeconds.Length ? CaptureStage.Second : CaptureStage.Dead;
        next.EndsAt = next.Stage == CaptureStage.Dead ? 0d : Clock + executions.StageSeconds(next.Stage);
        Commit(next);
        if (next.Stage == CaptureStage.Dead) Die();
    }

    // Время в ловушке вышло: свинку не спасли, она погибает (без второго отсчёта).
    public void Advance(HouseExecutions executions)
    {
        if (!Authority || !IsCaptive || executions == null) return;
        PigCaptureState next = state;
        next.Stage = CaptureStage.Dead;
        next.EndsAt = 0d;
        next.RescueSince = 0d;
        next.Game = 0;
        Commit(next);
        Die();
    }

    // Последний шанс: все живые в ловушках, у каждого ровно столько секунд.
    public void GiveLastChance(double endsAt)
    {
        if (!Authority || !IsCaptive) return;
        PigCaptureState next = state;
        next.EndsAt = endsAt;
        Commit(next);
    }

    public void SetRescue(bool active)
    {
        if (!Authority || !IsCaptive || BeingRescued == active) return;
        PigCaptureState next = state;
        next.RescueSince = active ? Clock : 0d;
        Commit(next);
    }

    public void SetGame(EscapeGame game)
    {
        if (!Authority || !IsHeld || IsExecuted || Game == game) return;
        PigCaptureState next = state;
        next.Game = (byte)game;
        if (game != EscapeGame.None) next.Round++;
        Commit(next);
    }

    public void Penalize(float seconds)
    {
        if (!Authority || !IsCaptive || seconds <= 0f) return;
        PigCaptureState next = state;
        next.EndsAt = System.Math.Max(Clock, next.EndsAt - seconds);
        Commit(next);
    }

    public void SetPepper(bool value)
    {
        if (!Authority || state.Pepper == value) return;
        PigCaptureState next = state;
        next.Pepper = value;
        Commit(next);
    }

    private void Commit(PigCaptureState next)
    {
        if (network != null) network.ServerSetCapture(next);
        else Apply(next);
    }

    private void Die()
    {
        if (network != null) network.ServerExecute();
        else GetComponent<PlayerKnockdown>()?.ApplyHit(2);
    }

    public void Apply(PigCaptureState next)
    {
        PigCaptureState previous = state;
        ExecutionPoint previousPlace = place;
        bool wasHeld = IsHeld;
        state = next;
        if (!InHands) holder = null;
        else if (next.Holder != null) holder = next.Holder.GetComponent<GrandpaAnimator>();
        place = next.Place > 0 ? HouseExecutions.ForScene(gameObject.scene)?.Point(next.Place - 1) : null;
        if (previousPlace != null && (previousPlace != place || previous.Slot != next.Slot)) previousPlace.Leave(previous.Slot, this);
        if (place != null && (previousPlace != place || previous.Slot != next.Slot)) place.Hold(next.Slot, this);
        if (previous.Game != next.Game || previous.Round != next.Round) gameSince = Time.time;

        if (IsHeld)
        {
            bool moved = !wasHeld || previous.Stage == CaptureStage.Hands != (next.Stage == CaptureStage.Hands) ||
                previous.Place != next.Place || previous.Slot != next.Slot;
            if (moved)
            {
                pinnedSince = Time.time;
                if (!wasHeld)
                {
                    poseTime = 0f;
                    gripReady = false;
                    gripVelocity = Vector3.zero;
                }
                if (visual != null)
                {
                    grabPosition = visual.position;
                    grabRotation = visual.rotation;
                    grabScale = visual.localScale;
                }
                if (!wasHeld) motion?.ResetPose();
            }
            if (controller != null) controller.enabled = false;
            return;
        }
        if (!wasHeld) return;
        RestoreVisual();
        Vector3 exit = next.ReleasePosition;
        if (float.IsFinite(exit.x) && float.IsFinite(exit.y) && float.IsFinite(exit.z)) transform.position = exit;
        motion?.ResetPose();
        if (clips != null && clips.Animations != null) clips.Play(clips.Animations.Freed(previousPlace));
        if (controller != null)
            controller.enabled = Avatar != null && Avatar.IsAlive && GetComponent<PlayerBallForm>()?.IsBall != true;
    }

    private AnimationClip HeldPose()
    {
        PigAnimationSet set = clips != null ? clips.Animations : null;
        if (set == null) return tuning.pigStruggleClip;
        PigAnimationSet.Entry entry = InHands || place == null ? set.struggle : set.Captive(place.Kind);
        if (entry.clip != null) return entry.clip;
        return set.struggle.clip != null ? set.struggle.clip : tuning.pigStruggleClip;
    }

    private void RestoreVisual()
    {
        if (visual == null) return;
        visual.localPosition = visualRestPosition;
        visual.localRotation = visualRestRotation;
        visual.localScale = visualRestScale;
    }

    private void LateUpdate() => UpdatePose(Time.deltaTime);

    private void UpdatePose(float deltaTime)
    {
        if (!IsHeld) return;
        var target = new CaptureTarget { Scale = visualRestScale, Settle = AttachSeconds, Rate = 1f };
        Vector3 modelScale = visual != null && visual.parent != null
            ? Vector3.Scale(visual.parent.lossyScale, visualRestScale)
            : visualRestScale;
        if (InHands ? !AimInHands(ref target, modelScale, deltaTime) : !AimAtPlace(ref target, modelScale)) return;
        if (visual == null) return;
        ShowPose(target, deltaTime);
    }

    private bool AimInHands(ref CaptureTarget target, Vector3 modelScale, float deltaTime)
    {
        if (holder == null)
        {
            if (Authority) Release(transform.position);
            return false;
        }
        Transform socket = holder.PigSocket != null ? holder.PigSocket : holder.transform;
        transform.SetPositionAndRotation(holder.transform.position, holder.transform.rotation);
        target.Rotation = socket.rotation;
        target.Position = socket.position;
        if (visual != null && holder.TryGetPigGrip(out Vector3 leftPalm, out Vector3 rightPalm))
            FitGrip(ref target, socket, leftPalm, rightPalm, modelScale, deltaTime);
        return true;
    }

    private void FitGrip(ref CaptureTarget target, Transform socket, Vector3 leftPalm, Vector3 rightPalm, Vector3 modelScale, float deltaTime)
    {
        Quaternion intoSocket = Quaternion.Inverse(target.Rotation);
        Vector3 left = intoSocket * (leftPalm - socket.position);
        Vector3 right = intoSocket * (rightPalm - socket.position);

        float atCheeks = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.15f, -.47f, right.z));
        target.TwoHandWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.66f, .93f, atCheeks));
        Vector3 torso = appearance.IsMinipig ? MiniCarrySide : CarrySide;
        Vector3 carry = Vector3.Scale(torso, modelScale) - Vector3.right * PalmClearance;
        Vector3 cheek = Vector3.Scale(CatchCheek, modelScale) + Vector3.right * PalmClearance;
        Vector3 leftCheek = new Vector3(-cheek.x, cheek.y, cheek.z);

        float detached = (1f - atCheeks) * Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(1.05f, 1.55f, Vector3.Distance(left, AuthoredCarryPalm)));
        Vector3 oneHand = Vector3.Lerp(left, AuthoredCarryPalm, detached) - Vector3.Lerp(carry, leftCheek, atCheeks);
        Vector3 twoHands = (left + right) * .5f - new Vector3(0f, cheek.y, cheek.z);
        Vector3 wantedOffset = Vector3.Lerp(oneHand, twoHands, target.TwoHandWeight);

        if (gripReady && deltaTime > 0f)
            gripOffset = Vector3.SmoothDamp(gripOffset, wantedOffset, ref gripVelocity,
                GripSettleSeconds, Mathf.Infinity, deltaTime);
        else gripOffset = wantedOffset;
        gripReady = true;

        float correction = Mathf.InverseLerp(.018f, .12f, Vector3.Distance(gripOffset, wantedOffset));
        target.LeftHandWeight = Mathf.Max(target.TwoHandWeight, correction * (1f - detached));
        target.LeftContact = Vector3.Lerp(torso, new Vector3(-CatchCheek.x, CatchCheek.y, CatchCheek.z), atCheeks);
        target.Position += target.Rotation * gripOffset;
    }

    private bool AimAtPlace(ref CaptureTarget target, Vector3 modelScale)
    {
        if (place == null)
        {
            place = HouseExecutions.ForScene(gameObject.scene)?.Point(state.Place - 1);
            if (place != null) place.Hold(state.Slot, this);
        }
        Transform slot = place != null ? place.Slot(state.Slot) : null;
        if (slot == null) return false;
        transform.SetPositionAndRotation(slot.position, Quaternion.Euler(0f, slot.eulerAngles.y, 0f));
        target.Position = slot.position;
        target.Rotation = slot.rotation;
        target.Scale = visualRestScale * slot.localScale.x;
        target.Settle = tuning.executionSettleSeconds;
        target.Rate = state.Stage == CaptureStage.First ? tuning.captiveStruggleRate : state.Stage == CaptureStage.Second ? 1f : 0f;
        target.InOven = place.Kind == ExecutionKind.Stove;
        if (target.InOven) SeatInOven(ref target, slot, modelScale);
        else if (place.Kind == ExecutionKind.Spit)
            target.Position += slot.up * (SpitBodyCenter * (1f - modelScale.y * slot.localScale.x));
        return true;
    }

    private void SeatInOven(ref CaptureTarget target, Transform slot, Vector3 modelScale)
    {
        float worldSize = Mathf.Max(.001f, modelScale.x);
        float compression = Mathf.Lerp(1f, .8f, Mathf.InverseLerp(.4f, .8f, worldSize));
        float seatedSize = Mathf.Min(worldSize * compression, slot.localScale.x * 1.08f);
        target.Scale = visualRestScale * (seatedSize / worldSize);
        float depth = Mathf.Clamp(.445f - .62f * seatedSize, .025f, .22f);
        float seatedHeight = OvenGrateHeight + .020f * seatedSize;
        target.Position += slot.forward * depth + slot.up * seatedHeight;
        target.OvenEntry = slot.position + slot.forward * .85f + slot.up * seatedHeight;
        target.OvenStance = OvenGrateSpacing / seatedSize;
        target.Settle = Mathf.Max(target.Settle, OvenSettleSeconds);
    }

    private void ShowPose(CaptureTarget target, float deltaTime)
    {
        float progress = Mathf.Clamp01((Time.time - pinnedSince) / Mathf.Max(0.01f, target.Settle));
        float blend = Mathf.SmoothStep(0f, 1f, progress);
        Vector3 position = Vector3.Lerp(grabPosition, target.Position, blend);
        if (target.InOven)
        {
            blend = Mathf.SmoothStep(0f, 1f, progress / .60f);
            float slide = Mathf.SmoothStep(0f, 1f, (progress - .55f) / .45f);
            position = Vector3.Lerp(grabPosition, target.OvenEntry, blend) + (target.Position - target.OvenEntry) * slide;
        }
        visual.SetPositionAndRotation(position, Quaternion.Slerp(grabRotation, target.Rotation, blend));
        visual.localScale = Vector3.Lerp(grabScale, target.Scale, blend);
        AnimationClip pose = HeldPose();
        if (pose != null && pose.length > 0f)
        {
            poseTime += deltaTime * target.Rate;
            pose.SampleAnimation(visual.gameObject, IsExecuted ? DeadPoseTime : Mathf.Repeat(poseTime, pose.length));
        }
        if (target.InOven) motion?.SitInOven(poseTime, blend, target.OvenStance);
        motion?.KeepCapturedArmsClear();
        if (target.LeftHandWeight > 0f)
        {
            Vector3 clearance = visual.right * PalmClearance;
            holder.FitCatchHands(visual.TransformPoint(target.LeftContact) - clearance,
                visual.TransformPoint(CatchCheek) + clearance, target.LeftHandWeight * blend, target.TwoHandWeight * blend);
        }
    }

    private void OnDisable()
    {
        if (place != null) place.Leave(state.Slot, this);
        if (IsHeld)
        {
            RestoreVisual();
            motion?.ResetPose();
        }
        state = default;
        holder = null;
        place = null;
    }

    private struct CaptureTarget
    {
        public Vector3 Position, Scale, LeftContact, OvenEntry;
        public Quaternion Rotation;
        public float Settle, Rate, LeftHandWeight, TwoHandWeight, OvenStance;
        public bool InOven;
    }
}
