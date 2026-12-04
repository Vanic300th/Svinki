using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[DefaultExecutionOrder(210)]
public sealed class GrandpaFood : MonoBehaviour
{
    public const float Reach = 1.6f;
    public const float SmallestStandIn = 0.45f;
    private const float DroppedReach = 2f;
    private const float HeldScale = 0.55f;
    private const float FloorGap = 0.01f;
    private const float TopShare = 0.8f;
    private const float DropDistance = .9f;
    private const float DefaultBodyRadius = .45f;
    private const float BodyGap = .05f;
    private const float DropStep = .1f;
    private const float DropProbeHeight = .6f;
    private const float WallGap = .2f;
    private const float FootprintShare = .85f;
    private const int FootprintRays = 8;
    private const float SideProbeHeight = .15f;
    private const float TopProbeHeight = .4f;
    private const float LevelTolerance = .1f;
    private static readonly List<GrandpaFood> items = new List<GrandpaFood>();
    private static readonly float[] DropTurns = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };

    [SerializeField] private FoodDefinition definition;

    [Header("Parts, assembled in the editor")]
    [SerializeField] private Transform view;
    [SerializeField] private BoxCollider pickup;
    [Tooltip("One model per stage. Empty where the dish has no model yet: the stand-in shows instead.")]
    [SerializeField] private GameObject[] stageModels = new GameObject[0];
    [Tooltip("The box a pig grabs for each stage, in the space of the view.")]
    [SerializeField] private Bounds[] stageBounds = new Bounds[0];
    [SerializeField] private GameObject standIn;
    [SerializeField] private GameObject leftover;

    private HouseFood registry;
    private int index = -1;
    private Vector3 home;
    private Quaternion homeRotation = Quaternion.identity;

    private bool Built => definition != null && view != null && pickup != null && leftover != null &&
        stageModels.Length == StageCount && stageBounds.Length == StageCount;

    public PlayerAvatar Holder { get; private set; }
    public int Id => index;
    public FoodDefinition Definition => definition;
    public int StageCount => definition != null ? definition.StageCount : 1;
    public int Stage => registry != null ? registry.State(index).Stage : 0;
    public bool IsEaten => Stage >= StageCount;
    public bool Moved => registry != null && registry.State(index).Moved;
    public string DisplayName => definition != null ? definition.DisplayName : name;

    public bool Present
    {
        get
        {
            Vector3 position = home;
            Quaternion rotation = homeRotation;
            return Moved || registry == null || registry.Pose(index, ref position, ref rotation);
        }
    }

    public static GrandpaFood Find(Scene scene, int id)
    {
        foreach (var item in items)
            if (item.index == id && item.gameObject.scene == scene) return item;
        return null;
    }

    public static GrandpaFood HeldBy(PlayerAvatar player)
    {
        if (player == null) return null;
        foreach (var item in items)
            if (item.Holder == player && !item.IsEaten) return item;
        return null;
    }

    public string Portions(bool russian)
    {
        int left = StageCount - Stage;
        if (Stage <= 0 || left <= 0) return DisplayName;
        return DisplayName + (russian ? " · осталось " + left + " из " + StageCount : " · " + left + " of " + StageCount + " left");
    }

    internal void Bind(HouseFood owner, int slot)
    {
        registry = owner;
        index = slot;
        home = transform.position;
        homeRotation = transform.rotation;
    }

    private void Start()
    {
        if (!Built) Debug.LogWarning("Food " + name + " has no assembled parts. Run Svinki > Grandpa's Fridge > Prepare house.", this);
        Refresh();
    }

    private void OnEnable()
    {
        if (!items.Contains(this)) items.Add(this);
        if (view != null) view.gameObject.SetActive(true);
        if (Built) Refresh();
    }

    private void OnDisable()
    {
        items.Remove(this);
        if (view != null) view.gameObject.SetActive(false);
    }

    public static void Fit(Transform primitive, FoodDefinition dish, Vector3 size)
    {
        float halfHeight = dish.Shape == PrimitiveType.Cylinder || dish.Shape == PrimitiveType.Capsule ? size.y : size.y * 0.5f;
        primitive.localScale = size;
        primitive.localPosition = Vector3.up * halfHeight;
    }

    public static Vector3 StandInSize(FoodDefinition dish, int stage)
    {
        float share = (float)(dish.StageCount - stage) / dish.StageCount;
        return dish.Size * Mathf.Lerp(SmallestStandIn, 1f, share);
    }

    internal void Refresh()
    {
        if (!Built) return;
        int stage = Stage;
        int count = StageCount;
        bool eaten = stage >= count;
        bool gone = stage > count;
        for (int i = 0; i < stageModels.Length; i++)
            if (stageModels[i] != null && stageModels[i].activeSelf != (i == stage)) stageModels[i].SetActive(i == stage);
        if (standIn != null)
        {
            bool shown = !eaten && stageModels[stage] == null;
            if (standIn.activeSelf != shown) standIn.SetActive(shown);
            if (shown) Fit(standIn.transform, definition, StandInSize(definition, stage));
        }
        if (leftover.activeSelf != (eaten && !gone)) leftover.SetActive(eaten && !gone);
        if (!eaten)
        {
            pickup.center = stageBounds[stage].center;
            pickup.size = stageBounds[stage].size;
        }
        FoodState state = registry != null ? registry.State(index) : default;
        Vector3 position = home;
        Quaternion rotation = homeRotation;
        bool present = state.Moved || registry == null || registry.Pose(index, ref position, ref rotation);
        if (view.gameObject.activeSelf != present) view.gameObject.SetActive(present);
        pickup.enabled = Holder == null && !eaten && present;
        if (Holder != null) return;
        view.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        view.localScale = Vector3.one;
        transform.SetPositionAndRotation(state.Moved ? state.Position : position, rotation);
    }

    private void LateUpdate()
    {
        if (!Built || Holder == null || IsEaten) return;
        if (Holder.IsLocal && Holder.TryGetView(out var eye))
            view.SetPositionAndRotation(eye.Eye + eye.Rotation * new Vector3(.29f, -.24f, .65f), eye.Rotation);
        else if (Holder.TryGetComponent<NetworkPlayer>(out var player))
            view.SetPositionAndRotation(player.EyePosition + Holder.transform.rotation * new Vector3(.33f, -.42f, .28f),
                Holder.transform.rotation);
        view.localScale = Vector3.one * HeldScale;
    }

    internal void SetHolder(PlayerAvatar player)
    {
        Holder = player;
        Refresh();
    }

    internal void Release(PlayerAvatar player)
    {
        if (Holder == player) SetHolder(null);
    }

    internal bool TryDrop(PlayerAvatar player)
    {
        if (player == null || Holder != player || !FloorAhead(player, out Vector3 floor)) return false;
        Holder = null;
        if (registry != null) registry.Place(index, floor);
        Refresh();
        return true;
    }

    internal bool EatStage(PlayerAvatar eater) => registry != null && registry.EatStage(index, eater);

    private bool FloorAhead(PlayerAvatar player, out Vector3 floor)
    {
        var physics = gameObject.scene.GetPhysicsScene();
        Vector3 start = player.Position + Vector3.up * DropProbeHeight;
        Vector3 forward = player.transform.forward;
        float radius = IsEaten ? definition.LeftoverRadius : definition.Radius;
        float nearest = BodyRadius(player) + BodyGap;
        float distance = Mathf.Min(DropDistance, Farthest(physics, start, forward, radius));
        foreach (float turn in DropTurns)
        {
            Vector3 direction = Quaternion.Euler(0f, turn, 0f) * forward;
            if (Settle(physics, start, direction, radius, nearest, out floor)) return true;
        }
        if (!physics.Raycast(start + forward * distance, Vector3.down, out var hit, 15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            !physics.Raycast(start, Vector3.down, out hit, 15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            floor = default;
            return false;
        }
        floor = hit.point + Vector3.up * FloorGap;
        return true;
    }

    private static float BodyRadius(PlayerAvatar player)
    {
        if (!player.TryGetComponent<CharacterController>(out var body)) return DefaultBodyRadius;
        Vector3 scale = player.transform.lossyScale;
        return body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
    }

    private static float Farthest(PhysicsScene physics, Vector3 start, Vector3 direction, float radius)
    {
        float clearance = Mathf.Max(WallGap, radius);
        float farthest = DropDistance + radius;
        if (physics.Raycast(start, direction, out var wall, farthest + clearance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            farthest = Mathf.Max(0f, wall.distance - clearance);
        return farthest;
    }

    private static bool Settle(PhysicsScene physics, Vector3 start, Vector3 direction, float radius, float nearest, out Vector3 floor)
    {
        float farthest = Farthest(physics, start, direction, radius);
        float distance = Mathf.Clamp(DropDistance, nearest, Mathf.Max(nearest, farthest));
        int steps = Mathf.CeilToInt(Mathf.Max(distance - nearest, farthest - distance) / DropStep);
        for (int step = 0; step <= steps; step++)
        {
            for (int side = step == 0 ? 1 : -1; side <= 1; side += 2)
            {
                float candidate = distance + side * step * DropStep;
                if (candidate < nearest || candidate > farthest) continue;
                if (physics.Raycast(start + direction * candidate, Vector3.down, out var ground, 15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    Settles(physics, ground.point, radius))
                {
                    floor = ground.point + Vector3.up * FloorGap;
                    return true;
                }
            }
        }
        floor = default;
        return false;
    }

    private static bool Settles(PhysicsScene physics, Vector3 centre, float radius)
    {
        float spread = radius * FootprintShare;
        Vector3 low = centre + Vector3.up * SideProbeHeight;
        Vector3 high = centre + Vector3.up * TopProbeHeight;
        for (int ray = 0; ray < FootprintRays; ray++)
        {
            float angle = ray * Mathf.PI * 2f / FootprintRays;
            var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            if (physics.Raycast(low, outward, spread, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (!physics.Raycast(high + outward * spread, Vector3.down, out var ground, TopProbeHeight + LevelTolerance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                Mathf.Abs(ground.point.y - centre.y) > LevelTolerance) return false;
        }
        return true;
    }

    public bool CanPickUpFrom(Ray look)
    {
        if (!isActiveAndEnabled || !Built || Holder != null || IsEaten || !pickup.enabled) return false;
        float reach = Moved ? DroppedReach : Reach;
        Bounds box = pickup.bounds;
        if ((box.ClosestPoint(look.origin) - look.origin).sqrMagnitude > reach * reach ||
            Vector3.Angle(look.direction, box.center - look.origin) >= 35f) return false;
        return Sees(look.origin, box.center, reach) || Sees(look.origin, box.center + Vector3.up * box.extents.y * TopShare, reach);
    }

    private bool Sees(Vector3 eye, Vector3 point, float reach) =>
        gameObject.scene.GetPhysicsScene().Raycast(eye, (point - eye).normalized, out RaycastHit hit, reach + 0.5f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider == pickup;

    public float Advance(float progress, float deltaTime, bool crouching, float speed)
    {
        float seconds = definition != null ? definition.Seconds(Stage) : 1f;
        return Mathf.Clamp01(progress + deltaTime * Mathf.Max(0.05f, speed) / (seconds * (crouching ? 2f : 1f)));
    }

    public bool LiftableBy(PlayerAvatar pig) => definition == null || !definition.Heavy || PigClassPreset.For(pig).CanLiftHeavy;

    public float CarrySpeed(PlayerAvatar pig) => definition != null && definition.Heavy ? PigClassPreset.For(pig).HeavyCarrySpeed : 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => items.Clear();
}
