using System.Collections.Generic;
using UnityEngine;

public enum HouseSpinKind : byte { Free = 0, Spring = 1, Steady = 2 }

[DisallowMultipleComponent]
public sealed class HouseSpinners : MonoBehaviour
{
    private const float PigRadius = 0.5f;
    private const float PigHeight = 2.1f;
    private const float GrandpaRadius = 0.75f;
    private const float GrandpaHeight = 3.7f;
    private const float TouchMargin = 0.2f;
    private const float FullPushSpeed = 6f;
    private const float KickDegrees = 420f;
    private const float FastestDegrees = 900f;
    private const float FreeDamping = 0.8f;
    private const float SpringStiffness = 45f;
    private const float SpringDamping = 5f;
    private const float SpringLimit = 150f;
    private const float RestSpeed = 3f;
    private const float RestAngle = 0.5f;
    private const float GrandpaSearchInterval = 1f;
    private const float TeleportStep = 1.5f;

    [SerializeField] private Transform[] parts = new Transform[0];
    [Tooltip("The turning axis of each part, in the part's own space.")]
    [SerializeField] private Vector3[] axes = new Vector3[0];
    [SerializeField] private HouseSpinKind[] kinds = new HouseSpinKind[0];
    [Tooltip("Degrees per second for parts that turn all the time.")]
    [SerializeField] private float[] rates = new float[0];

    private readonly List<PlayerAvatar> walkers = new List<PlayerAvatar>();
    private readonly Dictionary<Transform, Vector3> before = new Dictionary<Transform, Vector3>();
    private Quaternion[] rests;
    private Vector3[] centres;
    private float[] reaches;
    private float[] angles;
    private float[] speeds;
    private bool[] moving;
    private Transform grandpa;
    private float nextGrandpaSearch;

    public int Count => parts.Length;

    public float Speed(int index) => speeds != null && index >= 0 && index < speeds.Length ? speeds[index] : 0f;

    private void Awake()
    {
        int count = parts.Length;
        rests = new Quaternion[count];
        centres = new Vector3[count];
        reaches = new float[count];
        angles = new float[count];
        speeds = new float[count];
        moving = new bool[count];
        for (int i = 0; i < count; i++)
        {
            Transform part = parts[i];
            if (part == null) continue;
            rests[i] = part.localRotation;
            Bounds local = LocalBounds(part);
            centres[i] = local.center;
            reaches[i] = local.extents.magnitude + TouchMargin;
            moving[i] = kinds[i] == HouseSpinKind.Steady;
        }
    }

    private static Bounds LocalBounds(Transform part)
    {
        bool measured = false;
        var bounds = new Bounds(Vector3.zero, Vector3.zero);
        foreach (MeshFilter filter in part.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds mesh = filter.sharedMesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                Vector3 point = part.InverseTransformPoint(filter.transform.TransformPoint(mesh.center + Vector3.Scale(mesh.extents, sign)));
                if (measured) bounds.Encapsulate(point);
                else bounds = new Bounds(point, Vector3.zero);
                measured = true;
            }
        }
        return bounds;
    }

    private void OnDisable()
    {
        if (rests == null) return;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == null) continue;
            parts[i].localRotation = rests[i];
            angles[i] = 0f;
            speeds[i] = 0f;
        }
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
        for (int i = 0; i < parts.Length; i++)
            if (moving[i] && parts[i] != null) Step(i, deltaTime);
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
        for (int i = 0; i < parts.Length; i++)
        {
            Transform part = parts[i];
            if (part == null || kinds[i] == HouseSpinKind.Steady) continue;
            Vector3 centre = part.TransformPoint(centres[i]);
            if (centre.y + reaches[i] < position.y || centre.y - reaches[i] > position.y + height) continue;
            Vector3 offset = centre - position;
            offset.y = 0f;
            if (offset.magnitude > radius + reaches[i]) continue;
            Vector3 axis = part.TransformDirection(axes[i]).normalized;
            float side = Vector3.Dot(Vector3.Cross(axis, offset), velocity);
            speeds[i] = Mathf.Clamp(speeds[i] + Mathf.Sign(side + 0.0001f) * push * KickDegrees * deltaTime * 6f, -FastestDegrees, FastestDegrees);
            moving[i] = true;
        }
    }

    private void Step(int index, float deltaTime)
    {
        switch (kinds[index])
        {
            case HouseSpinKind.Steady:
                angles[index] = Mathf.Repeat(angles[index] + rates[index] * deltaTime, 360f);
                break;
            case HouseSpinKind.Spring:
                speeds[index] += (-SpringStiffness * angles[index] - SpringDamping * speeds[index]) * deltaTime;
                angles[index] = Mathf.Clamp(angles[index] + speeds[index] * deltaTime, -SpringLimit, SpringLimit);
                if (Mathf.Abs(angles[index]) < RestAngle && Mathf.Abs(speeds[index]) < RestSpeed)
                {
                    angles[index] = 0f;
                    speeds[index] = 0f;
                    moving[index] = false;
                }
                break;
            default:
                speeds[index] *= Mathf.Exp(-FreeDamping * deltaTime);
                angles[index] = Mathf.Repeat(angles[index] + speeds[index] * deltaTime, 360f);
                if (Mathf.Abs(speeds[index]) < RestSpeed)
                {
                    speeds[index] = 0f;
                    moving[index] = false;
                }
                break;
        }
        parts[index].localRotation = rests[index] * Quaternion.AngleAxis(angles[index], axes[index]);
    }
}
