using UnityEngine;
using UnityEngine.AI;

public enum HouseThingWeight : byte { Light = 0, Heavy = 1 }

[DisallowMultipleComponent]
public sealed class HouseThing : MonoBehaviour
{
    private const string WholeMark = "_Whole_";
    private const float LightestCore = 0.3f;

    [Tooltip("Light things fly from under the feet. Heavy things stand in the way and only sway or fall when run into.")]
    [SerializeField] private HouseThingWeight weight;
    [Tooltip("Loses its pieces when hit hard enough.")]
    [SerializeField] private bool breakable;
    [Tooltip("A piece of the thing above it. It becomes a thing of its own only when it breaks off.")]
    [SerializeField] private bool piece;
    [SerializeField, Min(0.05f)] private float mass = 1f;
    [Tooltip("How loud its hits are compared with a hard thing of the same mass. Soft things are quiet.")]
    [SerializeField, Range(0f, 2f)] private float loudness = 1f;
    [Tooltip("Shatters on a much softer hit than furniture: china, glass, mirrors.")]
    [SerializeField] private bool fragile;
    [Tooltip("A shard lies unseen inside its whole thing and shows up only when the thing shatters.")]
    [SerializeField] private bool shard;
    [Tooltip("Hangs on a wall and never moves as a whole. Its pieces still fall off.")]
    [SerializeField] private bool hung;
    [Tooltip("Colliders on the core that stand in for this piece while it is attached. They switch off when the piece breaks off.")]
    [SerializeField] private Collider[] attachedShapes = new Collider[0];

    private HouseThings registry;
    private Rigidbody looseBody;
    private bool hides;
    private Renderer mesh;

    public HouseThingWeight Weight => weight;
    public bool Breakable => breakable;
    public bool Piece => piece;
    public float Mass => mass;
    public float Loudness => loudness;
    public bool Fragile => fragile;
    public bool Shard => shard;
    public bool Hung => hung;
    public bool Attached { get; private set; }
    public bool Leg { get; private set; }
    public bool Unsteady { get; private set; }
    public HouseThing Core { get; private set; }
    public NavMeshObstacle Obstacle { get; private set; }
    public int Index { get; private set; } = -1;
    public Rigidbody Body { get; private set; }
    public Collider[] Shapes { get; private set; }
    public Collider[] WholeShapes { get; private set; }
    public Vector3 HomePosition { get; private set; }
    public Quaternion HomeRotation { get; private set; }

    public bool StandsIn(Collider shape) => shape != null && System.Array.IndexOf(attachedShapes, shape) >= 0;

    public bool Movable => Body != null && !hung && !Attached && !hides && System.Array.Exists(Shapes, shape => shape.enabled);

    public Bounds Bounds
    {
        get
        {
            var bounds = new Bounds(transform.position, Vector3.zero);
            foreach (Collider shape in Shapes)
                if (shape.enabled) bounds.Encapsulate(shape.bounds);
            return bounds;
        }
    }

    public Vector3 Centre
    {
        get
        {
            if (Attached && mesh != null) return mesh.bounds.center;
            if (Shapes.Length == 0) return transform.position;
            Bounds bounds = Shapes[0].bounds;
            for (int i = 1; i < Shapes.Length; i++) bounds.Encapsulate(Shapes[i].bounds);
            return bounds.center;
        }
    }

    internal void FindLeg(float reach) =>
        Leg = piece && mesh != null && Core != null && Core.weight == HouseThingWeight.Heavy &&
              mesh.bounds.min.y <= Core.Bounds.min.y + reach;

    internal void Bind(HouseThings things, int index)
    {
        registry = things;
        Index = index;
        HomePosition = transform.position;
        HomeRotation = transform.rotation;
        Shapes = System.Array.FindAll(GetComponentsInChildren<Collider>(true),
            shape => !shape.isTrigger && shape.GetComponentInParent<HouseThing>(true) == this);
        WholeShapes = System.Array.FindAll(Shapes, shape => shape.name.Contains(WholeMark));
        Obstacle = GetComponent<NavMeshObstacle>();
        hides = GetComponentInChildren<HidingSpot>(true) != null;
        if (piece)
        {
            Attached = true;
            mesh = GetComponentInChildren<Renderer>(true);
            Core = transform.parent != null ? transform.parent.GetComponentInParent<HouseThing>(true) : null;
            looseBody = GetComponent<Rigidbody>();
            if (shard) Show(false);
            return;
        }
        Body = GetComponent<Rigidbody>();
        Body.mass = mass;
        Body.isKinematic = true;
        Body.interpolation = RigidbodyInterpolation.None;
        Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    internal void BreakOff(bool simulated)
    {
        if (!Attached || Core == null) return;
        Attached = false;
        foreach (Collider stand in attachedShapes)
            if (stand != null) stand.enabled = false;
        if (shard) Show(true);
        else
            foreach (Collider shape in Shapes) shape.enabled = true;
        transform.SetParent(Core.transform.parent, true);
        Body = looseBody;
        Body.mass = mass;
        Body.isKinematic = !simulated;
        Body.interpolation = simulated ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
        Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        foreach (Collider shape in Shapes)
            foreach (Collider other in Core.Shapes)
                Physics.IgnoreCollision(shape, other, true);
        foreach (Collider whole in Core.WholeShapes) whole.enabled = false;
        Core.Lost(this);
    }

    private void Lost(HouseThing lost)
    {
        if (Body == null) return;
        Body.mass = Mathf.Max(LightestCore, Body.mass - lost.mass);
        if (lost.Leg) Unsteady = true;
        if (hides) Uncover();
        foreach (Collider shape in Shapes)
            if (shape.enabled) return;
        Body.isKinematic = true;
        foreach (Renderer look in GetComponents<Renderer>()) look.enabled = false;
    }

    private void Uncover()
    {
        hides = false;
        foreach (HidingSpot spot in GetComponentsInChildren<HidingSpot>(true)) spot.gameObject.SetActive(false);
    }

    private void Show(bool visible)
    {
        foreach (Renderer look in GetComponentsInChildren<Renderer>(true)) look.enabled = visible;
        foreach (Collider shape in Shapes) shape.enabled = visible;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (registry == null || Attached) return;
        registry.Touching(this, collision);
        registry.Struck(this, collision);
    }

    private void OnCollisionStay(Collision collision)
    {
        if (registry != null && !Attached) registry.Touching(this, collision);
    }
}
