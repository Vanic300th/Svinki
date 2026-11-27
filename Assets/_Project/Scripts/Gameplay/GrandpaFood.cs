using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[DefaultExecutionOrder(210)]
public sealed class GrandpaFood : MonoBehaviour
{
    public const float Reach = 1.6f;
    private static readonly List<GrandpaFood> items = new List<GrandpaFood>();

    [SerializeField, Range(0, 30)] private int foodId;
    [SerializeField] private string englishName = "Snack";
    [SerializeField] private string russianName = "Закуска";
    [SerializeField, Min(.1f), Tooltip("Seconds of uninterrupted eating while standing. Crouching takes twice as long.")]
    private float eatSeconds = 2f;
    [SerializeField] private PrimitiveType shape = PrimitiveType.Sphere;
    [SerializeField] private Vector3 portionSize = new Vector3(.25f, .16f, .25f);
    [SerializeField] private Material portionMaterial;
    [SerializeField] private Color portionColor = Color.white;

    private GameObject portion;
    private BoxCollider portionCollider;
    private bool eatenOffline;
    private bool dropped;

    public PlayerAvatar Holder { get; private set; }
    public int Id => foodId;
    public int Mask => 1 << foodId;
    public string DisplayName => GameLanguage.Code == "ru" ? russianName : englishName;
    public bool IsEaten => eatenOffline ||
        ((NetworkLobby.Instance?.EatenGrandpaFood ?? 0) & Mask) != 0;

    public static GrandpaFood Find(Scene scene, int id)
    {
        foreach (var item in items)
            if (item.foodId == id && item.gameObject.scene == scene) return item;
        return null;
    }

    public static GrandpaFood HeldBy(PlayerAvatar player)
    {
        if (player == null) return null;
        foreach (var item in items)
            if (item.Holder == player && !item.IsEaten) return item;
        return null;
    }

    private void Start()
    {
        portion = GameObject.CreatePrimitive(shape);
        portion.name = "Portion";
        SceneManager.MoveGameObjectToScene(portion, gameObject.scene);
        portion.transform.SetParent(transform, false);
        portion.transform.localScale = portionSize;
        var primitiveCollider = portion.GetComponent<Collider>();
        primitiveCollider.enabled = false;
        Destroy(primitiveCollider);
        Bounds bounds = portion.GetComponent<MeshFilter>().sharedMesh.bounds;
        portionCollider = portion.AddComponent<BoxCollider>();
        portionCollider.center = bounds.center;
        portionCollider.size = bounds.size;
        portionCollider.enabled = Holder == null && !IsEaten;

        var renderer = portion.GetComponent<Renderer>();
        if (portionMaterial != null) renderer.sharedMaterial = portionMaterial;
        var color = new MaterialPropertyBlock();
        color.SetColor("_Color", portionColor);
        color.SetColor("_BaseColor", portionColor);
        renderer.SetPropertyBlock(color);
    }

    private void OnEnable() => items.Add(this);
    private void OnDisable()
    {
        items.Remove(this);
        if (portion != null) portion.SetActive(false);
    }
    private void LateUpdate()
    {
        if (portion == null) return;
        portion.SetActive(!IsEaten);
        if (IsEaten) return;

        if (Holder == null)
        {
            if (NetworkLobby.Instance != null && NetworkLobby.Instance.TryGetGrandpaFoodDrop(Id, out var position))
                SetDropPosition(position);
            return;
        }
        if (Holder.IsLocal && Holder.TryGetView(out var view))
            portion.transform.SetPositionAndRotation(view.Eye + view.Rotation * new Vector3(.29f, -.24f, .65f), view.Rotation);
        else if (Holder.TryGetComponent<NetworkPlayer>(out var player))
            portion.transform.SetPositionAndRotation(player.EyePosition + Holder.transform.rotation * new Vector3(.33f, -.42f, .28f),
                Holder.transform.rotation);
        portion.transform.localScale = portionSize * .55f;
    }

    internal void SetHolder(PlayerAvatar player)
    {
        Holder = player;
        if (portionCollider == null) return;
        if (player == null)
        {
            portion.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            portion.transform.localScale = portionSize;
        }
        portionCollider.enabled = player == null && !IsEaten;
    }

    internal void Release(PlayerAvatar player)
    {
        if (Holder == player) SetHolder(null);
    }

    internal bool TryDrop(PlayerAvatar player)
    {
        if (player == null || Holder != player || portionCollider == null) return false;
        var physics = gameObject.scene.GetPhysicsScene();
        Vector3 start = player.Position + Vector3.up * .45f;
        Vector3 forward = player.transform.forward;
        const float dropDistance = .9f;
        float distance = dropDistance;
        if (physics.Raycast(start, forward, out var wall, dropDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            distance = Mathf.Max(0f, wall.distance - .2f);

        if (!physics.Raycast(start + forward * distance, Vector3.down, out var floor, 15f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            !physics.Raycast(start, Vector3.down, out floor, 15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return false;

        float bottom = (portionCollider.size.y * .5f - portionCollider.center.y) * portionSize.y * Mathf.Abs(transform.lossyScale.y);
        SetDropPosition(floor.point + Vector3.up * (bottom + .02f));
        SetHolder(null);
        return true;
    }

    private void SetDropPosition(Vector3 position)
    {
        if (transform.position != position) transform.position = position;
        dropped = true;
    }

    public bool CanPickUpFrom(Ray view)
    {
        if (!isActiveAndEnabled || Holder != null || IsEaten) return false;
        float reach = dropped ? 2f : Reach;
        Vector3 direction = transform.position - view.origin;
        return direction.sqrMagnitude <= reach * reach &&
            Vector3.Angle(view.direction, direction) < 35f &&
            gameObject.scene.GetPhysicsScene().Raycast(view.origin, direction.normalized, out RaycastHit hit,
                reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            hit.collider.gameObject == portion;
    }

    public void EatOffline()
    {
        eatenOffline = true;
        SetHolder(null);
        portion.SetActive(false);
    }

    public float Advance(float progress, float deltaTime, bool crouching) =>
        Mathf.Clamp01(progress + deltaTime / (Mathf.Max(.1f, eatSeconds) * (crouching ? 2f : 1f)));
}
