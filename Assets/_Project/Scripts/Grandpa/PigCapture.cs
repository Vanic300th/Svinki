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

    // Contact points measured in the pig model's unscaled space.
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

    public void Advance(HouseExecutions executions)
    {
        if (!Authority || !IsCaptive || executions == null) return;
        PigCaptureState next = state;
        if (state.Stage == CaptureStage.First)
        {
            next.Stage = CaptureStage.Second;
            next.EndsAt = Clock + executions.StageSeconds(CaptureStage.Second);
        }
        else
        {
            next.Stage = CaptureStage.Dead;
            next.EndsAt = 0d;
            next.RescueSince = 0d;
            next.Game = 0;
        }
        Commit(next);
        if (next.Stage == CaptureStage.Dead) Die();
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
        Vector3 wantedPosition, wantedScale = visualRestScale;
        Quaternion wantedRotation;
        float leftHandWeight = 0f, twoHandWeight = 0f;
        Vector3 leftContact = Vector3.zero;
        Vector3 ovenEntry = Vector3.zero;
        float ovenStance = 0f;
        bool inOven = false;
        Vector3 modelScale = visual != null && visual.parent != null
            ? Vector3.Scale(visual.parent.lossyScale, visualRestScale)
            : visualRestScale;
        float settle = AttachSeconds, rate = 1f;
        if (InHands)
        {
            if (holder == null)
            {
                if (Authority) Release(transform.position);
                return;
            }
            Transform socket = holder.PigSocket != null ? holder.PigSocket : holder.transform;
            transform.SetPositionAndRotation(holder.transform.position, holder.transform.rotation);
            wantedRotation = socket.rotation;
            wantedPosition = socket.position;
            if (visual != null && holder.TryGetPigGrip(out Vector3 leftPalm, out Vector3 rightPalm))
            {
                Quaternion intoSocket = Quaternion.Inverse(wantedRotation);
                Vector3 left = intoSocket * (leftPalm - socket.position);
                Vector3 right = intoSocket * (rightPalm - socket.position);

                // Catch closes both palms near the front of the socket. Carry
                // keeps the right hand on the stick and the left on the belly.
                float atCheeks = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.15f, -.47f, right.z));
                twoHandWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.66f, .93f, atCheeks));
                Vector3 torso = appearance.IsMinipig ? MiniCarrySide : CarrySide;
                Vector3 carry = Vector3.Scale(torso, modelScale) - Vector3.right * PalmClearance;
                Vector3 cheek = Vector3.Scale(CatchCheek, modelScale) + Vector3.right * PalmClearance;
                Vector3 leftCheek = new Vector3(-cheek.x, cheek.y, cheek.z);

                // During the handoff the left palm slides from the cheek to the side.
                // Keep following the authored socket if a release has separated it from the hand.
                float detached = (1f - atCheeks) * Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(1.05f, 1.55f, Vector3.Distance(left, AuthoredCarryPalm)));
                Vector3 oneHand = Vector3.Lerp(left, AuthoredCarryPalm, detached) - Vector3.Lerp(carry, leftCheek, atCheeks);
                Vector3 twoHands = (left + right) * .5f - new Vector3(0f, cheek.y, cheek.z);
                Vector3 wantedOffset = Vector3.Lerp(oneHand, twoHands, twoHandWeight);

                // Keep the socket's authored movement and ease just the added fit
                // offset as the left hand takes over.
                if (gripReady && deltaTime > 0f)
                    gripOffset = Vector3.SmoothDamp(gripOffset, wantedOffset, ref gripVelocity,
                        GripSettleSeconds, Mathf.Infinity, deltaTime);
                else gripOffset = wantedOffset;
                gripReady = true;

                float correction = Mathf.InverseLerp(.018f, .12f, Vector3.Distance(gripOffset, wantedOffset));
                leftHandWeight = Mathf.Max(twoHandWeight, correction * (1f - detached));
                leftContact = Vector3.Lerp(torso, new Vector3(-CatchCheek.x, CatchCheek.y, CatchCheek.z), atCheeks);
                wantedPosition += wantedRotation * gripOffset;
            }
        }
        else
        {
            if (place == null)
            {
                place = HouseExecutions.ForScene(gameObject.scene)?.Point(state.Place - 1);
                if (place != null) place.Hold(state.Slot, this);
            }
            Transform slot = place != null ? place.Slot(state.Slot) : null;
            if (slot == null) return;
            transform.SetPositionAndRotation(slot.position, Quaternion.Euler(0f, slot.eulerAngles.y, 0f));
            wantedPosition = slot.position;
            wantedRotation = slot.rotation;
            wantedScale = visualRestScale * slot.localScale.x;
            settle = tuning.executionSettleSeconds;
            rate = state.Stage == CaptureStage.First ? tuning.captiveStruggleRate : state.Stage == CaptureStage.Second ? 1f : 0f;
            inOven = place.Kind == ExecutionKind.Stove;
            if (inOven)
            {
                // A sitting pig is shorter than the standing model used to size this slot.
                // Keep the minipig at full size and leave room for the larger pigs' ears and clothes.
                float worldSize = Mathf.Max(.001f, modelScale.x);
                float compression = Mathf.Lerp(1f, .8f, Mathf.InverseLerp(.4f, .8f, worldSize));
                float seatedSize = Mathf.Min(worldSize * compression, slot.localScale.x * 1.08f);
                wantedScale = visualRestScale * (seatedSize / worldSize);
                float depth = Mathf.Clamp(.445f - .62f * seatedSize, .025f, .22f);
                float seatedHeight = OvenGrateHeight + .020f * seatedSize;
                wantedPosition += slot.forward * depth + slot.up * seatedHeight;
                ovenEntry = slot.position + slot.forward * .85f + slot.up * seatedHeight;
                ovenStance = OvenGrateSpacing / seatedSize;
                settle = Mathf.Max(settle, OvenSettleSeconds);
            }
            else if (place.Kind == ExecutionKind.Spit)
            {
                // Align the torso with the middle of the rod at the actual class scale.
                wantedPosition += slot.up * (SpitBodyCenter * (1f - modelScale.y * slot.localScale.x));
            }
        }
        if (visual == null) return;
        float progress = Mathf.Clamp01((Time.time - pinnedSince) / Mathf.Max(0.01f, settle));
        float blend = Mathf.SmoothStep(0f, 1f, progress);
        Vector3 position = Vector3.Lerp(grabPosition, wantedPosition, blend);
        if (inOven)
        {
            // Turn upright at the opening, then slide through it at the fitted height.
            blend = Mathf.SmoothStep(0f, 1f, progress / .60f);
            float slide = Mathf.SmoothStep(0f, 1f, (progress - .55f) / .45f);
            position = Vector3.Lerp(grabPosition, ovenEntry, blend) + (wantedPosition - ovenEntry) * slide;
        }
        visual.SetPositionAndRotation(position, Quaternion.Slerp(grabRotation, wantedRotation, blend));
        visual.localScale = Vector3.Lerp(grabScale, wantedScale, blend);
        AnimationClip pose = HeldPose();
        if (pose != null && pose.length > 0f)
        {
            poseTime += deltaTime * rate;
            pose.SampleAnimation(visual.gameObject, IsExecuted ? DeadPoseTime : Mathf.Repeat(poseTime, pose.length));
        }
        if (inOven) motion?.SitInOven(poseTime, blend, ovenStance);
        motion?.KeepCapturedArmsClear();
        if (leftHandWeight > 0f)
        {
            Vector3 clearance = visual.right * PalmClearance;
            holder.FitCatchHands(visual.TransformPoint(leftContact) - clearance,
                visual.TransformPoint(CatchCheek) + clearance, leftHandWeight * blend, twoHandWeight * blend);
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
}
