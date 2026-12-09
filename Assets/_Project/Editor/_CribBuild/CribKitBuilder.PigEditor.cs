using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string PigRowPath = Session + "/PigLookRow.prefab";
    const string PigPreviewTexture = "Assets/_Project/Content/UI/PigPreview.renderTexture";
    const string PigStringsPath = "output/ui_tools/strings_pig.json";

    public static float PigWidth = 1360, PigColumns = 640, PigPreviewWidth = 540, PigToolsHeight = 56, PigGap = 24,
        PigRowHeight = 60, PigRowRadius = 18, PigArrow = 44, PigValueWidth = 230, PigCaptionSize = 18, PigValueSize = 18,
        PigGlowOpacity = .1f, PigFade = 28;

    static readonly (string heading, string icon, (PigLookSetting setting, string caption)[] rows)[] PigSections =
    {
        ("FACE", "Smile", new[] { (PigLookSetting.Eyes, "Eyes"), (PigLookSetting.Brows, "Brows") }),
        ("HAIR & FACIAL HAIR", "User", new[] { (PigLookSetting.HairStyle, "Hair style"), (PigLookSetting.HairColour, "Hair colour"), (PigLookSetting.Moustache, "Moustache"), (PigLookSetting.Goatee, "Goatee"), (PigLookSetting.FacialHairColour, "Facial hair colour") }),
        ("GLASSES", "Eye", new[] { (PigLookSetting.Glasses, "Glasses") }),
        ("PIERCINGS", "Pin", new[] { (PigLookSetting.EarPiercing, "Ear piercing"), (PigLookSetting.BrowPiercing, "Brow piercing"), (PigLookSetting.NoseRing, "Nose ring") }),
        ("SKIN & PATTERNS", "Image", new[] { (PigLookSetting.SkinColour, "Skin colour"), (PigLookSetting.Pattern, "Pattern"), (PigLookSetting.PatternColour, "Pattern colour") }),
        ("TATTOOS", "Pen", new[] { (PigLookSetting.Tattoo, "Tattoo"), (PigLookSetting.TattooPlacement, "Tattoo placement"), (PigLookSetting.TattooColour, "Tattoo colour") }),
    };

    public static string PigStrings() => AddStrings(PigStringsPath);

    public static string BuildPigRow()
    {
        Prepare();
        try
        {
            var root = Node("PigLookRow", null);
            root.sizeDelta = new Vector2(700, PigRowHeight);
            Size(root, -1, PigRowHeight);
            Ignore(Layer(root, "Back", fill, PigRowRadius, Role.Row));
            var caption = Label(root, "Label", "Eyes", PigCaptionSize, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, "Eyes", true);
            caption.enableAutoSizing = true; caption.fontSizeMin = 13; caption.fontSizeMax = PigCaptionSize;
            Stretch(caption.rectTransform, 22, 0, PigArrow * 2 + PigValueWidth + 40, 0);

            var controls = Node("Controls", root);
            Place(controls, Right, Right, -8, 0, PigArrow * 2 + PigValueWidth + 12, PigArrow);
            Group<HorizontalLayoutGroup>(controls, 0, 0, 0, 0, 6, TextAnchor.MiddleRight, false, false);
            var previous = Spawn(Kit + "/IconButton.prefab", controls, "Previous");
            Size(previous.transform, PigArrow, PigArrow);
            SetIcon(previous, "Face/Icon", "Left");
            var value = Node("Value", controls);
            Size(value, PigValueWidth, PigArrow);
            Layer(value, "Well", fill, 14, Role.Well);
            var valueLabel = Label(value, "Label", "open", PigValueSize, FontRole.Strong, Role.Heading, TextAlignmentOptions.Center, "", true);
            valueLabel.enableAutoSizing = true; valueLabel.fontSizeMin = 12; valueLabel.fontSizeMax = PigValueSize;
            Stretch(valueLabel.rectTransform, 10, 0, 10, 0);
            var next = Spawn(Kit + "/IconButton.prefab", controls, "Next");
            Size(next.transform, PigArrow, PigArrow);
            SetIcon(next, "Face/Icon", "Right");

            var row = root.gameObject.AddComponent<PigAppearanceRow>();
            Set(row, "setting", (int)PigLookSetting.Eyes);
            Set(row, "caption", "Eyes");
            Set(row, "label", caption);
            Set(row, "valueLabel", valueLabel);
            Set(row, "previous", previous.GetComponent<Button>());
            Set(row, "next", next.GetComponent<Button>());
            Save(root, PigRowPath);
        }
        finally { Finish(); }
        return "pig row built";
    }

    public static string BuildPigEditor()
    {
        Prepare();
        try
        {
            var root = Node("PigEditorOverlay", null); Stretch(root);
            root.gameObject.AddComponent<ProjectSvinThemeScope>();
            var shade = root.gameObject.AddComponent<Image>(); shade.raycastTarget = true;
            Themed(root.gameObject, Role.Shade, SettingsShade);

            var window = Spawn(Kit + "/Window.prefab", root, "Pig Appearance Panel");
            Place((RectTransform)window.transform, Center, Center, 0, 0, PigWidth, 820);
            var group = window.GetComponent<VerticalLayoutGroup>(); group.padding = new RectOffset(36, 36, 30, 24); group.spacing = 12;
            var backing = Layer(window.transform, "Backing", fill, 30, Role.Ink, SettingsBacking);
            Ignore(backing); backing.transform.SetSiblingIndex(Child(window, "Body").GetSiblingIndex());

            var header = Node("Header", window.transform); Size(header, -1, 52);
            var tile = Layer(header, "Icon Tile", fill, 16, Role.IconTile);
            Place(tile.rectTransform, Left, Left, 0, 0, 52, 52);
            Place(Picture(tile.transform, "Icon", Icon("Hanger"), Role.Text).rectTransform, Center, Center, 0, 0, 28, 28);
            var title = Label(header, "Title", "Your pig", 38, FontRole.Heading, Role.Heading, TextAlignmentOptions.MidlineLeft, null, true);
            Stretch(title.rectTransform, 68, 0, 70, 0);
            var close = Spawn(Kit + "/IconButton.prefab", header, "Close");
            Place((RectTransform)close.transform, Right, Right, 0, 0, 52, 52);
            SetIcon(close, "Face/Icon", "Close");

            float inner = PigWidth - 72;
            var columns = Node("Columns", window.transform); Size(columns, -1, PigColumns);

            var preview = Node("Preview", columns);
            Place(preview, TopLeft, TopLeft, 0, 0, PigPreviewWidth, PigColumns - PigToolsHeight - 16);
            Layer(preview, "Well", fill, 26, Role.Well);
            var floorGlow = Picture(preview, "Floor Glow", glow, Role.Accent, PigGlowOpacity);
            floorGlow.preserveAspect = false;
            Place(floorGlow.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, .5f), 0, 70, PigPreviewWidth * .8f, 150);
            var picture = Node("3D Pig Preview", preview);
            Stretch(picture, 6, 6, 6, 6);
            var raw = picture.gameObject.AddComponent<RawImage>();
            raw.texture = Need(Load<RenderTexture>(PigPreviewTexture), PigPreviewTexture); raw.raycastTarget = false;
            Layer(preview, "Ring", ringThin, 26, Role.Line, .77f);

            var tools = Node("Tools", columns);
            Place(tools, BottomLeft, BottomLeft, 0, 0, PigPreviewWidth, PigToolsHeight);
            Group<HorizontalLayoutGroup>(tools, 0, 0, 0, 0, 14, TextAnchor.MiddleCenter, false, false);
            var left = Spawn(Kit + "/IconButton.prefab", tools, "Rotate Left");
            Size(left.transform, 52, 52); SetIcon(left, "Face/Icon", "Undo");
            var reset = Spawn(Kit + "/ChipButton.prefab", tools, "Reset Appearance");
            SetLabel(reset, "Label", "Reset to Default");
            var right = Spawn(Kit + "/IconButton.prefab", tools, "Rotate Right");
            Size(right.transform, 52, 52); SetIcon(right, "Face/Icon", "Undo");
            Child(right, "Face/Icon").localScale = new Vector3(-1, 1, 1);

            var choices = Node("Appearance Choices", columns);
            Place(choices, TopRight, TopRight, 0, 0, inner - PigPreviewWidth - PigGap, PigColumns);
            var viewport = Stretch(Node("Viewport", choices), 0, 0, 14, 0);
            var mask = viewport.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(0, (int)PigFade);
            var hit = viewport.gameObject.AddComponent<Image>(); hit.color = new Color(1, 1, 1, 0); hit.raycastTarget = true;
            var content = Node("Content", viewport);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            Group<VerticalLayoutGroup>(content, 0, 0, 10, (int)PigFade + 8, 8, TextAnchor.UpperLeft, true, false);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var rows = new List<UnityEngine.Object>();
            bool first = true;
            foreach (var section in PigSections)
            {
                if (!first) Size(Node("Gap " + section.heading, content), -1, 6);
                first = false;
                var heading = AddHeading(content, section.heading, section.icon);
                heading.name = "Group: " + section.heading;
                foreach (var (setting, caption) in section.rows)
                {
                    var row = Spawn(PigRowPath, content, caption);
                    var look = row.GetComponent<PigAppearanceRow>();
                    Set(look, "setting", (int)setting);
                    Set(look, "caption", caption);
                    SetLabel(row, "Label", caption);
                    rows.Add(look);
                }
            }

            var bar = Node("Scrollbar", choices);
            Place(bar, TopRight, TopRight, 0, -8, 6, PigColumns - 16);
            Layer(bar, "Track", fill, 3, Role.Track);
            var area = Stretch(Node("Sliding Area", bar));
            var handle = Stretch(Node("Handle", area));
            var handleImage = Layer(handle, "Fill", fill, 3, Role.MutedText, .6f);
            handleImage.raycastTarget = true;
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle; scrollbar.targetGraphic = handleImage;
            var scroll = choices.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 32; scroll.inertia = true;
            scroll.verticalScrollbar = scrollbar; scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            var footer = Node("Footer", window.transform); Size(footer, -1, 64);
            var hints = Node("Hints", footer);
            Place(hints, Left, Left, 0, 0, 760, 40);
            Group<HorizontalLayoutGroup>(hints, 0, 0, 0, 0, 30, TextAnchor.MiddleLeft, false, false);
            var hint = Spawn(Kit + "/KeyHint.prefab", hints, "Close hint"); SetLabel(hint, "Label", "Close");
            var saved = Node("Saved note", hints);
            Group<HorizontalLayoutGroup>(saved, 0, 0, 0, 0, 9, TextAnchor.MiddleLeft, false, false);
            Size(Picture(saved, "Icon", Icon("Check"), Role.Accent), 18, 18);
            Label(saved, "Label", "", 18, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "Changes save instantly");
            var done = AddButton("Button_Primary", footer, "Done", "Done", "Check");
            Place((RectTransform)done.transform, Right, Right, 0, 0, 240, 60);

            root.gameObject.SetActive(false);
            Save(root, OverlayPath);
            return "pig editor built, rows " + rows.Count;
        }
        finally { Finish(); }
    }

    public static string WirePigEditor()
    {
        var log = new StringBuilder();
        var menu = PrefabUtility.LoadPrefabContents(MenuPath);
        try
        {
            var layout = menu.GetComponent<ProjectSvinMenuLayout>();
            var overlay = menu.transform.GetComponentsInChildren<Transform>(true).First(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == OverlayPath);
            overlay.name = "Customize overlay";
            Stretch((RectTransform)overlay);
            overlay.gameObject.SetActive(false);
            var panel = overlay.Find("Pig Appearance Panel");
            layout.appearanceOverlay = overlay.gameObject;
            layout.appearancePanel = panel.gameObject;
            layout.appearanceTitle = Part<TMP_Text>(panel.gameObject, "Header/Title");
            layout.appearanceClose = Part<Button>(panel.gameObject, "Header/Close");
            layout.appearanceChoices = (RectTransform)Child(panel.gameObject, "Columns/Appearance Choices");
            layout.previewRect = (RectTransform)Child(panel.gameObject, "Columns/Preview");
            layout.rotateLeft = Part<Button>(panel.gameObject, "Columns/Tools/Rotate Left");
            layout.rotateRight = Part<Button>(panel.gameObject, "Columns/Tools/Rotate Right");
            layout.appearanceChoiceTemplate = null;
            EditorUtility.SetDirty(layout);
            RecordAll(menu);
            PrefabUtility.SaveAsPrefabAsset(menu, MenuPath);
            log.AppendLine("main menu wired");
        }
        finally { PrefabUtility.UnloadPrefabContents(menu); }

        var session = PrefabUtility.LoadPrefabContents(SessionPath);
        try
        {
            var layout = session.GetComponentInChildren<ProjectSvinMenuLayout>(true);
            var panel = layout.appearancePanel;
            var pig = session.GetComponent<PigAppearanceMenu>();
            Set(pig, "panel", panel);
            Set(pig, "choices", Part<ScrollRect>(panel, "Columns/Appearance Choices"));
            Set(pig, "rows", panel.GetComponentsInChildren<PigAppearanceRow>(true).Cast<UnityEngine.Object>().ToArray());
            Set(pig, "rotateLeft", layout.rotateLeft);
            Set(pig, "rotateRight", layout.rotateRight);
            Set(pig, "reset", Part<Button>(panel, "Columns/Tools/Reset Appearance"));
            Set(session.GetComponent<SessionMenu>(), "appearanceDone", Part<Button>(panel, "Footer/Done"));
            Empty(pig, log);
            PrefabUtility.SaveAsPrefabAsset(session, SessionPath);
            log.AppendLine("session wired, rows " + panel.GetComponentsInChildren<PigAppearanceRow>(true).Length);
        }
        finally { PrefabUtility.UnloadPrefabContents(session); }
        return log.ToString();
    }

    public static string ShotPigEditor(string output, string background, bool english)
    {
        return ShotOverlay(OverlayPath, 1920, 1080, output, background, english, item =>
        {
            var camera = item.scene.GetRootGameObjects().Select(g => g.GetComponent<Camera>()).First(c => c != null);
            var canvas = item.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10;
            var scaler = item.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1;
            var title = Child(item, "Pig Appearance Panel/Header/Title").GetComponent<TMP_Text>();
            title.text = english ? "Your pig" : "Ваша свинка";
            var values = new Dictionary<string, string> { { "Eyes", "open" }, { "Brows", "cheeky" }, { "Hair style", "mohawk" }, { "Hair colour", "magenta" }, { "Moustache", "curled" }, { "Goatee", "none" }, { "Facial hair colour", "magenta" }, { "Glasses", "round" } };
            foreach (var row in item.GetComponentsInChildren<PigAppearanceRow>(true))
            {
                string caption = new SerializedObject(row).FindProperty("caption").stringValue;
                var label = Child(row.gameObject, "Controls/Value/Label").GetComponent<TMP_Text>();
                string value = values.TryGetValue(caption, out var known) ? known : "none";
                label.text = english ? value : Russian(value);
            }
        });
    }
}
