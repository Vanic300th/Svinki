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
    private const float FloorGap = 0.01f;
    private const float TopShare = 0.8f;
    private const float LeftoverProbeHeight = .3f;
    private const float ChewMemory = .3f;
    private static readonly List<GrandpaFood> items = new List<GrandpaFood>();

    [SerializeField] private FoodDefinition definition;
    [Tooltip("Laid out only when at least this many pigs play the level.")]
    [SerializeField, Min(1)] private int fromPigs = 1;

    [Header("Parts, assembled in the editor")]
    [SerializeField] private Transform view;
    [SerializeField] private BoxCollider pickup;
    [Tooltip("One model per stage. Empty where the dish has no model yet: the stand-in shows instead.")]
    [SerializeField] private GameObject[] stageModels = new GameObject[0];
    [Tooltip("The box a pig grabs for each stage, in the space of the view.")]
    [SerializeField] private Bounds[] stageBounds = new Bounds[0];
    [SerializeField] private GameObject standIn;
    [SerializeField] private GameObject leftover;
    [Tooltip("The dish hangs on this spring while pigs carry it on the beam.")]
    [SerializeField] private SpringCarry carry;

    private HouseFood registry;
    private int index = -1;
    private Vector3 home;
    private Quaternion homeRotation = Quaternion.identity;
    private readonly Dictionary<PlayerAvatar, Chewer> chewers = new Dictionary<PlayerAvatar, Chewer>();

    private struct Chewer
    {
        public float Last;
        public float Next;
    }

    private bool Built => definition != null && view != null && pickup != null && leftover != null && carry != null &&
        stageModels.Length == StageCount && stageBounds.Length == StageCount;

    public PlayerAvatar Holder => carry != null ? carry.Leader : null;
    public SpringCarry Carry => carry;
    public bool Big => definition != null && definition.Heavy;
    public int CarrierCount => carry != null ? carry.Carriers.Count : 0;
    public bool Dragged => carry != null && carry.Grip.Dragged;
    public int Id => index;
    public FoodDefinition Definition => definition;
    public int FromPigs => Mathf.Max(1, fromPigs);
    public int StageCount => definition != null ? definition.StageCount : 1;
    public int Stage => registry != null ? registry.State(index).Stage : 0;
    public bool IsEaten => Stage >= StageCount;
    public bool Moved => registry != null && registry.State(index).Moved;
    public string DisplayName => definition != null ? definition.DisplayName : name;
    public FoodSpill Spill => definition != null ? definition.Spill : FoodSpill.None;
    public bool CanSpill => !Big && !IsEaten && Spill != FoodSpill.None;
    public float Share => Mathf.Clamp01((float)(StageCount - Stage) / StageCount);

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
        SpringGrip grip = SpringGrip.Of(player);
        return grip != null && grip.Load != null && grip.Load.TryGetComponent(out GrandpaFood item) && !item.IsEaten ? item : null;
    }

    public bool IsHeldBy(PlayerAvatar player) => carry != null && carry.Carries(player);

    public bool Lost(PlayerAvatar player) => carry != null && carry.Lost(player);

    public bool LiftsAlone(PlayerAvatar pig) => !Big || PigClassPreset.For(pig).HeavyCarrySpeed >= SpringGrip.LiftStrength;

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
        if (carry != null)
        {
            carry.Settled += Rested;
            carry.Stopped += Refresh;
        }
        if (view != null) view.gameObject.SetActive(true);
        if (Built) Refresh();
    }

    private void OnDisable()
    {
        items.Remove(this);
        if (carry != null)
        {
            carry.Settled -= Rested;
            carry.Stopped -= Refresh;
        }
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
        pickup.enabled = !eaten && present;
        view.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        view.localScale = Vector3.one;
        if (carry.Driven) return;
        transform.SetPositionAndRotation(state.Moved ? state.Position : position,
            state.Moved ? Quaternion.Euler(0f, state.Yaw, 0f) : rotation);
    }

    private void LateUpdate()
    {
        if (carry == null || Big) return;
        foreach (PlayerAvatar pig in carry.Carriers) carry.Grip.BringToMouth(pig, Eats(pig));
    }

    internal void Take(PlayerAvatar player)
    {
        if (player == null || carry == null) return;
        if (registry != null) registry.Unmark(index);
        carry.Join(player);
    }

    internal void Release(PlayerAvatar player)
    {
        if (player != null && carry != null) carry.Leave(player);
    }

    internal void ReleaseAll()
    {
        if (carry != null) carry.LeaveAll();
    }

    internal bool TryDrop(PlayerAvatar player)
    {
        if (!IsHeldBy(player)) return false;
        carry.Leave(player);
        return true;
    }

    internal void LoosenIn(Bounds area)
    {
        if (carry != null && !IsEaten && Present && area.Contains(transform.position)) carry.Loosen();
    }

    public bool SpillFits(PlayerAvatar pig)
    {
        HouseTraps traps = HouseTraps.ForScene(gameObject.scene);
        return traps != null && CanSpill && traps.Fits(Spill, pig, Share, out _);
    }

    internal bool TrySpill(PlayerAvatar player)
    {
        if (registry == null || player == null || !CanSpill || !IsHeldBy(player)) return false;
        HouseTraps traps = HouseTraps.ForScene(gameObject.scene);
        if (traps == null || !traps.Lay(Spill, player, Share, out Vector3 floor)) return false;
        carry.Freeze();
        registry.Empty(index, floor, player.transform.eulerAngles.y);
        Refresh();
        return true;
    }

    internal bool EatStage(PlayerAvatar eater)
    {
        if (registry == null || !registry.EatStage(index, eater)) return false;
        LayLeftover();
        return true;
    }

    internal void Chew(PlayerAvatar eater, bool crouching)
    {
        if (eater == null) return;
        float now = Time.time;
        chewers.TryGetValue(eater, out Chewer chewer);
        if (now - chewer.Last > ChewMemory) chewer.Next = now;
        chewer.Last = now;
        if (now >= chewer.Next)
        {
            chewer.Next = now + GrandpaTuning.Current.chewInterval;
            Mouthful(eater, crouching);
        }
        chewers[eater] = chewer;
    }

    private void Mouthful(PlayerAvatar eater, bool crouching)
    {
        HouseNoise noise = HouseNoise.ForScene(gameObject.scene);
        if (noise == null) return;
        GrandpaTuning numbers = GrandpaTuning.Current;
        float loudness = numbers.chewLoudness * PigClassPreset.For(eater).FootstepLoudness;
        if (crouching) loudness *= numbers.chewCrouchShare;
        if (HidingSpot.Hiding(eater) != null) loudness *= numbers.chewHiddenShare;
        loudness *= 1f + numbers.chewCrowdBoost * Mathf.Max(0, Chewing() - 1);
        noise.Emit(eater.Position, loudness, NoiseKind.Other, eater);
    }

    public int Eaters(List<PlayerAvatar> into)
    {
        into.Clear();
        if (carry == null) return 0;
        foreach (PlayerAvatar pig in carry.Carriers)
            if (Eats(pig)) into.Add(pig);
        return into.Count;
    }

    private bool Eats(PlayerAvatar pig)
    {
        if (pig == null) return false;
        if (pig.TryGetComponent(out NetworkPlayer player) && player.IsSpawned) return player.EatingGrandpaFood;
        return chewers.TryGetValue(pig, out Chewer chewer) && Time.time - chewer.Last <= ChewMemory;
    }

    private int Chewing()
    {
        int count = 0;
        float now = Time.time;
        foreach (KeyValuePair<PlayerAvatar, Chewer> pair in chewers)
            if (pair.Key != null && now - pair.Value.Last <= ChewMemory) count++;
        return count;
    }

    private void Rested()
    {
        if (registry == null || carry.Body == null) return;
        registry.Rest(index, carry.Body.position, carry.Body.rotation.eulerAngles.y);
    }

    private void LayLeftover()
    {
        carry.Freeze();
        Vector3 floor = transform.position;
        if (gameObject.scene.GetPhysicsScene().Raycast(floor + Vector3.up * LeftoverProbeHeight, Vector3.down, out RaycastHit ground, 15f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            floor = ground.point + Vector3.up * FloorGap;
        registry.Rest(index, floor, transform.eulerAngles.y);
    }

    public bool CanPickUpFrom(Ray look)
    {
        if (!isActiveAndEnabled || !Built || IsEaten || !pickup.enabled) return false;
        if (carry.Full) return false;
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

    public bool LiftableBy(PlayerAvatar pig) => !Big || PigClassPreset.For(pig).CanLiftHeavy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => items.Clear();
}
