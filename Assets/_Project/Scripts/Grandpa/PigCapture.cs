using FishNet.Object;
using UnityEngine;

public enum CaptureStage : byte { Free = 0, Hands = 1, First = 2, Second = 3, Dead = 4 }

public enum EscapeGame : byte { None = 0, Arrow = 1, Mash = 2, Rock = 3 }

[DisallowMultipleComponent, DefaultExecutionOrder(165)]
public sealed class PigCapture : MonoBehaviour
{
    private const float AttachSeconds = 0.18f;
    private const float DeadPoseTime = 0.2f;

    private PlayerAvatar avatar;
    private NetworkPlayer network;
    private CharacterController controller;
    private GrandpaTuning tuning;
    private Transform visual, headBone;
    private Vector3 visualRestPosition, visualRestScale;
    private Quaternion visualRestRotation;
    private PigCaptureState state;
    private GrandpaAnimator holder;
    private ExecutionPoint place;
    private HouseRound round;
    private float pinnedSince, poseTime, gameSince;
    private Vector3 grabPosition, grabScale;
    private Quaternion grabRotation;

    public PigCaptureState State => state;
    public CaptureStage Stage => state.Stage;
    public bool IsHeld => state.Stage != CaptureStage.Free;
    public bool InHands => state.Stage == CaptureStage.Hands;
    public bool IsCaptive => state.Stage == CaptureStage.First || state.Stage == CaptureStage.Second;
    public bool IsExecuted => state.Stage == CaptureStage.Dead;
    public GrandpaAnimator Holder => holder;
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
        var appearance = GetComponentInChildren<PigAppearance>(true);
        if (appearance == null) return;
        SkinnedMeshRenderer body = null;
        foreach (SkinnedMeshRenderer skin in appearance.ModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (skin.name == "Body") { body = skin; break; }
        Transform rig = null;
        if (body != null)
            foreach (Transform bone in body.bones)
            {
                if (bone == null) continue;
                if (bone.name == "Head") headBone = bone;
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
        GetComponent<PlayerBallForm>()?.Exit();
        GetComponent<PlayerKnockdown>()?.SetDown(false, Vector3.zero);
        GrandpaFood.HeldBy(Avatar)?.TryDrop(Avatar);
        Apply(next);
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
        holder = next.Stage == CaptureStage.Hands && next.Holder != null ? next.Holder.GetComponent<GrandpaAnimator>() : null;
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
                if (!wasHeld) poseTime = 0f;
                if (visual != null)
                {
                    grabPosition = visual.position;
                    grabRotation = visual.rotation;
                    grabScale = visual.localScale;
                }
            }
            if (controller != null) controller.enabled = false;
            return;
        }
        if (!wasHeld) return;
        RestoreVisual();
        Vector3 exit = next.ReleasePosition;
        if (float.IsFinite(exit.x) && float.IsFinite(exit.y) && float.IsFinite(exit.z)) transform.position = exit;
        if (controller != null)
            controller.enabled = Avatar != null && Avatar.IsAlive && GetComponent<PlayerBallForm>()?.IsBall != true;
    }

    private void RestoreVisual()
    {
        if (visual == null) return;
        visual.localPosition = visualRestPosition;
        visual.localRotation = visualRestRotation;
        visual.localScale = visualRestScale;
    }

    private void LateUpdate()
    {
        if (!IsHeld) return;
        Vector3 wantedPosition, wantedScale = visualRestScale;
        Quaternion wantedRotation;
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
            wantedPosition = socket.position;
            wantedRotation = socket.rotation;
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
        }
        if (visual == null) return;
        float blend = Mathf.SmoothStep(0f, 1f, (Time.time - pinnedSince) / Mathf.Max(0.01f, settle));
        visual.SetPositionAndRotation(Vector3.Lerp(grabPosition, wantedPosition, blend), Quaternion.Slerp(grabRotation, wantedRotation, blend));
        visual.localScale = Vector3.Lerp(grabScale, wantedScale, blend);
        AnimationClip pose = tuning.pigStruggleClip;
        if (pose == null || pose.length <= 0f) return;
        poseTime += Time.deltaTime * rate;
        pose.SampleAnimation(visual.gameObject, IsExecuted ? DeadPoseTime : Mathf.Repeat(poseTime, pose.length));
    }

    private void OnDisable()
    {
        if (place != null) place.Leave(state.Slot, this);
        if (IsHeld) RestoreVisual();
        state = default;
        holder = null;
        place = null;
    }
}
