using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class GrandpaRoundSetup
{
    public const string HudName = "Round HUD";
    public const string HudPrefabPath = SvinkiAssetPaths.Prefabs + "/UI/GrandpaRoundHUD.prefab";
    public const string ExitName = "Burrow exit";
    public const string BurrowPieceName = "Burrow";
    public const string HoleMaterialName = "M_Hole_Black";
    public const string GlowMaterialName = "M_Hole_Glow";

    private const string HudFontGuid = "8f586378b4e144a9851e7b34d9b748ee";
    private const string SignFontPath = SvinkiAssetPaths.Content + "/UI/ProjectSvin/Fonts/ClimateCrisis-Regular SDF.asset";
    private const string TextMaterialFolder = SvinkiAssetPaths.Content + "/UI/Grandpa/Materials";
    private const int HudSortingOrder = 94;
    private const int ResultRows = 6;
    private const float ResultsSpacing = 6f;
    private const float ZoneMargin = 0.75f;
    private const float ZoneBelow = 0.5f;
    private const float ZoneHeight = 4.5f;
    private const float GlowAboveHole = 0.55f;
    private const float GlowRange = 7f;
    private const float GlowIntensity = 4f;
    private const float SignAboveMound = 2.1f;
    private const float SignTitleSize = 11f;
    private const float SignHintSize = 6f;
    internal const float SignOutline = 0.22f;

    private static readonly Color Panel = new Color(0.025f, 0.045f, 0.06f, 0.94f);
    private static readonly Color Track = new Color(0.12f, 0.16f, 0.19f, 1f);
    private static readonly Color RowColour = new Color(0.06f, 0.09f, 0.11f, 1f);
    private static readonly Color Muted = new Color(0.72f, 0.8f, 0.86f, 1f);
    private static readonly Color Good = new Color(0.36f, 0.86f, 0.46f, 1f);
    private static readonly Color Warm = new Color(1f, 0.86f, 0.3f, 1f);
    private static readonly Color GlowColour = new Color(1f, 0.62f, 0.3f, 1f);

    public static string Place(Transform gameplay, Transform building)
    {
        GameObject hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
        if (hudPrefab == null) hudPrefab = BuildHud();
        Transform hud = gameplay.Find(HudName);
        if (hud != null) Object.DestroyImmediate(hud.gameObject);
        var hudInstance = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab, gameplay);
        hudInstance.name = HudName;
        return "round HUD, " + PlaceExit(gameplay, building);
    }

    private static string PlaceExit(Transform gameplay, Transform building)
    {
        Transform old = gameplay.Find(ExitName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        Transform piece = building.GetComponentsInChildren<Transform>(true).FirstOrDefault(part =>
            part.name == BurrowPieceName && PrefabUtility.GetOutermostPrefabInstanceRoot(part.gameObject) == part.gameObject);
        if (piece == null) return "no burrow exit (PROBLEM: no " + BurrowPieceName + " piece in the house)";
        MeshRenderer mound = piece.GetComponentsInChildren<MeshRenderer>(true)
            .FirstOrDefault(part => part.sharedMaterials.Any(material => material != null && material.name == HoleMaterialName));
        MeshFilter shape = mound != null ? mound.GetComponent<MeshFilter>() : null;
        if (shape == null || shape.sharedMesh == null) return "no burrow exit (PROBLEM: the burrow has no " + HoleMaterialName + " hole)";
        int slot = Array.FindIndex(mound.sharedMaterials, material => material != null && material.name == HoleMaterialName);
        Material glowing = GrandpaHouseKit.PlainMaterial(GlowMaterialName);

        Transform root = new GameObject(ExitName).transform;
        root.SetParent(gameplay, false);
        root.SetPositionAndRotation(piece.position, piece.rotation);
        root.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
        Bounds body = LocalBounds(root, shape.transform, shape.sharedMesh.bounds);
        Bounds mouth = slot < shape.sharedMesh.subMeshCount ? LocalBounds(root, shape.transform, shape.sharedMesh.GetSubMesh(slot).bounds) : body;

        var zone = root.gameObject.AddComponent<BoxCollider>();
        zone.isTrigger = true;
        zone.center = new Vector3(body.center.x, ZoneHeight * 0.5f - ZoneBelow, body.center.z);
        zone.size = new Vector3(body.size.x + ZoneMargin * 2f, ZoneHeight, body.size.z + ZoneMargin * 2f);
        zone.enabled = false;

        var glowHolder = new GameObject("Glow");
        glowHolder.transform.SetParent(root, false);
        glowHolder.transform.localPosition = new Vector3(mouth.center.x, mouth.center.y + GlowAboveHole, mouth.center.z);
        var glow = glowHolder.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = GlowColour;
        glow.range = GlowRange;
        glow.intensity = GlowIntensity;
        glow.shadows = LightShadows.None;
        glowHolder.SetActive(false);

        Transform sign = new GameObject("Sign").transform;
        sign.SetParent(root, false);
        sign.localPosition = new Vector3(mouth.center.x, body.max.y + SignAboveMound, mouth.center.z);
        TextMeshPro title = SignLabel("Title", sign, new Vector3(0f, 0.45f, 0f), new Vector2(10f, 1.6f), "BURROW",
            SignFont(), SignTitleSize, Good, SignOutline);
        TextMeshPro hint = SignLabel("Hint", sign, new Vector3(0f, -0.6f, 0f), new Vector2(10f, 1f), "everyone here!",
            SignFont(), SignHintSize, Color.white, SignOutline);
        sign.gameObject.SetActive(false);

        var burrow = root.gameObject.AddComponent<HouseBurrow>();
        var data = new SerializedObject(burrow);
        data.FindProperty("zone").objectReferenceValue = zone;
        SerializedProperty shown = data.FindProperty("shownWhenOpen");
        shown.arraySize = 2;
        shown.GetArrayElementAtIndex(0).objectReferenceValue = glowHolder;
        shown.GetArrayElementAtIndex(1).objectReferenceValue = sign.gameObject;
        data.FindProperty("hole").objectReferenceValue = mound;
        data.FindProperty("holeSlot").intValue = slot;
        data.FindProperty("openHole").objectReferenceValue = glowing;
        data.FindProperty("glow").objectReferenceValue = glow;
        data.FindProperty("sign").objectReferenceValue = sign;
        data.FindProperty("signTitle").objectReferenceValue = title;
        data.FindProperty("signHint").objectReferenceValue = hint;
        data.ApplyModifiedPropertiesWithoutUndo();
        return "burrow exit (zone " + zone.size.x.ToString("0.0") + " x " + zone.size.z.ToString("0.0") + " m" +
            (glowing == null ? ", PROBLEM: no " + GlowMaterialName : "") + ")";
    }

    private static TextMeshPro SignLabel(string name, Transform parent, Vector3 position, Vector2 size, string text,
        TMP_FontAsset font, float fontSize, Color colour, float outline)
    {
        var label = new GameObject(name).AddComponent<TextMeshPro>();
        label.transform.SetParent(parent, false);
        label.transform.localPosition = position;
        label.rectTransform.sizeDelta = size;
        if (font != null) label.font = font;
        label.fontSize = fontSize;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.richText = false;
        label.text = text;
        label.color = colour;
        Material outlined = OutlinedText(label.font, outline);
        if (outlined != null) label.fontSharedMaterial = outlined;
        return label;
    }

    internal static TMP_FontAsset SignFont() => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SignFontPath);

    internal static Material OutlinedText(TMP_FontAsset font, float width)
    {
        if (font == null || font.material == null) return null;
        string path = TextMaterialFolder + "/" + font.name + " Outline " + Mathf.RoundToInt(width * 100f) + ".mat";
        var preset = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (preset != null) return preset;
        preset = new Material(font.material);
        preset.EnableKeyword(ShaderUtilities.Keyword_Outline);
        preset.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
        preset.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
        SvinkiAssetPaths.EnsureFolder(TextMaterialFolder);
        AssetDatabase.CreateAsset(preset, path);
        return preset;
    }

    private static Bounds LocalBounds(Transform frame, Transform owner, Bounds local)
    {
        var result = new Bounds(frame.InverseTransformPoint(owner.TransformPoint(local.center)), Vector3.zero);
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 offset = Vector3.Scale(local.extents, new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
            result.Encapsulate(frame.InverseTransformPoint(owner.TransformPoint(local.center + offset)));
        }
        return result;
    }

    private static TMP_FontAsset HudFont() =>
        AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(HudFontGuid));

    [MenuItem("Svinki/Grandpa's Fridge/Build round HUD")]
    public static void BuildHudMenu() => Debug.Log("Round HUD saved to " + AssetDatabase.GetAssetPath(BuildHud()));

    public static GameObject BuildHud()
    {
        TMP_FontAsset font = HudFont();
        var root = new GameObject("GrandpaRoundHUD", typeof(RectTransform));
        try
        {
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = HudSortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var hud = root.AddComponent<GrandpaRoundHud>();
            var data = new SerializedObject(hud);

            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var top = new Vector2(0.5f, 1f);
            var bottom = new Vector2(0.5f, 0f);
            var centre = new Vector2(0.5f, 0.5f);
            var left = new Vector2(0f, 0.5f);
            var right = new Vector2(1f, 0.5f);

            RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color? colour)
            {
                var item = new GameObject(name, typeof(RectTransform));
                var rect = (RectTransform)item.transform;
                rect.SetParent(parent, false);
                rect.anchorMin = rect.anchorMax = anchor;
                rect.pivot = anchor;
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
            RectTransform Fill(RectTransform track, Color colour)
            {
                RectTransform rect = Box("Fill", track, Vector2.zero, Vector2.zero, Vector2.zero, colour);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = new Vector2(0.5f, 1f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                return rect;
            }
            TextMeshProUGUI Label(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string text,
                float fontSize, Color colour, FontStyles style, TextAlignmentOptions alignment)
            {
                RectTransform rect = Box(name, parent, anchor, position, size, null);
                var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
                label.font = font;
                label.fontSize = fontSize;
                label.fontStyle = style;
                label.text = text;
                label.color = colour;
                label.alignment = alignment;
                label.raycastTarget = false;
                label.richText = false;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                return label;
            }
            void Bind(string property, Object value) => data.FindProperty(property).objectReferenceValue = value;

            RectTransform pill = Box("Grandpa", root.transform, topLeft, new Vector2(22f, -137f), new Vector2(390f, 42f), Panel);
            Bind("grandpaRoot", pill.gameObject);
            Bind("grandpaState", Label("State", pill, centre, Vector2.zero, new Vector2(365f, 34f), "GRANDPA WANDERS", 20f, Color.white, FontStyles.Normal, TextAlignmentOptions.Center));

            RectTransform quota = Box("Quota", root.transform, topLeft, new Vector2(22f, -189f), new Vector2(390f, 76f), Panel);
            Bind("quotaRoot", quota.gameObject);
            Bind("quotaTitle", Label("Title", quota, topLeft, new Vector2(16f, -10f), new Vector2(230f, 30f), "QUOTA", 20f, Muted, FontStyles.Bold, TextAlignmentOptions.Left));
            Bind("quotaCount", Label("Count", quota, topRight, new Vector2(-16f, -8f), new Vector2(150f, 32f), "0 / 150", 24f, Color.white, FontStyles.Bold, TextAlignmentOptions.Right));
            RectTransform quotaFill = Fill(Box("Track", quota, bottom, new Vector2(0f, 14f), new Vector2(358f, 14f), Track), Warm);
            Bind("quotaFill", quotaFill);
            Bind("quotaFillImage", quotaFill.GetComponent<Image>());

            RectTransform burrow = Box("Burrow", root.transform, topLeft, new Vector2(22f, -273f), new Vector2(390f, 42f), Panel);
            Bind("burrowRoot", burrow.gameObject);
            Bind("burrowHint", Label("Hint", burrow, centre, Vector2.zero, new Vector2(370f, 34f), "ALL TO THE BURROW  ·  0 OF 1 THERE", 18f, Good, FontStyles.Bold, TextAlignmentOptions.Center));

            RectTransform results = Box("Results", root.transform, centre, new Vector2(0f, 10f), new Vector2(940f, 0f), Panel);
            Bind("resultsRoot", results.gameObject);
            var stack = results.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.padding = new RectOffset(20, 20, 18, 20);
            stack.spacing = ResultsSpacing;
            stack.childAlignment = TextAnchor.UpperCenter;
            stack.childControlWidth = false;
            stack.childControlHeight = true;
            stack.childForceExpandWidth = false;
            stack.childForceExpandHeight = false;
            results.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            T Stacked<T>(T item, float height) where T : Component
            {
                item.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
                return item;
            }

            Bind("resultsLevel", Stacked(Label("Level", results, top, Vector2.zero, new Vector2(600f, 30f), "LEVEL 1", 22f, Muted, FontStyles.Bold, TextAlignmentOptions.Center), 30f));
            Bind("resultsTitle", Stacked(Label("Title", results, top, Vector2.zero, new Vector2(900f, 76f), "LEVEL COMPLETE", 62f, Good, FontStyles.Bold, TextAlignmentOptions.Center), 76f));
            Bind("resultsReason", Stacked(Label("Reason", results, top, Vector2.zero, new Vector2(880f, 36f), "The pigs got out through the burrow.", 26f, Color.white, FontStyles.Normal, TextAlignmentOptions.Center), 36f));
            Bind("resultsEaten", Stacked(Label("Eaten", results, top, Vector2.zero, new Vector2(760f, 40f), "Eaten 0 of 150", 28f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center), 40f));
            RectTransform eatenFill = Fill(Stacked(Box("Eaten track", results, top, Vector2.zero, new Vector2(760f, 16f), Track), 16f), Good);
            Bind("resultsFill", eatenFill);
            Bind("resultsFillImage", eatenFill.GetComponent<Image>());
            Bind("resultsHeader", Stacked(Label("Header", results, top, Vector2.zero, new Vector2(760f, 42f), "WHO ATE HOW MUCH", 20f, Muted, FontStyles.Bold, TextAlignmentOptions.Bottom), 42f));

            SerializedProperty rows = data.FindProperty("rows");
            rows.arraySize = ResultRows;
            for (int i = 0; i < ResultRows; i++)
            {
                RectTransform row = Stacked(Box("Row " + (i + 1), results, top, Vector2.zero, new Vector2(760f, 40f), RowColour), 40f);
                SerializedProperty entry = rows.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("root").objectReferenceValue = row.gameObject;
                entry.FindPropertyRelative("rank").objectReferenceValue =
                    Label("Rank", row, left, new Vector2(10f, 0f), new Vector2(36f, 34f), (i + 1).ToString(), 24f, Warm, FontStyles.Bold, TextAlignmentOptions.Center);
                TextMeshProUGUI pigName = Label("Name", row, left, new Vector2(56f, 0f), new Vector2(300f, 34f), "Pig " + (i + 1), 24f, Color.white, FontStyles.Normal, TextAlignmentOptions.Left);
                pigName.overflowMode = TextOverflowModes.Truncate;
                entry.FindPropertyRelative("name").objectReferenceValue = pigName;
                RectTransform badge = Box("Badge", row, left, new Vector2(362f, 0f), new Vector2(172f, 30f), null);
                entry.FindPropertyRelative("badge").objectReferenceValue = badge.gameObject;
                entry.FindPropertyRelative("badgeText").objectReferenceValue =
                    Label("Text", badge, centre, Vector2.zero, new Vector2(172f, 30f), "TOP EATER", 17f, Warm, FontStyles.Bold, TextAlignmentOptions.Center);
                badge.gameObject.SetActive(i == 0);
                entry.FindPropertyRelative("bar").objectReferenceValue = Fill(Box("Bar", row, left, new Vector2(544f, 0f), new Vector2(130f, 10f), Track), Warm);
                entry.FindPropertyRelative("eaten").objectReferenceValue =
                    Label("Eaten", row, right, new Vector2(-12f, 0f), new Vector2(70f, 34f), "0", 24f, Color.white, FontStyles.Bold, TextAlignmentOptions.Right);
            }
            Bind("resultsCountdown", Stacked(Label("Countdown", results, top, Vector2.zero, new Vector2(700f, 40f), "Back to the lobby in 9", 22f, Color.white, FontStyles.Normal, TextAlignmentOptions.Bottom), 40f));

            data.ApplyModifiedPropertiesWithoutUndo();
            SvinkiAssetPaths.EnsureFolder(HudPrefabPath.Substring(0, HudPrefabPath.LastIndexOf('/')));
            return PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
    }
}
