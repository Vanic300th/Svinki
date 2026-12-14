using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class HidingSpot : MonoBehaviour
{
    private static readonly List<HidingSpot> spots = new List<HidingSpot>();

    [Tooltip("Where Grandpa stands to look inside.")]
    [SerializeField] private Transform checkPoint;
    [Tooltip("The pig is hidden only while it crouches.")]
    [SerializeField] private bool requiresCrouch;
    [Tooltip("Cupboard doors that shut this place off. Grandpa opens them when he looks inside.")]
    [SerializeField] private HouseDoor[] doors = new HouseDoor[0];
    [Tooltip("Rank of the biggest pig class that fits inside: 0 mini pig, 1 pig, 2 boar.")]
    [SerializeField, Min(0)] private int largestClass = 2;

    private BoxCollider zone;

    public Vector3 CheckPosition => checkPoint != null ? checkPoint.position : transform.position;
    public Vector3 Center => zone != null ? transform.TransformPoint(zone.center) : transform.position;

    public IReadOnlyList<HouseDoor> Doors => doors;

    public Vector3 Size
    {
        get
        {
            if (zone == null) zone = GetComponent<BoxCollider>();
            if (zone == null) return Vector3.zero;
            Vector3 scale = transform.lossyScale;
            return Vector3.Scale(zone.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        }
    }

    public static IReadOnlyList<HidingSpot> All => spots;

    public static HidingSpot Hiding(PlayerAvatar pig)
    {
        if (pig == null) return null;
        Scene scene = pig.gameObject.scene;
        Vector3 point = pig.Position + Vector3.up * 0.5f;
        foreach (HidingSpot spot in spots)
            if (spot != null && spot.gameObject.scene == scene && spot.Contains(point))
                return (!spot.requiresCrouch || pig.CrouchAmount > 0.5f) && PigClassPreset.For(pig).Rank <= spot.largestClass ? spot : null;
        return null;
    }

    public bool Holds(PlayerAvatar pig) => pig != null && pig.gameObject.scene == gameObject.scene &&
        Contains(pig.Position + Vector3.up * 0.5f);

    private bool Contains(Vector3 worldPoint)
    {
        if (zone == null) return false;
        Vector3 local = transform.InverseTransformPoint(worldPoint) - zone.center;
        Vector3 half = zone.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    private void Awake()
    {
        zone = GetComponent<BoxCollider>();
        zone.isTrigger = true;
    }

    private void OnEnable() { if (!spots.Contains(this)) spots.Add(this); }
    private void OnDisable() => spots.Remove(this);

    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.3f, 0.8f, 0.4f, 0.25f);
        Gizmos.DrawCube(box.center, box.size);
        Gizmos.matrix = Matrix4x4.identity;
        if (checkPoint != null)
        {
            Gizmos.color = new Color(0.3f, 0.8f, 0.4f, 1f);
            Gizmos.DrawLine(checkPoint.position, Center);
            Gizmos.DrawWireSphere(checkPoint.position, 0.25f);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => spots.Clear();
}
