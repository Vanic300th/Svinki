using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class GrandpaFoodSetup
{
    public const string RootName = "House food";
    public const string SpotsName = "Food spots";
    public const string DefinitionFolder = SvinkiAssetPaths.Content + "/Food/Definitions";

    private const string MaterialPath = SvinkiAssetPaths.Environment + "/GrandpasHouse/Materials/Food orange.mat";
    private const string FridgeName = "Fridge";
    private const string ViewName = "Portion";
    private const string StandInFolder = GrandpaFoodModels.MaterialFolder + "/Stand-ins";
    private static readonly Vector3 CrumbShare = new Vector3(0.35f, 0.25f, 0.35f);
    private const int SmallStages = 3;
    private const int BigStages = 5;
    private const float ProbeLift = 0.6f;
    private const float FridgeLift = 0.3f;
    private const float ProbeDepth = 1.4f;
    private const float FlatTolerance = 0.03f;
    private const float RoomStep = 0.025f;
    private const float MostRoom = 0.5f;
    private const float LeastRoom = 0.09f;
    private const float RoomMargin = 0.015f;
    private const float MostHeadroom = 1.2f;
    private const float LeastHeadroom = 0.1f;
    private const float ColumnStart = 0.02f;
    private const float TallestColumn = 0.5f;
    private const float NearRenderers = 1.2f;
    private const float WideShell = 6f;
    private const float BedTurnStep = 97f;
    private const float PigRadius = 0.45f;
    private const float PigHeight = 2f;
    private const float PigEye = 1.65f;
    private const float CrouchedEye = 0.95f;
    private const float PigReach = 1.6f;
    private const float TargetLift = 0.1f;
    private const float TopLift = 0.22f;
    private const float NominalRadius = 0.12f;
    private const float SlatProbe = 0.03f;
    private const float FloorReach = 3f;
    private const float FloorSearch = 1f;
    private const float FloorMatch = 0.25f;
    private static readonly float[] StandRings = { 0.6f, 0.75f, 0.9f, 1.05f, 1.2f, 1.35f };
    private const int StandAngles = 24;

    private readonly struct Dish
    {
        public readonly string Id, English, Russian;
        public readonly float Seconds, Satiety;
        public readonly int Stages, Copies;
        public readonly bool Heavy;
        public readonly FoodPlace Places;
        public readonly PrimitiveType Shape;
        public readonly Vector3 Size;
        public readonly Color Colour;

        public Dish(string id, string english, string russian, float seconds, float satiety, int stages, FoodPlace places, int copies,
            bool heavy, PrimitiveType shape, Vector3 size, Color colour)
        {
            Id = id; English = english; Russian = russian; Seconds = seconds; Satiety = satiety; Stages = stages;
            Places = places; Copies = copies; Heavy = heavy; Shape = shape; Size = size; Colour = colour;
        }
    }

    private static readonly Dish[] Dishes =
    {
        new Dish("Chicken", "Roast chicken", "Курица", 12f, 80f, BigStages, FoodPlace.Fridge, 1, true,
            PrimitiveType.Cube, new Vector3(0.8f, 0.3f, 0.56f), new Color(0.82f, 0.5f, 0.2f)),
        new Dish("Watermelon", "Watermelon", "Арбуз", 10f, 70f, BigStages,
            FoodPlace.Kitchen | FoodPlace.Pantry | FoodPlace.Garden | FoodPlace.GardenBed, 1, true,
            PrimitiveType.Sphere, new Vector3(0.59f, 0.45f, 0.45f), new Color(0.22f, 0.5f, 0.2f)),
        new Dish("Pasta", "Pasta", "Паста", 6f, 30f, SmallStages, FoodPlace.Fridge | FoodPlace.Kitchen | FoodPlace.Dining, 2, false,
            PrimitiveType.Cylinder, new Vector3(0.57f, 0.08f, 0.57f), new Color(0.95f, 0.8f, 0.5f)),
        new Dish("Beans", "Beans", "Фасоль", 4f, 25f, SmallStages, FoodPlace.Pantry | FoodPlace.Cellar | FoodPlace.Kitchen, 2, false,
            PrimitiveType.Cylinder, new Vector3(0.2f, 0.14f, 0.2f), new Color(0.8f, 0.3f, 0.2f)),
        new Dish("Noodles", "Noodles", "Лапша", 4.5f, 25f, SmallStages, FoodPlace.Kitchen | FoodPlace.Pantry | FoodPlace.Study, 2, false,
            PrimitiveType.Cube, new Vector3(0.36f, 0.21f, 0.29f), new Color(0.95f, 0.45f, 0.25f)),
        new Dish("Milk", "Milk", "Молоко", 3f, 20f, SmallStages, FoodPlace.Fridge | FoodPlace.Kitchen, 2, false,
            PrimitiveType.Cylinder, new Vector3(0.19f, 0.23f, 0.19f), new Color(0.95f, 0.95f, 0.92f)),
        new Dish("Apple", "Apple", "Яблоко", 2f, 10f, SmallStages,
            FoodPlace.Fridge | FoodPlace.Pantry | FoodPlace.Kitchen | FoodPlace.Garden | FoodPlace.Living, 3, false,
            PrimitiveType.Sphere, new Vector3(0.22f, 0.2f, 0.22f), new Color(0.87f, 0.21f, 0.16f)),
        new Dish("Cake", "Cake", "Торт", 7f, 60f, BigStages, FoodPlace.Fridge, 1, true,
            PrimitiveType.Cylinder, new Vector3(0.62f, 0.15f, 0.62f), new Color(1f, 0.63f, 0.7f)),
        new Dish("Sandwich", "Sandwich", "Бутерброд", 4f, 25f, SmallStages,
            FoodPlace.Fridge | FoodPlace.Kitchen | FoodPlace.Dining | FoodPlace.Living | FoodPlace.Study, 1, false,
            PrimitiveType.Cube, new Vector3(0.35f, 0.13f, 0.24f), new Color(0.98f, 0.75f, 0.43f)),
        new Dish("Pie", "Pie", "Пирог", 6f, 40f, SmallStages, FoodPlace.Kitchen | FoodPlace.Dining | FoodPlace.Pantry, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.47f, 0.12f, 0.47f), new Color(1f, 0.58f, 0.24f)),
        new Dish("Jam", "Jam", "Варенье", 4f, 20f, SmallStages, FoodPlace.Cellar | FoodPlace.Pantry, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.23f, 0.14f, 0.23f), new Color(0.66f, 0.19f, 0.36f)),
        new Dish("Cookie", "Cookie", "Печенье", 1.5f, 8f, SmallStages, FoodPlace.Kitchen | FoodPlace.Living | FoodPlace.Bedroom | FoodPlace.Study, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.25f, 0.05f, 0.25f), new Color(0.92f, 0.63f, 0.39f)),
        new Dish("Pear", "Pear", "Груша", 2f, 10f, SmallStages, FoodPlace.Kitchen | FoodPlace.Pantry | FoodPlace.Dining | FoodPlace.Garden, 1, false,
            PrimitiveType.Sphere, new Vector3(0.21f, 0.27f, 0.21f), new Color(0.67f, 0.78f, 0.23f)),
        new Dish("Bun", "Bun", "Булочка", 3f, 15f, SmallStages, FoodPlace.Kitchen | FoodPlace.Pantry | FoodPlace.Dining, 1, false,
            PrimitiveType.Sphere, new Vector3(0.31f, 0.19f, 0.29f), new Color(0.94f, 0.72f, 0.38f)),
        new Dish("Chocolate", "Chocolate", "Шоколад", 2.5f, 15f, SmallStages, FoodPlace.Bedroom | FoodPlace.Study | FoodPlace.Living, 1, false,
            PrimitiveType.Cube, new Vector3(0.22f, 0.08f, 0.31f), new Color(0.48f, 0.26f, 0.17f)),
        new Dish("BerryJam", "Berry jam", "Ягодное варенье", 4f, 20f, SmallStages, FoodPlace.Cellar | FoodPlace.Pantry, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.24f, 0.16f, 0.24f), new Color(0.65f, 0.27f, 0.57f)),
        new Dish("Orange", "Orange", "Апельсин", 2f, 12f, SmallStages, FoodPlace.Kitchen | FoodPlace.Pantry | FoodPlace.Dining | FoodPlace.Living, 1, false,
            PrimitiveType.Sphere, new Vector3(0.33f, 0.3f, 0.33f), new Color(1f, 0.48f, 0.075f)),
        new Dish("Pizza", "Pizza", "Пицца", 8f, 50f, BigStages, FoodPlace.Kitchen | FoodPlace.Living | FoodPlace.Study, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.56f, 0.02f, 0.56f), new Color(0.95f, 0.62f, 0.25f)),
        new Dish("Pancakes", "Pancakes", "Блины", 7f, 40f, BigStages, FoodPlace.Kitchen | FoodPlace.Dining | FoodPlace.Living, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.4f, 0.08f, 0.4f), new Color(0.93f, 0.72f, 0.4f)),
        new Dish("Cheese", "Cheese", "Сыр", 5f, 30f, 4, FoodPlace.Pantry | FoodPlace.Cellar | FoodPlace.Fridge, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.36f, 0.06f, 0.36f), new Color(0.98f, 0.82f, 0.35f)),
        new Dish("Sausage", "Sausage", "Колбаса", 4.5f, 30f, SmallStages, FoodPlace.Pantry | FoodPlace.Cellar | FoodPlace.Kitchen, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.35f, 0.035f, 0.35f), new Color(0.6f, 0.25f, 0.2f)),
        new Dish("Eggs", "Eggs", "Яйца", 3f, 18f, SmallStages, FoodPlace.Fridge | FoodPlace.Kitchen, 1, false,
            PrimitiveType.Cube, new Vector3(0.34f, 0.14f, 0.2f), new Color(0.95f, 0.92f, 0.85f)),
        new Dish("Pumpkin", "Pumpkin", "Тыква", 10f, 60f, BigStages, FoodPlace.GardenBed, 4, true,
            PrimitiveType.Sphere, new Vector3(0.52f, 0.33f, 0.52f), new Color(0.93f, 0.5f, 0.15f))
    };

    private readonly struct Hint
    {
        public readonly FoodPlace Place;
        public readonly Vector3 Point;
        public readonly float Lift;

        public Hint(FoodPlace place, float x, float y, float z, float lift = ProbeLift)
        {
            Place = place;
            Point = new Vector3(x, y, z);
            Lift = lift;
        }
    }

    private static readonly Hint[] Hints =
    {
        new Hint(FoodPlace.Kitchen, 17.85f, 1.91f, 20.15f), new Hint(FoodPlace.Kitchen, 17.7f, 1.91f, 21.25f),
        new Hint(FoodPlace.Kitchen, 15.25f, 1.91f, 19.95f), new Hint(FoodPlace.Kitchen, 23.1f, 1.85f, 20.75f),
        new Hint(FoodPlace.Kitchen, 22.0f, 0.46f, 21.2f),
        new Hint(FoodPlace.Kitchen, 19.45f, 1.88f, 25.8f),
        new Hint(FoodPlace.Kitchen, 20.3f, 1.88f, 25.8f), new Hint(FoodPlace.Kitchen, 23.4f, 1.88f, 25.75f),
        new Hint(FoodPlace.Kitchen, 24.5f, 1.88f, 25.25f), new Hint(FoodPlace.Kitchen, 25.15f, 1.88f, 24.3f),
        new Hint(FoodPlace.Kitchen, 20.35f, 1.04f, 26.3f, 0.3f),
        new Hint(FoodPlace.Pantry, 6.1f, 1.1f, 21.25f), new Hint(FoodPlace.Pantry, 8.05f, 1.1f, 16.75f),
        new Hint(FoodPlace.Pantry, 8.05f, 1.9f, 16.8f), new Hint(FoodPlace.Pantry, 8.2f, 1.7f, 21.12f),
        new Hint(FoodPlace.Pantry, 1.9f, 1.7f, 16.7f),
        new Hint(FoodPlace.Dining, 24.62f, 2.1f, 9.3f),

        new Hint(FoodPlace.Living, 4.4f, 1f, 7.5f), new Hint(FoodPlace.Living, 6.05f, 1f, 8.45f),
        new Hint(FoodPlace.Living, 9.62f, 1f, 11.85f),
        new Hint(FoodPlace.Living, 0.62f, 1f, 24.8f), new Hint(FoodPlace.Living, 16.1f, 1f, 0.55f),
        new Hint(FoodPlace.Cellar, 0.75f, -4.3f, 16.55f), new Hint(FoodPlace.Cellar, 0.75f, -4.3f, 17.9f),
        new Hint(FoodPlace.Cellar, 1.65f, -4.3f, 6.7f), new Hint(FoodPlace.Cellar, 5.75f, -4.3f, 6.7f),
        new Hint(FoodPlace.Study, 18f, 7.21f, 24.95f),
        new Hint(FoodPlace.Study, 17.7f, 6.5f, 11.2f), new Hint(FoodPlace.Study, 17.7f, 6.5f, 12.25f),
        new Hint(FoodPlace.Study, 19.8f, 6.5f, 15.3f),
        new Hint(FoodPlace.GardenBed, 27.3f, -0.55f, 32.9f), new Hint(FoodPlace.GardenBed, 27.3f, -0.55f, 34.6f),
        new Hint(FoodPlace.GardenBed, 27.3f, -0.55f, 36.3f), new Hint(FoodPlace.GardenBed, 27.3f, -0.55f, 38.0f),
        new Hint(FoodPlace.Garden, 6.5f, -0.88f, 40.6f)
    };

    private static readonly Vector3[] FridgeHints =
    {
        new Vector3(0.4f, 0.56f, 0.6f), new Vector3(-0.4f, 0.56f, 0.6f), new Vector3(0.55f, 0.56f, 1.02f), new Vector3(0f, 0.56f, 1.02f),
        new Vector3(-0.55f, 0.56f, 1.02f), new Vector3(0.5f, 1.98f, 0.9f), new Vector3(0f, 1.98f, 0.9f), new Vector3(-0.5f, 1.98f, 0.9f)
    };

    private struct Measured
    {
        public bool Ok;
        public string Why;
        public Vector3 Surface;
        public float Room, Headroom, Stand;
        public Quaternion Facing;
        public string Support, Limit;
    }

    public static string LastReport { get; private set; } = "";

    public static string Place(Transform gameplay, GameObject registryHolder, NavMeshQueryFilter floor)
    {
        Scene house = gameplay.gameObject.scene;
        Transform building = house.GetRootGameObjects().Select(root => root.transform)
            .FirstOrDefault(root => root.name == GrandpaHouseBuilder.RootName);
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        var definitions = Dishes.ToDictionary(dish => dish.Id, dish => Definition(dish, material));

        List<KeyValuePair<FoodPlace, Measured>> spots = MeasureSpots(house, building, floor);
        Transform spotRoot = Child(gameplay, SpotsName);
        for (int i = spotRoot.childCount - 1; i >= 0; i--) Object.DestroyImmediate(spotRoot.GetChild(i).gameObject);
        var made = new List<FoodSpot>();
        var counts = new Dictionary<FoodPlace, int>();
        foreach (KeyValuePair<FoodPlace, Measured> pair in spots.Where(pair => pair.Value.Ok))
        {
            counts[pair.Key] = counts.TryGetValue(pair.Key, out int count) ? count + 1 : 1;
            var point = new GameObject(pair.Key + " " + counts[pair.Key]).transform;
            point.SetParent(spotRoot, false);
            point.SetPositionAndRotation(pair.Value.Surface, Turned(pair.Key, counts[pair.Key], pair.Value.Facing));
            var spot = point.gameObject.AddComponent<FoodSpot>();
            var spotData = new SerializedObject(spot);
            spotData.FindProperty("place").intValue = (int)pair.Key;
            spotData.FindProperty("room").floatValue = pair.Value.Room;
            spotData.FindProperty("headroom").floatValue = pair.Value.Headroom;
            spotData.ApplyModifiedPropertiesWithoutUndo();
            made.Add(spot);
        }

        Transform root = Child(gameplay, RootName);
        var wanted = new List<KeyValuePair<string, Dish>>();
        foreach (Dish dish in Dishes)
            for (int copy = 1; copy <= dish.Copies; copy++)
                wanted.Add(new KeyValuePair<string, Dish>(dish.Copies == 1 ? dish.English : dish.English + " " + copy, dish));
        var names = new HashSet<string>(wanted.Select(pair => pair.Key));
        for (int i = root.childCount - 1; i >= 0; i--)
            if (!names.Contains(root.GetChild(i).name)) Object.DestroyImmediate(root.GetChild(i).gameObject);

        var placed = new List<GrandpaFood>();
        var taken = new HashSet<FoodSpot>();
        foreach (KeyValuePair<string, Dish> pair in wanted)
        {
            FoodDefinition definition = definitions[pair.Value.Id];
            Transform item = root.Find(pair.Key);
            if (item == null)
            {
                item = new GameObject(pair.Key).transform;
                item.SetParent(root, false);
            }
            var food = item.GetComponent<GrandpaFood>();
            if (food == null) food = item.gameObject.AddComponent<GrandpaFood>();
            Assemble(food, definition, pair.Value);
            placed.Add(food);
        }

        foreach (GrandpaFood food in placed.OrderBy(food => made.Count(spot => Suits(spot, food.Definition))))
        {
            FoodSpot preview = made.FirstOrDefault(spot => !taken.Contains(spot) && Suits(spot, food.Definition));
            if (preview != null)
            {
                taken.Add(preview);
                food.transform.SetPositionAndRotation(preview.transform.position, preview.transform.rotation);
            }
            else food.transform.SetPositionAndRotation(root.position, Quaternion.identity);
        }

        var registry = registryHolder.GetComponent<HouseFood>();
        if (registry == null) registry = registryHolder.AddComponent<HouseFood>();
        var registryData = new SerializedObject(registry);
        SetArray(registryData.FindProperty("items"), placed.Cast<Object>().ToArray());
        SetArray(registryData.FindProperty("spots"), made.Cast<Object>().ToArray());
        registryData.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();

        var report = new StringBuilder();
        foreach (KeyValuePair<FoodPlace, Measured> pair in spots)
        {
            Measured spot = pair.Value;
            report.AppendLine((spot.Ok ? "ok  " : "NO  ") + pair.Key + " " + spot.Surface.ToString("F2") + " room " + spot.Room.ToString("F2") +
                " head " + spot.Headroom.ToString("F2") + " stand " + spot.Stand.ToString("F2") + " on " + spot.Support +
                " limit " + spot.Limit + (spot.Ok ? "" : " - " + spot.Why));
        }
        LastReport = report.ToString();
        Debug.Log("Food spots:\n" + LastReport);
        int rejected = spots.Count(pair => !pair.Value.Ok);
        return placed.Count + " food items, " + made.Count + " food spots" + (rejected == 0 ? "" : " (" + rejected + " candidate spots rejected)");
    }

    private static bool Suits(FoodSpot spot, FoodDefinition definition) =>
        (spot.Place & definition.Places) != 0 && spot.Fits(definition.Radius, definition.Height, spot.Room);

    private static Quaternion Turned(FoodPlace place, int number, Quaternion facing) =>
        place == FoodPlace.GardenBed ? facing * Quaternion.Euler(0f, number * BedTurnStep, 0f) : facing;

    private static void Assemble(GrandpaFood food, FoodDefinition definition, Dish dish)
    {
        Transform item = food.transform;
        Transform view = item.Find(ViewName);
        if (view == null)
        {
            view = new GameObject(ViewName).transform;
            view.SetParent(item, false);
        }
        view.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        view.localScale = Vector3.one;
        for (int i = view.childCount - 1; i >= 0; i--) Object.DestroyImmediate(view.GetChild(i).gameObject);
        var pickup = view.GetComponent<BoxCollider>();
        if (pickup == null) pickup = view.gameObject.AddComponent<BoxCollider>();

        int count = definition.StageCount;
        var models = new GameObject[count];
        var bounds = new Bounds[count];
        bool needsStandIn = false;
        for (int stage = 0; stage < count; stage++)
        {
            GameObject model = definition.Model(stage);
            if (model == null)
            {
                needsStandIn = true;
                Vector3 size = GrandpaFood.StandInSize(definition, stage);
                float height = definition.Shape == PrimitiveType.Cylinder || definition.Shape == PrimitiveType.Capsule ? size.y * 2f : size.y;
                bounds[stage] = new Bounds(Vector3.up * height * 0.5f, new Vector3(size.x, height, size.z));
                continue;
            }
            models[stage] = Piece(model, view, "Stage " + (stage + 1), stage == 0);
            bounds[stage] = ModelBounds(model);
        }
        Material tint = needsStandIn || definition.Leftover == null ? StandInMaterial(dish, definition) : null;
        GameObject standIn = null;
        if (needsStandIn)
        {
            standIn = Primitive(definition, view, "Stand-in", tint);
            GrandpaFood.Fit(standIn.transform, definition, GrandpaFood.StandInSize(definition, 0));
            standIn.SetActive(models[0] == null);
        }
        GameObject leftover;
        if (definition.Leftover != null) leftover = Piece(definition.Leftover, view, "Leftover", false);
        else
        {
            leftover = Primitive(definition, view, "Leftover", tint);
            GrandpaFood.Fit(leftover.transform, definition, Vector3.Scale(definition.Size, CrumbShare));
            leftover.SetActive(false);
        }
        pickup.center = bounds[0].center;
        pickup.size = bounds[0].size;

        var data = new SerializedObject(food);
        data.FindProperty("definition").objectReferenceValue = definition;
        data.FindProperty("view").objectReferenceValue = view;
        data.FindProperty("pickup").objectReferenceValue = pickup;
        SerializedProperty stageList = data.FindProperty("stageModels");
        stageList.arraySize = count;
        for (int i = 0; i < count; i++) stageList.GetArrayElementAtIndex(i).objectReferenceValue = models[i];
        SerializedProperty boundsList = data.FindProperty("stageBounds");
        boundsList.arraySize = count;
        for (int i = 0; i < count; i++) boundsList.GetArrayElementAtIndex(i).boundsValue = bounds[i];
        data.FindProperty("standIn").objectReferenceValue = standIn;
        data.FindProperty("leftover").objectReferenceValue = leftover;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject Piece(GameObject prefab, Transform view, string label, bool shown)
    {
        var piece = (GameObject)PrefabUtility.InstantiatePrefab(prefab, view);
        piece.name = label;
        piece.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (Collider solid in piece.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(solid);
        piece.SetActive(shown);
        return piece;
    }

    private static GameObject Primitive(FoodDefinition definition, Transform view, string label, Material material)
    {
        GameObject piece = GameObject.CreatePrimitive(definition.Shape);
        piece.name = label;
        Object.DestroyImmediate(piece.GetComponent<Collider>());
        SceneManager.MoveGameObjectToScene(piece, view.gameObject.scene);
        piece.transform.SetParent(view, false);
        piece.GetComponent<Renderer>().sharedMaterial = material;
        return piece;
    }

    private static Material StandInMaterial(Dish dish, FoodDefinition definition)
    {
        SvinkiAssetPaths.EnsureFolder(StandInFolder);
        string path = StandInFolder + "/M_StandIn_" + dish.Id + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Material source = definition.Material != null ? definition.Material : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material = new Material(source) { name = "M_StandIn_" + dish.Id };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", dish.Colour);
        material.SetColor("_Color", dish.Colour);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Bounds ModelBounds(GameObject model)
    {
        Matrix4x4 toModel = model.transform.worldToLocalMatrix;
        Bounds all = new Bounds(Vector3.zero, Vector3.zero);
        bool any = false;
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds mesh = filter.sharedMesh.bounds;
            Matrix4x4 toRoot = toModel * filter.transform.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = toRoot.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents,
                    new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f)));
                if (any) all.Encapsulate(point);
                else all = new Bounds(point, Vector3.zero);
                any = true;
            }
        }
        return any ? all : new Bounds(Vector3.up * 0.1f, Vector3.one * 0.2f);
    }

    private static Transform Child(Transform parent, string name)
    {
        Transform found = parent.Find(name);
        if (found != null) return found;
        found = new GameObject(name).transform;
        found.SetParent(parent, false);
        return found;
    }

    private static void SetArray(SerializedProperty property, Object[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static FoodDefinition Definition(Dish dish, Material material)
    {
        SvinkiAssetPaths.EnsureFolder(DefinitionFolder);
        string path = DefinitionFolder + "/" + dish.Id + ".asset";
        var definition = AssetDatabase.LoadAssetAtPath<FoodDefinition>(path);
        bool fresh = definition == null;
        if (fresh)
        {
            definition = ScriptableObject.CreateInstance<FoodDefinition>();
            AssetDatabase.CreateAsset(definition, path);
        }
        var models = new List<GameObject>();
        while (true)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(GrandpaFoodModels.PrefabFolder + "/Food_" + dish.Id + "_S" + models.Count + ".prefab");
            if (model == null) break;
            models.Add(model);
        }
        var leftover = AssetDatabase.LoadAssetAtPath<GameObject>(GrandpaFoodModels.PrefabFolder + "/Food_" + dish.Id + "_Left.prefab");
        int stageCount = models.Count > 0 ? models.Count : dish.Stages;

        var data = new SerializedObject(definition);
        data.FindProperty("englishName").stringValue = dish.English;
        data.FindProperty("russianName").stringValue = dish.Russian;
        data.FindProperty("shape").enumValueIndex = (int)dish.Shape;
        data.FindProperty("size").vector3Value = dish.Size;
        data.FindProperty("colour").colorValue = dish.Colour;
        data.FindProperty("material").objectReferenceValue = material;
        data.FindProperty("heavy").boolValue = dish.Heavy;
        data.FindProperty("places").intValue = (int)dish.Places;
        data.FindProperty("leftover").objectReferenceValue = leftover;
        SerializedProperty stages = data.FindProperty("stages");
        bool resized = stages.arraySize != stageCount;
        stages.arraySize = stageCount;
        for (int i = 0; i < stageCount; i++)
        {
            SerializedProperty stage = stages.GetArrayElementAtIndex(i);
            stage.FindPropertyRelative("model").objectReferenceValue = i < models.Count ? models[i] : null;
            if (!fresh && !resized) continue;
            stage.FindPropertyRelative("seconds").floatValue = dish.Seconds / stageCount;
            stage.FindPropertyRelative("satiety").floatValue = dish.Satiety / stageCount;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(definition);
        return definition;
    }

    private static List<KeyValuePair<FoodPlace, Measured>> MeasureSpots(Scene house, Transform building, NavMeshQueryFilter floor)
    {
        var hints = new List<KeyValuePair<FoodPlace, Hint>>();
        foreach (Hint hint in Hints) hints.Add(new KeyValuePair<FoodPlace, Hint>(hint.Place, hint));
        Transform fridge = building == null ? null : building.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(part => part.name == FridgeName && PrefabUtility.IsOutermostPrefabInstanceRoot(part.gameObject));
        if (fridge != null)
            foreach (Vector3 local in FridgeHints)
            {
                Vector3 world = fridge.TransformPoint(local);
                hints.Add(new KeyValuePair<FoodPlace, Hint>(FoodPlace.Fridge, new Hint(FoodPlace.Fridge, world.x, world.y, world.z, FridgeLift)));
            }

        Renderer[] renderers = house.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Renderer>(false))
            .Where(part => part.enabled && part.bounds.size.x < WideShell && part.bounds.size.z < WideShell && part.GetComponentInParent<GrandpaBrain>() == null &&
                part.GetComponentInParent<GrandpaFood>() == null)
            .ToArray();
        HouseDoor[] doors = building == null ? new HouseDoor[0] : building.GetComponentsInChildren<HouseDoor>(true);
        Physics.SyncTransforms();
        var measured = hints.Select(pair => new KeyValuePair<FoodPlace, Measured>(pair.Key, Shape(house, pair.Value, renderers))).ToList();

        var turned = doors.Select(door => new KeyValuePair<Transform, Quaternion>(door.transform, door.transform.localRotation)).ToList();
        foreach (HouseDoor door in doors) door.Turn(1f);
        Physics.SyncTransforms();
        try
        {
            for (int i = 0; i < measured.Count; i++)
            {
                Measured spot = measured[i].Value;
                if (spot.Ok) Reach(house, floor, ref spot);
                measured[i] = new KeyValuePair<FoodPlace, Measured>(measured[i].Key, spot);
            }
        }
        finally
        {
            foreach (KeyValuePair<Transform, Quaternion> pair in turned) pair.Key.localRotation = pair.Value;
            Physics.SyncTransforms();
        }
        return measured;
    }

    private static bool Mine(Collider collider, Scene house) =>
        collider != null && !collider.isTrigger && collider.gameObject.scene == house && collider.GetComponentInParent<GrandpaBrain>() == null &&
        collider.GetComponentInParent<GrandpaFood>() == null;

    private static bool Nearest(Scene house, Vector3 from, Vector3 direction, float distance, out RaycastHit nearest)
    {
        nearest = default;
        bool any = false;
        foreach (RaycastHit hit in Physics.RaycastAll(from, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!Mine(hit.collider, house) || any && hit.distance >= nearest.distance) continue;
            nearest = hit;
            any = true;
        }
        return any;
    }

    private static Measured Shape(Scene house, Hint hint, Renderer[] renderers)
    {
        var spot = new Measured { Surface = hint.Point, Support = "-", Limit = "-" };
        if (!Nearest(house, hint.Point + Vector3.up * hint.Lift, Vector3.down, hint.Lift + ProbeDepth, out RaycastHit ground))
            return Fail(spot, "no surface under the point");
        spot.Surface = ground.point;
        GameObject owner = PrefabUtility.GetOutermostPrefabInstanceRoot(ground.collider.gameObject) ?? ground.collider.gameObject;
        spot.Support = owner.name;
        if (ground.normal.y < 0.9f) return Fail(spot, "surface is not level");
        var thing = ground.collider.GetComponentInParent<HouseThing>();
        if (thing != null && thing.Weight == HouseThingWeight.Light) return Fail(spot, "lies on a light loose thing");
        foreach (Collider zone in Physics.OverlapSphere(spot.Surface + Vector3.up * 0.15f, 0.12f, Physics.AllLayers, QueryTriggerInteraction.Collide))
            if (zone.gameObject.scene == house && zone.GetComponentInParent<HidingSpot>() != null) return Fail(spot, "inside a hiding place");

        float headroom = MostHeadroom;
        if (Nearest(house, spot.Surface + Vector3.up * ColumnStart, Vector3.up, MostHeadroom, out RaycastHit ceiling))
            headroom = Mathf.Min(headroom, ceiling.distance + ColumnStart);
        var mine = new HashSet<Renderer>(owner.GetComponentsInChildren<Renderer>(true));
        foreach (Renderer part in renderers)
        {
            if (mine.Contains(part)) continue;
            Bounds box = part.bounds;
            if (box.min.y <= spot.Surface.y + ColumnStart || box.min.y >= spot.Surface.y + headroom) continue;
            if (spot.Surface.x < box.min.x || spot.Surface.x > box.max.x || spot.Surface.z < box.min.z || spot.Surface.z > box.max.z) continue;
            headroom = box.min.y - spot.Surface.y;
        }
        spot.Headroom = headroom;
        if (headroom < LeastHeadroom) return Fail(spot, "no headroom");

        float column = Mathf.Min(TallestColumn, headroom - ColumnStart * 2f);
        float room = MostRoom;
        for (float r = RoomStep; r <= MostRoom + 0.001f && r <= room; r += RoomStep)
        {
            bool edge = false;
            for (int k = 0; k < 8 && !edge; k++)
            {
                Vector3 side = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * r;
                edge = !Level(house, spot.Surface + side, spot.Surface.y);
            }
            if (edge)
            {
                room = r - RoomStep;
                spot.Limit = "edge";
                break;
            }
            Vector3 middle = spot.Surface + Vector3.up * (ColumnStart + column * 0.5f);
            Collider blocker = Physics.OverlapBox(middle, new Vector3(r, column * 0.5f, r), Quaternion.identity, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore).FirstOrDefault(other => Mine(other, house) && other != ground.collider);
            if (blocker != null)
            {
                room = r - RoomStep;
                spot.Limit = blocker.name;
                break;
            }
        }
        foreach (Renderer part in renderers)
        {
            if (mine.Contains(part)) continue;
            Bounds box = part.bounds;
            if (box.max.y <= spot.Surface.y + ColumnStart || box.min.y >= spot.Surface.y + ColumnStart + column) continue;
            float dx = Mathf.Max(box.min.x - spot.Surface.x, 0f, spot.Surface.x - box.max.x);
            float dz = Mathf.Max(box.min.z - spot.Surface.z, 0f, spot.Surface.z - box.max.z);
            float gap = Mathf.Sqrt(dx * dx + dz * dz);
            if (gap > NearRenderers || gap - RoomMargin >= room) continue;
            room = gap - RoomMargin;
            spot.Limit = part.name;
        }
        spot.Room = Mathf.Max(0f, room - RoomMargin);
        if (spot.Room < LeastRoom) return Fail(spot, "no room");
        spot.Ok = true;
        return spot;
    }

    private static bool Level(Scene house, Vector3 point, float height)
    {
        Vector3 from = point + Vector3.up * 0.1f;
        foreach (RaycastHit hit in Physics.SphereCastAll(from, SlatProbe, Vector3.down, 0.1f + FlatTolerance * 2f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore).OrderBy(hit => hit.distance))
        {
            if (!Mine(hit.collider, house)) continue;
            return hit.distance > 0f && hit.normal.y >= 0.85f && Mathf.Abs(hit.point.y - height) <= FlatTolerance;
        }
        return false;
    }

    private static void Reach(Scene house, NavMeshQueryFilter walkable, ref Measured spot)
    {
        Vector3 target = spot.Surface + Vector3.up * TargetLift;
        float height = Mathf.Min(TopLift, spot.Headroom * 0.8f);
        Vector3 top = spot.Surface + Vector3.up * height;
        float side = Mathf.Min(NominalRadius, spot.Room);
        var dish = new Bounds(spot.Surface + Vector3.up * height * 0.5f, new Vector3(side * 2f, height, side * 2f));
        float best = float.MaxValue;
        Vector3 bestStand = Vector3.zero;
        foreach (float ring in StandRings)
            for (int k = 0; k < StandAngles; k++)
            {
                Vector3 offset = Quaternion.Euler(0f, k * 360f / StandAngles, 0f) * Vector3.forward * ring;
                Vector3 above = spot.Surface + offset + Vector3.up * 0.3f;
                if (!Nearest(house, above, Vector3.down, FloorReach, out RaycastHit floor) || floor.normal.y < 0.7f) continue;
                if (floor.point.y > spot.Surface.y + 0.05f) continue;
                Vector3 feet = floor.point;
                if (!NavMesh.SamplePosition(feet, out NavMeshHit ground, FloorSearch, walkable) || Mathf.Abs(ground.position.y - feet.y) > FloorMatch) continue;
                bool crowded = Physics.OverlapCapsule(feet + Vector3.up * (PigRadius + 0.05f), feet + Vector3.up * (PigHeight - PigRadius),
                    PigRadius - 0.02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(other => Mine(other, house));
                if (crowded) continue;
                foreach (float lift in new[] { PigEye, CrouchedEye })
                {
                    Vector3 eye = feet + Vector3.up * lift;
                    float distance = Vector3.Distance(dish.ClosestPoint(eye), eye);
                    if (distance > PigReach || distance >= best || !Sees(house, eye, target) && !Sees(house, eye, top)) continue;
                    best = distance;
                    bestStand = feet;
                }
            }
        if (best == float.MaxValue)
        {
            spot.Ok = false;
            spot.Why = "a pig cannot reach it";
            return;
        }
        spot.Stand = best;
        Vector3 away = spot.Surface - bestStand;
        away.y = 0f;
        spot.Facing = away.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(away.normalized, Vector3.up) : Quaternion.identity;
    }

    private static bool Sees(Scene house, Vector3 eye, Vector3 point)
    {
        Vector3 line = point - eye;
        float distance = line.magnitude;
        return !Nearest(house, eye, line / distance, distance - 0.02f, out _);
    }

    private static Measured Fail(Measured spot, string why)
    {
        spot.Ok = false;
        spot.Why = why;
        return spot;
    }
}
