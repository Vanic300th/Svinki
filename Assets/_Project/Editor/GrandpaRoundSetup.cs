using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class GrandpaRoundSetup
{
    public const string HudName = "Round HUD";
    public const string HudPrefabPath = SvinkiAssetPaths.Prefabs + "/UI/GrandpaRoundHUD.prefab";
    public const string ExitName = "Burrow exit";
    public const string BurrowPieceName = "Burrow";
    public const string HoleMaterialName = "M_Hole_Black";
    public const string GlowMaterialName = "M_Hole_Glow";

    private const string SignFontPath = SvinkiAssetPaths.Content + "/UI/ProjectSvin/Fonts/ClimateCrisis-Regular SDF.asset";
    private const string ThemePath = "Assets/Resources/UI/ProjectSvinTheme.asset";
    private const string TextMaterialFolder = SvinkiAssetPaths.Content + "/UI/Grandpa/Materials";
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

    private static readonly Color Good = new Color(0.36f, 0.86f, 0.46f, 1f);
    private static readonly Color GlowColour = new Color(1f, 0.62f, 0.3f, 1f);

    public static string Place(Transform gameplay, Transform building)
    {
        GameObject hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
        if (hudPrefab == null) throw new InvalidOperationException("Missing " + HudPrefabPath + ".");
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
        Themed(title, false);
        Themed(hint, true);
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

    internal static void Themed(TextMeshPro label, bool themeColour)
    {
        var theme = AssetDatabase.LoadAssetAtPath<ProjectSvinTheme>(ThemePath);
        if (theme == null) throw new System.InvalidOperationException("UI theme is missing: " + ThemePath);
        var element = label.gameObject.AddComponent<ProjectSvinElement>();
        element.theme = theme;
        element.role = ProjectSvinRole.Text;
        element.useThemeColor = themeColour;
        element.Apply();
    }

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
}
