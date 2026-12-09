using System;
using UnityEngine;

public enum FoodTexture
{
    Crunchy,
    Soft,
    Drink
}

public enum FoodSpill
{
    None,
    Puddle,
    Peas
}

[CreateAssetMenu(menuName = "Svinki/Grandpa's Fridge/Food")]
public sealed class FoodDefinition : ScriptableObject
{
    [Serializable]
    public struct Stage
    {
        [Tooltip("What the dish looks like before this stage is eaten. Empty: the stand-in shape shrinks instead.")]
        public GameObject model;
        [Tooltip("Seconds of uninterrupted eating that clear this stage while standing. Crouching takes twice as long.")]
        [Min(0.1f)] public float seconds;
        [Tooltip("Fullness this stage gives when it is eaten.")]
        [Min(0f)] public float satiety;
    }

    [SerializeField] private string englishName = "Snack";
    [SerializeField] private string russianName = "Закуска";
    [SerializeField] private Stage[] stages = { new Stage { seconds = 1f, satiety = 5f } };
    [Tooltip("What stays after the last stage: a core, bones, an empty tin. Empty: a small crumb of the stand-in.")]
    [SerializeField] private GameObject leftover;
    [Tooltip("Big dishes: carried slowly with both hands.")]
    [SerializeField] private bool heavy;
    [Tooltip("Where the dish may be laid out when a level starts.")]
    [SerializeField] private FoodPlace places = FoodPlace.Kitchen;
    [Tooltip("How the dish sounds in the mouth: bites and chewing.")]
    [SerializeField] private FoodTexture texture = FoodTexture.Soft;
    [Tooltip("What a pig leaves on the floor when it empties the dish there instead of eating it: a trap for Grandpa.")]
    [SerializeField] private FoodSpill spill = FoodSpill.None;
    [Tooltip("Grandpa may leave this dish half-eaten on one of his snack spots when a level starts.")]
    [SerializeField] private bool grandpaSnack;

    [Header("Stand-in until the model is made")]
    [SerializeField] private PrimitiveType shape = PrimitiveType.Sphere;
    [SerializeField] private Vector3 size = new Vector3(0.25f, 0.16f, 0.25f);
    [SerializeField] private Color colour = Color.white;
    [SerializeField] private Material material;

    [NonSerialized] private bool measured;
    [NonSerialized] private Vector3 extent;
    [NonSerialized] private float leftoverRadius;
    [NonSerialized] private Bounds footprint;

    public string DisplayName => GameLanguage.Code == "ru" ? russianName : englishName;
    public int StageCount => Mathf.Max(1, stages != null ? stages.Length : 0);
    public bool Heavy => heavy;
    public FoodPlace Places => places;
    public FoodTexture Texture => texture;
    public FoodSpill Spill => spill;
    public bool GrandpaSnack => grandpaSnack;
    public float Radius => Mathf.Max(Extent.x, Extent.z) * 0.5f;
    public float Height => Extent.y;
    public Bounds Footprint
    {
        get
        {
            Measure();
            return footprint;
        }
    }
    public float LeftoverRadius
    {
        get
        {
            Measure();
            return leftoverRadius;
        }
    }
    public GameObject Leftover => leftover;
    public PrimitiveType Shape => shape;
    public Vector3 Size => size;
    public Color Colour => colour;
    public Material Material => material;

    public float TotalSatiety => SatietyFrom(0);

    public float SatietyFrom(int stage)
    {
        float total = 0f;
        for (int i = Mathf.Max(0, stage); i < StageCount; i++) total += Satiety(i);
        return total;
    }

    public GameObject Model(int stage) => Valid(stage) ? stages[stage].model : null;
    public float Seconds(int stage) => Valid(stage) ? Mathf.Max(0.1f, stages[stage].seconds) : 1f;
    public float Satiety(int stage) => Valid(stage) ? stages[stage].satiety : 0f;

    private bool Valid(int stage) => stages != null && stage >= 0 && stage < stages.Length;

    private void OnValidate() => measured = false;

    private Vector3 Extent
    {
        get
        {
            Measure();
            return extent;
        }
    }

    private void Measure()
    {
        if (measured) return;
        var reach = Vector3.zero;
        var box = new Bounds();
        bool any = false;
        for (int stage = 0; stage < StageCount; stage++) any |= Spread(Model(stage), ref reach, ref box, any);
        if (!any)
        {
            bool tall = shape == PrimitiveType.Cylinder || shape == PrimitiveType.Capsule;
            reach = new Vector3(size.x * 0.5f, tall ? size.y * 2f : size.y, size.z * 0.5f);
            box.SetMinMax(new Vector3(-reach.x, 0f, -reach.z), reach);
        }
        extent = new Vector3(reach.x * 2f, reach.y, reach.z * 2f);
        footprint = box;
        var rest = Vector3.zero;
        var restBox = new Bounds();
        leftoverRadius = Spread(leftover, ref rest, ref restBox, false) ? Mathf.Max(rest.x, rest.z) : Mathf.Max(reach.x, reach.z);
        measured = true;
    }

    private static bool Spread(GameObject model, ref Vector3 reach, ref Bounds box, bool boxed)
    {
        if (model == null) return false;
        bool any = false;
        Matrix4x4 toModel = model.transform.worldToLocalMatrix;
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds mesh = filter.sharedMesh.bounds;
            Matrix4x4 toRoot = toModel * filter.transform.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = toRoot.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents,
                    new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f)));
                reach = new Vector3(Mathf.Max(reach.x, Mathf.Abs(point.x)), Mathf.Max(reach.y, point.y), Mathf.Max(reach.z, Mathf.Abs(point.z)));
                if (boxed || any) box.Encapsulate(point);
                else box = new Bounds(point, Vector3.zero);
                any = true;
            }
        }
        return any;
    }
}
