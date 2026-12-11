using System;
using System.Collections.Generic;
using System.IO;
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
    const string OverlayPath = Session + "/PigEditorOverlay.prefab";
    const string MenuPath = Session + "/MainMenu.prefab";
    const string SettingsPath = Session + "/Settings.prefab";
    const string SessionPath = Session + "/SessionUI.prefab";
    const string MapPath = "output/ui_tools/pig_editor_refs.json";

    [Serializable]
    sealed class RefEntry
    {
        public string owner, property, indices, type;
    }

    [Serializable]
    sealed class RefMap
    {
        public List<RefEntry> entries = new List<RefEntry>();
    }

    static void Collect(UnityEngine.Object owner, Transform overlay, string key, RefMap map)
    {
        var data = new SerializedObject(owner);
        var property = data.GetIterator();
        while (property.NextVisible(true))
        {
            if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null) continue;
            var target = property.objectReferenceValue;
            Transform place = target is GameObject item ? item.transform : target is Component part ? part.transform : null;
            if (place == null || !place.IsChildOf(overlay)) continue;
            var steps = new List<string>();
            for (Transform walk = place; walk != overlay; walk = walk.parent) steps.Insert(0, walk.GetSiblingIndex().ToString());
            map.entries.Add(new RefEntry
            {
                owner = key,
                property = property.propertyPath,
                indices = string.Join("/", steps),
                type = target is GameObject ? "GameObject" : target.GetType().AssemblyQualifiedName
            });
        }
    }

    static UnityEngine.Object Resolve(Transform overlay, RefEntry entry)
    {
        Transform walk = overlay;
        if (entry.indices.Length > 0)
            foreach (string step in entry.indices.Split('/')) walk = walk.GetChild(int.Parse(step));
        return entry.type == "GameObject" ? (UnityEngine.Object)walk.gameObject : Need(walk.GetComponent(Type.GetType(entry.type)), entry.property);
    }

    static void Restore(UnityEngine.Object owner, Transform overlay, string key)
    {
        var map = JsonUtility.FromJson<RefMap>(File.ReadAllText(MapPath));
        var data = new SerializedObject(owner);
        foreach (var entry in map.entries.Where(e => e.owner == key))
        {
            var property = data.FindProperty(entry.property);
            if (property == null) throw new Exception("No property " + entry.property);
            property.objectReferenceValue = Resolve(overlay, entry);
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    public static string ExtractPigEditor()
    {
        if (Load<GameObject>(OverlayPath) != null) return "already extracted";
        var contents = PrefabUtility.LoadPrefabContents(SessionPath);
        try
        {
            var layout = contents.GetComponentInChildren<ProjectSvinMenuLayout>(true);
            var overlay = layout.appearanceOverlay.transform;
            var map = new RefMap();
            Collect(contents.GetComponent<PigAppearanceMenu>(), overlay, "pig", map);
            Collect(layout, overlay, "layout", map);
            Directory.CreateDirectory(Path.GetDirectoryName(MapPath));
            File.WriteAllText(MapPath, JsonUtility.ToJson(map, true));
            PrefabUtility.UnpackPrefabInstance(layout.gameObject, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            PrefabUtility.SaveAsPrefabAsset(overlay.gameObject, OverlayPath);
            return "extracted, " + map.entries.Count + " references mapped";
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
    }

    static RectTransform FieldColumn(Transform parent, string source, string placeholder, bool literalPlaceholder, int limit, out TMP_InputField field)
    {
        var column = Node(source + " Field", parent);
        Group<VerticalLayoutGroup>(column, 0, 0, 0, 0, 8, TextAnchor.UpperLeft, true, false);
        var caption = Label(column, "Caption", source, 14, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, source);
        caption.fontStyle = FontStyles.UpperCase;
        caption.characterSpacing = 12;
        caption.margin = new Vector4(4, 0, 0, 0);
        Size(caption, -1, 18);
        var input = Spawn(Kit + "/Input.prefab", column, source);
        SetLabel(input, "Text Area/Placeholder", placeholder, literalPlaceholder);
        field = input.GetComponent<TMP_InputField>();
        field.characterLimit = limit;
        return column;
    }

    public static string BuildMainMenu()
    {
        Prepare();
        try
        {
            var root = Node("MainMenu", null);
            Stretch(root);
            var layout = root.gameObject.AddComponent<ProjectSvinMenuLayout>();

            var backdrop = Stretch(Node("Backdrop", root));
            var floor = Stretch(Node("Base", backdrop));
            floor.gameObject.AddComponent<Image>().raycastTarget = false;
            Themed(floor.gameObject, Role.Ink);
            var picture = Stretch(Node("Picture", backdrop));
            var image = picture.gameObject.AddComponent<Image>();
            image.sprite = theme.menuBackground;
            image.raycastTarget = false;
            Themed(picture.gameObject, Role.Background);
            picture.gameObject.AddComponent<ProjectSvinBackgroundMotion>();
            var fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = theme.menuBackground.rect.width / theme.menuBackground.rect.height;
            var dim = Stretch(Node("Shade", backdrop));
            dim.gameObject.AddComponent<Image>().raycastTarget = false;
            Themed(dim.gameObject, Role.Shade, MenuShade);
            var side = Node("Shade Left", backdrop);
            side.anchorMin = Vector2.zero;
            side.anchorMax = new Vector2(.56f, 1);
            side.offsetMin = side.offsetMax = Vector2.zero;
            var sideImage = side.gameObject.AddComponent<Image>();
            sideImage.raycastTarget = false;
            Themed(side.gameObject, Role.Shade, MenuShadeLeft);
            Fade(sideImage, true, 1, 0);

            var menu = Stretch(Node("Menu", root));
            menu.gameObject.AddComponent<ProjectSvinThemeScope>();
            var logo = Spawn(Kit + "/Logo.prefab", menu);
            Place((RectTransform)logo.transform, TopLeft, TopLeft, 97, -62, 290, 92);

            var nav = Spawn(Kit + "/Window.prefab", menu, "Navigation");
            Place((RectTransform)nav.transform, TopLeft, TopLeft, 97, -331, 568, 495);
            var buttons = new[]
            {
                AddButton("Button_Primary", nav.transform, "Create Lobby", "Create Lobby", "Plus"),
                AddButton("Button", nav.transform, "Join by Code", "Join by Code", "Key"),
                AddButton("Button", nav.transform, "Play Solo", "Play Solo", "User"),
                AddButton("Button", nav.transform, "How to Play", "How to Play", "Book"),
                AddButton("Button", nav.transform, "Settings", "Settings", "Settings"),
                AddButton("Button_Quiet", nav.transform, "Exit", "Exit", "Power")
            };

            var fields = Spawn(Kit + "/Window.prefab", menu, "Fields");
            Place((RectTransform)fields.transform, TopLeft, TopLeft, 97, -864, 568, 123);
            var fieldsGroup = fields.GetComponent<VerticalLayoutGroup>();
            fieldsGroup.padding = new RectOffset(24, 24, 20, 24);
            fieldsGroup.spacing = 0;
            var row = Node("Row", fields.transform);
            Group<HorizontalLayoutGroup>(row, 0, 0, 0, 0, 16, TextAnchor.UpperLeft, true, false);
            Size(FieldColumn(row, "Nickname", "Nickname", false, 24, out var nickname), 0, -1, 284);
            Size(FieldColumn(row, "Friend's Code", "ABC123", true, 6, out var code), 0, -1, 218);

            var status = Label(menu, "Status", "", 18, FontRole.Strong, Role.Text, TextAlignmentOptions.TopLeft, "");
            status.textWrappingMode = TextWrappingModes.Normal;
            Place(status.rectTransform, TopLeft, TopLeft, 101, -1004, 900, 64);

            var customize = AddButton("Button", menu, "Customize", "Customize", "Hanger");
            Place((RectTransform)customize.transform, BottomRight, BottomRight, -53, 322, 346, 58);
            Retheme(Child(customize, "Face/Body"), Role.Panel);

            var language = Node("Language", menu);
            Place(language, TopRight, TopRight, -53, -62, 120, 48);
            Group<HorizontalLayoutGroup>(language, 4, 4, 4, 4, 0, TextAnchor.MiddleCenter, false, false);
            Ignore(Layer(language, "Back", fill, 24, Role.Panel));
            Ignore(Layer(language, "Border", ringThick, 24, Role.Line));
            var russianChip = Spawn(Kit + "/ChoiceChip.prefab", language, "Russian");
            SetLabel(russianChip, "Selected/Text", "RU", true);
            SetLabel(russianChip, "Idle/Text", "RU", true);
            var englishChip = Spawn(Kit + "/ChoiceChip.prefab", language, "English");
            englishChip.GetComponent<ProjectSvinChoice>().Select(false);

            var overlay = Spawn(OverlayPath, root, "Customize overlay");
            Stretch((RectTransform)overlay.transform);

            layout.menuPanel = menu.gameObject;
            layout.background = backdrop.gameObject;
            layout.status = status;
            layout.nickname = nickname;
            layout.joinCode = code;
            layout.mainButtons = buttons.Select(b => b.GetComponent<Button>()).ToArray();
            layout.customizeButton = customize.GetComponent<Button>();
            layout.russianLanguageButton = russianChip.GetComponent<Button>();
            layout.englishLanguageButton = englishChip.GetComponent<Button>();
            layout.homeOnly = new[] { nav, fields, language.gameObject, logo };
            layout.joinCodeAlwaysShown = true;
            Restore(layout, overlay.transform, "layout");
            Save(root, MenuPath);
        }
        finally { Finish(); }
        return "main menu built";
    }

    public static float MenuShade = .25f, MenuShadeLeft = .8f, SettingsShade = 1f, SettingsBacking = 1f;

    public static string BuildSettings()
    {
        Prepare();
        try
        {
            var root = Node("Settings", null);
            Stretch(root);
            root.gameObject.AddComponent<ProjectSvinThemeScope>();
            var dim = Stretch(Node("Shade", root));
            dim.gameObject.AddComponent<Image>().raycastTarget = true;
            Themed(dim.gameObject, Role.Shade, SettingsShade);

            var window = Spawn(Kit + "/Window.prefab", root, "Window");
            Place((RectTransform)window.transform, Center, Center, 0, 0, 1040, 820);
            FitSettings((RectTransform)window.transform);
            var group = window.GetComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(36, 36, 30, 24);
            group.spacing = 10;
            var backing = Layer(window.transform, "Backing", fill, 30, Role.Ink, SettingsBacking);
            Ignore(backing);
            backing.transform.SetSiblingIndex(Child(window, "Body").GetSiblingIndex());

            var header = Node("Header", window.transform);
            Size(header, -1, 52);
            var tile = Layer(header, "Icon Tile", fill, 16, Role.IconTile);
            Place(tile.rectTransform, Left, Left, 0, 0, 52, 52);
            Place(Picture(tile.transform, "Icon", Icon("Settings"), Role.Text).rectTransform, Center, Center, 0, 0, 28, 28);
            var title = Label(header, "Title", "Settings", 38, FontRole.Heading, Role.Heading, TextAlignmentOptions.MidlineLeft, "Settings", true);
            Stretch(title.rectTransform, 68, 0, 70, 0);
            var close = Spawn(Kit + "/IconButton.prefab", header, "Close");
            Place((RectTransform)close.transform, Right, Right, 0, 0, 52, 52);

            AddHeading(window.transform, "Controls", "Mouse");
            var mouse = AddSetting(window.transform, "Mouse Sensitivity");
            Size(mouse.transform, -1, 100);
            var mouseLabel = (RectTransform)Child(mouse, "Left/Label");
            mouseLabel.offsetMin = new Vector2(0, 42);
            var reset = Spawn(Kit + "/ChipButton.prefab", Child(mouse, "Left"), "Reset to Default");
            Place((RectTransform)reset.transform, BottomLeft, BottomLeft, 0, 0, 170, 38);
            SetLabel(reset, "Label", "Reset to Default");
            var mouseSlider = (RectTransform)Child(mouse, "Middle/Slider");
            mouseSlider.offsetMin = new Vector2(0, -5);
            mouseSlider.offsetMax = new Vector2(0, 27);
            var slow = Label(Child(mouse, "Middle"), "Slow", "25% — slow", 15, FontRole.Strong, Role.MutedText, TextAlignmentOptions.BottomLeft, "25% — slow");
            Place(slow.rectTransform, BottomLeft, BottomLeft, 0, 6, 240, 20);
            var fast = Label(Child(mouse, "Middle"), "Fast", "300% — fast", 15, FontRole.Strong, Role.MutedText,
                TextAlignmentOptions.BottomRight, "300% — fast");
            Place(fast.rectTransform, BottomRight, BottomRight, 0, 6, 240, 20);

            AddHeading(window.transform, "Sound", "Music");
            AddSetting(window.transform, "Music volume");
            StreamerSetting(window.transform);

            AddHeading(window.transform, "Language", "Globe");
            var languages = ChoiceRow(window.transform, "Languages");
            AddChoice(languages, "Russian", "RU", "Русский");
            AddChoice(languages, "English", "EN", "English").GetComponent<ProjectSvinChoice>().Select(false);

            var screen = AddHeading(window.transform, "Interface", "Layout");
            Label(screen.transform, "Dot", "•", 15, FontRole.Strong, Role.MutedText, TextAlignmentOptions.Midline);
            Label(screen.transform, "Note", "", 15, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "only changes your own screen");
            AddSetting(window.transform, "Minimap size");
            AddSetting(window.transform, "Pig portrait size").SetActive(false);

            var footer = Node("Footer", window.transform);
            Size(footer, -1, 84);
            var hints = Node("Hints", footer);
            Place(hints, BottomLeft, BottomLeft, 0, 17, 680, 40);
            Group<HorizontalLayoutGroup>(hints, 0, 0, 0, 0, 30, TextAnchor.MiddleLeft, false, false);
            var hint = Spawn(Kit + "/KeyHint.prefab", hints, "Close hint");
            SetLabel(hint, "Label", "Close");
            var saved = Node("Saved note", hints);
            Group<HorizontalLayoutGroup>(saved, 0, 0, 0, 0, 9, TextAnchor.MiddleLeft, false, false);
            Size(Picture(saved, "Icon", Icon("Check"), Role.Accent), 18, 18);
            Label(saved, "Label", "", 18, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "Changes save instantly");
            var done = AddButton("Button_Primary", footer, "Done", "Done", "Check");
            Place((RectTransform)done.transform, BottomRight, BottomRight, 0, 8, 240, 60);
            Save(root, SettingsPath);
        }
        finally { Finish(); }
        return "settings built";
    }

    public static string Wire()
    {
        var log = new StringBuilder();
        var contents = PrefabUtility.LoadPrefabContents(SessionPath);
        try
        {
            var canvas = contents.transform.Find("Session Canvas");
            var session = contents.GetComponent<SessionMenu>();
            var pig = contents.GetComponent<PigAppearanceMenu>();
            var old = canvas.GetComponentInChildren<ProjectSvinMenuLayout>(true);
            int place = old.transform.GetSiblingIndex();
            UnityEngine.Object.DestroyImmediate(old.gameObject);
            var menu = (GameObject)PrefabUtility.InstantiatePrefab(Need(Load<GameObject>(MenuPath), MenuPath), canvas);
            menu.transform.SetSiblingIndex(place);
            Stretch((RectTransform)menu.transform);
            var layout = menu.GetComponent<ProjectSvinMenuLayout>();
            Set(session, "editableMenu", layout);
            Restore(pig, layout.appearanceOverlay.transform, "pig");

            var oldSettings = canvas.Find("Settings");
            place = oldSettings.GetSiblingIndex();
            UnityEngine.Object.DestroyImmediate(oldSettings.gameObject);
            var settings = (GameObject)PrefabUtility.InstantiatePrefab(Need(Load<GameObject>(SettingsPath), SettingsPath), canvas);
            settings.transform.SetSiblingIndex(place);
            Stretch((RectTransform)settings.transform);
            settings.SetActive(false);
            Set(session, "settingsPanel", settings);
            Set(session, "settingsClose", Child(settings, "Window/Header/Close").GetComponent<Button>());
            Set(session, "settingsDone", Child(settings, "Window/Footer/Done").GetComponent<Button>());
            Set(session, "mouseSensitivity", Child(settings, "Window/Mouse Sensitivity").GetComponent<SettingsSliderRow>());
            Set(session, "mouseReset", Child(settings, "Window/Mouse Sensitivity/Left/Reset to Default").GetComponent<Button>());
            Set(session, "musicVolume", Child(settings, "Window/Music volume").GetComponent<SettingsSliderRow>());
            Set(session, "streamerMusic", Child(settings, "Window/" + StreamerRowName).GetComponent<Button>());
            Set(session, "streamerMusicSwitch", Child(settings, "Window/" + StreamerRowName + "/Switch").GetComponent<ProjectSvinChoice>());
            Set(session, "englishLanguage", Child(settings, "Window/Languages/English").GetComponent<Button>());
            Set(session, "russianLanguage", Child(settings, "Window/Languages/Russian").GetComponent<Button>());
            Set(session, "minimapSize", Child(settings, "Window/Minimap size").GetComponent<SettingsSliderRow>());
            Set(session, "portraitSize", Child(settings, "Window/Pig portrait size").GetComponent<SettingsSliderRow>());
            RecordAll(menu);
            RecordAll(settings);
            foreach (var owner in new UnityEngine.Object[] { session, pig })
            {
                var data = new SerializedObject(owner);
                var property = data.GetIterator();
                while (property.NextVisible(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null)
                        log.AppendLine("empty: " + owner.GetType().Name + "." + property.propertyPath);
            }
            for (int i = 0; i < canvas.childCount; i++)
                log.AppendLine("canvas " + i + ": " + canvas.GetChild(i).name + (canvas.GetChild(i).gameObject.activeSelf ? "" : " (off)"));
            PrefabUtility.SaveAsPrefabAsset(contents, SessionPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        return log.ToString();
    }
}
