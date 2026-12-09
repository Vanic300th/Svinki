using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string Art = "Assets/_Project/Content/UI/Crib";
    const string Kit = "Assets/_Project/Prefabs/UI/Kit";
    const string Session = "Assets/_Project/Prefabs/UI/Session";
    const string ThemePath = Art + "/CribTheme.asset";
    const string PinkThemePath = "Assets/Resources/UI/ProjectSvinTheme.asset";

    static ProjectSvinTheme theme;
    static Scene stage;
    static Sprite fill, ringThin, ring, ringThick, lip, shadow, circle, glow, snout;

    static T Load<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path);
    static Sprite Shape(string name) => Need(Load<Sprite>(Art + "/Sprites/" + name + ".png"), name);
    static Sprite Icon(string name) => Need(Load<Sprite>(Art + "/Icons/Icon_" + name + ".png"), name);
    static T Need<T>(T value, string what) where T : UnityEngine.Object { if (value == null) throw new Exception("Missing " + what); return value; }

    static void Prepare()
    {
        theme = Need(Load<ProjectSvinTheme>(ThemePath), "crib theme");
        fill = Shape("Round_Fill"); ringThin = Shape("Round_Ring_Thin"); ring = Shape("Round_Ring"); ringThick = Shape("Round_Ring_Thick");
        lip = Shape("Round_Lip"); shadow = Shape("Round_Shadow"); circle = Shape("Circle"); glow = Shape("Glow_Radial"); snout = Shape("Snout_Dot");
        if (!stage.IsValid()) stage = EditorSceneManager.NewPreviewScene();
        traced = SceneManager.GetActiveScene().isDirty;
        Trace("Prepare end");
    }

    static void Finish()
    {
        if (stage.IsValid()) EditorSceneManager.ClosePreviewScene(stage);
        stage = default;
        Trace("Finish");
        if (blank != null) UnityEngine.Object.DestroyImmediate(blank);
        AssetDatabase.SaveAssets();
        Trace("Finish end");
    }

    public static string Import()
    {
        foreach (string folder in new[] { Kit, Art + "/Fonts" }) Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        var log = new StringBuilder();
        var borders = new Dictionary<string, Vector4>
        {
            { "Round_Fill", new Vector4(66, 66, 66, 66) }, { "Round_Ring_Thin", new Vector4(66, 66, 66, 66) }, { "Round_Ring", new Vector4(66, 66, 66, 66) },
            { "Round_Ring_Thick", new Vector4(66, 66, 66, 66) }, { "Round_Lip", new Vector4(66, 86, 66, 66) }, { "Round_Shadow", new Vector4(182, 182, 182, 182) }
        };
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art + "/Sprites", Art + "/Icons" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = Path.GetFileNameWithoutExtension(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = path.Contains("/Icons/") ? 100 : 200;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 512;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            settings.spriteBorder = borders.TryGetValue(name, out var border) ? border : Vector4.zero;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            log.Append(name).Append(' ');
        }
        return log.ToString();
    }

    static string Characters(bool accents)
    {
        var text = new StringBuilder();
        for (char c = ' '; c <= '~'; c++) text.Append(c);
        for (char c = 'А'; c <= 'я'; c++) text.Append(c);
        text.Append("Ёё«»—–…№•·×°©“”„‘’₽€");
        if (accents) for (char c = 'À'; c <= 'ÿ'; c++) text.Append(c);
        return text.ToString();
    }

    static TMP_FontAsset FontAsset(string file, string assetName, int size, int padding, string characters, StringBuilder log) =>
        FontAssetIn(Art + "/Fonts", file, assetName, size, padding, characters, log);

    static TMP_FontAsset FontAssetIn(string folder, string file, string assetName, int size, int padding, string characters, StringBuilder log)
    {
        string path = folder + "/" + assetName + ".asset";
        var existing = Load<TMP_FontAsset>(path);
        if (existing != null) return existing;
        var source = Need(Load<Font>(folder + "/" + file), file);
        var asset = TMP_FontAsset.CreateFontAsset(source, size, padding, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
        asset.name = assetName;
        AssetDatabase.CreateAsset(asset, path);
        asset.atlasTextures[0].name = assetName + " Atlas";
        AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
        asset.material.name = assetName + " Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        asset.TryAddCharacters(characters, out string missing, true);
        log.AppendLine(assetName + ": glyphs " + asset.glyphTable.Count + ", atlases " + asset.atlasTextures.Length + ", kerning pairs " +
            asset.fontFeatureTable.glyphPairAdjustmentRecords.Count + ", missing '" + missing + "'");
        asset.atlasPopulationMode = AtlasPopulationMode.Static;
        EditorUtility.SetDirty(asset);
        EditorUtility.SetDirty(asset.material);
        foreach (var texture in asset.atlasTextures) EditorUtility.SetDirty(texture);
        return asset;
    }

    public static float NeonAlpha = .4f, NeonOffset = 0f, NeonOuter = .7f, NeonPower = .75f;

    public static string Fonts()
    {
        var log = new StringBuilder();
        var body = FontAsset("Rubik-Medium.ttf", "Rubik-Medium SDF", 84, 9, Characters(true), log);
        var strong = FontAsset("Rubik-Bold.ttf", "Rubik-Bold SDF", 84, 9, Characters(true), log);
        var heading = FontAsset("Unbounded-ExtraBold.ttf", "Unbounded-ExtraBold SDF", 80, 9, Characters(false), log);
        var logo = FontAsset("Unbounded-Black.ttf", "Unbounded-Black Logo SDF", 96, 24, Characters(false).Substring(0, 95), log);
        var wide = Load<TMP_FontAsset>("Assets/_Project/Localization/Fonts/SvinkiBilingual.asset");
        body.fallbackFontAssetTable = new List<TMP_FontAsset> { wide };
        strong.fallbackFontAssetTable = new List<TMP_FontAsset> { body, wide };
        heading.fallbackFontAssetTable = new List<TMP_FontAsset> { strong, wide };
        logo.fallbackFontAssetTable = new List<TMP_FontAsset> { heading, strong, wide };
        foreach (var asset in new[] { body, strong, heading, logo }) EditorUtility.SetDirty(asset);
        string glowPath = Art + "/Fonts/Unbounded-Black Logo Neon.mat";
        var neon = Load<Material>(glowPath);
        if (neon == null)
        {
            neon = new Material(logo.material) { name = "Unbounded-Black Logo Neon", shader = Shader.Find("TextMeshPro/Distance Field") };
            AssetDatabase.CreateAsset(neon, glowPath);
        }
        neon.EnableKeyword("GLOW_ON");
        neon.SetColor("_GlowColor", new Color(1f, .37f, .82f, NeonAlpha));
        neon.SetFloat("_GlowOffset", NeonOffset);
        neon.SetFloat("_GlowInner", 0f);
        neon.SetFloat("_GlowOuter", NeonOuter);
        neon.SetFloat("_GlowPower", NeonPower);
        EditorUtility.SetDirty(neon);
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    public static string Theme()
    {
        var pink = Need(Load<ProjectSvinTheme>(PinkThemePath), "pink theme");
        var asset = Load<ProjectSvinTheme>(ThemePath);
        if (asset == null) { asset = ScriptableObject.CreateInstance<ProjectSvinTheme>(); AssetDatabase.CreateAsset(asset, ThemePath); }
        Func<string, TMP_FontAsset> font = name => Need(Load<TMP_FontAsset>(Art + "/Fonts/" + name + ".asset"), name);
        asset.projectName = pink.projectName; asset.gameName = pink.gameName;
        asset.font = asset.bodyFont = font("Rubik-Medium SDF");
        asset.strongFont = asset.inputFont = font("Rubik-Bold SDF");
        asset.headingFont = asset.brandFont = font("Unbounded-ExtraBold SDF");
        asset.logoFont = font("Unbounded-Black Logo SDF");
        asset.worldHeadingFont = pink.worldHeadingFont;
        asset.buttonScale = 1; asset.buttonTextScale = 1;
        asset.background = Rgb(12, 9, 30); asset.backgroundOpacity = .8f;
        asset.panel = Rgb(30, 26, 54); asset.panelOpacity = .91f;
        asset.button = new Color(1, 1, 1, .022f);
        asset.primary = Rgb(82, 242, 192); asset.primaryText = Rgb(14, 42, 34); asset.primaryLip = Rgb(31, 174, 132);
        asset.text = Rgb(239, 237, 249); asset.heading = Color.white; asset.muted = Rgb(170, 164, 203); asset.ink = Rgb(29, 25, 52);
        asset.border = new Color(1, 1, 1, .024f); asset.line = new Color(1, 1, 1, .034f);
        asset.track = new Color(1, 1, 1, .045f); asset.selected = Rgb(82, 242, 192);
        asset.lip = Rgb(8, 6, 22, .6f); asset.row = new Color(1, 1, 1, .016f); asset.well = Rgb(8, 6, 22, .6f);
        asset.raised = Rgb(39, 35, 74);
        asset.iconTile = new Color(1, 1, 1, .032f); asset.key = Rgb(239, 237, 249); asset.keyLip = Rgb(138, 132, 170);
        asset.accentSoft = Rgb(82, 242, 192, .045f); asset.secondary = Rgb(183, 164, 255);
        asset.good = Rgb(107, 227, 143); asset.danger = Rgb(255, 107, 129); asset.gold = Rgb(255, 208, 90);
        asset.shade = Rgb(12, 9, 30, .79f); asset.knob = Color.white;
        asset.inGamePanelOpacity = asset.inGameButtonOpacity = asset.inGameTrackOpacity = 1;
        asset.backgroundTravel = pink.backgroundTravel; asset.backgroundPeriod = pink.backgroundPeriod; asset.backgroundZoom = pink.backgroundZoom;
        asset.appearanceControlScale = pink.appearanceControlScale;
        asset.menuBackground = pink.menuBackground;
        asset.panelShape = asset.buttonShape = Shape("Round_Fill");
        asset.snout = Shape("Snout_Dot"); asset.hoof = pink.hoof; asset.hanger = pink.hanger; asset.gamepad = pink.gamepad;
        asset.actionIcons = new[] { Icon("Plus"), Icon("Key"), Icon("User"), Icon("Book"), Icon("Settings"), Icon("Power") };
        asset.labels = pink.labels.Select(l => new ProjectSvinTheme.MenuText(l.key, l.english, l.russian)).ToArray();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return "theme saved";
    }

    static Color Rgb(int r, int g, int b, float a = 1) => new Color(r / 255f, g / 255f, b / 255f, a);

    public static string Strings()
    {
        var add = new[] { new[] { "only changes your own screen", "меняется только у вас на экране" }, new[] { "Changes save instantly", "Всё сохраняется сразу" } };
        var collection = LocalizationEditorSettings.GetStringTableCollection(GameLanguage.Table);
        foreach (var table in collection.StringTables)
        {
            string code = table.LocaleIdentifier.Code;
            foreach (var pair in add) table.AddEntry(GameLanguage.Key(pair[0]), code == "ru" ? pair[1] : pair[0]);
            EditorUtility.SetDirty(table);
        }
        EditorUtility.SetDirty(collection); EditorUtility.SetDirty(collection.SharedData);
        AssetDatabase.SaveAssets();
        return GameLanguageSetup.Validate();
    }

    static bool traced;
    static void Trace(string label)
    {
        bool dirty = SceneManager.GetActiveScene().isDirty;
        if (dirty && !traced) Debug.Log("[crib] open scene became dirty before: " + label);
        traced = dirty;
    }

    static GameObject blank;

    static GameObject Blank(Transform parent, Scene scene)
    {
        if (blank == null) blank = EditorUtility.CreateGameObjectWithHideFlags("Blank", HideFlags.HideAndDontSave, typeof(RectTransform));
        var item = parent != null ? UnityEngine.Object.Instantiate(blank, parent) : (GameObject)UnityEngine.Object.Instantiate(blank, scene);
        item.hideFlags = HideFlags.None; item.layer = 5;
        return item;
    }

    static RectTransform Node(string name, Transform parent)
    {
        Trace("Node " + name);
        var item = Blank(parent, stage);
        item.name = name;
        return (RectTransform)item.transform;
    }

    static RectTransform Stretch(RectTransform rect, float left = 0, float bottom = 0, float right = 0, float top = 0)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, .5f);
        rect.offsetMin = new Vector2(left, bottom); rect.offsetMax = new Vector2(-right, -top);
        return rect;
    }

    static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 pivot, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot;
        rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    static readonly Vector2 TopLeft = new Vector2(0, 1), TopRight = new Vector2(1, 1), BottomLeft = new Vector2(0, 0), BottomRight = new Vector2(1, 0),
        Center = new Vector2(.5f, .5f), Left = new Vector2(0, .5f), Right = new Vector2(1, .5f);

    static ProjectSvinElement Themed(GameObject item, Role role, float opacity = 1, FontRole font = FontRole.Auto, bool keepSize = true)
    {
        Trace("Themed " + item.name);
        var element = item.GetComponent<ProjectSvinElement>() ?? item.AddComponent<ProjectSvinElement>();
        element.theme = theme; element.role = role; element.opacity = opacity; element.useThemeSprite = false;
        element.fontRole = font; element.keepAuthoredSize = true; element.preserveFontSize = keepSize;
        element.Apply();
        return element;
    }

    static Image Layer(Transform parent, string name, Sprite sprite, float radius, Role role, float opacity = 1)
    {
        var rect = Stretch(Node(name, parent));
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite; image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = 32f / radius; image.raycastTarget = false;
        Themed(rect.gameObject, role, opacity);
        return image;
    }

    static Image LipLayer(Transform parent, float radius, Role role)
    {
        var image = Layer(parent, "Lip", lip, radius, role);
        image.rectTransform.offsetMin = new Vector2(0, -radius * .3125f);
        return image;
    }

    static Image Picture(Transform parent, string name, Sprite sprite, Role role, float opacity = 1)
    {
        var rect = Node(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite; image.type = Image.Type.Simple; image.preserveAspect = true; image.raycastTarget = false;
        Themed(rect.gameObject, role, opacity);
        return image;
    }

    static TextMeshProUGUI Label(Transform parent, string name, string text, float size, FontRole font, Role role,
        TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, string source = null, bool shrink = false, float opacity = 1)
    {
        var rect = Node(name, parent);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = string.IsNullOrEmpty(source) ? text : source; label.fontSize = size; label.alignment = align; label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap; label.overflowMode = TextOverflowModes.Overflow;
        label.margin = Vector4.zero; label.richText = false;
        Themed(rect.gameObject, role, opacity, font, !shrink);
        if (source != null) Localize(label, source);
        return label;
    }

    static void Localize(TMP_Text label, string source)
    {
        var binding = label.GetComponent<GameLocalizedText>() ?? label.gameObject.AddComponent<GameLocalizedText>();
        Set(binding, "source", source);
        if (source.Length > 0) label.text = source;
    }

    static void Ignore(Component item) => (item.GetComponent<LayoutElement>() ?? item.gameObject.AddComponent<LayoutElement>()).ignoreLayout = true;

    static LayoutElement Size(Component item, float width = -1, float height = -1, float flexWidth = -1, float flexHeight = -1)
    {
        var element = item.GetComponent<LayoutElement>() ?? item.gameObject.AddComponent<LayoutElement>();
        if (width >= 0) { element.minWidth = width; element.preferredWidth = width; }
        if (height >= 0) { element.minHeight = height; element.preferredHeight = height; }
        if (flexWidth >= 0) element.flexibleWidth = flexWidth;
        if (flexHeight >= 0) element.flexibleHeight = flexHeight;
        return element;
    }

    static T Group<T>(Component item, int left, int right, int top, int bottom, float spacing, TextAnchor align, bool expandWidth, bool expandHeight) where T : HorizontalOrVerticalLayoutGroup
    {
        var group = item.gameObject.AddComponent<T>();
        group.padding = new RectOffset(left, right, top, bottom); group.spacing = spacing; group.childAlignment = align;
        group.childControlWidth = group.childControlHeight = true;
        group.childForceExpandWidth = expandWidth; group.childForceExpandHeight = expandHeight;
        return group;
    }

    static void Set(UnityEngine.Object target, string name, object value)
    {
        Trace("Set " + name);
        var data = new SerializedObject(target);
        var property = data.FindProperty(name);
        if (property == null) throw new Exception(target.GetType().Name + "." + name + " not found");
        if (value is UnityEngine.Object[] list)
        {
            property.arraySize = list.Length;
            for (int i = 0; i < list.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
        }
        else if (value is UnityEngine.Object item) property.objectReferenceValue = item;
        else if (value == null) property.objectReferenceValue = null;
        else if (value is bool flag) property.boolValue = flag;
        else if (value is float number) property.floatValue = number;
        else if (value is int whole) { if (property.propertyType == SerializedPropertyType.Enum) property.enumValueIndex = whole; else property.intValue = whole; }
        else if (value is string text) property.stringValue = text;
        else throw new Exception("Unsupported value for " + name);
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Fade(Graphic graphic, bool horizontal, float start, float end)
    {
        var fade = graphic.gameObject.AddComponent<ProjectSvinGradient>();
        Set(fade, "axis", horizontal ? 1 : 0); Set(fade, "start", start); Set(fade, "end", end);
    }

    static void RecordAll(GameObject root)
    {
        foreach (var item in root.GetComponentsInChildren<Transform>(true))
        {
            if (PrefabUtility.IsPartOfPrefabInstance(item.gameObject)) PrefabUtility.RecordPrefabInstancePropertyModifications(item.gameObject);
            foreach (var component in item.GetComponents<Component>())
                if (component != null && PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }
    }

    static GameObject Save(RectTransform root, string path)
    {
        Trace("Save " + path);
        RecordAll(root.gameObject);
        Trace("Save after record " + path);
        var asset = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
        Trace("Save after write " + path);
        UnityEngine.Object.DestroyImmediate(root.gameObject);
        Trace("Save after destroy " + path);
        return asset;
    }

    static GameObject Spawn(string path, Transform parent, string name = null)
    {
        Trace("Spawn " + path);
        var asset = Need(Load<GameObject>(path), path);
        var item = parent != null ? (GameObject)PrefabUtility.InstantiatePrefab(asset, parent) : (GameObject)PrefabUtility.InstantiatePrefab(asset, stage);
        if (name != null) item.name = name;
        return item;
    }

    static Transform Child(GameObject root, string path) => Need(root.transform.Find(path), root.name + "/" + path);

    static Button Pressable(RectTransform root, RectTransform face, Image hover)
    {
        hover.raycastTarget = true;
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = hover;
        var colors = button.colors;
        colors.normalColor = colors.selectedColor = colors.disabledColor = new Color(1, 1, 1, 0);
        colors.highlightedColor = Color.white; colors.pressedColor = new Color(1, 1, 1, .5f);
        colors.colorMultiplier = 1; colors.fadeDuration = .08f;
        button.colors = colors;
        var group = root.gameObject.AddComponent<CanvasGroup>();
        var press = root.gameObject.AddComponent<ProjectSvinPress>();
        Set(press, "face", face); Set(press, "dimmed", group);
        return button;
    }

    public static string Shot(string prefabPath, int width, int height, string output, string backdrop = "#17132B", bool english = true, Action<GameObject> prepare = null)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        try
        {
            var cameraObject = Blank(null, scene);
            var camera = cameraObject.AddComponent<Camera>();
            camera.scene = scene; camera.orthographic = true; camera.clearFlags = CameraClearFlags.SolidColor;
            ColorUtility.TryParseHtmlString(backdrop, out var colour); camera.backgroundColor = colour;
            camera.cullingMask = 1 << 5; camera.nearClipPlane = .1f; camera.farClipPlane = 100; camera.targetTexture = target;
            var canvasObject = Blank(null, scene);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvasObject.AddComponent<CanvasScaler>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1;
            var item = (GameObject)PrefabUtility.InstantiatePrefab(Need(Load<GameObject>(prefabPath), prefabPath), canvasObject.transform);
            item.SetActive(true);
            prepare?.Invoke(item);
            if (!english)
                foreach (var label in item.GetComponentsInChildren<TMP_Text>(true))
                {
                    var binding = label.GetComponent<GameLocalizedText>();
                    if (binding == null) continue;
                    var data = new SerializedObject(binding);
                    if (data.FindProperty("literal").boolValue) continue;
                    string source = data.FindProperty("source").stringValue;
                    if (source.Length > 0) label.text = Russian(source);
                }
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (var rect in item.GetComponentsInChildren<RectTransform>(true)) LayoutRebuilder.MarkLayoutForRebuild(rect);
                Canvas.ForceUpdateCanvases();
                if (pass == 1) foreach (var wrap in item.GetComponentsInChildren<ProjectSvinPrettyWrap>()) wrap.Settle();
            }
            camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0); picture.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(output, picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);
            return "saved " + output;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            if (blank != null) UnityEngine.Object.DestroyImmediate(blank);
            target.Release(); UnityEngine.Object.DestroyImmediate(target);
        }
    }

    static Dictionary<string, string> russian;
    static List<KeyValuePair<System.Text.RegularExpressions.Regex, string>> russianPatterns;
    static string Russian(string source)
    {
        if (russian == null)
        {
            var entries = JsonUtility.FromJson<GameLanguage.Catalog>(File.ReadAllText("Tools/Localization/en-ru.json")).entries;
            russian = entries.ToDictionary(e => e.source, e => e.translation);
            russianPatterns = entries.Where(e => e.source.Contains("{0}")).OrderByDescending(e => e.source.Length).Select(e =>
            {
                string expression = System.Text.RegularExpressions.Regex.Escape(e.source);
                for (int i = 0; i < 10; i++) expression = expression.Replace(System.Text.RegularExpressions.Regex.Escape("{" + i + "}"), "(?<a" + i + ">.*?)");
                return new KeyValuePair<System.Text.RegularExpressions.Regex, string>(
                    new System.Text.RegularExpressions.Regex("\\A" + expression + "\\z", System.Text.RegularExpressions.RegexOptions.Singleline), e.translation);
            }).ToList();
        }
        if (russian.TryGetValue(source, out string value)) return value;
        foreach (var pattern in russianPatterns)
        {
            var match = pattern.Key.Match(source);
            if (!match.Success) continue;
            string result = pattern.Value;
            for (int i = 0; i < 10; i++) if (match.Groups["a" + i].Success) result = result.Replace("{" + i + "}", match.Groups["a" + i].Value);
            return result;
        }
        return source;
    }
}
