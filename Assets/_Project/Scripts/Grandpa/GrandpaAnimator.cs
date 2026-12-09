using System;
using System.Collections.Generic;
using UnityEngine;

public enum GrandpaAction : byte
{
    None = 0, Catch = 1, CatchMiss = 2, MeleeSweep = 3, MeleeChop = 4,
    ReleaseFloor = 5, ReleaseFire = 6, ReleaseTable = 7, ReleaseThrow = 8,
    FistShake = 9, HairPull = 10, Happy = 11, Stomp = 12, BreathIn = 13, BreathOut = 14,
    SlipFall = 15, TripFall = 16
}

public enum GrandpaGait : byte { Normal = 0, Carry = 1, Crouch = 2 }

[DisallowMultipleComponent]
public sealed class GrandpaAnimator : MonoBehaviour
{
    public const int UpperBodyLayer = 1;
    public const string LocomotionState = "Locomotion";
    public const string EmptyState = "Empty";

    private static readonly int SpeedParameter = Animator.StringToHash("Speed");
    private static readonly int RateParameter = Animator.StringToHash("LocomotionRate");
    private static readonly int GaitParameter = Animator.StringToHash("Gait");

    [SerializeField] private Animator animator;
    [SerializeField] private Transform pigSocket;
    [SerializeField] private Transform head;

    private readonly Dictionary<string, float> lengths = new Dictionary<string, float>();
    private GrandpaTuning tuning;
    private Vector3 lastPosition;
    private float smoothedSpeed, gaitBlend;

    public event Action<GrandpaAction, float> Played;
    public event Action<GrandpaGait> GaitChanged;

    public Transform PigSocket => pigSocket;
    public Transform Head => head;
    public GrandpaGait Gait { get; private set; }
    public float Speed => smoothedSpeed;

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                if (clip != null) lengths[clip.name] = clip.length;
        lastPosition = transform.position;
    }

    private void OnEnable() => lastPosition = transform.position;

    public static string StateName(GrandpaAction action, out int layer)
    {
        layer = action == GrandpaAction.MeleeSweep ? UpperBodyLayer : 0;
        switch (action)
        {
            case GrandpaAction.Catch: return "Catch";
            case GrandpaAction.CatchMiss: return "Catch_Miss";
            case GrandpaAction.MeleeSweep: return "Melee_Sweep";
            case GrandpaAction.MeleeChop: return "Melee_Chop";
            case GrandpaAction.ReleaseFloor: return "Release_Floor";
            case GrandpaAction.ReleaseFire: return "Release_Fire";
            case GrandpaAction.ReleaseTable: return "Release_Table";
            case GrandpaAction.ReleaseThrow: return "Release_Throw";
            case GrandpaAction.FistShake: return "Emote_FistShake";
            case GrandpaAction.HairPull: return "Emote_HairPull";
            case GrandpaAction.Happy: return "Emote_Happy";
            case GrandpaAction.Stomp: return "Emote_Stomp";
            case GrandpaAction.BreathIn: return "Emote_OutOfBreath_In";
            case GrandpaAction.BreathOut: return "Emote_OutOfBreath_Out";
            case GrandpaAction.SlipFall: return "Slip_Fall";
            case GrandpaAction.TripFall: return "Trip_Fall";
            default: return null;
        }
    }

    public float Length(GrandpaAction action)
    {
        string state = StateName(action, out _);
        return state != null && lengths.TryGetValue(state, out float length) ? length : 0f;
    }

    public void Play(GrandpaAction action, float offsetSeconds = 0f)
    {
        Execute(action, offsetSeconds);
        Played?.Invoke(action, offsetSeconds);
    }

    public void Execute(GrandpaAction action, float offsetSeconds)
    {
        if (animator == null || !animator.isActiveAndEnabled) return;
        string state = StateName(action, out int layer);
        if (state == null)
        {
            animator.CrossFadeInFixedTime(LocomotionState, 0.15f, 0);
            animator.CrossFadeInFixedTime(EmptyState, 0.1f, UpperBodyLayer);
            return;
        }
        animator.CrossFadeInFixedTime(state, 0.1f, layer, Mathf.Max(0f, offsetSeconds));
    }

    public void SetGait(GrandpaGait gait)
    {
        if (Gait == gait) return;
        ApplyGait(gait);
        GaitChanged?.Invoke(gait);
    }

    public void ApplyGait(GrandpaGait gait) => Gait = gait;

    private void Update()
    {
        if (animator == null || Time.deltaTime <= 0f) return;
        Vector3 moved = transform.position - lastPosition;
        lastPosition = transform.position;
        moved.y = 0f;
        float speed = moved.magnitude / Time.deltaTime;
        if (speed > 30f) speed = 0f;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, 1f - Mathf.Exp(-Time.deltaTime * 12f));
        gaitBlend = Mathf.MoveTowards(gaitBlend, (float)Gait, Time.deltaTime * 6f);

        animator.SetFloat(SpeedParameter, Mathf.Clamp01(smoothedSpeed / 0.6f));
        float rate = smoothedSpeed > 0.3f ? Mathf.Clamp(smoothedSpeed / tuning.walkClipSpeed, 0.7f, tuning.maxLocomotionRate) : 1f;
        animator.SetFloat(RateParameter, rate);
        animator.SetFloat(GaitParameter, gaitBlend);
    }
}
