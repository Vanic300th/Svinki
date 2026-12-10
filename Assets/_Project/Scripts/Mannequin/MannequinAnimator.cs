using System.Collections.Generic;
using UnityEngine;

public class MannequinAnimator : MonoBehaviour
{
    public enum Command : byte { None = 0, StartMoving = 1, Settle = 2, Freeze = 3, Attack = 4, Scare = 5 }
    private float scareUntil;
    private Vector3 modelRestPosition;

    private static readonly int SpeedParam = Animator.StringToHash("Speed");
    private const string LocomotionState = "Locomotion";

    [SerializeField] private Animator animator;

    [Header("Замирание")]
    [Tooltip("Состояние в Animator, в которое манекен всегда перетекает при замирании (первый кадр Idle_Loop)")]
    [SerializeField] private string restPoseState = "RestPose";
    [Tooltip("Выключено: всегда перетекает в позу покоя (стоит прямо, руки вниз). Включено: старые случайные позы")]
    [SerializeField] private bool randomFreezePoses = false;

    [Header("Случайные позы (только если включено Random Freeze Poses)")]
    [Tooltip("Позы, в которые манекен может «дотянуться» перед замиранием (имена клипов)")]
    [SerializeField] private string[] freezePoses =
    {
        "Punch_Jab", "Punch_Cross", "Sword_Attack", "Spell_Simple_Shoot",
        "Interact", "PickUp_Table", "Hit_Head", "Hit_Chest"
    };
    [Tooltip("Шанс сменить позу при замирании. Иначе замирает прямо в текущем шаге")]
    [Range(0f, 1f)] [SerializeField] private float poseSwapChance = 0.6f;
    [Tooltip("Из какой части клипа брать случайный кадр позы")]
    [SerializeField] private Vector2 poseTimeRange = new Vector2(0.25f, 0.75f);

    [Header("Атака")]
    [SerializeField] private string attackClip = "Punch_Cross";

    [Header("Движение")]
    [Tooltip("Скорость проигрывания ходьбы и бега (у маленьких манекенов ноги короче — им нужно быстрее)")]
    [SerializeField] private float moveAnimationSpeed = 1f;

    [Header("Голова")]
    [Tooltip("Доворачивать голову к игроку в конце замирания. Выдаёт живого манекена, поэтому по умолчанию выключено")]
    [SerializeField] private bool turnHeadToPlayer = false;
    [SerializeField] private Transform headBone;
    [Range(0f, 1f)] [SerializeField] private float headLookWeight = 0.85f;
    [SerializeField] private float headMaxAngle = 75f;

    private readonly Dictionary<string, float> clipLengths = new();
    private bool settling;
    private float settleTimer, settleDuration, settleHoldPart;
    private float headWeight, headWeightTarget;
    private Vector3 headLookTarget;
    private Transform headTarget;
    private Vector3 headLocalForward;
    private bool hasRestState;

    public float AttackLength => GetLength(attackClip, 1f);
    public float MoveSpeed { get; private set; }
    public float MoveAnimationSpeed { get => moveAnimationSpeed; set => moveAnimationSpeed = value; }
    public event System.Action<Command, float> Commanded;

    private bool hasCommand;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        modelRestPosition = animator.transform.localPosition;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        if (animator.runtimeAnimatorController != null)
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                clipLengths[ShortName(clip.name)] = clip.length;

        if (headBone != null)
            headLocalForward = Quaternion.Inverse(headBone.rotation) * transform.forward;

