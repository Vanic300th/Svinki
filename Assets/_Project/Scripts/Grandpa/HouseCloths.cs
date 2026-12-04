using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class HouseCloths : MonoBehaviour
{
    private sealed class Cloth
    {
        public MeshFilter Filter;
        public Mesh Shared;
        public Mesh Live;
        public Vector3[] Rest;
        public Vector3[] Moved;
        public float[] Free;
        public float[] Along;
        public int Folds;
        public Vector3[] Anchors;
        public bool[] Stirred;
        public Vector3[] Offsets;
        public Vector3[] Speeds;
        public Vector3 Back;
        public bool Backed;
        public bool Ring;
        public float Stiffness;
        public float Damping;
        public float Length;
        public bool Awake;
        public bool Unusable;
    }

    private struct Walker
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public float Radius;
        public float Height;
    }

    private const int FewestFolds = 4;
    private const int MostFolds = 16;
    private const int ColumnsPerFold = 2;
    private const float ColumnStep = 0.01f;
    private const float PigRadius = 0.45f;
    private const float PigHeight = 2f;
    private const float GrandpaRadius = 0.75f;
    private const float GrandpaHeight = 3.7f;
    private const float Gravity = 9.81f;
    private const float ShortestLength = 0.3f;
    private const float PinnedBelow = 0.02f;
    private const float AnchoredAbove = 0.3f;
    private const float StillOffset = 0.003f;
    private const float StillSpeed = 0.02f;
    private const float Catch = 10f;
    private const float LongestStep = 0.05f;
    private const float SidewaysEnough = 0.05f;
    private const float TeleportStep = 1.5f;
    private const float WallSearch = 1f;
    private const float GrandpaSearchInterval = 1f;

    [SerializeField] private MeshFilter[] cloths = new MeshFilter[0];
    [Tooltip("Where each cloth can be touched, in world space. Same order as the cloths.")]
    [SerializeField] private Bounds[] areas = new Bounds[0];
    [Tooltip("Hangs in front of a wall and is never pushed back into it. Same order as the cloths.")]
    [SerializeField] private bool[] backed = new bool[0];
    [Tooltip("Hangs all the way around a table, so its two ends are neighbours. Same order as the cloths.")]
    [SerializeField] private bool[] rings = new bool[0];

    private readonly List<PlayerAvatar> pigs = new List<PlayerAvatar>();
    private readonly List<Walker> walkers = new List<Walker>();
    private readonly Dictionary<Transform, Vector3> before = new Dictionary<Transform, Vector3>();
    private readonly List<Vector2> marks = new List<Vector2>();
    private readonly HashSet<int> columns = new HashSet<int>();
    private readonly Vector3[] local = new Vector3[MostFolds];
    private readonly Vector3[] sums = new Vector3[MostFolds];
    private readonly int[] counts = new int[MostFolds];
    private Cloth[] states;
    private GrandpaTuning tuning;
    private Transform grandpa;
    private float nextGrandpaSearch;

    public int Count => cloths.Length;

    public float Stir(int index)
    {
        if (states == null || index < 0 || index >= states.Length || states[index] == null || !states[index].Awake) return 0f;
        float most = 0f;
        foreach (Vector3 offset in states[index].Offsets) most = Mathf.Max(most, offset.magnitude);
        return most;
    }

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        states = new Cloth[cloths.Length];
    }

    private void OnDisable()
    {
        if (states == null) return;
        foreach (Cloth cloth in states)
            if (cloth != null && cloth.Awake) Rest(cloth);
    }

    private void OnDestroy()
    {
        if (states == null) return;
        foreach (Cloth cloth in states)
            if (cloth != null && cloth.Live != null) Destroy(cloth.Live);
    }

    private void Update()
    {
        float deltaTime = Mathf.Min(Time.deltaTime, LongestStep);
        if (deltaTime <= 0f) return;
        Gather(deltaTime);
        for (int i = 0; i < cloths.Length; i++)
        {
            Cloth cloth = states[i];
            bool touched = Touched(i);
            if (!touched && (cloth == null || !cloth.Awake)) continue;
            if (cloth == null) cloth = states[i] = Prepare(i);
            if (cloth.Unusable) continue;
            if (!cloth.Awake) Wake(cloth);
            Simulate(cloth, areas[i], deltaTime);
            if (!touched && Still(cloth)) Rest(cloth);
            else Write(cloth);
        }
    }

    private void Gather(float deltaTime)
    {
        walkers.Clear();
        PlayerRegistry.GetPlayers(gameObject.scene, pigs);
        if (before.Count > pigs.Count + 1) before.Clear();
        foreach (PlayerAvatar pig in pigs)
            if (pig != null) Note(pig.transform, PigRadius, PigHeight, deltaTime);
        if (grandpa == null && Time.unscaledTime >= nextGrandpaSearch)
        {
            nextGrandpaSearch = Time.unscaledTime + GrandpaSearchInterval;
            foreach (GrandpaAnimator candidate in FindObjectsByType<GrandpaAnimator>())
            {
                if (candidate.gameObject.scene != gameObject.scene) continue;
                grandpa = candidate.transform;
                break;
            }
        }
        if (grandpa != null) Note(grandpa, GrandpaRadius, GrandpaHeight, deltaTime);
    }

    private void Note(Transform body, float radius, float height, float deltaTime)
    {
        Vector3 position = body.position;
        Vector3 velocity = Vector3.zero;
        if (before.TryGetValue(body, out Vector3 last))
        {
            Vector3 step = position - last;
            step.y = 0f;
            if (step.sqrMagnitude <= TeleportStep * TeleportStep) velocity = step / deltaTime;
        }
        before[body] = position;
        walkers.Add(new Walker { Position = position, Velocity = velocity, Radius = radius, Height = height });
    }

    private bool Touched(int index)
    {
        foreach (Walker walker in walkers)
        {
            var body = new Bounds(walker.Position + Vector3.up * (walker.Height * 0.5f),
                new Vector3(walker.Radius * 2f, walker.Height, walker.Radius * 2f));
            if (areas[index].Intersects(body)) return true;
        }
        return false;
    }

    private Cloth Prepare(int index)
    {
        var cloth = new Cloth { Filter = cloths[index], Backed = backed[index], Ring = rings[index] };
        Mesh mesh = cloth.Filter != null ? cloth.Filter.sharedMesh : null;
        if (mesh == null || !mesh.isReadable)
        {
            cloth.Unusable = true;
            return cloth;
        }
        mesh.GetUVs(1, marks);
        if (marks.Count != mesh.vertexCount)
        {
            cloth.Unusable = true;
            return cloth;
        }
        cloth.Shared = mesh;
        cloth.Rest = mesh.vertices;
        cloth.Moved = new Vector3[cloth.Rest.Length];
        cloth.Free = new float[cloth.Rest.Length];
        cloth.Along = new float[cloth.Rest.Length];
        columns.Clear();
        for (int i = 0; i < cloth.Rest.Length; i++)
        {
            cloth.Free[i] = Mathf.Clamp01(marks[i].x);
            cloth.Along[i] = Mathf.Clamp01(marks[i].y);
            if (cloth.Free[i] > PinnedBelow) columns.Add(Mathf.RoundToInt(cloth.Along[i] / ColumnStep));
        }
        cloth.Folds = Mathf.Clamp(columns.Count / ColumnsPerFold, FewestFolds, MostFolds);
        cloth.Anchors = new Vector3[cloth.Folds];
        cloth.Stirred = new bool[cloth.Folds];
        cloth.Offsets = new Vector3[cloth.Folds];
        cloth.Speeds = new Vector3[cloth.Folds];
        return cloth;
    }

    private void Wake(Cloth cloth)
    {
        if (cloth.Live == null)
        {
            cloth.Live = Instantiate(cloth.Shared);
            cloth.Live.name = cloth.Shared.name;
            cloth.Live.MarkDynamic();
        }
        cloth.Filter.sharedMesh = cloth.Live;
        cloth.Awake = true;

        Transform frame = cloth.Filter.transform;
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        for (int fold = 0; fold < cloth.Folds; fold++)
        {
            sums[fold] = Vector3.zero;
            counts[fold] = 0;
        }
        for (int i = 0; i < cloth.Rest.Length; i++)
        {
            if (cloth.Free[i] <= PinnedBelow) continue;
            Vector3 world = frame.TransformPoint(cloth.Rest[i]);
            low = Mathf.Min(low, world.y);
            high = Mathf.Max(high, world.y);
            if (cloth.Free[i] < AnchoredAbove) continue;
            int fold = Nearest(cloth, cloth.Along[i]);
            sums[fold] += world;
            counts[fold]++;
        }
        for (int fold = 0; fold < cloth.Folds; fold++)
        {
            cloth.Stirred[fold] = counts[fold] > 0;
            if (counts[fold] > 0) cloth.Anchors[fold] = sums[fold] / counts[fold];
            cloth.Offsets[fold] = Vector3.zero;
            cloth.Speeds[fold] = Vector3.zero;
        }
        cloth.Length = float.IsInfinity(low) ? ShortestLength : Mathf.Max(ShortestLength, high - low);
        cloth.Stiffness = tuning.clothStiffness * Gravity / cloth.Length;
        cloth.Damping = 2f * tuning.clothDamping * Mathf.Sqrt(cloth.Stiffness);
        if (cloth.Backed) FindWall(cloth, frame);
    }

    private void FindWall(Cloth cloth, Transform frame)
    {
        Vector3 centre = cloth.Filter.GetComponent<Renderer>().bounds.center;
        Vector3 forward = frame.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            cloth.Backed = false;
            return;
        }
        forward.Normalize();
        PhysicsScene physics = gameObject.scene.GetPhysicsScene();
        bool ahead = physics.Raycast(centre, forward, out RaycastHit front, WallSearch, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        bool behind = physics.Raycast(centre, -forward, out RaycastHit rear, WallSearch, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (!ahead && !behind) cloth.Backed = false;
        else cloth.Back = !behind || ahead && front.distance < rear.distance ? forward : -forward;
    }

    private static int Nearest(Cloth cloth, float along)
    {
        if (cloth.Ring) return Mathf.RoundToInt(along * cloth.Folds) % cloth.Folds;
        return Mathf.Clamp(Mathf.RoundToInt(along * (cloth.Folds - 1)), 0, cloth.Folds - 1);
    }

    private void Simulate(Cloth cloth, Bounds area, float deltaTime)
    {
        int folds = cloth.Folds;
        for (int fold = 0; fold < folds; fold++)
        {
            if (!cloth.Stirred[fold]) continue;
            Vector3 offset = cloth.Offsets[fold];
            Vector3 speed = cloth.Speeds[fold];
            Vector3 pull = -cloth.Stiffness * offset - cloth.Damping * speed;
            int left = cloth.Ring ? (fold + folds - 1) % folds : fold - 1;
            int right = cloth.Ring ? (fold + 1) % folds : fold + 1;
            if (left >= 0 && cloth.Stirred[left]) pull += (cloth.Offsets[left] - offset) * tuning.clothSpread;
            if (right < folds && cloth.Stirred[right]) pull += (cloth.Offsets[right] - offset) * tuning.clothSpread;
            speed += pull * deltaTime;

            Vector3 point = cloth.Anchors[fold] + offset;
            foreach (Walker walker in walkers)
            {
                if (walker.Position.y > area.max.y || walker.Position.y + walker.Height < area.min.y) continue;
                Vector3 away = point - walker.Position;
                away.y = 0f;
                float distance = away.magnitude;
                float reach = walker.Radius + tuning.clothReach;
                if (distance >= reach) continue;
                float share = 1f - distance / reach;
                Vector3 push = Aside(cloth, away, walker.Velocity);
                Vector3 wanted = push * (tuning.clothPush * share) + walker.Velocity * (tuning.clothDrag * share);
                speed = Vector3.Lerp(speed, wanted, Mathf.Clamp01(Catch * share * deltaTime));
            }

            offset += speed * deltaTime;
            offset.y = 0f;
            speed.y = 0f;
            if (cloth.Backed)
            {
                float into = Vector3.Dot(offset, cloth.Back);
                if (into > 0f) offset -= cloth.Back * into;
                into = Vector3.Dot(speed, cloth.Back);
                if (into > 0f) speed -= cloth.Back * into;
            }
            float most = tuning.clothMaxOffset;
            if (offset.sqrMagnitude > most * most)
            {
                offset = offset.normalized * most;
                speed *= 0.5f;
            }
            cloth.Offsets[fold] = offset;
            cloth.Speeds[fold] = speed;
        }
    }

    private static Vector3 Aside(Cloth cloth, Vector3 away, Vector3 velocity)
    {
        velocity.y = 0f;
        if (cloth.Backed)
        {
            away -= cloth.Back * Vector3.Dot(away, cloth.Back);
            velocity -= cloth.Back * Vector3.Dot(velocity, cloth.Back);
        }
        if (away.sqrMagnitude > SidewaysEnough * SidewaysEnough) return away.normalized;
        if (velocity.sqrMagnitude > 0.01f) return velocity.normalized;
        return away.sqrMagnitude > 0.000001f ? away.normalized : Vector3.zero;
    }

    private static bool Still(Cloth cloth)
    {
        for (int fold = 0; fold < cloth.Folds; fold++)
            if (cloth.Offsets[fold].sqrMagnitude > StillOffset * StillOffset || cloth.Speeds[fold].sqrMagnitude > StillSpeed * StillSpeed) return false;
        return true;
    }

    private void Write(Cloth cloth)
    {
        Transform frame = cloth.Filter.transform;
        Vector3 up = frame.InverseTransformVector(Vector3.up);
        int folds = cloth.Folds;
        for (int fold = 0; fold < folds; fold++) local[fold] = frame.InverseTransformVector(cloth.Offsets[fold]);
        int last = folds - 1;
        for (int i = 0; i < cloth.Rest.Length; i++)
        {
            float free = cloth.Free[i];
            if (free <= PinnedBelow)
            {
                cloth.Moved[i] = cloth.Rest[i];
                continue;
            }
            float place = cloth.Along[i] * (cloth.Ring ? folds : last);
            int first = Mathf.FloorToInt(place);
            float blend = place - first;
            int second;
            if (cloth.Ring)
            {
                first %= folds;
                second = (first + 1) % folds;
            }
            else
            {
                first = Mathf.Min(first, last);
                second = Mathf.Min(first + 1, last);
            }
            float weight = free * Mathf.Sqrt(free);
            float reach = Vector3.LerpUnclamped(cloth.Offsets[first], cloth.Offsets[second], blend).magnitude * weight;
            float lift = Mathf.Min(reach, reach * reach / (2f * Mathf.Max(ShortestLength, cloth.Length * free)));
            cloth.Moved[i] = cloth.Rest[i] + Vector3.LerpUnclamped(local[first], local[second], blend) * weight + up * lift;
        }
        cloth.Live.vertices = cloth.Moved;
        cloth.Live.RecalculateBounds();
    }

    private static void Rest(Cloth cloth)
    {
        cloth.Awake = false;
        if (cloth.Filter != null) cloth.Filter.sharedMesh = cloth.Shared;
        for (int fold = 0; fold < cloth.Folds; fold++)
        {
            cloth.Offsets[fold] = Vector3.zero;
            cloth.Speeds[fold] = Vector3.zero;
        }
    }
}
