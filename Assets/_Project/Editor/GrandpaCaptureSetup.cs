using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

public static class GrandpaCaptureSetup
{
    public const string PlacesName = "Execution places";
    public const string PeppersName = "House peppers";
    public const string HudName = "Capture HUD";
    public const string HudPrefabPath = SvinkiAssetPaths.Prefabs + "/UI/GrandpaCaptureHUD.prefab";
    public const string PepperIconPath = SvinkiAssetPaths.Content + "/UI/Grandpa/Icon_Pepper.png";

    private const string PepperModelPath = GrandpaHouseKit.MeshFolder + "/Props/Tin_Pepper.fbx";
    private const string HudFontGuid = "8f586378b4e144a9851e7b34d9b748ee";
    private const float PigRadius = 0.45f;
    private const float PigHeight = 1.8f;
    private const float HandReachFire = 1.44f;
    private const float HandReachTable = 1.53f;
    private const float HandAngleFire = 73f;
    private const float HandAngleTable = 75f;
    private const float PepperProbeDepth = 1.5f;
    private const float PigMiddle = 0.75f;
    private const float PigBack = 0.3f;
    private const float StovePigScale = 0.55f;
    private const float StoveDoorClearance = 0.45f;
    private const float RackSpacing = 0.45f;
    private const float StoveZoneAhead = 0.06f;
    private const float StoveZoneDepth = 0.06f;
    private const float PepperIconYaw = 180f;
    private const float TimerFontSize = 3.2f;

    private static readonly Vector3 StoveDoorOpenEuler = new Vector3(95f, 0f, 0f);
    private static readonly float[] TablePlaces = { 1.92f, 4.47f };

    private static readonly Color Panel = new Color(0.025f, 0.045f, 0.06f, 0.94f);
    private static readonly Color Track = new Color(0.12f, 0.16f, 0.19f, 1f);
    private static readonly Color Good = new Color(0.36f, 0.86f, 0.46f, 1f);
    private static readonly Color Warm = new Color(1f, 0.86f, 0.3f, 1f);

    private readonly struct Hold
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly float Scale;
        public readonly Vector3 ZoneCentre;
        public readonly Vector3 ZoneSize;
        public readonly Vector3 Timer;
        public readonly Vector3 Exit;

