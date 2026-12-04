using System.Collections.Generic;
using UnityEngine;

public enum HouseSwingKind : byte { Hook = 0, Nail = 1 }

[DisallowMultipleComponent]
public sealed class HouseSwings : MonoBehaviour
{
    private const float PigRadius = 0.5f;
    private const float PigHeight = 2.1f;
    private const float GrandpaRadius = 0.75f;
    private const float GrandpaHeight = 3.7f;
    private const float FullPushSpeed = 6f;
    private const float Gravity = 9.81f;
    private const float ShortestArm = 0.25f;
    private const float NailStiffening = 2f;
    private const float NailDamping = 3f;
    private const float RestAngle = 0.05f;
    private const float RestSpeed = 0.2f;
    private const float GrandpaSearchInterval = 1f;
    private const float TeleportStep = 1.5f;

    [SerializeField] private Transform[] items = new Transform[0];
    [SerializeField] private HouseSwingKind[] kinds = new HouseSwingKind[0];
    [Tooltip("The point each thing hangs from, in its own space. Same order as the things.")]
    [SerializeField] private Vector3[] pivots = new Vector3[0];
    [Tooltip("Where each thing can be bumped, in world space. Same order as the things.")]
    [SerializeField] private Bounds[] areas = new Bounds[0];
    [SerializeField] private Transform[] pendulums = new Transform[0];

    private readonly List<PlayerAvatar> walkers = new List<PlayerAvatar>();
    private readonly Dictionary<Transform, Vector3> before = new Dictionary<Transform, Vector3>();
    private Vector3[] restPositions;
    private Quaternion[] restRotations;
    private Vector3[] pivotPoints;
    private float[] stiffness;
    private float[] damping;
    private Vector2[] angles;
    private Vector2[] speeds;
    private bool[] moving;
    private Quaternion[] pendulumRests;
    private float[] pendulumPhases;
    private GrandpaTuning tuning;
    private Transform grandpa;
    private float nextGrandpaSearch;

    public int Count => items.Length;

