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
    public static float FridgeMenuRadius = 38, FridgeMenuSteel = 10, FridgeMenuChrome = 7;
    public static float FridgeSettingsSide = 52, FridgeSettingsTop = 32, FridgeSettingsBottom = 24, FridgeSettingsHeader = 60, FridgeSettingsTitle = 58;
    public static float FridgeSectionSize = 19, FridgeRowText = 25, FridgeValueText = 28, FridgeButtonText = 21, FridgeDoneText = 24, FridgePauseTitle = 40;
    public static float FridgeLanguageWidth = 220, FridgeLanguageGap = 18, FridgeLanguageText = 24, FridgeLanguageRadius = 18, FridgeLanguageLip = 5;
    public static float FridgeThumb = 46, FridgeThumbCore = 36;
    static readonly Color MintLip = Hex("#5FAE95"), MintInk = Hex("#0F4F45"), MintRing = Hex("#0F4F45", .4f), CreamRing = Hex("#FFF3DA", .6f);

    static readonly string[] CribWindowParts = { "Shadow", "Lip", "Backing", "Body", "Border" };
    static readonly string[] SettingHeadings = { "Controls Heading", "Sound Heading", "Language Heading", "Interface Heading" };
    static readonly string[] SettingSliders = { "Mouse Sensitivity", "Music volume", "Minimap size", "Pig portrait size" };

    static TextSpec Kept(TMP_Text label)
    {
        var element = label.GetComponent<ProjectSvinElement>();
        return new TextSpec
        {
            label = label, role = element.role, font = element.fontRole,
            size = label.enableAutoSizing ? label.fontSizeMax : label.fontSize,
            style = label.fontStyle, alignment = label.alignment, spacing = label.characterSpacing, margin = label.margin
        };
    }

    static TextSpec Restyled(TMP_Text label, Role role, FontRole font, float size, TextAlignmentOptions? alignment = null, float? spacing = null, Vector4? margin = null)
    {
        var spec = Kept(label);
        spec.role = role; spec.font = font; spec.size = size;
        if (alignment.HasValue) spec.alignment = alignment.Value;
        if (spacing.HasValue) spec.spacing = spacing.Value;
        if (margin.HasValue) spec.margin = margin.Value;
        return spec;
    }

    static Vector4 Padding(LayoutGroup group) => new Vector4(group.padding.left, group.padding.right, group.padding.top, group.padding.bottom);

    static IEnumerable<GameObject> Present(Transform root, params string[] paths)
    {
        foreach (string path in paths)
            if (root.Find(path) is Transform part) yield return part.gameObject;
    }

    static RectTransform FridgeFrame(Transform window)
    {
        ClearChildren(window, "Fridge Frame");
        var frame = Stretch(Node("Fridge Frame", window));
        Ignore(frame);
        frame.SetSiblingIndex(0);
        SoftShadow(frame, 56, 0, 28, .5f);
        Band(frame, "Steel", HudSteel, FridgeMenuRadius, FridgeMenuSteel);
        Band(frame, "Chrome", Chrome, FridgeMenuRadius, FridgeMenuChrome);
        var body = Band(frame, "Body", Color.white, FridgeMenuRadius, 0);
        body.raycastTarget = true;
        EnamelFace(body, "White", 460, Hex("#FBF6EC", .74f));
        var warm = Plain(body.transform, "Warm", null, WarmShade);
        warm.rectTransform.anchorMax = new Vector2(1, 0);
        warm.rectTransform.offsetMax = new Vector2(0, 48);
        Fade(warm, false, 0, 1);
        return frame;
    }

    static RectTransform LanguageFace(Transform parent, string name, string text, Color body, Color lipColour, Color ringColour, Color ink, float lift)
    {
        var face = Stretch(Node(name, parent));
        SoftShadow(face, 18, 0, 10, lift);
        Band(face, "Lip", lipColour, FridgeLanguageRadius, 0, FridgeLanguageLip);
        Band(face, "Body", body, FridgeLanguageRadius, 0);
        Band(face, "Ring", ringColour, FridgeLanguageRadius, -3);
        Band(face, "Inner", body, FridgeLanguageRadius, -5);
        var label = Words(face, "Label", text, FridgeLanguageText, FontRole.Strong, ink, TextAlignmentOptions.Center, false);
        Stretch(label.rectTransform);
        return face;
    }

    static GameObject LanguageButton(Transform choice, string text)
    {
        ClearChildren(choice, "Fridge Face");
        var holder = Stretch(Node("Fridge Face", choice));
        Ignore(holder);
        holder.SetSiblingIndex(0);
        var picked = LanguageFace(holder, "Picked", text, Cherry, Wine, CreamRing, Cream, .3f);
        var idle = LanguageFace(holder, "Idle", text, Mint, MintLip, MintRing, MintInk, .22f);
        var choiceState = choice.GetComponent<ProjectSvinChoice>();
        Configure(choiceState, data =>
        {
            void Append(string field, GameObject part, string drop)
            {
                var list = Prop(data, field);
                var kept = new List<Object>();
                for (int i = 0; i < list.arraySize; i++)
                {
                    var item = list.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (item != null && item.name != drop) kept.Add(item);
                }
                kept.Add(part);
                list.arraySize = kept.Count;
                for (int i = 0; i < kept.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = kept[i];
            }
            Append("selectedParts", picked.gameObject, "Picked");
            Append("idleParts", idle.gameObject, "Idle");
        });
        bool selected = choiceState.Selected;
        picked.gameObject.SetActive(selected);
        idle.gameObject.SetActive(!selected);
        return holder.gameObject;
    }

    static GameObject FridgeKnob(Transform handle)
    {
        ClearChildren(handle, "Fridge Thumb");
        var thumb = Node("Fridge Thumb", handle);
        Place(thumb, Center, Center, 0, 0, FridgeThumb, FridgeThumb);
        SoftShadow(thumb, 14, 0, 4, .3f);
        Stretch(Dot(thumb, "Ring", Color.white).rectTransform);
        var core = Dot(thumb, "Core", Cherry);
        Place(core.rectTransform, Center, Center, 0, 0, FridgeThumbCore, FridgeThumbCore);
        return thumb.gameObject;
    }

    public static string BuildFridgeSettings()
    {
        var log = new StringBuilder();
        PrepareFridge();
        var crib = Need(Load<ProjectSvinTheme>(ThemePath), "crib theme");
        var contents = PrefabUtility.LoadPrefabContents(SettingsPath);
        try
        {
            var scope = contents.GetComponent<ProjectSvinThemeScope>();
            scope.followSceneTheme = true;
            var window = Child(contents, "Window");
            var cribParts = new List<GameObject>(Present(window, CribWindowParts));
            var fridgeParts = new List<GameObject> { FridgeFrame(window).gameObject };
            var cribTexts = new List<TextSpec>();
            var fridgeTexts = new List<TextSpec>();
            void Text(TMP_Text label, TextSpec fridgeLook) { cribTexts.Add(Kept(label)); fridgeTexts.Add(fridgeLook); }

            var header = Child(contents, "Window/Header");
            cribParts.AddRange(Present(header, "Icon Tile", "Close"));
            float headerHeight = header.GetComponent<LayoutElement>().preferredHeight;
            Variant(header, new LookSpec { theme = crib, height = headerHeight }, new LookSpec { theme = fridge, height = FridgeSettingsHeader });
            var title = Child(contents, "Window/Header/Title").GetComponent<TMP_Text>();
            float clear = ((RectTransform)title.transform).offsetMin.x;
            Text(title, Restyled(title, Role.Heading, FontRole.Heading, FridgeSettingsTitle, margin: new Vector4(-clear, 0, 0, 0)));

            foreach (string name in SettingHeadings)
            {
                var heading = Child(window.gameObject, name);
                cribParts.AddRange(Present(heading, "Icon"));
                var label = Child(heading.gameObject, "Label").GetComponent<TMP_Text>();
                Text(label, Restyled(label, Role.PrimaryLip, FontRole.Strong, FridgeSectionSize));
                var headingPadding = Padding(heading.GetComponent<HorizontalLayoutGroup>());
                Variant(heading, new LookSpec { theme = crib, padding = headingPadding }, new LookSpec { theme = fridge, padding = new Vector4(0, headingPadding.y, headingPadding.z, headingPadding.w) });
            }

            foreach (string name in SettingSliders)
            {
                var row = Child(window.gameObject, name);
                cribParts.AddRange(Present(row, "Back", "Value/Body", "Value/Border"));
                fridgeParts.Add(FridgeKnob(Child(row.gameObject, "Middle/Slider/Handle Slide Area/Handle")));
                var label = Child(row.gameObject, "Left/Label").GetComponent<TMP_Text>();
                Text(label, Restyled(label, Role.Text, FontRole.Body, FridgeRowText));
                var value = Child(row.gameObject, "Value/Label").GetComponent<TMP_Text>();
                Text(value, Restyled(value, Role.Text, FontRole.Body, FridgeValueText, TextAlignmentOptions.MidlineRight));
                var group = row.GetComponent<HorizontalLayoutGroup>();
                var padding = Padding(group);
                Variant(row, new LookSpec { theme = crib, padding = padding }, new LookSpec { theme = fridge, padding = new Vector4(0, 0, padding.z, padding.w) });
            }

            var streamer = Child(window.gameObject, StreamerRowName);
            cribParts.AddRange(Present(streamer, "Back"));
            var streamerLabel = Child(streamer.gameObject, "Left/Label").GetComponent<TMP_Text>();
            Text(streamerLabel, Restyled(streamerLabel, Role.Text, FontRole.Body, FridgeRowText));
            var streamerLeft = (RectTransform)Child(streamer.gameObject, "Left");
            var streamerSwitch = (RectTransform)Child(streamer.gameObject, "Switch");
            Variant(streamerLeft, new LookSpec { theme = crib }, new LookSpec { theme = fridge, shift = new Vector2(-streamerLeft.offsetMin.x, 0) });
            float switchRight = streamerSwitch.anchorMin.x >= 1 ? -(streamerSwitch.anchoredPosition.x + streamerSwitch.sizeDelta.x * (1 - streamerSwitch.pivot.x)) : 0;
            Variant(streamerSwitch, new LookSpec { theme = crib }, new LookSpec { theme = fridge, shift = new Vector2(switchRight, 0) });

            var languages = Child(window.gameObject, "Languages");
            cribParts.AddRange(Present(languages, "Back"));
            var languageGroup = languages.GetComponent<HorizontalLayoutGroup>();
            var languagePadding = Padding(languageGroup);
            float inner = ((RectTransform)window).sizeDelta.x - 2 * FridgeSettingsSide;
            Variant(languages,
                new LookSpec { theme = crib, padding = languagePadding, gap = languageGroup.spacing },
                new LookSpec { theme = fridge, padding = new Vector4(0, inner - 2 * FridgeLanguageWidth - FridgeLanguageGap, languagePadding.z, languagePadding.w + 4), gap = FridgeLanguageGap });
            foreach (var (name, text) in new[] { ("Russian", "Русский"), ("English", "English") })
            {
                var choice = Child(languages.gameObject, name);
                cribParts.AddRange(Present(choice, "Selected/Fill", "Selected/Ring", "Content"));
                fridgeParts.Add(LanguageButton(choice, text));
            }

            var done = Child(window.gameObject, "Footer/Done/Face/Label").GetComponent<TMP_Text>();
            Text(done, Restyled(done, Role.PrimaryText, FontRole.Strong, FridgeDoneText));

            var windowGroup = window.GetComponent<VerticalLayoutGroup>();
            Variant(window,
                new LookSpec { theme = crib, parts = cribParts.ToArray(), padding = Padding(windowGroup), texts = cribTexts.ToArray() },
                new LookSpec { theme = fridge, parts = fridgeParts.ToArray(), padding = new Vector4(FridgeSettingsSide, FridgeSettingsSide, FridgeSettingsTop, FridgeSettingsBottom), texts = fridgeTexts.ToArray() });
            Settle(contents);
            RecordAll(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, SettingsPath);
            log.AppendLine("fridge settings saved: " + cribParts.Count + " crib parts, " + fridgeParts.Count + " fridge parts, " + fridgeTexts.Count + " texts");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    public static string BuildFridgePause()
    {
        var log = new StringBuilder();
        PrepareFridge();
        var crib = Need(Load<ProjectSvinTheme>(ThemePath), "crib theme");
        var contents = PrefabUtility.LoadPrefabContents(PausePath);
        try
        {
            contents.GetComponent<ProjectSvinThemeScope>().followSceneTheme = true;
            foreach (string name in new[] { "Stage/Menu", "Stage/Players" })
            {
                var window = Child(contents, name);
                var cribParts = Present(window, CribWindowParts).ToArray();
                var frame = FridgeFrame(window);
                var cribTexts = new List<TextSpec>();
                var fridgeTexts = new List<TextSpec>();
                foreach (var button in window.GetComponentsInChildren<Button>(true))
                {
                    var label = button.transform.Find("Face/Label")?.GetComponent<TMP_Text>();
                    if (label == null || label.GetComponent<ProjectSvinElement>()?.fontRole != FontRole.Heading) continue;
                    cribTexts.Add(Kept(label));
                    fridgeTexts.Add(Restyled(label, label.GetComponent<ProjectSvinElement>().role, FontRole.Strong, FridgeButtonText));
                }
                if (window.Find("Heading/Title")?.GetComponent<TMP_Text>() is TMP_Text title)
                {
                    cribTexts.Add(Kept(title));
                    fridgeTexts.Add(Restyled(title, Role.Heading, FontRole.Heading, FridgePauseTitle));
                }
                Variant(window,
                    new LookSpec { theme = crib, parts = cribParts, texts = cribTexts.ToArray() },
                    new LookSpec { theme = fridge, parts = new[] { frame.gameObject }, texts = fridgeTexts.ToArray() });
                log.AppendLine(name + ": " + cribParts.Length + " crib parts, " + fridgeTexts.Count + " texts");
            }
            var hint = Child(contents, "Stage/Hint/Label").GetComponent<TMP_Text>();
            Variant(hint.transform.parent,
                new LookSpec { theme = crib, texts = new[] { Kept(hint) } },
                new LookSpec { theme = fridge, texts = new[] { Restyled(hint, Role.PrimaryText, FontRole.Strong, hint.fontSize) } });
            Settle(contents);
            RecordAll(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, PausePath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    public static string ShotFridgeMenu(string panel, string output, string background, bool english, bool fridgeLook)
    {
        return ShotOverlay(SessionPath, 1920, 1080, output, background, english, ui =>
        {
            foreach (var part in ui.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 5;
            foreach (var motion in ui.GetComponentsInChildren<ProjectSvinMotion>(true)) motion.enabled = false;
            var canvas = ui.transform.Find("Session Canvas");
            foreach (Transform child in canvas) child.gameObject.SetActive(child.name == panel);
            if (fridgeLook) WearFridge(ui);
        });
    }
}