        public Hold(Vector3 position, Quaternion rotation, float scale, Vector3 zoneCentre, Vector3 zoneSize, Vector3 timer, Vector3 exit)
        {
            Position = position;
            Rotation = rotation;
            Scale = scale;
            ZoneCentre = zoneCentre;
            ZoneSize = zoneSize;
            Timer = timer;
            Exit = exit;
        }
    }

    private readonly struct Pepper
    {
        public readonly string Name;
        public readonly string Anchor;
        public readonly Vector3 Probe;
        public readonly float Yaw;

        public Pepper(string name, string anchor, Vector3 probe, float yaw)
        {
            Name = name;
            Anchor = anchor;
            Probe = probe;
            Yaw = yaw;
        }
    }

    private static readonly Pepper[] Peppers =
    {
        new Pepper("Pepper kitchen cupboard", "Grandpa's house/Ground floor/Kitchen/Counter_Base_2m#1", new Vector3(0.37f, 0.6f, 0.5f), 20f),
        new Pepper("Pepper sideboard", "Grandpa's house/Ground floor/Dining room/Furniture/Sideboard", new Vector3(1f, 0.6f, -0.205f), 350f),
        new Pepper("Pepper kitchen dresser", "Grandpa's house/Ground floor/Kitchen/Furniture/Dresser_Kitchen", new Vector3(-0.55f, 0.6f, -0.33f), 20f),
        new Pepper("Pepper pantry shelf", "Grandpa's house/Ground floor/Pantry/Furniture/Shelving_2m", new Vector3(0f, 1.5f, 0.03f), 190f),
        new Pepper("Pepper workshop bench", "Grandpa's house/Upper floor/Workshop/Furniture/Workbench", new Vector3(0.85f, 2.2f, -0.18f), 160f),
        new Pepper("Pepper butcher table", "Grandpa's house/Basement/Torture room/Furniture/Table_Butcher", new Vector3(-0.99f, 2.2f, 0.55f), 0f),
        new Pepper("Pepper boiler bench", "Grandpa's house/Basement/Boiler room/Furniture/Workbench", new Vector3(-0.57f, 2.2f, -0.18f), 30f)
    };

    public static string Place(Transform gameplay, Transform building, GameObject registryHolder, NavMeshQueryFilter filter, Vector3 grandpaStart)
    {
        var problems = new List<string>();
        PhysicsScene physics = gameplay.gameObject.scene.GetPhysicsScene();
        Physics.SyncTransforms();

        Transform old = gameplay.Find(PlacesName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Transform places = new GameObject(PlacesName).transform;
        places.SetParent(gameplay, false);

        Transform Furniture(string name) => building.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(part => part.name == name && PrefabUtility.GetOutermostPrefabInstanceRoot(part.gameObject) == part.gameObject);
        Transform Part(Transform owner, string name) => owner.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == name);

        var points = new List<ExecutionPoint>();
        var path = new NavMeshPath();

        bool Standing(Vector3 opening, Vector3 into, float reach, out Vector3 standing)
        {
            Vector3 wanted = opening - Flat(into) * reach;
            standing = wanted;
            float best = float.PositiveInfinity;
            for (float radius = 0f; radius <= 1.61f; radius += 0.2f)
            {
                for (int step = 0; step < (radius < 0.01f ? 1 : 16); step++)
                {
                    Vector3 candidate = wanted + Quaternion.Euler(0f, step * 22.5f, 0f) * Vector3.forward * radius;
                    if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 0.35f, filter) || Mathf.Abs(hit.position.y - wanted.y) > 0.6f) continue;
                    if (!NavMesh.CalculatePath(grandpaStart, hit.position, filter, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    float distance = Vector3.Distance(hit.position, wanted);
                    if (distance >= best) continue;
                    best = distance;
                    standing = hit.position;
                }
                if (best < radius + 0.25f) break;
            }
            return !float.IsPositiveInfinity(best);
        }

        ExecutionPoint Build(string name, ExecutionKind kind, Vector3 opening, Vector3 into, Hold[] holds, GameObject[] shown, Transform door, Vector3 doorEuler)
        {
            Transform root = new GameObject(name).transform;
            root.SetParent(places, false);
            root.position = opening;
            var point = root.gameObject.AddComponent<ExecutionPoint>();

            float angle = Fire(kind) ? HandAngleFire : HandAngleTable;
            Transform stand = new GameObject("Stand").transform;
            stand.SetParent(root, false);
            if (!Standing(opening, into, Fire(kind) ? HandReachFire : HandReachTable, out Vector3 standing))
                problems.Add(name + ": Grandpa cannot stand near it");
            Vector3 towards = opening - standing;
            towards.y = 0f;
            float yaw = towards.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(towards).eulerAngles.y + angle : 0f;
            stand.SetPositionAndRotation(standing, Quaternion.Euler(0f, yaw, 0f));

            var slots = new List<Transform>();
            var exits = new List<Transform>();
            var zones = new List<Collider>();
            var timers = new List<TMP_Text>();
            for (int i = 0; i < holds.Length; i++)
            {
                Hold hold = holds[i];
                Transform slot = new GameObject("Slot " + i).transform;
                slot.SetParent(root, false);
                slot.SetPositionAndRotation(hold.Position, hold.Rotation);
                slot.localScale = Vector3.one * hold.Scale;
                slots.Add(slot);

                Transform exit = new GameObject("Exit " + i).transform;
                exit.SetParent(root, false);
                if (!FreeFloor(physics, hold.Exit, out Vector3 landing)) problems.Add(name + ": no free floor for exit " + i);
                exit.position = landing;
                exits.Add(exit);

                var zoneHolder = new GameObject("Rescue zone " + i);
                zoneHolder.transform.SetParent(root, false);
                zoneHolder.transform.SetPositionAndRotation(hold.ZoneCentre, Quaternion.identity);
                var zone = zoneHolder.AddComponent<BoxCollider>();
                zone.isTrigger = true;
                zone.size = hold.ZoneSize;
                zone.enabled = false;
                zones.Add(zone);

                var label = new GameObject("Timer " + i).AddComponent<TextMeshPro>();
                label.transform.SetParent(root, false);
                label.transform.position = hold.Timer;
                label.rectTransform.sizeDelta = new Vector2(3f, 1f);
                label.font = HudFont();
                label.fontSize = TimerFontSize;
                label.fontStyle = FontStyles.Bold;
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.text = "0:00";
                Vector2 footprint = label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity);
                label.font = GrandpaRoundSetup.SignFont();
                Vector2 display = label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity);
                if (display.x > 0f && display.y > 0f)
                    label.fontSize *= Mathf.Min(1f, footprint.x / display.x, footprint.y / display.y);
                Material outlined = GrandpaRoundSetup.OutlinedText(label.font, GrandpaRoundSetup.SignOutline);
                if (outlined != null) label.fontSharedMaterial = outlined;
                label.color = Warm;
                timers.Add(label);
            }

            var data = new SerializedObject(point);
            data.FindProperty("kind").enumValueIndex = (int)kind;
            data.FindProperty("stand").objectReferenceValue = stand;
            SetArray(data.FindProperty("slots"), slots);
            SetArray(data.FindProperty("exits"), exits);
            SetArray(data.FindProperty("rescueZones"), zones);
            SetArray(data.FindProperty("timers"), timers);
            SetArray(data.FindProperty("shownWhileHeld"), shown ?? new GameObject[0]);
            data.FindProperty("door").objectReferenceValue = door;
            data.FindProperty("doorOpenEuler").vector3Value = doorEuler;
            data.ApplyModifiedPropertiesWithoutUndo();
            points.Add(point);
            return point;
        }

        Transform stove = Furniture("Stove");
        Transform ovenDoor = stove != null ? Part(stove, "Stove_Door") : null;
        Transform glow = stove != null ? Part(stove, GrandpaHouseKit.StoveGlowName) : null;
        if (ovenDoor == null || glow == null) problems.Add("no Stove with Stove_Door and " + GrandpaHouseKit.StoveGlowName);
        else
        {
            Vector3 floor = stove.position;
            Vector3 front = Flat(ovenDoor.position - floor);
            Bounds cavity = Bounds(glow);
            Bounds leaf = Bounds(ovenDoor);
            float doorway = Vector3.Dot(leaf.center - floor, front) + StoveDoorClearance;
            float face = Mathf.Max(Vector3.Dot(ovenDoor.position - floor, front), Reach(leaf, floor, front));
            foreach (Collider shape in stove.GetComponentsInChildren<Collider>(true))
                if (shape.enabled && !shape.isTrigger) face = Mathf.Max(face, Reach(shape.bounds, floor, front));
            Vector3 seat = new Vector3(cavity.center.x, cavity.min.y + 0.04f, cavity.center.z);
            Build("Stove", ExecutionKind.Stove, floor + front * doorway, -front, new[]
            {
                new Hold(seat, Quaternion.LookRotation(front), StovePigScale,
                    floor + front * (face + StoveZoneAhead) + Vector3.up * (leaf.center.y - floor.y),
                    AxisSize(Cross(front), 1.5f, leaf.size.y + 0.1f, StoveZoneDepth),
                    floor + front * doorway + Vector3.up * (leaf.max.y - floor.y + 0.55f), floor + front * (doorway + 0.5f) + Cross(front) * 1.3f)
            }, new[] { glow.gameObject }, ovenDoor, StoveDoorOpenEuler);
        }

        Transform fireplace = Furniture("Fireplace");
        Transform spit = fireplace != null ? Part(fireplace, "Fireplace_Spit") : null;
        if (spit == null) problems.Add("no Fireplace with Fireplace_Spit");
        else
        {
            Bounds bar = Bounds(spit);
            Vector3 rod = spit.position;
            Vector3 along = bar.size.x > bar.size.z ? Vector3.right : Vector3.forward;
            Vector3 front = Flat(rod - fireplace.position);
            front = Mathf.Abs(Vector3.Dot(front, along)) > 0.7f ? Cross(along) : Flat(front - along * Vector3.Dot(front, along));
            Vector3 floor = new Vector3(rod.x, fireplace.position.y, rod.z);
            Build("Spit", ExecutionKind.Spit, floor + front * 0.85f, -front, new[]
            {
                new Hold(rod - along * PigMiddle + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.down, along), 1f,
                    rod, AxisSize(along, 2.1f, 1.1f, 0.7f),
                    rod + front * 0.95f + Vector3.up * 1.3f, floor + front * 1.9f - along * 1.4f)
            }, null, null, Vector3.zero);
        }

        Transform table = Furniture("Table_Dining");
        if (table == null) problems.Add("no Table_Dining");
        else
        {
            Bounds top = Bounds(table);
            bool northSouth = top.size.z > top.size.x;
            Vector3 along = northSouth ? Vector3.forward : Vector3.right;
            Vector3 across = Cross(along);
            float half = Vector3.Dot(top.extents, new Vector3(Mathf.Abs(across.x), 0f, Mathf.Abs(across.z)));
            float length = Vector3.Dot(top.extents, new Vector3(Mathf.Abs(along.x), 0f, Mathf.Abs(along.z)));
            Vector3 centre = new Vector3(top.center.x, top.max.y, top.center.z);
            Vector3 ground = new Vector3(top.center.x, table.position.y, top.center.z);
            Vector3 middle = ground + along * (length - (TablePlaces[0] + TablePlaces[TablePlaces.Length - 1]) * 0.5f);
            if (!Standing(middle + across * (half + 0.1f), -across, HandReachTable, out _)) across = -across;
            var holds = new List<Hold>();
            foreach (float place in TablePlaces)
            {
                Vector3 spot = centre + along * (length - place);
                Vector3 body = spot + Vector3.up * (PigBack + 0.1f);
                holds.Add(new Hold(spot - across * PigMiddle + Vector3.up * PigBack, Quaternion.LookRotation(Vector3.up, across), 1f,
                    body, AxisSize(across, 2.1f, 0.9f, 1.3f),
                    body + Vector3.up * 1.2f, ground + along * (length - place) - across * (half + 1.3f)));
            }
            Build("Table", ExecutionKind.Table, middle + across * (half + 0.1f), -across, holds.ToArray(), null, null, Vector3.zero);
        }

        Transform rack = Furniture("Rack");
        Transform bed = rack != null ? Part(rack, "Rack_Pig") : null;
        if (bed == null) problems.Add("no Rack with Rack_Pig");
        else
        {
            Bounds frame = Bounds(rack);
            Vector3 along = frame.size.x > frame.size.z ? Vector3.right : Vector3.forward;
            Vector3 side = Cross(along);
            Vector3 ground = new Vector3(bed.position.x, rack.position.y, bed.position.z);
            var holds = new List<Hold>();
            foreach (float offset in new[] { RackSpacing, -RackSpacing })
            {
                Vector3 spot = bed.position + side * offset;
                Vector3 body = spot + Vector3.up * (PigBack + 0.1f);
                holds.Add(new Hold(spot - along * PigMiddle + Vector3.up * PigBack, Quaternion.LookRotation(Vector3.up, along), 1f,
                    body, AxisSize(along, 2.1f, 0.9f, 0.9f),
                    body + Vector3.up * 1.2f, ground - side * 2.1f + along * (offset > 0f ? 0.8f : -0.8f)));
            }
            Build("Rack", ExecutionKind.Rack, ground + side * 1.2f, -side, holds.ToArray(), null, null, Vector3.zero);
        }

        Transform oldPeppers = gameplay.Find(PeppersName);
        if (oldPeppers != null) Object.DestroyImmediate(oldPeppers.gameObject);
        Transform pepperRoot = new GameObject(PeppersName).transform;
        pepperRoot.SetParent(gameplay, false);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(PepperModelPath);
        var tins = new List<HousePepper>();
        if (model == null) problems.Add("no pepper model at " + PepperModelPath);
        else
            foreach (Pepper pepper in Peppers)
            {
                Transform anchor = GrandpaFoodSetup.Anchor(gameplay.gameObject.scene, pepper.Anchor);
                if (anchor == null)
                {
                    problems.Add(pepper.Name + ": no " + pepper.Anchor);
                    continue;
                }
                if (!physics.Raycast(anchor.TransformPoint(pepper.Probe), Vector3.down, out RaycastHit hit, PepperProbeDepth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    problems.Add(pepper.Name + ": no surface");
                    continue;
                }
                Transform item = new GameObject(pepper.Name).transform;
                item.SetParent(pepperRoot, false);
                item.SetPositionAndRotation(hit.point, Quaternion.Euler(0f, anchor.eulerAngles.y + pepper.Yaw, 0f));
                var tin = (GameObject)PrefabUtility.InstantiatePrefab(model, item);
                tin.name = "Model";
                tin.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (Collider solid in tin.GetComponentsInChildren<Collider>(true)) solid.enabled = false;
                Bounds size = Bounds(tin.transform);
                var shape = item.gameObject.AddComponent<BoxCollider>();
                shape.isTrigger = true;
                shape.center = item.InverseTransformPoint(size.center);
                shape.size = new Vector3(size.size.x + 0.12f, size.size.y + 0.08f, size.size.z + 0.12f);
                var pickup = item.gameObject.AddComponent<HousePepper>();
                var pickupData = new SerializedObject(pickup);
                pickupData.FindProperty("model").objectReferenceValue = tin;
                pickupData.FindProperty("shape").objectReferenceValue = shape;
                pickupData.ApplyModifiedPropertiesWithoutUndo();
                tins.Add(pickup);
            }

        var registry = registryHolder.GetComponent<HouseExecutions>();
        if (registry == null) registry = registryHolder.AddComponent<HouseExecutions>();
        var registryData = new SerializedObject(registry);
        SetArray(registryData.FindProperty("points"), points);
        SetArray(registryData.FindProperty("peppers"), tins);
        registryData.ApplyModifiedPropertiesWithoutUndo();

        GameObject hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
        if (hudPrefab == null) hudPrefab = BuildHud();
        Transform hud = gameplay.Find(HudName);
        if (hud != null) Object.DestroyImmediate(hud.gameObject);
        var hudInstance = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab, gameplay);
        hudInstance.name = HudName;

        return points.Count + " execution places (" + points.Sum(point => point.SlotCount) + " slots), " + tins.Count + " pepper tins" +
            (problems.Count == 0 ? "" : " (PROBLEMS: " + string.Join("; ", problems) + ")");
    }

    private static bool Fire(ExecutionKind kind) => kind == ExecutionKind.Stove || kind == ExecutionKind.Spit;

    private static Vector3 Flat(Vector3 direction)
    {
        direction.y = 0f;
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
    }

    private static Vector3 Cross(Vector3 along) => new Vector3(along.z, 0f, -along.x);

    private static float Reach(Bounds bounds, Vector3 from, Vector3 along) => Vector3.Dot(bounds.center - from, along) +
        Mathf.Abs(bounds.extents.x * along.x) + Mathf.Abs(bounds.extents.y * along.y) + Mathf.Abs(bounds.extents.z * along.z);

    private static Vector3 AxisSize(Vector3 along, float length, float height, float width)
    {
        Vector3 across = Cross(along);
        return new Vector3(Mathf.Abs(along.x) * length + Mathf.Abs(across.x) * width, height,
            Mathf.Abs(along.z) * length + Mathf.Abs(across.z) * width);
    }

    private static Bounds Bounds(Transform owner)
    {
        Renderer[] parts = owner.GetComponentsInChildren<Renderer>(true);
        if (parts.Length == 0) return new Bounds(owner.position, Vector3.zero);
        Bounds all = parts[0].bounds;
        foreach (Renderer part in parts) all.Encapsulate(part.bounds);
        return all;
    }

    private static bool FreeFloor(PhysicsScene physics, Vector3 wanted, out Vector3 landing)
    {
        for (float radius = 0f; radius <= 2.01f; radius += 0.25f)
            for (int step = 0; step < (radius < 0.01f ? 1 : 12); step++)
            {
                Vector3 candidate = wanted + Quaternion.Euler(0f, step * 30f, 0f) * Vector3.forward * radius;
                if (!physics.Raycast(candidate + Vector3.up * 0.9f, Vector3.down, out RaycastHit floor, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(floor.point.y - wanted.y) > 0.35f) continue;
                Vector3 feet = floor.point + Vector3.up * 0.08f;
                if (Physics.CheckCapsule(feet + Vector3.up * PigRadius, feet + Vector3.up * (PigHeight - PigRadius), PigRadius,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                landing = feet;
                return true;
            }
        landing = wanted;
        return false;
    }

    private static void SetArray<T>(SerializedProperty property, IEnumerable<T> values) where T : Object
    {
        T[] items = values.ToArray();
        property.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    private static TMP_FontAsset HudFont() =>
        AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(HudFontGuid));

    [MenuItem("Svinki/Grandpa's Fridge/Build capture HUD")]
    public static void BuildHudMenu() => Debug.Log("Capture HUD saved to " + AssetDatabase.GetAssetPath(BuildHud()));

    public static GameObject BuildHud()
    {
        Sprite icon = BuildPepperIcon();
        TMP_FontAsset font = HudFont();
        var root = new GameObject("GrandpaCaptureHUD", typeof(RectTransform));
        try
        {
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var hud = root.AddComponent<CaptureHud>();
            var data = new SerializedObject(hud);

            RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color? colour)
            {
                var item = new GameObject(name, typeof(RectTransform));
                var rect = (RectTransform)item.transform;
                rect.SetParent(parent, false);
                rect.anchorMin = rect.anchorMax = anchor;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = position;
                rect.sizeDelta = size;
                if (colour.HasValue)
                {
                    var image = item.AddComponent<Image>();
                    image.color = colour.Value;
                    image.raycastTarget = false;
                }
                return rect;
            }
            RectTransform Stretch(string name, Transform parent, Color colour)
            {
                RectTransform rect = Box(name, parent, Vector2.zero, Vector2.zero, Vector2.zero, colour);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = new Vector2(0.5f, 1f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                return rect;
            }
            TextMeshProUGUI Label(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string text, float fontSize, Color colour, FontStyles style)
            {
                RectTransform rect = Box(name, parent, anchor, position, size, null);
                var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
                label.font = font;
                label.fontSize = fontSize;
                label.fontStyle = style;
                label.text = text;
                label.color = colour;
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
                label.richText = false;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                return label;
            }
            void Bind(string property, Object value) => data.FindProperty(property).objectReferenceValue = value;

            RectTransform held = Box("Captive", root.transform, new Vector2(0.5f, 1f), new Vector2(0f, -215f), new Vector2(820f, 190f), Panel);
            Bind("heldRoot", held.gameObject);
            Bind("heldTitle", Label("Title", held, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(780f, 46f), "YOU ARE IN THE OVEN", 34f, Color.white, FontStyles.Bold));
            Bind("heldTimer", Label("Timer", held, new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(300f, 66f), "0:42", 58f, Warm, FontStyles.Bold));
            Bind("heldHint", Label("Hint", held, new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(790f, 32f), "Friends can free you. Then the last countdown begins.", 22f, new Color(0.82f, 0.88f, 0.92f), FontStyles.Normal));
            RectTransform rescue = Box("Rescue progress", held, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(700f, 14f), Track);
            Bind("rescueRoot", rescue.gameObject);
            Bind("rescueFill", Stretch("Fill", rescue, Good));

            RectTransform game = Box("Breaking free", root.transform, new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(860f, 170f), Panel);
            Bind("gameRoot", game.gameObject);
            Bind("gameFrame", game.GetComponent<Image>());
            Bind("gameTitle", Label("Title", game, new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(820f, 36f), "BREAK FREE! SPACE when the marker is in the zone", 25f, Color.white, FontStyles.Bold));
            Bind("gameCount", Label("Count", game, new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(300f, 36f), "0 / 4", 28f, Warm, FontStyles.Bold));

            RectTransform arrow = Box("Arrow game", game, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(720f, 40f), Track);
            Bind("arrowRoot", arrow.gameObject);
            Bind("arrowZone", Stretch("Zone", arrow, Good));
            RectTransform marker = Box("Marker", arrow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 62f), Color.white);
            Bind("arrowMarker", marker);

            RectTransform mash = Box("Mash game", game, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(720f, 40f), Track);
            Bind("mashRoot", mash.gameObject);
            Bind("mashFill", Stretch("Fill", mash, Warm));

            RectTransform rock = Box("Rock game", game, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(560f, 14f), Track);
            Bind("rockRoot", rock.gameObject);
            RectTransform left = Box("Left", rock, new Vector2(0f, 0.5f), new Vector2(-44f, 0f), new Vector2(64f, 64f), Track);
            Label("Key", left, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f), "A", 36f, new Color(0.05f, 0.07f, 0.09f), FontStyles.Bold);
            RectTransform right = Box("Right", rock, new Vector2(1f, 0.5f), new Vector2(44f, 0f), new Vector2(64f, 64f), Track);
            Label("Key", right, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f), "D", 36f, new Color(0.05f, 0.07f, 0.09f), FontStyles.Bold);
            Bind("rockLeft", left.GetComponent<Image>());
            Bind("rockRight", right.GetComponent<Image>());
            Bind("rockMarker", Box("Marker", rock, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f), Color.white));

            RectTransform pepper = Box("Pepper", root.transform, new Vector2(1f, 0f), new Vector2(-215f, 96f), new Vector2(390f, 76f), Panel);
            Bind("pepperRoot", pepper.gameObject);
            RectTransform picture = Box("Icon", pepper, new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(60f, 60f), Color.white);
            picture.GetComponent<Image>().sprite = icon;
            picture.GetComponent<Image>().preserveAspect = true;
            Bind("pepperHint", Label("Hint", pepper, new Vector2(0.5f, 0.5f), new Vector2(34f, 0f), new Vector2(300f, 40f), "PEPPER IN POCKET", 22f, Color.white, FontStyles.Bold));

            data.ApplyModifiedPropertiesWithoutUndo();
            SvinkiAssetPaths.EnsureFolder(HudPrefabPath.Substring(0, HudPrefabPath.LastIndexOf('/')));
            return PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    public static Sprite BuildPepperIcon()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(PepperModelPath);
        if (model == null) return null;
        const int size = 256;
        var preview = new PreviewRenderUtility();
        try
        {
            var tin = (GameObject)Object.Instantiate(model);
            preview.AddSingleGO(tin);
            Bounds bounds = Bounds(tin.transform);
            Camera view = preview.camera;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(Panel.r, Panel.g, Panel.b, 0f);
            view.fieldOfView = 18f;
            view.nearClipPlane = 0.05f;
            view.farClipPlane = 20f;
            float distance = bounds.extents.magnitude / Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            Vector3 from = Quaternion.Euler(14f, PepperIconYaw, 0f) * Vector3.back;
            view.transform.position = bounds.center + from * distance;
            view.transform.LookAt(bounds.center);
            preview.lights[0].intensity = 2.1f;
            preview.lights[0].transform.rotation = Quaternion.Euler(40f, 150f, 0f);
            preview.lights[1].intensity = 1.2f;
            preview.ambientColor = new Color(0.6f, 0.6f, 0.6f);
            preview.BeginStaticPreview(new Rect(0f, 0f, size, size));
            view.Render();
            Texture2D shot = preview.EndStaticPreview();
            SvinkiAssetPaths.EnsureFolder(PepperIconPath.Substring(0, PepperIconPath.LastIndexOf('/')));
            File.WriteAllBytes(PepperIconPath, shot.EncodeToPNG());
            Object.DestroyImmediate(shot);
        }
        finally { preview.Cleanup(); }
        AssetDatabase.ImportAsset(PepperIconPath, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(PepperIconPath);
        if (importer.textureType != TextureImporterType.Sprite || !importer.alphaIsTransparency)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(PepperIconPath);
    }
}