    public float Swing(int index) => moving != null && index >= 0 && index < moving.Length && moving[index] ? angles[index].magnitude : 0f;

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        int count = items.Length;
        restPositions = new Vector3[count];
        restRotations = new Quaternion[count];
        pivotPoints = new Vector3[count];
        stiffness = new float[count];
        damping = new float[count];
        angles = new Vector2[count];
        speeds = new Vector2[count];
        moving = new bool[count];
        for (int i = 0; i < count; i++)
        {
            Transform item = items[i];
            if (item == null) continue;
            restPositions[i] = item.position;
            restRotations[i] = item.rotation;
            pivotPoints[i] = item.TransformPoint(pivots[i]);
            float arm = Mathf.Max(ShortestArm, Vector3.Distance(pivotPoints[i], areas[i].center));
            bool nail = kinds[i] == HouseSwingKind.Nail;
            stiffness[i] = tuning.swingStiffness * Gravity / arm * (nail ? NailStiffening : 1f);
            damping[i] = 2f * tuning.swingDampingRatio * Mathf.Sqrt(stiffness[i]) * (nail ? NailDamping : 1f);
        }
        pendulumRests = new Quaternion[pendulums.Length];
        pendulumPhases = new float[pendulums.Length];
        for (int i = 0; i < pendulums.Length; i++)
        {
            if (pendulums[i] == null) continue;
            pendulumRests[i] = pendulums[i].localRotation;
            pendulumPhases[i] = i * 0.37f;
        }
    }

    private void OnDisable()
    {
        if (moving == null) return;
        for (int i = 0; i < items.Length; i++)
            if (moving[i]) Settle(i);
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return;
        PlayerRegistry.GetPlayers(gameObject.scene, walkers);
        FindGrandpa();
        if (before.Count > walkers.Count + 1) before.Clear();
        foreach (PlayerAvatar walker in walkers)
            if (walker != null) Touch(walker.transform, PigRadius, PigHeight, deltaTime);
        if (grandpa != null) Touch(grandpa, GrandpaRadius, GrandpaHeight, deltaTime);
        for (int i = 0; i < items.Length; i++)
            if (moving[i]) Step(i, deltaTime);
        Tick();
    }

    private void FindGrandpa()
    {
        if (grandpa != null || Time.unscaledTime < nextGrandpaSearch) return;
        nextGrandpaSearch = Time.unscaledTime + GrandpaSearchInterval;
        foreach (GrandpaAnimator candidate in FindObjectsByType<GrandpaAnimator>())
        {
            if (candidate.gameObject.scene != gameObject.scene) continue;
            grandpa = candidate.transform;
            break;
        }
    }

    private void Touch(Transform walker, float radius, float height, float deltaTime)
    {
        Vector3 position = walker.position;
        bool known = before.TryGetValue(walker, out Vector3 last);
        before[walker] = position;
        if (!known) return;
        Vector3 step = position - last;
        step.y = 0f;
        if (step.sqrMagnitude > TeleportStep * TeleportStep) return;
        Vector3 velocity = step / deltaTime;
        float push = Mathf.Clamp01(velocity.magnitude / FullPushSpeed);
        if (push <= 0f) return;
        var body = new Bounds(position + Vector3.up * (height * 0.5f), new Vector3(radius * 2f, height, radius * 2f));
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == null || !areas[i].Intersects(body)) continue;
            float kick = push * tuning.swingPushDegrees;
            if (kinds[i] == HouseSwingKind.Hook)
            {
                Vector3 away = areas[i].center - position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.0001f) away = velocity;
                away.Normalize();
                speeds[i] += new Vector2(-away.z, away.x) * kick;
            }
            else
            {
                Vector3 side = restRotations[i] * Vector3.right;
                speeds[i].x += Mathf.Sign(Vector3.Dot(side, velocity) + 0.001f) * kick * tuning.swingNailShare;
            }
            moving[i] = true;
        }
    }

    private void Step(int index, float deltaTime)
    {
        bool nail = kinds[index] == HouseSwingKind.Nail;
        float limit = nail ? tuning.swingNailMaxDegrees : tuning.swingHookMaxDegrees;
        Vector2 angle = angles[index];
        Vector2 speed = speeds[index];
        speed += (-stiffness[index] * angle - damping[index] * speed) * deltaTime;
        angle += speed * deltaTime;
        if (nail)
        {
            angle.y = 0f;
            speed.y = 0f;
        }
        if (angle.magnitude > limit)
        {
            angle = angle.normalized * limit;
            speed *= 0.5f;
        }
        angles[index] = angle;
        speeds[index] = speed;
        if (angle.magnitude < RestAngle && speed.magnitude < RestSpeed)
        {
            Settle(index);
            return;
        }
        Quaternion turn = nail
            ? Quaternion.AngleAxis(angle.x, restRotations[index] * Vector3.forward)
            : Quaternion.AngleAxis(angle.x, Vector3.right) * Quaternion.AngleAxis(angle.y, Vector3.forward);
        Vector3 pivot = pivotPoints[index];
        items[index].SetPositionAndRotation(pivot + turn * (restPositions[index] - pivot), turn * restRotations[index]);
    }

    private void Settle(int index)
    {
        moving[index] = false;
        angles[index] = Vector2.zero;
        speeds[index] = Vector2.zero;
        if (items[index] != null) items[index].SetPositionAndRotation(restPositions[index], restRotations[index]);
    }

    private void Tick()
    {
        if (pendulums.Length == 0) return;
        float period = Mathf.Max(0.2f, tuning.pendulumSeconds);
        float time = Time.time;
        for (int i = 0; i < pendulums.Length; i++)
        {
            if (pendulums[i] == null) continue;
            float angle = tuning.pendulumDegrees * Mathf.Sin((time / period + pendulumPhases[i]) * Mathf.PI * 2f);
            pendulums[i].localRotation = pendulumRests[i] * Quaternion.AngleAxis(angle, Vector3.forward);
        }
    }
}
