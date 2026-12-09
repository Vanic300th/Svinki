using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static partial class CribKitBuilder
{
    const string FridgeArt = "Assets/_Project/Content/UI/Fridge";
    const string FridgeThemePath = FridgeArt + "/FridgeTheme.asset";
    const string FridgeFonts = FridgeArt + "/Fonts";

    static readonly Color Cream = Hex("#FFF3DA"), Enamel = Hex("#FBF6EC"), Chrome = Hex("#ECEEF1"), Steel = Hex("#9AA1AA"),
        Cocoa = Hex("#2A1714"), Brown = Hex("#7B5A4C"), Cherry = Hex("#D7262E"), Wine = Hex("#9E1B22"), Mint = Hex("#9ED9C3"),
        Teal = Hex("#1F8A7A"), Parchment = Hex("#EFE1C1");

    static ProjectSvinTheme fridge;
    static TMP_FontAsset lobster, rubikBlack;

    public static float LobsterDrop = .5f, LobsterBigDrop = .55f, LobsterWeight = .18f;

    static Color Hex(string hex, float alpha = 1)
    {
        ColorUtility.TryParseHtmlString(hex, out var colour);
        colour.a = alpha;
        return colour;
    }

    static Sprite Piece(string name) => Need(Load<Sprite>(FridgeArt + "/Sprites/" + name + ".png"), name);
    static Sprite GrandpaFace(GrandpaMood mood) => Need(Load<Sprite>(FridgeArt + "/Grandpa/Grandpa_" + mood + ".png"), "grandpa " + mood);

    public static string ImportFridge()
    {
        AssetDatabase.Refresh();
        int sprites = 0, faces = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { FridgeArt + "/Sprites" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = System.IO.Path.GetFileName(path);
                var border = file.StartsWith("Bar_") ? new Vector4(22, 0, 22, 0) : file.StartsWith("Paper_") ? new Vector4(16, 16, 16, 16) : file.StartsWith("Groove") ? new Vector4(58, 58, 58, 58) : file.StartsWith("Ring_") ? new Vector4(112, 112, 112, 112) : file.StartsWith("Stamp_") ? new Vector4(36, 36, 36, 36) : Vector4.zero;
                ImportSprite(path, 200, file.StartsWith("Class_") ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed, 1024, border);
                sprites++;
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { FridgeArt + "/Grandpa" }))
            {
                ImportSprite(AssetDatabase.GUIDToAssetPath(guid), 200, TextureImporterCompression.CompressedHQ, 512, Vector4.zero);
                faces++;
            }
            foreach (string kind in new[] { "Green", "White" })
            {
                string path = FridgeArt + "/Textures/Enamel_" + kind + ".jpg";
                ImportSprite(path, 100, TextureImporterCompression.CompressedHQ, 512, Vector4.zero);
                var enamel = (TextureImporter)AssetImporter.GetAtPath(path);
                enamel.alphaIsTransparency = false;
                enamel.wrapMode = TextureWrapMode.Repeat;
                enamel.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        return sprites + " sprites, " + faces + " faces and the enamels imported";
    }

    public static string MakeFridgeFonts()
    {
        var log = new StringBuilder();
        var strong = CribFont("Rubik-Bold SDF");
        var wide = Need(Load<TMP_FontAsset>("Assets/_Project/Localization/Fonts/SvinkiBilingual.asset"), "bilingual font");
        var script = FontAssetIn(FridgeFonts, "Lobster-Regular.ttf", "Lobster SDF", 84, 10, Characters(false), log);
        var black = FontAssetIn(FridgeFonts, "Rubik-Black.ttf", "Rubik-Black SDF", 84, 9, Characters(true), log);
        script.fallbackFontAssetTable = new List<TMP_FontAsset> { strong, wide };
        black.fallbackFontAssetTable = new List<TMP_FontAsset> { strong, wide };
        EditorUtility.SetDirty(script);
        EditorUtility.SetDirty(black);
        LobsterPresets(script);
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    static Material TextPreset(TMP_FontAsset font, string suffix, Action<Material> setup)
    {
        string path = FridgeFonts + "/" + font.name + " " + suffix + ".mat";
        var material = Load<Material>(path);
        if (material == null)
        {
            material = new Material(font.material) { name = font.name + " " + suffix };
            AssetDatabase.CreateAsset(material, path);
        }
        setup(material);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Material HardDrop(TMP_FontAsset font, string suffix, Color colour, float offset) => TextPreset(font, suffix, material =>
    {
        material.EnableKeyword("UNDERLAY_ON");
        material.SetColor("_UnderlayColor", colour);
        material.SetFloat("_UnderlayOffsetX", 0);
        material.SetFloat("_UnderlayOffsetY", -offset);
        material.SetFloat("_FaceDilate", 0);
        material.SetFloat("_UnderlayDilate", 0);
        material.SetFloat("_UnderlaySoftness", 0);
    });

    static void LobsterPresets(TMP_FontAsset script)
    {
        script.material.SetFloat("_FaceDilate", LobsterWeight);
        EditorUtility.SetDirty(script.material);
        HardDrop(script, "Teal Drop", Hex("#0F4F45"), LobsterDrop);
        HardDrop(script, "Wine Drop", Wine, LobsterBigDrop);
    }

    static Material Preset(TMP_FontAsset font, string suffix) => Need(Load<Material>(FridgeFonts + "/" + font.name + " " + suffix + ".mat"), font.name + " " + suffix);

    public static string MakeFridgeTheme()
    {
        var crib = Need(Load<ProjectSvinTheme>(ThemePath), "crib theme");
        var asset = Load<ProjectSvinTheme>(FridgeThemePath);
        if (asset == null) { asset = ScriptableObject.CreateInstance<ProjectSvinTheme>(); AssetDatabase.CreateAsset(asset, FridgeThemePath); }
        var script = Need(Load<TMP_FontAsset>(FridgeFonts + "/Lobster SDF.asset"), "Lobster SDF");
        var black = Need(Load<TMP_FontAsset>(FridgeFonts + "/Rubik-Black SDF.asset"), "Rubik-Black SDF");
        asset.projectName = crib.projectName; asset.gameName = crib.gameName;
        asset.font = asset.bodyFont = CribFont("Rubik-Medium SDF");
        asset.strongFont = asset.inputFont = CribFont("Rubik-Bold SDF");
        asset.headingFont = asset.brandFont = asset.logoFont = script;
        asset.displayFont = black;
        asset.worldHeadingFont = crib.worldHeadingFont;
        asset.buttonScale = 1; asset.buttonTextScale = 1;
        asset.background = Hex("#2A1714"); asset.backgroundOpacity = .8f;
        asset.panel = Enamel; asset.panelOpacity = 1;
        asset.button = Mint;
        asset.primary = Cherry; asset.primaryText = Cream; asset.primaryLip = Wine;
        asset.text = Cocoa; asset.heading = Cherry; asset.muted = Brown; asset.ink = Cocoa;
        asset.border = Chrome; asset.line = Hex("#2A1714", .15f);
        asset.track = Parchment; asset.selected = Cherry;
        asset.lip = Hex("#C9AD7F"); asset.row = Hex("#FFF8EA"); asset.raised = Cream; asset.well = Hex("#FFFDF6");
        asset.iconTile = Hex("#F6E7C8"); asset.key = Cream; asset.keyLip = Hex("#D4BC92");
        asset.accentSoft = Hex("#9ED9C3", .35f); asset.secondary = Teal;
        asset.good = Hex("#2F9A5C"); asset.danger = Cherry; asset.gold = Hex("#F2B530");
        asset.shade = Hex("#2A1714", .55f); asset.knob = Color.white;
        asset.mapFloor = Hex("#7B5A4C", .06f); asset.mapWall = Brown;
        asset.inGamePanelOpacity = asset.inGameButtonOpacity = asset.inGameTrackOpacity = 1;
        asset.backgroundTravel = crib.backgroundTravel; asset.backgroundPeriod = crib.backgroundPeriod; asset.backgroundZoom = crib.backgroundZoom;
        asset.appearanceControlScale = crib.appearanceControlScale;
        asset.menuBackground = crib.menuBackground;
        asset.panelShape = crib.panelShape; asset.buttonShape = crib.buttonShape;
        asset.snout = crib.snout; asset.hoof = crib.hoof; asset.hanger = crib.hanger; asset.gamepad = crib.gamepad;
        asset.actionIcons = crib.actionIcons.ToArray();
        asset.labels = crib.labels.Select(l => new ProjectSvinTheme.MenuText(l.key, l.english, l.russian)).ToArray();
        EditorUtility.SetDirty(asset);

        crib.displayFont = null;
        crib.mapFloor = MapFloor; crib.mapWall = MapWall;
        EditorUtility.SetDirty(crib);
        AssetDatabase.SaveAssets();
        return "fridge theme saved";
    }

    static void PrepareFridge()
    {
        Prepare();
        fridge = Need(Load<ProjectSvinTheme>(FridgeThemePath), "fridge theme");
        lobster = Need(Load<TMP_FontAsset>(FridgeFonts + "/Lobster SDF.asset"), "Lobster SDF");
        rubikBlack = Need(Load<TMP_FontAsset>(FridgeFonts + "/Rubik-Black SDF.asset"), "Rubik-Black SDF");
        theme = fridge;
    }

    static T Mid<T>(T item, float x, float y, float width, float height) where T : Component
    {
        var rect = (RectTransform)item.transform;
        rect.anchorMin = rect.anchorMax = TopLeft; rect.pivot = Center;
        rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
        return item;
    }

    static T Foot<T>(T item, float x, float bottom, float width, float height) where T : Component
    {
        var rect = (RectTransform)item.transform;
        rect.anchorMin = rect.anchorMax = TopLeft; rect.pivot = new Vector2(.5f, 0);
        rect.anchoredPosition = new Vector2(x, -bottom); rect.sizeDelta = new Vector2(width, height);
        return item;
    }

    static T Turned<T>(T item, float cssDegrees) where T : Component
    {
        item.transform.localEulerAngles = new Vector3(0, 0, -cssDegrees);
        return item;
    }

    static Image Sticker(Transform parent, string name, Sprite sprite, Color? colour = null)
    {
        var rect = Node(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite; image.color = colour ?? Color.white; image.raycastTarget = false;
        return image;
    }

    static Image Rounded(Transform parent, string name, Color colour, float radius)
    {
        var rect = Node(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = fill; image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = 32f / Mathf.Max(radius, .5f);
        image.color = colour; image.raycastTarget = false;
        return image;
    }

    static Image Band(Transform parent, string name, Color colour, float radius, float spread, float drop = 0)
    {
        var image = Plain(parent, name, fill, colour, radius + spread);
        Grow(image.rectTransform, spread, spread + drop, spread, spread - drop);
        Ignore(image);
        return image;
    }

    static Image SoftShadow(Transform parent, float blur, float spread, float drop, float alpha)
    {
        float radius = Mathf.Max(blur / 1.19f, 4);
        var image = Plain(parent, "Shadow", shadow, new Color(0, 0, 0, alpha), radius);
        float pad = 116f * radius / 64 + spread;
        Grow(image.rectTransform, pad, pad + drop, pad, pad - drop);
        Ignore(image);
        return image;
    }

    static Image Dot(Transform parent, string name, Color colour)
    {
        var rect = Node(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = circle; image.color = colour; image.raycastTarget = false;
        return image;
    }

    static TextMeshProUGUI Words(Transform parent, string name, string text, float size, ProjectSvinFontRole font, Color colour,
        TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool translated = true)
    {
        var label = Label(parent, name, text, size, font, ProjectSvinRole.Text, align, translated ? text : "");
        label.text = text;
        label.GetComponent<ProjectSvinElement>().useThemeColor = false;
        label.color = colour;
        return label;
    }

    static TMP_Text Typeface(TMP_Text label, TMP_FontAsset font, Material material = null)
    {
        label.GetComponent<ProjectSvinElement>().useThemeFont = false;
        label.font = font;
        label.fontSharedMaterial = material != null ? material : font.material;
        return label;
    }

    static ProjectSvinMotion Snap(Component magnet, float delay) => Animate(magnet, new Spec
    {
        duration = .6f, delay = delay, repeats = 1, fill = ProjectSvinFill.Backwards, easing = Curve(.3f, 1.5f, .5f, 1),
        move = new[] { 0, 0, 40f, .6f, 0, -4f, 1, 0, 0 }, scale = new[] { 0, 1.2f, .6f, .95f, 1, 1 }, alpha = new[] { 0, 0, .6f, 1, 1, 1 }
    });

    static Image EnamelFace(Image body, string kind, float tile, Color veil)
    {
        body.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var texture = Plain(body.transform, "Enamel", Need(Load<Sprite>(FridgeArt + "/Textures/Enamel_" + kind + ".jpg"), "enamel " + kind), Color.white);
        texture.type = Image.Type.Tiled;
        texture.pixelsPerUnitMultiplier = texture.sprite.rect.width / tile;
        if (veil.a > 0) Plain(body.transform, "Veil", null, veil);
        return texture;
    }

    static Image Magnet(Transform parent, string kind, float x, float y, float size, float cssDegrees, float delay)
    {
        float scale = size / 96f;
        var image = Sticker(parent, "Magnet " + kind, Piece("Magnet_" + kind));
        Mid(image, x, y + 4 * scale, 120 * scale, 128 * scale);
        Turned(image, cssDegrees);
        Snap(image, delay);
        return image;
    }
}
