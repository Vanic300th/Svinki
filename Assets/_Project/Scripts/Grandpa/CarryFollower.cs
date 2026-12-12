using UnityEngine;

public sealed class CarryFollower
{
    private const float Extrapolation = 0.12f;
    private const float Timeout = 2f;
    private const float ArrivedDistance = 0.003f;
    private const float ArrivedDegrees = 0.5f;
    private const float CastShrink = 0.85f;
    private const float CastSkin = 0.02f;
    private const float MaxCompensation = 1.2f;
    private const int HistorySize = 64;
    private const float HistoryStep = 1f / 90f;

    private readonly Transform load;
    private readonly Rigidbody body;
    private readonly Collider[] shapes;
    private readonly SpringGrip grip;
    private readonly GrandpaTuning tuning;
    private readonly RaycastHit[] castHits = new RaycastHit[16];
    private readonly Vector3[] history = new Vector3[HistorySize];
    private readonly float[] historyTimes = new float[HistorySize];
    private Vector3 wantedPosition;
    private Quaternion wantedRotation = Quaternion.identity;
    private Vector3 wantedVelocity;
    private float heardAt;
    private float latency;
    private int historyCount;
    private int historyHead;

    public bool Following { get; private set; }
    public bool Settling { get; private set; }

    public CarryFollower(Transform load, Rigidbody body, Collider[] shapes, SpringGrip grip)
    {
        this.load = load;
        this.body = body;
        this.shapes = shapes;
        this.grip = grip;
        tuning = GrandpaTuning.Current;
    }

    public void Hear(Vector3 position, Quaternion rotation, Vector3 velocity, bool rest, float roundTrip)
    {
        wantedPosition = position;
        wantedRotation = rotation;
        wantedVelocity = rest ? Vector3.zero : velocity;
        heardAt = Time.time;
        Settling = rest;
        if (!rest) latency = roundTrip;
        Following = true;
    }

    public bool Step(float deltaTime)
    {
        if (!Following) return true;
        if (!Settling && grip.Carriers.Count == 0 && Time.time - heardAt > Timeout)
        {
            Following = false;
            return false;
        }
        Vector3 goal = wantedPosition;
        if (!Settling)
        {
            goal += wantedVelocity * Mathf.Min(Time.time - heardAt, Extrapolation);
            goal += Compensation(goal);
        }
        float share = 1f - Mathf.Exp(-tuning.carryFollowSharpness * deltaTime);
        Vector3 position = Vector3.Lerp(load.position, goal, share);
        Quaternion rotation = Quaternion.Slerp(load.rotation, wantedRotation, share);
        if (Settling && (position - wantedPosition).sqrMagnitude < ArrivedDistance * ArrivedDistance &&
            Quaternion.Angle(rotation, wantedRotation) < ArrivedDegrees)
        {
            load.SetPositionAndRotation(wantedPosition, wantedRotation);
            Following = false;
            return true;
        }
        load.SetPositionAndRotation(position, rotation);
        return true;
    }

    private Vector3 Compensation(Vector3 goal)
    {
        PlayerAvatar mine = null;
        foreach (PlayerAvatar pig in grip.Carriers)
        {
            if (pig == null || !pig.IsLocal) continue;
            mine = pig;
            break;
        }
        if (mine == null || !grip.Budges)
        {
            historyCount = 0;
            return Vector3.zero;
        }
        Vector3 now = grip.TargetFor(mine);
        Record(now);
        if (!Recall(Time.time - tuning.carryLagCompensation - latency, out Vector3 then)) return Vector3.zero;
        Vector3 shift = Vector3.ClampMagnitude((now - then) / grip.Carriers.Count, MaxCompensation);
        if (!grip.Lifted) shift.y = 0f;
        return Clear(goal, shift);
    }

    private void Record(Vector3 target)
    {
        float now = Time.time;
        int previous = (historyHead - 1 + HistorySize) % HistorySize;
        if (historyCount < 2 || now - historyTimes[previous] >= HistoryStep)
        {
            historyHead = (historyHead + 1) % HistorySize;
            historyCount = Mathf.Min(historyCount + 1, HistorySize);
        }
        history[historyHead] = target;
        historyTimes[historyHead] = now;
    }

    private bool Recall(float time, out Vector3 target)
    {
        target = default;
        if (historyCount == 0) return false;
        int newer = historyHead;
        for (int step = 1; step < historyCount; step++)
        {
            int older = (historyHead - step + HistorySize) % HistorySize;
            if (historyTimes[older] <= time)
            {
                float span = historyTimes[newer] - historyTimes[older];
                float share = span > 0f ? Mathf.Clamp01((time - historyTimes[older]) / span) : 0f;
                target = Vector3.Lerp(history[older], history[newer], share);
                return true;
            }
            newer = older;
        }
        target = history[newer];
        return true;
    }

    private Vector3 Clear(Vector3 goal, Vector3 shift)
    {
        float distance = shift.magnitude;
        if (distance < 0.001f || !Measure(goal, out Vector3 centre, out Vector3 half, out Quaternion turn)) return shift;
        Vector3 direction = shift / distance;
        int count = load.gameObject.scene.GetPhysicsScene().BoxCast(centre, half, direction, castHits, turn, distance + CastSkin,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float allowed = distance;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = castHits[i];
            if (hit.collider == null || hit.distance <= 0f || Owns(hit.collider)) continue;
            allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - CastSkin));
        }
        return direction * allowed;
    }

    private bool Measure(Vector3 goal, out Vector3 centre, out Vector3 half, out Quaternion turn)
    {
        centre = goal;
        half = default;
        turn = load.rotation;
        Vector3 shift = goal - load.position;
        bool found = false;
        var bounds = new Bounds();
        foreach (Collider shape in shapes)
        {
            if (shape == null || !shape.enabled) continue;
            if (shape is BoxCollider box && shapes.Length == 1)
            {
                centre = box.transform.TransformPoint(box.center) + shift;
                half = Vector3.Scale(box.size, box.transform.lossyScale) * (0.5f * CastShrink);
                turn = box.transform.rotation;
                return true;
            }
            if (found) bounds.Encapsulate(shape.bounds);
            else bounds = shape.bounds;
            found = true;
        }
        if (!found) return false;
        centre = bounds.center + shift;
        half = bounds.extents * CastShrink;
        turn = Quaternion.identity;
        return true;
    }

    private bool Owns(Collider shape)
    {
        if (body != null && shape.attachedRigidbody == body) return true;
        foreach (Collider own in shapes)
            if (own == shape) return true;
        return shape is CharacterController;
    }
}
