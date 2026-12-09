using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    public static string BuildKit()
    {
        Prepare();
        try
        {
            Window(); ButtonBase(); ButtonVariants(); IconButton(); Chip(); Pill(); KeyHint(); SliderControl();
            Choice(); ChoiceChip(); SectionHeading(); SettingSlider(); Input(); Logo();
        }
        finally { Finish(); }
        return "kit built";
    }

    static void Retheme(Transform item, Role role, float opacity = -1)
    {
        var element = item.GetComponent<ProjectSvinElement>();
        element.role = role;
        if (opacity >= 0) element.opacity = opacity;
        element.Apply();
    }

    static void Window()
    {
        var root = Node("Window", null); root.sizeDelta = new Vector2(568, 300);
        Group<VerticalLayoutGroup>(root, 30, 30, 30, 34, 12, TextAnchor.UpperLeft, true, false);
        root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var dark = Layer(root, "Shadow", shadow, 30, Role.Shade, .72f);
        float pad = 116f * 30 / 64;
        dark.fillCenter = false;
        dark.rectTransform.offsetMin = new Vector2(-pad, -pad - 18); dark.rectTransform.offsetMax = new Vector2(pad, pad - 18);
        Ignore(dark);
        Ignore(LipLayer(root, 30, Role.Lip));
        var body = Layer(root, "Body", fill, 30, Role.Panel); body.raycastTarget = true; Ignore(body);
        Ignore(Layer(root, "Border", ringThin, 30, Role.Line, .77f));
        Save(root, Kit + "/Window.prefab");
    }

    static void ButtonBase()
    {
        var root = Node("Button", null); root.sizeDelta = new Vector2(510, 62);
        Size(root, -1, 62, 1);
        LipLayer(root, 20, Role.Lip);
        var face = Stretch(Node("Face", root));
        Layer(face, "Body", fill, 20, Role.Button);
        var hover = Layer(face, "Hover", fill, 20, Role.Heading, .02f);
        Layer(face, "Border", ring, 20, Role.Line, .55f);
        var tile = Layer(face, "Icon Tile", fill, 14, Role.IconTile);
        Place(tile.rectTransform, Left, Left, 9, 0, 44, 44);
        var icon = Picture(tile.transform, "Icon", Icon("Plus"), Role.Text);
        Place(icon.rectTransform, Center, Center, 0, 0, 24, 24);
        var label = Label(face, "Label", "Button", 21, FontRole.Heading, Role.Text, TextAlignmentOptions.MidlineLeft, "", true);
        Stretch(label.rectTransform, 67, 0, 18, 0);
        Pressable(root, face, hover);
        Save(root, Kit + "/Button.prefab");
    }

    static void ButtonVariants()
    {
        var primary = Spawn(Kit + "/Button.prefab", null, "Button_Primary");
        Retheme(Child(primary, "Lip"), Role.PrimaryLip);
        Retheme(Child(primary, "Face/Body"), Role.PrimaryButton);
        Retheme(Child(primary, "Face/Hover"), Role.Heading, .12f);
        Child(primary, "Face/Border").gameObject.SetActive(false);
        Retheme(Child(primary, "Face/Icon Tile"), Role.PrimaryText);
        Retheme(Child(primary, "Face/Icon Tile/Icon"), Role.Accent);
        Retheme(Child(primary, "Face/Label"), Role.PrimaryText);
        Save((RectTransform)primary.transform, Kit + "/Button_Primary.prefab");

        var quiet = Spawn(Kit + "/Button.prefab", null, "Button_Quiet");
        Child(quiet, "Lip").gameObject.SetActive(false);
        Child(quiet, "Face/Body").gameObject.SetActive(false);
        Retheme(Child(quiet, "Face/Hover"), Role.Heading, .016f);
        Retheme(Child(quiet, "Face/Border"), Role.Line, 1f);
        Retheme(Child(quiet, "Face/Icon Tile"), Role.IconTile, 0f);
        Retheme(Child(quiet, "Face/Icon Tile/Icon"), Role.MutedText);
        Retheme(Child(quiet, "Face/Label"), Role.MutedText);
        Save((RectTransform)quiet.transform, Kit + "/Button_Quiet.prefab");
    }

    static void IconButton()
    {
        var root = Node("IconButton", null); root.sizeDelta = new Vector2(52, 52);
        Size(root, 52, 52);
        var face = Stretch(Node("Face", root));
        Layer(face, "Body", fill, 26, Role.Button);
        var hover = Layer(face, "Hover", fill, 26, Role.Heading, .024f);
        Layer(face, "Border", ringThick, 26, Role.Line, 1f);
        var icon = Picture(face, "Icon", Icon("Close"), Role.Text);
        Place(icon.rectTransform, Center, Center, 0, 0, 24, 24);
        Pressable(root, face, hover);
        Save(root, Kit + "/IconButton.prefab");
    }

    static void Chip()
    {
        var root = Node("ChipButton", null); root.sizeDelta = new Vector2(160, 38);
        Group<HorizontalLayoutGroup>(root, 12, 14, 0, 0, 8, TextAnchor.MiddleCenter, false, false);
        var fit = root.gameObject.AddComponent<ContentSizeFitter>(); fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        var hover = Layer(root, "Hover", fill, 13, Role.Heading, .02f); Ignore(hover);
        Size(root, -1, 38);
        Ignore(Layer(root, "Border", ringThick, 13, Role.Line, 1f));
        var icon = Picture(root, "Icon", Icon("Undo"), Role.MutedText); Size(icon, 16, 16);
        Label(root, "Label", "Chip", 15, FontRole.Strong, Role.MutedText, TextAlignmentOptions.Midline, "");
        QuietButton(root.gameObject, hover);
        Save(root, Kit + "/ChipButton.prefab");
    }

    static void Pill()
    {
        var root = Node("Pill", null); root.sizeDelta = new Vector2(84, 44);
        Size(root, 84, 44);
        Layer(root, "Body", fill, 14, Role.Well);
        Layer(root, "Border", ringThick, 14, Role.Line, .6f);
        Stretch(Label(root, "Label", "100%", 20, FontRole.Strong, Role.Heading, TextAlignmentOptions.Center).rectTransform);
        Save(root, Kit + "/Pill.prefab");
    }

    static void KeyHint()
    {
        var root = Node("KeyHint", null); root.sizeDelta = new Vector2(150, 40);
        Group<HorizontalLayoutGroup>(root, 0, 0, 0, 0, 10, TextAnchor.MiddleLeft, false, false);
        var key = Node("Key", root);
        Group<HorizontalLayoutGroup>(key, 9, 9, 0, 0, 0, TextAnchor.MiddleCenter, false, false);
        var size = Size(key, -1, 40); size.minWidth = 40;
        Ignore(LipLayer(key, 11, Role.KeyLip));
        Ignore(Layer(key, "Body", fill, 11, Role.Key));
        Label(key, "Label", "Esc", 17, FontRole.Strong, Role.Ink, TextAlignmentOptions.Center);
        Label(root, "Label", "Close", 18, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "");
        Save(root, Kit + "/KeyHint.prefab");
    }

    static void SliderControl()
    {
        var root = Node("Slider", null); root.sizeDelta = new Vector2(498, 32);
        var hit = root.gameObject.AddComponent<Image>(); hit.color = Color.clear; hit.raycastTarget = true;
        var track = Layer(root, "Track", fill, 6, Role.Track);
        track.rectTransform.anchorMin = new Vector2(0, .5f); track.rectTransform.anchorMax = new Vector2(1, .5f);
        track.rectTransform.offsetMin = new Vector2(0, -6); track.rectTransform.offsetMax = new Vector2(0, 6);
        var fillArea = Node("Fill Area", root);
        fillArea.anchorMin = new Vector2(0, .5f); fillArea.anchorMax = new Vector2(1, .5f);
        fillArea.offsetMin = new Vector2(16, -6); fillArea.offsetMax = new Vector2(-16, 6);
        var bar = Layer(fillArea, "Fill", fill, 6, Role.Accent);
        bar.rectTransform.anchorMin = Vector2.zero; bar.rectTransform.anchorMax = new Vector2(.5f, 1);
        bar.rectTransform.offsetMin = new Vector2(-16, 0); bar.rectTransform.offsetMax = Vector2.zero;
        var area = Stretch(Node("Handle Slide Area", root), 16, 0, 16, 0);
        var handle = Node("Handle", area);
        handle.anchorMin = new Vector2(.5f, 0); handle.anchorMax = new Vector2(.5f, 1); handle.sizeDelta = new Vector2(32, 0);
        var knob = handle.gameObject.AddComponent<Image>();
        knob.sprite = circle; knob.raycastTarget = true;
        Themed(handle.gameObject, Role.Knob);
        Layer(handle, "Ring", ringThick, 16, Role.Accent);
        var slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = bar.rectTransform; slider.handleRect = handle; slider.targetGraphic = knob;
        slider.direction = Slider.Direction.LeftToRight; slider.minValue = 0; slider.maxValue = 1; slider.value = .5f;
        var navigation = slider.navigation; navigation.mode = Navigation.Mode.None; slider.navigation = navigation;
        Save(root, Kit + "/Slider.prefab");
    }

    static void QuietButton(GameObject root, Graphic hover)
    {
        hover.raycastTarget = true;
        var button = root.AddComponent<Button>();
        button.targetGraphic = hover;
        var colors = button.colors;
        colors.normalColor = colors.selectedColor = colors.disabledColor = new Color(1, 1, 1, 0);
        colors.highlightedColor = Color.white; colors.pressedColor = new Color(1, 1, 1, .5f); colors.fadeDuration = .08f;
        button.colors = colors;
    }

    static void Choice()
    {
        var root = Node("Choice", null); root.sizeDelta = new Vector2(470, 62);
        Size(root, -1, 62, 1);
        var hover = Layer(root, "Hover", fill, 19, Role.Heading, .016f);
        var selected = Stretch(Node("Selected", root));
        Layer(selected, "Fill", fill, 19, Role.AccentSoft);
        Layer(selected, "Ring", ringThick, 19, Role.Accent);
        var content = Stretch(Node("Content", root));
        Group<HorizontalLayoutGroup>(content, 12, 12, 0, 0, 12, TextAnchor.MiddleCenter, false, false);
        var tag = Node("Tag", content); Size(tag, 44, 30);
        var on = Stretch(Node("On", tag));
        Layer(on, "Fill", fill, 9, Role.Accent);
        Stretch(Label(on, "Text", "EN", 13, FontRole.Strong, Role.PrimaryText, TextAlignmentOptions.Center).rectTransform);
        var off = Stretch(Node("Off", tag));
        Layer(off, "Ring", ringThick, 9, Role.MutedText, .55f);
        Stretch(Label(off, "Text", "EN", 13, FontRole.Strong, Role.MutedText, TextAlignmentOptions.Center).rectTransform);
        Label(content, "Label", "Choice", 22, FontRole.Strong, Role.Text, TextAlignmentOptions.Midline, "");
        QuietButton(root.gameObject, hover);
        var choice = root.gameObject.AddComponent<ProjectSvinChoice>();
        Set(choice, "selectedParts", new[] { selected.gameObject, on.gameObject });
        Set(choice, "idleParts", new[] { off.gameObject });
        Set(choice, "selected", true);
        off.gameObject.SetActive(false);
        Save(root, Kit + "/Choice.prefab");
    }

    static void ChoiceChip()
    {
        var root = Node("ChoiceChip", null); root.sizeDelta = new Vector2(56, 40);
        Size(root, 56, 40);
        var hover = Layer(root, "Hover", fill, 20, Role.Heading, .02f);
        var selected = Stretch(Node("Selected", root));
        Layer(selected, "Fill", fill, 20, Role.Accent);
        Stretch(Label(selected, "Text", "EN", 15, FontRole.Strong, Role.PrimaryText, TextAlignmentOptions.Center).rectTransform);
        var idle = Stretch(Node("Idle", root));
        Stretch(Label(idle, "Text", "EN", 15, FontRole.Strong, Role.MutedText, TextAlignmentOptions.Center).rectTransform);
        QuietButton(root.gameObject, hover);
        var choice = root.gameObject.AddComponent<ProjectSvinChoice>();
        Set(choice, "selectedParts", new[] { selected.gameObject });
        Set(choice, "idleParts", new[] { idle.gameObject });
        Set(choice, "selected", true);
        idle.gameObject.SetActive(false);
        Save(root, Kit + "/ChoiceChip.prefab");
    }

    static void SectionHeading()
    {
        var root = Node("SectionHeading", null); root.sizeDelta = new Vector2(968, 32);
        Size(root, -1, 32);
        Group<HorizontalLayoutGroup>(root, 13, 0, 0, 0, 13, TextAnchor.MiddleLeft, false, false);
        var icon = Picture(root, "Icon", Icon("Settings"), Role.MutedText); Size(icon, 16, 16);
        var label = Label(root, "Label", "Section", 15, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "");
        label.fontStyle = FontStyles.UpperCase; label.characterSpacing = 12;
        Save(root, Kit + "/SectionHeading.prefab");
    }

    static void SettingSlider()
    {
        var root = Node("SettingSlider", null); root.sizeDelta = new Vector2(968, 76);
        Size(root, -1, 76);
        Group<HorizontalLayoutGroup>(root, 26, 14, 10, 10, 18, TextAnchor.MiddleLeft, false, false);
        Ignore(Layer(root, "Back", fill, 24, Role.Row));
        var left = Node("Left", root); Size(left, 312, -1, 0, 1);
        Stretch(Label(left, "Label", "Setting", 22, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, "", true).rectTransform);
        var middle = Node("Middle", root); Size(middle, -1, -1, 1, 1);
        var slider = Spawn(Kit + "/Slider.prefab", middle);
        var rect = (RectTransform)slider.transform;
        rect.anchorMin = new Vector2(0, .5f); rect.anchorMax = new Vector2(1, .5f); rect.pivot = Center;
        rect.offsetMin = new Vector2(0, -16); rect.offsetMax = new Vector2(0, 16);
        var pill = Spawn(Kit + "/Pill.prefab", root, "Value");
        var row = root.gameObject.AddComponent<SettingsSliderRow>();
        Set(row, "slider", slider.GetComponent<Slider>());
        Set(row, "value", Child(pill, "Label").GetComponent<TMP_Text>());
        Save(root, Kit + "/SettingSlider.prefab");
    }

    static void Input()
    {
        var root = Node("Input", null); root.sizeDelta = new Vector2(252, 52);
        Size(root, -1, 52, 1);
        var body = Layer(root, "Body", fill, 16, Role.Well); body.raycastTarget = true;
        Layer(root, "Border", ringThick, 16, Role.Line);
        var area = Stretch(Node("Text Area", root), 16, 4, 16, 4);
        area.gameObject.AddComponent<RectMask2D>();
        var placeholder = Label(area, "Placeholder", "Type here", 21, FontRole.Input, Role.MutedText, TextAlignmentOptions.MidlineLeft, "", false, .7f);
        Stretch(placeholder.rectTransform);
        var text = Label(area, "Text", "", 21, FontRole.Input, Role.Heading);
        Stretch(text.rectTransform);
        var field = root.gameObject.AddComponent<TMP_InputField>();
        field.textViewport = area; field.textComponent = text; field.placeholder = placeholder; field.targetGraphic = body;
        field.fontAsset = theme.inputFont; field.pointSize = 21; field.lineType = TMP_InputField.LineType.SingleLine;
        field.customCaretColor = true; field.caretColor = theme.primary; field.caretWidth = 2;
        var pick = theme.primary; pick.a = .35f; field.selectionColor = pick;
        field.transition = Selectable.Transition.None;
        var navigation = field.navigation; navigation.mode = Navigation.Mode.None; field.navigation = navigation;
        Save(root, Kit + "/Input.prefab");
    }

    static void Logo()
    {
        var root = Node("Logo", null); root.sizeDelta = new Vector2(290, 92);
        LipLayer(root, 22, Role.Lip);
        Layer(root, "Body", fill, 22, Role.Panel);
        var tint = Layer(root, "Tint", fill, 22, Role.Secondary, .05f); Fade(tint, false, 1, 0);
        var clip = Layer(root, "Glow Clip", fill, 22, Role.Panel);
        clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var neonColour = new Color(1f, .37f, .82f, .08f);
        var light = Node("Glow", clip.transform);
        var lightImage = light.gameObject.AddComponent<Image>();
        lightImage.sprite = glow; lightImage.raycastTarget = false; lightImage.color = neonColour;
        var lightTheme = Themed(light.gameObject, Role.Accent); lightTheme.useThemeColor = false; lightImage.color = neonColour;
        Place(light, Center, Center, 0, -34, 330, 150);
        Layer(root, "Border", ringThin, 22, Role.Line, .77f);
        var project = Label(root, "Project", "PROJECT", 11.5f, FontRole.Brand, Role.Accent, TextAlignmentOptions.Center);
        project.characterSpacing = 50;
        Place(project.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), 3, -12, 260, 16);
        var word = Node("Name", root);
        Place(word, new Vector2(.5f, 0), new Vector2(.5f, 0), 0, 4, 280, 62);
        Group<HorizontalLayoutGroup>(word, 0, 0, 0, 0, 2, TextAnchor.LowerCenter, false, true);
        var neon = Need(Load<Material>(Art + "/Fonts/Unbounded-Black Logo Neon.mat"), "neon material");
        foreach (char letter in "SVIN")
        {
            var glyph = Label(word, letter.ToString(), letter.ToString(), 46, FontRole.Logo, Role.Heading, TextAlignmentOptions.Bottom);
            glyph.fontSharedMaterial = neon;
            var dot = Node("Dot " + letter, word); Size(dot, 19, -1);
            var nose = Node("Snout", dot);
            Place(nose, new Vector2(.5f, 0), new Vector2(.5f, 0), 0, 11, 19, 14.5f);
            var noseImage = nose.gameObject.AddComponent<Image>();
            noseImage.sprite = snout; noseImage.raycastTarget = false; noseImage.preserveAspect = true;
            var noseTheme = Themed(nose.gameObject, Role.Snout); noseTheme.useThemeColor = false; noseImage.color = Color.white;
        }
        Save(root, Kit + "/Logo.prefab");
    }
}