        hasRestState = animator.HasState(0, Animator.StringToHash(restPoseState));
        if (!hasRestState)
            Debug.LogWarning($"[Mannequin] В Animator нет состояния {restPoseState}. " +
                             "Перезапусти Unity или выбери Tools > Mannequin > Add Rest Pose.", this);
    }

    private void Start()
    {
        if (hasCommand) return;
        if (randomFreezePoses && freezePoses.Length > 0)
        {
            string pose = freezePoses[Random.Range(0, freezePoses.Length)];
            animator.Play(pose, 0, Random.Range(poseTimeRange.x, poseTimeRange.y));
            animator.speed = 0f;
        }
        else
        {
            SnapToRestPose();
        }
    }

    public void SetMoveSpeed(float metersPerSecond)
    {
        MoveSpeed = metersPerSecond;
        animator.SetFloat(SpeedParam, metersPerSecond, 0.1f, Time.deltaTime);
    }

    public void StartMoving()
    {
        hasCommand = true;
        settling = false;
        animator.speed = moveAnimationSpeed;
        animator.CrossFadeInFixedTime(LocomotionState, 0.15f, 0);
        headWeightTarget = 0f;
        Commanded?.Invoke(Command.StartMoving, 0f);
    }

    public void Execute(Command command, float duration)
    {
        switch (command)
        {
            case Command.StartMoving: StartMoving(); break;
            case Command.Settle: BeginSettle(duration, null); break;
            case Command.Freeze: Freeze(); break;
            case Command.Attack: PlayAttack(); break;
            case Command.Scare: PlayScare(); break;
        }
    }

    public void BeginSettle(float duration, Transform lookAt)
    {
        BeginSettle(duration, lookAt, false);
    }

    public void BeginSettle(float duration, Transform lookAt, bool keepCurrentPose)
    {
        hasCommand = true;
        Commanded?.Invoke(Command.Settle, duration);
        settling = true;
        settleTimer = 0f;
        settleDuration = Mathf.Max(0.01f, duration);
        settleHoldPart = 0f;
        animator.speed = 1f;

        if (!randomFreezePoses)
        {
            settleHoldPart = 1f;
            if (hasRestState)
                animator.CrossFadeInFixedTime(restPoseState, settleDuration * 0.9f, 0, 0f);
            else
            {
                animator.SetFloat(SpeedParam, 0f);
                animator.CrossFadeInFixedTime(LocomotionState, settleDuration * 0.9f, 0);
            }
        }
        else if (!keepCurrentPose && freezePoses.Length > 0 && Random.value < poseSwapChance)
        {
            string pose = freezePoses[Random.Range(0, freezePoses.Length)];
            float t = Random.Range(poseTimeRange.x, poseTimeRange.y) * GetLength(pose, 1f);
            settleHoldPart = 0.6f;
            animator.CrossFadeInFixedTime(pose, settleDuration * settleHoldPart, 0, t);
        }

        headTarget = lookAt;
        headWeightTarget = turnHeadToPlayer && lookAt != null ? headLookWeight : 0f;
    }

    public void Freeze()
    {
        hasCommand = true;
        Commanded?.Invoke(Command.Freeze, 0f);
        settling = false;
        if (!randomFreezePoses && hasRestState)
            SnapToRestPose();
        else
            animator.speed = 0f;
        if (headTarget != null) headLookTarget = headTarget.position;
        headTarget = null;
        headWeight = headWeightTarget;
    }

    public void PlayAttack()
    {
        hasCommand = true;
        Commanded?.Invoke(Command.Attack, 0f);
        settling = false;
        animator.speed = 1f;
        animator.CrossFadeInFixedTime(attackClip, 0.1f, 0);
        headWeightTarget = 0f;
    }
    public void PlayScare()
    {
        scareUntil = Time.time + .45f;
        Commanded?.Invoke(Command.Scare, 0f);
    }

    private void SnapToRestPose()
    {
        if (!hasRestState) return;
        animator.speed = 1f;
        animator.Play(restPoseState, 0, 0f);
    }

    private void Update()
    {
        if (!settling) return;
        settleTimer += Time.deltaTime;
        float t = Mathf.Clamp01(settleTimer / settleDuration);

        float slowT = Mathf.InverseLerp(settleHoldPart, 1f, t);
        animator.speed = 1f - slowT * slowT * (3f - 2f * slowT);

        headWeight = headWeightTarget * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, t));
    }

    private void LateUpdate()
    {
        if (animator.transform != transform)
        {
            float t = Mathf.Clamp01((scareUntil - Time.time) / .45f);
            animator.transform.localPosition = modelRestPosition + Vector3.forward * (.38f * Mathf.Sin(t * Mathf.PI));
        }
        if (!settling && headWeightTarget == 0f)
            headWeight = Mathf.MoveTowards(headWeight, 0f, Time.deltaTime * 4f);

        if (headBone != null && headWeight > 0.001f) ApplyHeadLook();
    }

    private void ApplyHeadLook()
    {
        if (headTarget != null) headLookTarget = headTarget.position;

        Vector3 currentForward = headBone.rotation * headLocalForward;
        Vector3 desired = (headLookTarget - headBone.position).normalized;
        if (desired == Vector3.zero) return;
        desired = Vector3.RotateTowards(currentForward, desired, headMaxAngle * Mathf.Deg2Rad, 0f);
        Quaternion delta = Quaternion.FromToRotation(currentForward, desired);
        headBone.rotation = Quaternion.Slerp(Quaternion.identity, delta, headWeight) * headBone.rotation;
    }

    private static string ShortName(string clipName)
    {
        int bar = clipName.LastIndexOf('|');
        return bar >= 0 ? clipName.Substring(bar + 1) : clipName;
    }

    private float GetLength(string clipName, float fallback)
    {
        return clipLengths.TryGetValue(clipName, out float length) ? length : fallback;
    }
}
