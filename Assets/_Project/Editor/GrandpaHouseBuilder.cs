using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class GrandpaHouseBuilder
{
    public const string LayoutPath = GrandpaHouseKit.Folder + "/Layout/GrandpasHouse.csv";
    public const string RootName = "Grandpa's house";
    public const string PointsName = "Gameplay points";
    public const string RoutesName = "Walkthrough points";
    public const string DozeMarkersName = "Doze markers";
    public const string HideMarkersName = "Hide markers";
    public const string LightingName = "Lighting - dawn";

    private const string OldRootMarker = "house blockout";
    private const string SkyPath = GrandpaHouseKit.Folder + "/Lighting/Sky_Dawn.mat";
    private const string PostPath = GrandpaHouseKit.Folder + "/Lighting/Post_Dawn.asset";
    private const float LampIntensity = 7f;
    private const float MapMargin = 0.2f;
    private const float ViewDistance = 260f;
    private const float BushReach = 0.95f;
    private const float BushHeight = 1.6f;

    private static readonly string[] TwoSidedShadowFolders = { "/Rooms/", "/Exterior/" };
    private const int PitchColumn = 9;
    private const int RollColumn = 10;
    private const int BehaviourColumn = 11;
    private const string LooseBehaviours = "HMWC";
    private const char HeavyBehaviour = 'H';
    private const char LightBehaviour = 'M';
    private const char BreakableMark = 'b';
    private const float LightDensity = 25f;
    private const float HeavyDensity = 60f;
    private const float AvoidedMass = 8f;
    private const float FloorTolerance = 0.06f;
    private const float PlacedTolerance = 0.01f;
    private const float SoftLoudness = 0.3f;
    private const string PieceMark = "_Part_";
    private const string PendulumMark = "_Pendulum";
    private const char HookBehaviour = 'C';
    private const char NailBehaviour = 'W';
    private const float SwingTouchMargin = 0.1f;
    private const string ShardMark = "_Part_Shard";
    private const string GlassMark = "_Part_Glass";
    private const float DoorDegrees = 105f;
    private const float HouseDoorDegrees = 95f;
    private const string HouseDoorAsset = "Door_Exterior";
    private const string RoomShellPrefix = "Room_";
    private const float LidDegrees = 100f;
    private const string LidSuffix = "_Lid_Leaf";
    private const float ClothTouchMargin = 0.5f;
    private const string SpinMark = "_Spin_";
    private const string SwingMark = "_Swing_";
    private const string DaysSignAsset = "Sign_Days";
    private const string BoilerValveMark = "Boiler_Spin_Valve";
    private const float OrreryDegrees = 14f;
    private const string NotWalkableArea = "Not Walkable";

    private static readonly string[] GrandpaNeverStepsIn = { "Bin_Potato" };
    private static readonly Vector2 LightMassLimits = new Vector2(0.3f, 25f);
    private static readonly Vector2 HeavyMassLimits = new Vector2(60f, 400f);
    private static readonly string[] SoftThings =
    {
        "Hat_", "Pouf", "Sack_", "Newspaper", "Slippers", "Bread_", "Cheese_", "Boots_", "Book_Stack", "Sofa", "Armchair", "Mat", "Rug"
    };

    private static readonly string[] MovingParts = { "Door", "Leaf", "Glow", "_Part_", "Pendulum", "Spit", "Sheet", "_Cloth_", SpinMark, SwingMark, "_Digit_" };
    private static readonly KeyValuePair<string, Vector3>[] SpinAxes =
    {
        new KeyValuePair<string, Vector3>("Chair_Swivel_Spin_Seat", Vector3.up),
        new KeyValuePair<string, Vector3>("Orrery_Spin_Arms", Vector3.up),
        new KeyValuePair<string, Vector3>("Lathe_Spin_Work", Vector3.right),
        new KeyValuePair<string, Vector3>("SewingMachine_Spin_Wheel", Vector3.right),
        new KeyValuePair<string, Vector3>("ToiletPaper_Spin_Roll", Vector3.right),
        new KeyValuePair<string, Vector3>("MeatGrinder_Spin_Crank", Vector3.right),
        new KeyValuePair<string, Vector3>("Safe_Spin_Wheel", Vector3.forward),
        new KeyValuePair<string, Vector3>("Safe_Spin_Dial", Vector3.forward),
        new KeyValuePair<string, Vector3>("WashingMachine_Spin_Crank", Vector3.forward),
        new KeyValuePair<string, Vector3>("Rack_Spin_Wheel", Vector3.forward),
        new KeyValuePair<string, Vector3>("Scales_Spin_Needle", Vector3.forward),
        new KeyValuePair<string, Vector3>("Bicycle_Spin_Wheel", new Vector3(0f, -0.156f, 0.988f))
    };
    private static readonly string[] CupboardFolders = { "/Furniture/", "/Props/" };
    private static readonly string[] WallCloths = { "Curtain" };
    private static readonly string[] RoundCloths = { "Table" };
    private static readonly string[] LooseProps = { "Pan_", "Hook_" };
    private static readonly string[] RustlingPieces = { "Bush_" };

    [MenuItem("Svinki/Grandpa's Fridge/Build house")]
    public static void BuildMenu() => Debug.Log(Build());

    public static string Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var layout = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
        if (layout == null) throw new InvalidOperationException("House layout is missing: " + LayoutPath);
        string[][] rows = Rows(layout);
        Dictionary<string, string> catalogue = Catalogue();

        string scenePath = SvinkiAssetPaths.GrandpaHouseScene;
        Scene house = SceneManager.GetSceneByPath(scenePath);
        bool opened = !house.IsValid() || !house.isLoaded;
        if (opened) house = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        else if (house.isDirty) throw new InvalidOperationException("Save or discard the house changes first.");
        Scene previous = SceneManager.GetActiveScene();
        try
        {
            SceneManager.SetActiveScene(house);
            int removed = 0;
            foreach (GameObject stale in house.GetRootGameObjects().Where(root => root.name == RootName || root.name.Contains(OldRootMarker)))
            {
                Object.DestroyImmediate(stale);
                removed++;
            }

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, house);
            var levels = new Dictionary<string, float>();
            foreach (string[] row in rows.Where(row => row[0] == "level")) levels[row[1]] = Number(row[2]);
            var groups = new Dictionary<string, Transform>();
            Transform Group(string path)
            {
                if (groups.TryGetValue(path, out Transform known)) return known;
                int cut = path.LastIndexOf('/');
                Transform parent = cut < 0 ? root.transform : Group(path.Substring(0, cut));
                string name = cut < 0 ? path : path.Substring(cut + 1);
                var group = new GameObject(name).transform;
                group.SetParent(parent, false);
                if (cut < 0 && levels.TryGetValue(name, out float height)) group.localPosition = new Vector3(0f, height, 0f);
                groups[path] = group;
                return group;
            }
            foreach (string level in levels.OrderBy(pair => pair.Value).Select(pair => pair.Key)) Group(level);

            int pieces = 0;
            var missing = new SortedSet<string>();
            var bushes = new List<Transform>();
            var swingers = new List<KeyValuePair<Transform, HouseSwingKind>>();
            var cloths = new List<KeyValuePair<MeshFilter, string>>();
            var spinning = new List<KeyValuePair<Transform, Transform>>();
            int doorSets = 0;
            foreach (string[] row in rows.Where(row => row[0] == "piece"))
            {
                if (!catalogue.TryGetValue(row[2], out string assetPath))
                {
                    missing.Add(row[2]);
                    continue;
                }
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, Group(row[1]));
                var turn = Quaternion.Euler(Optional(row, PitchColumn), Number(row[6]), Optional(row, RollColumn));
                instance.transform.SetPositionAndRotation(Point(row, 3), turn);
                float scale = Number(row[7]);
                if (Mathf.Abs(scale - 1f) > 0.0001f) instance.transform.localScale = Vector3.one * scale;
                string poses = row.Length > 8 ? row[8] : "";
                if (CupboardFolders.Any(assetPath.Contains)) Doors(instance, poses, ref doorSets, null);
                else if (row[2] == HouseDoorAsset && poses.Length == 0) Doors(instance, poses, ref doorSets, RoomCentre(instance.transform.parent));
                if (poses.Length > 0) Pose(instance.transform, poses);
                foreach (MeshFilter cloth in instance.GetComponentsInChildren<MeshFilter>(true))
                    if (cloth.name.Contains(GrandpaHouseKitColliders.ClothMark)) cloths.Add(new KeyValuePair<MeshFilter, string>(cloth, row[2]));
                bool rustling = RustlingPieces.Any(row[2].StartsWith);
                bool loose = rustling || LooseProps.Any(row[2].StartsWith) || IsLoose(row);
                Settle(instance, TwoSidedShadowFolders.Any(assetPath.Contains), loose, assetPath.Contains("/Rooms/Room_"));
                if (GrandpaNeverStepsIn.Contains(row[2])) KeepGrandpaOut(instance);
                if (IsLoose(row)) Loosen(instance, row[2], row[BehaviourColumn], levels.Values.Any(height => Mathf.Abs(height - Number(row[4])) < FloorTolerance));
                if (rustling) bushes.Add(instance.transform);
                Swingers(instance.transform, row, swingers);
                foreach (Transform part in instance.GetComponentsInChildren<Transform>(true))
                    if (part.name.Contains(SpinMark)) spinning.Add(new KeyValuePair<Transform, Transform>(part, instance.transform));
                if (row[2] == DaysSignAsset) DaysSign(instance);
                pieces++;
            }
            Rustling(root, bushes);
            Swinging(root, swingers);
            Spinning(root, spinning);
            Cloths(root, cloths);

            int lights = 0;
            foreach (string[] row in rows.Where(row => row[0] == "light"))
            {
                var holder = new GameObject(row[2]);
                holder.transform.SetParent(Group(row[1]), false);
                holder.transform.position = Point(row, 3);
                var light = holder.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = Number(row[6]);
                light.intensity = Number(row[7]) * LampIntensity;
                light.color = new Color(Number(row[8]), Number(row[9]), Number(row[10]));
                light.shadows = LightShadows.None;
                light.bounceIntensity = 0f;
                holder.AddComponent<UniversalAdditionalLightData>();
                lights++;
            }

            foreach (KeyValuePair<string, float> level in levels)
            {
                string[] view = rows.FirstOrDefault(row => row[0] == "mapview" && row[1] == level.Key);
                Map(Group(level.Key), rows.Where(row => row[0] == "map" && row[1] == level.Key), view != null ? Number(view[2]) : 1f);
            }
            int points = Points(root.transform, rows);
            Lighting(house, root.transform);

            EditorSceneManager.MarkSceneDirty(house);
            EditorSceneManager.SaveScene(house);
            return "House built: " + pieces + " pieces, " + lights + " lights, " + points + " gameplay points, " + removed +
                " old roots removed" + (missing.Count == 0 ? "." : ". MISSING: " + string.Join(", ", missing));
        }
        finally
        {
            if (previous.IsValid() && previous != house) SceneManager.SetActiveScene(previous);
            if (opened) EditorSceneManager.CloseScene(house, true);
        }
    }

    [MenuItem("Svinki/Grandpa's Fridge/Apply movement marks")]
    public static void ApplyMarksMenu() => Debug.Log(ApplyMarks());

    public static string ApplyMarks()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var layout = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
        if (layout == null) throw new InvalidOperationException("House layout is missing: " + LayoutPath);
        string[][] rows = Rows(layout);
        float[] floors = rows.Where(row => row[0] == "level").Select(row => Number(row[2])).ToArray();

        string scenePath = SvinkiAssetPaths.GrandpaHouseScene;
        Scene house = SceneManager.GetSceneByPath(scenePath);
        bool opened = !house.IsValid() || !house.isLoaded;
        if (opened) house = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        else if (house.isDirty) throw new InvalidOperationException("Save or discard the house changes first.");
        try
        {
            GameObject root = house.GetRootGameObjects().FirstOrDefault(candidate => candidate.name == RootName);
            if (root == null) throw new InvalidOperationException("Build the house first: Svinki > Grandpa's Fridge > Build house.");
            var swingers = new List<KeyValuePair<Transform, HouseSwingKind>>();
            var missing = new SortedSet<string>();
            int marked = 0;
            foreach (string[] row in rows.Where(row => row[0] == "piece"))
            {
                Transform instance = Placed(root.transform, row);
                if (instance == null)
                {
                    missing.Add(row[2]);
                    continue;
                }
                Swingers(instance, row, swingers);
                if (!IsLoose(row) || instance.TryGetComponent(out NavMeshModifier known) && known.ignoreFromBuild) continue;
                foreach (Transform part in instance.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0);
                Loosen(instance.gameObject, row[2], row[BehaviourColumn], floors.Any(height => Mathf.Abs(height - Number(row[4])) < FloorTolerance));
                marked++;
            }
            Swinging(root, swingers);
            EditorSceneManager.MarkSceneDirty(house);
            EditorSceneManager.SaveScene(house);
            return marked + " things marked, " + swingers.Count + " swinging" +
                (missing.Count == 0 ? ". Prepare the house next." : ". NOT IN THE SCENE: " + string.Join(", ", missing));
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(house, true);
        }
    }

    private static Transform Placed(Transform root, string[] row)
    {
        IEnumerable<Transform> groups = new[] { root };
        foreach (string step in row[1].Split('/'))
            groups = groups.SelectMany(group => group.Cast<Transform>()).Where(child => child.name == step);
        Vector3 point = Point(row, 3);
        return groups.SelectMany(group => group.Cast<Transform>()).FirstOrDefault(piece => piece.name == row[2] &&
            (piece.position - point).sqrMagnitude < PlacedTolerance * PlacedTolerance);
    }

    private static void Swingers(Transform instance, string[] row, List<KeyValuePair<Transform, HouseSwingKind>> found)
    {
        if (IsLoose(row))
        {
            char behaviour = row[BehaviourColumn][0];
            if (behaviour == HookBehaviour) found.Add(new KeyValuePair<Transform, HouseSwingKind>(instance, HouseSwingKind.Hook));
            else if (behaviour == NailBehaviour) found.Add(new KeyValuePair<Transform, HouseSwingKind>(instance, HouseSwingKind.Nail));
            return;
        }
        foreach (Transform part in instance.GetComponentsInChildren<Transform>(true))
            if (part.name.Contains(SwingMark)) found.Add(new KeyValuePair<Transform, HouseSwingKind>(part, HouseSwingKind.Hook));
    }

    private static string[][] Rows(TextAsset layout) => layout.text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0)
        .Select(line => line.Split(';')).ToArray();

    private static Dictionary<string, string> Catalogue()
    {
        var catalogue = new Dictionary<string, string>();
        var searches = new[]
        {
            new KeyValuePair<string, string>("t:Prefab", GrandpaHouseKit.PrefabFolder),
            new KeyValuePair<string, string>("t:Model", GrandpaHouseKit.MeshFolder)
        };
        foreach (KeyValuePair<string, string> search in searches)
        {
            if (!AssetDatabase.IsValidFolder(search.Value)) continue;
            foreach (string guid in AssetDatabase.FindAssets(search.Key, new[] { search.Value }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                if (!catalogue.ContainsKey(name)) catalogue[name] = path;
            }
        }
        return catalogue;
    }

    private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    private static float Optional(string[] row, int column) => row.Length > column && row[column].Length > 0 ? Number(row[column]) : 0f;

    private static bool IsLoose(string[] row) =>
        row.Length > BehaviourColumn && row[BehaviourColumn].Length > 0 && LooseBehaviours.IndexOf(row[BehaviourColumn][0]) >= 0;

    private static Vector3 Point(string[] row, int first) => new Vector3(Number(row[first]), Number(row[first + 1]), Number(row[first + 2]));

    private static void Pose(Transform instance, string poses)
    {
        foreach (string pose in poses.Split(','))
        {
            string[] pair = pose.Split('=');
            Transform part = pair.Length == 2 ? instance.Find(pair[0]) : null;
            if (part == null || part.GetComponent<HouseDoor>() != null) continue;
            part.localRotation = Quaternion.Euler(0f, Number(pair[1]), 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(part);
        }
    }

    private static void Settle(GameObject instance, bool twoSidedShadows, bool loose, bool roomShell)
    {
        var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
        if (roomShell) flags |= StaticEditorFlags.OccluderStatic;
        foreach (Transform part in instance.GetComponentsInChildren<Transform>(true))
        {
            bool moving = loose;
            for (Transform step = part; step != null && step != instance.transform.parent; step = step.parent)
                if (step != instance.transform && MovingParts.Any(step.name.Contains)) moving = true;
            if (!moving) GameObjectUtility.SetStaticEditorFlags(part.gameObject, flags);
            if (twoSidedShadows && part.TryGetComponent(out MeshRenderer renderer)) renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
        }
    }

    private static void KeepGrandpaOut(GameObject instance)
    {
        var modifier = instance.AddComponent<NavMeshModifier>();
        modifier.overrideArea = true;
        modifier.area = NavMesh.GetAreaFromName(NotWalkableArea);
    }

    private static void Loosen(GameObject instance, string asset, string behaviour, bool onFloor)
    {
        instance.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        bool heavy = behaviour[0] == HeavyBehaviour;
        bool hung = behaviour[0] == HookBehaviour || behaviour[0] == NailBehaviour;
        bool breakable = behaviour.IndexOf(BreakableMark) > 0;
        Transform root = instance.transform;
        Transform[] parts = root.Cast<Transform>().Where(child => child.name.Contains(PieceMark)).ToArray();
        if (hung && !(breakable && parts.Length > 0)) return;
        if (!hung && !heavy && behaviour[0] != LightBehaviour) return;
        if (!Measure(root, root, out Bounds bounds)) return;

        if (instance.GetComponentsInChildren<Collider>(true).Length == 0)
        {
            var box = instance.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }
        float mass = Weigh(root, bounds, heavy ? HeavyDensity : LightDensity, heavy ? HeavyMassLimits : LightMassLimits);
        if (!hung && (heavy || onFloor && mass >= AvoidedMass))
        {
            var obstacle = instance.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = bounds.center;
            obstacle.size = bounds.size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
        }

        float loudness = SoftThings.Any(asset.StartsWith) ? SoftLoudness : 1f;
        bool fragile = parts.Any(part => part.name.Contains(ShardMark) || part.name.Contains(GlassMark));
        Describe(instance, heavy ? HouseThingWeight.Heavy : HouseThingWeight.Light, breakable, false, mass, loudness, fragile, false, hung);
        if (!breakable) return;
        foreach (Transform child in parts)
        {
            if (!Measure(child, child, out Bounds piece)) continue;
            Describe(child.gameObject, HouseThingWeight.Light, false, true, Weigh(child, piece, LightDensity, LightMassLimits), loudness, false,
                child.name.Contains(ShardMark), false);
        }
    }

    private static void Describe(GameObject holder, HouseThingWeight weight, bool breakable, bool piece, float mass, float loudness, bool fragile,
        bool shard, bool hung)
    {
        var thing = new SerializedObject(holder.AddComponent<HouseThing>());
        thing.FindProperty("weight").enumValueIndex = (int)weight;
        thing.FindProperty("breakable").boolValue = breakable;
        thing.FindProperty("piece").boolValue = piece;
        thing.FindProperty("mass").floatValue = mass;
        thing.FindProperty("loudness").floatValue = loudness;
        thing.FindProperty("fragile").boolValue = fragile;
        thing.FindProperty("shard").boolValue = shard;
        thing.FindProperty("hung").boolValue = hung;
        thing.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Vector3? RoomCentre(Transform group)
    {
        if (group == null) return null;
        foreach (Transform piece in group)
        {
            if (!piece.name.StartsWith(RoomShellPrefix)) continue;
            Renderer[] parts = piece.GetComponentsInChildren<Renderer>(true);
            if (parts.Length == 0) continue;
            Bounds shell = parts[0].bounds;
            foreach (Renderer part in parts) shell.Encapsulate(part.bounds);
            return shell.center;
        }
        return null;
    }

    private static void Doors(GameObject instance, string poses, ref int sets, Vector3? inside)
    {
        Transform root = instance.transform;
        Transform[] leaves = root.GetComponentsInChildren<Transform>(true)
            .Where(part => part.name.EndsWith(GrandpaHouseKitColliders.LeafSuffix) && part.GetComponent<Collider>() != null).ToArray();
        if (leaves.Length == 0 || !Measure(root, root, out Bounds body)) return;
        var posed = new HashSet<string>(poses.Split(',').Select(pose => pose.Split('=')[0]));
        var numbers = new Dictionary<string, int>();
        var opened = new HashSet<int>();
        var made = new List<HouseDoor>();
        foreach (Transform leaf in leaves)
        {
            if (!Measure(leaf, root, out Bounds panel)) continue;
            string front = leaf.name.Substring(0, leaf.name.Length - GrandpaHouseKitColliders.LeafSuffix.Length);
            if (front.EndsWith("_L") || front.EndsWith("_R")) front = front.Substring(0, front.Length - 2);
            if (!numbers.TryGetValue(front, out int set)) numbers[front] = set = sets++;
            bool lid = leaf.name.EndsWith(LidSuffix);
            Vector3 hinge = root.InverseTransformPoint(leaf.position);
            Vector3 arm = panel.center - hinge;
            Vector3 turnAxis = lid ? root.InverseTransformDirection(leaf.TransformDirection(Vector3.right)) : Vector3.up;
            if (!lid) arm.y = 0f;
            float Clear(float side)
            {
                Vector3 swung = hinge + Quaternion.AngleAxis(side * 90f, turnAxis) * arm - body.center;
                float rise = swung.y;
                swung.y = 0f;
                return lid ? rise + 0.5f * swung.magnitude : swung.sqrMagnitude;
            }
            float Inward(float side) =>
                (root.TransformPoint(hinge + Quaternion.AngleAxis(side * 90f, turnAxis) * arm) - inside.Value).sqrMagnitude;
            float degrees = inside.HasValue ? HouseDoorDegrees : lid ? LidDegrees : DoorDegrees;
            bool positive = inside.HasValue ? Inward(1f) <= Inward(-1f) : Clear(1f) >= Clear(-1f);
            var door = leaf.gameObject.AddComponent<HouseDoor>();
            var data = new SerializedObject(door);
            data.FindProperty("set").intValue = set;
            data.FindProperty("openDegrees").floatValue = positive ? degrees : -degrees;
            data.FindProperty("heavy").boolValue = inside.HasValue;
            data.FindProperty("closedRotation").quaternionValue = leaf.localRotation;
            data.FindProperty("axis").vector3Value = lid ? Vector3.right : Vector3.up;
            data.FindProperty("lid").boolValue = lid;
            data.ApplyModifiedPropertiesWithoutUndo();
            if (posed.Contains(leaf.name)) opened.Add(set);
            made.Add(door);
        }
        foreach (HouseDoor door in made)
        {
            var data = new SerializedObject(door);
            if (!opened.Contains(data.FindProperty("set").intValue)) continue;
            data.FindProperty("startsOpen").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            door.Turn(1f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(door.transform);
        }
    }

    private static void Cloths(GameObject root, List<KeyValuePair<MeshFilter, string>> found)
    {
        var kept = found.Where(cloth => cloth.Key.sharedMesh != null && cloth.Key.GetComponent<Renderer>() != null).ToList();
        var data = new SerializedObject(root.AddComponent<HouseCloths>());
        SerializedProperty cloths = data.FindProperty("cloths");
        SerializedProperty areas = data.FindProperty("areas");
        SerializedProperty backed = data.FindProperty("backed");
        SerializedProperty rings = data.FindProperty("rings");
        cloths.arraySize = kept.Count;
        areas.arraySize = kept.Count;
        backed.arraySize = kept.Count;
        rings.arraySize = kept.Count;
        for (int i = 0; i < kept.Count; i++)
        {
            Bounds area = kept[i].Key.GetComponent<Renderer>().bounds;
            area.Expand(ClothTouchMargin * 2f);
            cloths.GetArrayElementAtIndex(i).objectReferenceValue = kept[i].Key;
            areas.GetArrayElementAtIndex(i).boundsValue = area;
            backed.GetArrayElementAtIndex(i).boolValue = WallCloths.Any(kept[i].Value.StartsWith);
            rings.GetArrayElementAtIndex(i).boolValue = RoundCloths.Any(kept[i].Value.StartsWith);
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static bool Measure(Transform part, Transform frame, out Bounds bounds)
    {
        bool measured = false;
        bounds = new Bounds();
        foreach (MeshFilter filter in part.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || filter.GetComponent<MeshRenderer>() == null) continue;
            Bounds mesh = filter.sharedMesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                Vector3 point = frame.InverseTransformPoint(filter.transform.TransformPoint(mesh.center + Vector3.Scale(mesh.extents, sign)));
                if (measured) bounds.Encapsulate(point);
                else bounds = new Bounds(point, Vector3.zero);
                measured = true;
            }
        }
        return measured;
    }

    private static float Weigh(Transform frame, Bounds bounds, float density, Vector2 limits)
    {
        float scale = frame.lossyScale.x;
        float volume = bounds.size.x * bounds.size.y * bounds.size.z * scale * scale * scale;
        return Mathf.Clamp(volume * density, limits.x, limits.y);
    }

    private static void Swinging(GameObject root, List<KeyValuePair<Transform, HouseSwingKind>> swingers)
    {
        if (!root.TryGetComponent(out HouseSwings holder)) holder = root.AddComponent<HouseSwings>();
        var swings = new SerializedObject(holder);
        SerializedProperty items = swings.FindProperty("items");
        SerializedProperty kinds = swings.FindProperty("kinds");
        SerializedProperty pivots = swings.FindProperty("pivots");
        SerializedProperty areas = swings.FindProperty("areas");
        var kept = swingers.Where(swinger => Measure(swinger.Key, swinger.Key, out _)).ToList();
        items.arraySize = kept.Count;
        kinds.arraySize = kept.Count;
        pivots.arraySize = kept.Count;
        areas.arraySize = kept.Count;
        for (int i = 0; i < kept.Count; i++)
        {
            Transform item = kept[i].Key;
            Measure(item, item, out Bounds local);
            bool nail = kept[i].Value == HouseSwingKind.Nail;
            var world = new Bounds(item.TransformPoint(local.center), Vector3.zero);
            for (int corner = 0; corner < 8; corner++)
            {
                var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                world.Encapsulate(item.TransformPoint(local.center + Vector3.Scale(local.extents, sign)));
            }
            world.Expand(SwingTouchMargin);
            items.GetArrayElementAtIndex(i).objectReferenceValue = item;
            kinds.GetArrayElementAtIndex(i).enumValueIndex = (int)kept[i].Value;
            pivots.GetArrayElementAtIndex(i).vector3Value = nail ? new Vector3(local.center.x, local.max.y, local.center.z) : Vector3.zero;
            areas.GetArrayElementAtIndex(i).boundsValue = world;
        }
        Transform[] pendulums = root.GetComponentsInChildren<Transform>(true).Where(part => part.name.EndsWith(PendulumMark)).ToArray();
        SerializedProperty ticking = swings.FindProperty("pendulums");
        ticking.arraySize = pendulums.Length;
        for (int i = 0; i < pendulums.Length; i++) ticking.GetArrayElementAtIndex(i).objectReferenceValue = pendulums[i];
        swings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Spinning(GameObject root, List<KeyValuePair<Transform, Transform>> found)
    {
        var kept = new List<KeyValuePair<Transform, Vector3>>();
        foreach (KeyValuePair<Transform, Transform> pair in found)
        {
            Transform part = pair.Key;
            Transform owner = pair.Value;
            Vector3 axis;
            if (part.name.StartsWith(BoilerValveMark))
            {
                Vector3 radial = owner.InverseTransformPoint(part.position);
                radial.y = 0f;
                if (radial.sqrMagnitude < 0.0001f) continue;
                axis = radial.normalized;
            }
            else
            {
                KeyValuePair<string, Vector3> match = SpinAxes.FirstOrDefault(entry => part.name.StartsWith(entry.Key));
                if (match.Key == null) continue;
                axis = match.Value.normalized;
            }
            kept.Add(new KeyValuePair<Transform, Vector3>(part, part.InverseTransformDirection(owner.TransformDirection(axis)).normalized));
        }
        var data = new SerializedObject(root.AddComponent<HouseSpinners>());
        SerializedProperty parts = data.FindProperty("parts");
        SerializedProperty axes = data.FindProperty("axes");
        SerializedProperty kinds = data.FindProperty("kinds");
        SerializedProperty rates = data.FindProperty("rates");
        parts.arraySize = kept.Count;
        axes.arraySize = kept.Count;
        kinds.arraySize = kept.Count;
        rates.arraySize = kept.Count;
        for (int i = 0; i < kept.Count; i++)
        {
            string name = kept[i].Key.name;
            HouseSpinKind kind = name.StartsWith("Orrery") ? HouseSpinKind.Steady : name.StartsWith("Scales") ? HouseSpinKind.Spring : HouseSpinKind.Free;
            parts.GetArrayElementAtIndex(i).objectReferenceValue = kept[i].Key;
            axes.GetArrayElementAtIndex(i).vector3Value = kept[i].Value;
            kinds.GetArrayElementAtIndex(i).enumValueIndex = (int)kind;
            rates.GetArrayElementAtIndex(i).floatValue = kind == HouseSpinKind.Steady ? OrreryDegrees : 0f;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void DaysSign(GameObject instance)
    {
        Renderer Face(string name)
        {
            Transform face = instance.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == name);
            return face != null ? face.GetComponent<Renderer>() : null;
        }
        var data = new SerializedObject(instance.AddComponent<HouseDaysSign>());
        data.FindProperty("tens").objectReferenceValue = Face(HouseDaysSign.TensName);
        data.FindProperty("ones").objectReferenceValue = Face(HouseDaysSign.OnesName);
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Rustling(GameObject root, List<Transform> bushes)
    {
        var rustling = root.AddComponent<HouseBushes>();
        var data = new SerializedObject(rustling);
        SerializedProperty list = data.FindProperty("bushes");
        SerializedProperty reaches = data.FindProperty("reaches");
        SerializedProperty heights = data.FindProperty("heights");
        list.arraySize = bushes.Count;
        reaches.arraySize = bushes.Count;
        heights.arraySize = bushes.Count;
        for (int i = 0; i < bushes.Count; i++)
        {
            float scale = bushes[i].localScale.x;
            list.GetArrayElementAtIndex(i).objectReferenceValue = bushes[i];
            reaches.GetArrayElementAtIndex(i).floatValue = BushReach * scale;
            heights.GetArrayElementAtIndex(i).floatValue = BushHeight * scale;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Map(Transform level, IEnumerable<string[]> rows, float visibleRange)
    {
        var map = level.gameObject.AddComponent<StoreMap>();
        var data = new SerializedObject(map);
        Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (string kind in new[] { "floor", "wall" })
        {
            string[][] prints = rows.Where(row => row[2] == kind).ToArray();
            SerializedProperty array = data.FindProperty(kind + "s");
            array.arraySize = prints.Length;
            for (int i = 0; i < prints.Length; i++)
            {
                var center = new Vector2(Number(prints[i][4]), Number(prints[i][5]));
                var size = new Vector2(Number(prints[i][6]), Number(prints[i][7]));
                SerializedProperty print = array.GetArrayElementAtIndex(i);
                print.FindPropertyRelative("center").vector2Value = center;
                print.FindPropertyRelative("size").vector2Value = size;
                print.FindPropertyRelative("angle").floatValue = 0f;
                minimum = Vector2.Min(minimum, center - size * 0.5f);
                maximum = Vector2.Max(maximum, center + size * 0.5f);
            }
        }
        data.FindProperty("minimum").vector2Value = minimum - Vector2.one * MapMargin;
        data.FindProperty("maximum").vector2Value = maximum + Vector2.one * MapMargin;
        data.FindProperty("visibleRange").floatValue = Mathf.Clamp(visibleRange, 0.1f, 1f);
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static int Points(Transform root, string[][] rows)
    {
        Transform Holder(Transform parent, string name)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            return holder;
        }
        Transform points = Holder(root, PointsName);
        Transform routes = Holder(points, RoutesName);
        Transform naps = Holder(points, DozeMarkersName);
        Transform hides = Holder(points, HideMarkersName);
        int count = 0;
        foreach (string[] row in rows.Where(row => row[0] == "point"))
        {
            Transform parent = row[1] == "patrol" ? routes : row[1] == "doze" ? naps : points;
            Transform point = Holder(parent, row[2]);
            point.SetPositionAndRotation(Point(row, 3), Quaternion.Euler(0f, Number(row[6]), 0f));
            count++;
        }
        foreach (string[] row in rows.Where(row => row[0] == "hide"))
        {
            Transform zone = Holder(hides, row[1]);
            zone.position = Point(row, 2);
            zone.localScale = Point(row, 5);
            count++;
        }
        return count;
    }

    private static void Lighting(Scene house, Transform root)
    {
        var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
        if (sky != null) RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.45f, 0.56f);
        RenderSettings.ambientEquatorColor = new Color(0.44f, 0.38f, 0.32f);
        RenderSettings.ambientGroundColor = new Color(0.28f, 0.23f, 0.19f);
        RenderSettings.reflectionIntensity = 0.45f;
        RenderSettings.fog = false;

        var holder = new GameObject(LightingName);
        holder.transform.SetParent(root, false);
        var sunHolder = new GameObject("Sun");
        sunHolder.transform.SetParent(holder.transform, false);
        sunHolder.transform.rotation = Quaternion.Euler(24f, -42f, 0f);
        var sun = sunHolder.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.78f, 0.56f);
        sun.intensity = 2.6f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.85f;
        sunHolder.AddComponent<UniversalAdditionalLightData>();
        RenderSettings.sun = sun;

        foreach (GameObject sceneRoot in house.GetRootGameObjects())
            foreach (Camera view in sceneRoot.GetComponentsInChildren<Camera>(true).Where(view => view.CompareTag("MainCamera")))
            {
                view.clearFlags = CameraClearFlags.Skybox;
                view.farClipPlane = Mathf.Max(view.farClipPlane, ViewDistance);
            }

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostPath);
        if (profile == null) return;
        var volume = holder.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;
    }
}
