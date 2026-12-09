using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    static void SetLabel(GameObject root, string path, string source, bool literal = false)
    {
        var label = Child(root, path).GetComponent<TMP_Text>();
        var binding = label.GetComponent<GameLocalizedText>();
        if (binding != null && !literal) Localize(label, source); else label.text = source;
    }

    static void SetIcon(GameObject root, string path, string icon) => Child(root, path).GetComponent<Image>().sprite = Icon(icon);

    static GameObject AddButton(string prefab, Transform parent, string name, string source, string icon)
    {
        var item = Spawn(Kit + "/" + prefab + ".prefab", parent, name);
        SetLabel(item, "Face/Label", source);
        if (icon != null) SetIcon(item, "Face/Icon Tile/Icon", icon);
        return item;
    }

    static GameObject AddHeading(Transform parent, string source, string icon)
    {
        var item = Spawn(Kit + "/SectionHeading.prefab", parent, source + " Heading");
        SetLabel(item, "Label", source); SetIcon(item, "Icon", icon);
        return item;
    }

    static GameObject AddSetting(Transform parent, string source)
    {
        var item = Spawn(Kit + "/SettingSlider.prefab", parent, source);
        SetLabel(item, "Left/Label", source);
        return item;
    }

    static GameObject AddChoice(Transform parent, string name, string tag, string text)
    {
        var item = Spawn(Kit + "/Choice.prefab", parent, name);
        SetLabel(item, "Content/Tag/On/Text", tag, true); SetLabel(item, "Content/Tag/Off/Text", tag, true);
        SetLabel(item, "Content/Label", text, true);
        return item;
    }

    static RectTransform ChoiceRow(Transform parent, string name)
    {
        var row = Node(name, parent); Size(row, -1, 74);
        Group<HorizontalLayoutGroup>(row, 6, 6, 6, 6, 6, TextAnchor.MiddleCenter, true, true);
        Ignore(Layer(row, "Back", fill, 24, Role.Row));
        return row;
    }

    static void Backdrop(RectTransform root, float shade)
    {
        var picture = Stretch(Node("Picture", root));
        var image = picture.gameObject.AddComponent<Image>();
        image.sprite = theme.menuBackground; image.raycastTarget = false;
        var pictureTheme = Themed(picture.gameObject, Role.Background); pictureTheme.useThemeColor = false; image.color = Color.white;
        var dim = Stretch(Node("Shade", root));
        dim.gameObject.AddComponent<Image>().raycastTarget = false;
        Themed(dim.gameObject, Role.Shade, shade);
    }

    public static string BuildShowcase()
    {
        Prepare();
        try
        {
            var root = Node("Showcase", null); Stretch(root);
            root.gameObject.AddComponent<ProjectSvinThemeScope>();
            Backdrop(root, .7f);
            var title = Label(root, "Title", "UI kit: Crib", 34, FontRole.Heading, Role.Heading);
            Place(title.rectTransform, TopLeft, TopLeft, 60, -34, 700, 44);
            var logo = Spawn(Kit + "/Logo.prefab", root);
            Place((RectTransform)logo.transform, TopRight, TopRight, -60, -30, 290, 92);

            var buttons = Spawn(Kit + "/Window.prefab", root, "Buttons");
            Place((RectTransform)buttons.transform, TopLeft, TopLeft, 60, -150, 568, 300);
            AddButton("Button_Primary", buttons.transform, "Primary", "Create Lobby", "Plus");
            AddButton("Button", buttons.transform, "Normal", "Join by Code", "Key");
            AddButton("Button", buttons.transform, "Normal 2", "Settings", "Settings");
            AddButton("Button_Quiet", buttons.transform, "Quiet", "Exit", "Power");
            var small = Node("Small parts", buttons.transform); Size(small, -1, 52);
            Group<HorizontalLayoutGroup>(small, 0, 0, 0, 0, 14, TextAnchor.MiddleLeft, false, false);
            Spawn(Kit + "/IconButton.prefab", small);
            var chip = Spawn(Kit + "/ChipButton.prefab", small); SetLabel(chip, "Label", "Reset to Default");
            var hint = Spawn(Kit + "/KeyHint.prefab", small); SetLabel(hint, "Label", "Close");
            var chips = Node("Chips", small);
            Group<HorizontalLayoutGroup>(chips, 4, 4, 4, 4, 0, TextAnchor.MiddleCenter, false, false);
            Ignore(Layer(chips, "Back", fill, 24, Role.Well));
            var first = Spawn(Kit + "/ChoiceChip.prefab", chips, "RU"); SetLabel(first, "Selected/Text", "RU", true); SetLabel(first, "Idle/Text", "RU", true);
            var second = Spawn(Kit + "/ChoiceChip.prefab", chips, "EN"); second.GetComponent<ProjectSvinChoice>().Select(false);
            var fields = Node("Fields", buttons.transform); Size(fields, -1, 52);
            Group<HorizontalLayoutGroup>(fields, 0, 0, 0, 0, 16, TextAnchor.MiddleLeft, true, false);
            var input = Spawn(Kit + "/Input.prefab", fields); SetLabel(input, "Text Area/Placeholder", "Nickname");
            var filled = Spawn(Kit + "/Input.prefab", fields, "Input filled"); filled.GetComponent<TMP_InputField>().text = "MADE BY IVAN";

            var settings = Spawn(Kit + "/Window.prefab", root, "Settings parts");
            Place((RectTransform)settings.transform, TopLeft, TopLeft, 690, -150, 1040, 300);
            var group = settings.GetComponent<VerticalLayoutGroup>(); group.padding = new RectOffset(36, 36, 30, 30); group.spacing = 10;
            AddHeading(settings.transform, "Controls", "Mouse");
            AddSetting(settings.transform, "Mouse Sensitivity");
            AddHeading(settings.transform, "Sound", "Music");
            AddSetting(settings.transform, "Music volume").GetComponentInChildren<Slider>().value = .7f;
            AddHeading(settings.transform, "Language", "Globe");
            var languages = ChoiceRow(settings.transform, "Languages");
            AddChoice(languages, "Russian", "RU", "Русский");
            AddChoice(languages, "English", "EN", "English").GetComponent<ProjectSvinChoice>().Select(false);
            Save(root, Kit + "/Showcase.prefab");
        }
        finally { Finish(); }
        return "showcase built";
    }
}
