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
    public static float MagnetKeySize = 72, MagnetKeyTilt = 8, MagnetDepth = 4, MagnetOutline = .1f, MagnetShadowAlpha = .42f, MagnetShadowBlur = 10, MagnetShadowDrop = 9;
    public static float MagnetPressDrop = 3, MagnetPressScale = .94f, MagnetPressTime = .12f, MagnetPressShadowLift = 1;
    public static Vector2 MagnetPressShadowScale = new Vector2(.87f, .9f);
    public static Vector4 MagnetShadowInset = new Vector4(6, 16, 6, 14);
    public static Vector2 FridgePromptShift = new Vector2(-6, -39);
    public static float FridgePromptGap = 16;
    public static Vector4 CribPromptPadding = new Vector4(20, 22, 9, 11), FridgePromptPadding = new Vector4(16, 16, 8, 9);
    public static Vector4 CribToastPadding = new Vector4(28, 28, 11, 13), FridgeToastPadding = new Vector4(29, 29, 18, 19);
    public static float FridgeTitleSize = 24, FridgeNoteSize = 15, FridgeTitleLine = 25.2f, FridgeNoteLine = 18.75f, CribTitleLine = 21, CribNoteLine = 16, FridgePlateRadius = 13, FridgeToastSize = 30, FridgeToastRadius = 18;
    public static float FridgeFlashRight = 154, FridgeFlashBottom = 61, FridgeFlashScale = .84f, FridgeFlashHeight = 46, FridgeFlashText = 20;
    public static int BitePips = 8;
    static readonly Color MagnetBlue = Hex("#2F7FE0"), MagnetEdge = Hex("#1A56A8"), HudSteel = Hex("#A3A9B1"), BulbOff = Hex("#8A8A8A"), BulbOn = Hex("#FFD34D");

    sealed class TextSpec
    {
        public TMP_Text label;
        public Role role;
        public FontRole font;
        public float size;
        public FontStyles style;
        public TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft;
        public float spacing;
        public Vector4 margin;
        public float lineHeight;
    }

    sealed class LookSpec
    {
        public ProjectSvinTheme theme;
        public GameObject[] parts = new GameObject[0];
        public float tilt, scale;
        public Vector2 shift;
        public Vector4 padding;
        public float gap, height;
        public TextSpec[] texts = new TextSpec[0];
    }

    static void WriteLook(SerializedProperty look, LookSpec spec)
    {
        look.FindPropertyRelative("theme").objectReferenceValue = spec.theme;
        var parts = look.FindPropertyRelative("parts");
        parts.arraySize = spec.parts.Length;
        for (int i = 0; i < spec.parts.Length; i++) parts.GetArrayElementAtIndex(i).objectReferenceValue = spec.parts[i];
        look.FindPropertyRelative("tilt").floatValue = spec.tilt;
        look.FindPropertyRelative("scale").floatValue = spec.scale;
        look.FindPropertyRelative("shift").vector2Value = spec.shift;
        look.FindPropertyRelative("padding").vector4Value = spec.padding;
        look.FindPropertyRelative("gap").floatValue = spec.gap;
        look.FindPropertyRelative("height").floatValue = spec.height;
        var texts = look.FindPropertyRelative("texts");
        texts.arraySize = spec.texts.Length;
        for (int i = 0; i < spec.texts.Length; i++)
        {
            var text = texts.GetArrayElementAtIndex(i);
            var source = spec.texts[i];
            text.FindPropertyRelative("label").objectReferenceValue = source.label;
            text.FindPropertyRelative("role").intValue = (int)source.role;
            text.FindPropertyRelative("font").intValue = (int)source.font;
            text.FindPropertyRelative("size").floatValue = source.size;
            text.FindPropertyRelative("style").intValue = (int)source.style;
            text.FindPropertyRelative("alignment").intValue = (int)source.alignment;
            text.FindPropertyRelative("spacing").floatValue = source.spacing;
            text.FindPropertyRelative("margin").vector4Value = source.margin;
            text.FindPropertyRelative("lineHeight").floatValue = source.lineHeight;
        }
    }

    static ProjectSvinThemeVariant Variant(Component target, params LookSpec[] looks)
    {
        var variant = Ensure<ProjectSvinThemeVariant>(target);
        Configure(variant, data =>
        {
            var list = Prop(data, "looks");
            list.arraySize = looks.Length;
            for (int i = 0; i < looks.Length; i++) WriteLook(list.GetArrayElementAtIndex(i), looks[i]);
        });
        for (int i = looks.Length - 1; i >= 0; i--)
            foreach (var part in looks[i].parts) part.SetActive(i == 0);
        return variant;
    }

    static TextSpec Wears(TMP_Text label, Role role, FontRole font, float size, FontStyles style = FontStyles.Normal,
        TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, float spacing = 0, float clearLeft = 0, float line = 0) =>
        new TextSpec { label = label, role = role, font = font, size = size, style = style, alignment = alignment, spacing = spacing, margin = new Vector4(clearLeft, 0, 0, 0), lineHeight = line };

    static RectTransform ChromePlate(Transform parent, string name, float radius, float inner, float outer, Color body, float blur, float drop, float alpha)
    {
        var plate = Stretch(Node(name, parent));
        Ignore(plate);
        SoftShadow(plate, blur, 0, drop, alpha);
        Band(plate, "Steel", HudSteel, radius, outer);
        Band(plate, "Chrome", Chrome, radius, inner);
        Ignore(Plain(plate, "Body", fill, body, radius));
        return plate;
    }

    static Material MagnetFace(TMP_FontAsset font) => TextPreset(font, "Magnet Face", material =>
    {
        material.DisableKeyword("UNDERLAY_ON");
        material.EnableKeyword("OUTLINE_ON");
        material.SetFloat("_FaceDilate", 0);
        material.SetColor("_OutlineColor", MagnetEdge);
        material.SetFloat("_OutlineWidth", MagnetOutline);
    });

    static Material MagnetBack(TMP_FontAsset font) => TextPreset(font, "Magnet Back", material =>
    {
        material.DisableKeyword("UNDERLAY_ON");
        material.EnableKeyword("OUTLINE_ON");
        material.SetFloat("_FaceDilate", 0);
        material.SetColor("_OutlineColor", MagnetEdge);
        material.SetFloat("_OutlineWidth", MagnetOutline);
    });

    static TMP_Text MagnetLetter(Transform parent, string name, Color colour, Material material)
    {
        var label = Words(parent, name, "E", MagnetKeySize, FontRole.Display, colour, TextAlignmentOptions.Center, false);
        Typeface(label, rubikBlack, material);
        label.GetComponent<ProjectSvinElement>().preserveFontSize = true;
        return label;
    }

    static RectTransform BitePipsRow(Transform parent, out HudBites view)
    {
        var row = Node("Bites", parent);
        Group<HorizontalLayoutGroup>(row, 0, 0, 5, 1, 5, TextAnchor.MiddleLeft, false, false);
        var pips = new GameObject[BitePips];
        var fills = new Image[BitePips];
        var eaten = new GameObject[BitePips];
        for (int i = 0; i < BitePips; i++)
        {
            var pip = Node("Pip " + (i + 1), row);
            Size(pip, 24, 7);
            Plain(pip, "Off", Piece("Bite_Off"), Color.white);
            var fillImage = Plain(pip, "Fill", Piece("Bite_Pip"), Cherry);
            fillImage.type = Image.Type.Filled; fillImage.fillMethod = Image.FillMethod.Horizontal; fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            var done = Plain(pip, "Eaten", Piece("Bite_Pip"), Cherry);
            Animate(done, new Spec { duration = .3f, repeats = 1, easing = Curve(.3f, 1.6f, .5f, 1), stretch = new[] { 0, 1, .4f, .6f, 1, 1.5f } });
            fillImage.gameObject.SetActive(false);
            done.gameObject.SetActive(i < 1);
            pips[i] = pip.gameObject; fills[i] = fillImage; eaten[i] = done.gameObject;
            pip.gameObject.SetActive(i < 3);
        }
        view = row.gameObject.AddComponent<HudBites>();
        Configure(view, data =>
        {
            var list = Prop(data, "pips");
            list.arraySize = BitePips;
            for (int i = 0; i < BitePips; i++)
            {
                var pip = list.GetArrayElementAtIndex(i);
                pip.FindPropertyRelative("root").objectReferenceValue = pips[i];
                pip.FindPropertyRelative("fill").objectReferenceValue = fills[i];
                pip.FindPropertyRelative("eaten").objectReferenceValue = eaten[i];
            }
        });
        row.gameObject.SetActive(false);
        return row;
    }

    public static string FridgeGameHud()
    {
        var log = new StringBuilder();
        PrepareFridge();
        var crib = Need(Load<ProjectSvinTheme>(ThemePath), "crib theme");
        var face = MagnetFace(rubikBlack);
        var back = MagnetBack(rubikBlack);
        var contents = PrefabUtility.LoadPrefabContents(GameHudPath);
        try
        {
            var root = contents.transform;
            var hud = contents.GetComponent<GameHud>();
            Ensure<ProjectSvinThemeScope>(root).followSceneTheme = true;

            var cross = Child(contents, "Crosshair");
            ClearChildren(cross, "Ring", "Pin");
            var ring = Disc(cross, "Ring", Role.Ink, .5f);
            Place(ring.rectTransform, Center, Center, 0, 0, 18, 18);
            ring.transform.SetSiblingIndex(0);
            var pin = Disc(cross, "Pin", Role.Knob);
            Place(pin.rectTransform, Center, Center, 0, 0, 14, 14);
            pin.transform.SetSiblingIndex(1);
            Variant(cross,
                new LookSpec { theme = crib, parts = new[] { Child(contents, "Crosshair/Shade").gameObject, Child(contents, "Crosshair/Dot").gameObject } },
                new LookSpec { theme = fridge, parts = new[] { ring.gameObject, pin.gameObject } });

            var prompt = Child(contents, "Prompt");
            var key = Child(contents, "Prompt/Key");
            ClearChildren(key, "Magnet");
            var press = Ensure<ProjectSvinHoverGroup>(key);
            var magnet = Node("Magnet", key);
            Group<HorizontalLayoutGroup>(magnet, 0, 0, (int)(2 * MagnetDepth), 0, 0, TextAnchor.MiddleCenter, false, false);
            magnet.localEulerAngles = new Vector3(0, 0, MagnetKeyTilt);
            var shade = Stretch(Node("Shadow", magnet), MagnetShadowInset.x, MagnetShadowInset.y + MagnetDepth, MagnetShadowInset.z, MagnetShadowInset.w + MagnetDepth);
            Ignore(shade);
            SoftShadow(shade, MagnetShadowBlur, 0, MagnetShadowDrop, MagnetShadowAlpha);
            var depth = MagnetLetter(magnet, "Depth", MagnetEdge, back);
            var letter = MagnetLetter(magnet, "Label", MagnetBlue, face);
            Stretch(letter.rectTransform, 0, MagnetDepth, 0, MagnetDepth);
            Ignore(letter);
            OnHover(magnet, new PoseSpec { group = press, duration = MagnetPressTime, hoverScale = Vector2.one * MagnetPressScale });
            OnHover(letter, new PoseSpec { group = press, duration = MagnetPressTime, offset = new Vector2(0, -MagnetPressDrop) });
            OnHover(shade, new PoseSpec { group = press, duration = MagnetPressTime, offset = new Vector2(0, MagnetPressShadowLift), hoverScale = MagnetPressShadowScale });

            var text = Child(contents, "Prompt/Text");
            ClearChildren(text, "Plate", "Bites");
            var plate = ChromePlate(text, "Plate", FridgePlateRadius, 3, 5, Cream, 16, 8, .3f);
            plate.SetSiblingIndex(Child(contents, "Prompt/Text/Title").GetSiblingIndex());
            BitePipsRow(text, out var bites);

            var title = Child(contents, "Prompt/Text/Title").GetComponent<TMP_Text>();
            var note = Child(contents, "Prompt/Text/Note").GetComponent<TMP_Text>();
            Size(title, -1, CribTitleLine);
            Size(note, -1, CribNoteLine);
            var textBox = text.GetComponent<LayoutElement>();
            textBox.minHeight = PromptKey; textBox.preferredHeight = -1;
            var cribLabel = Child(contents, "Prompt/Key/Cap/Label").GetComponent<TMP_Text>();
            Variant(prompt,
                new LookSpec
                {
                    theme = crib, gap = PromptGap, padding = new Vector4(0, 0, 0, PromptLip),
                    parts = new[] { "Key/Cap", "Text/Lip", "Text/Body", "Text/Border" }.Select(path => prompt.Find(path).gameObject).ToArray(),
                    texts = new[] { Wears(title, Role.Heading, FontRole.Heading, PromptTitleSize, line: CribTitleLine), Wears(note, Role.MutedText, FontRole.Strong, PromptNoteSize, line: CribNoteLine) }
                },
                new LookSpec
                {
                    theme = fridge, shift = FridgePromptShift, gap = FridgePromptGap,
                    parts = new[] { magnet.gameObject, plate.gameObject },
                    texts = new[] { Wears(title, Role.PrimaryLip, FontRole.Display, FridgeTitleSize, line: FridgeTitleLine), Wears(note, Role.MutedText, FontRole.Strong, FridgeNoteSize, line: FridgeNoteLine) }
                });
            Set(prompt.GetComponent<HudPrompt>(), "keyLabels", new Object[] { cribLabel, letter, depth });
            Set(prompt.GetComponent<HudPrompt>(), "press", press);
            Variant(text,
                new LookSpec { theme = crib, padding = CribPromptPadding, gap = PromptTextGap },
                new LookSpec { theme = fridge, padding = FridgePromptPadding });
            Set(hud, "bites", bites);

            var flash = Child(contents, "Flashlight");
            ClearChildren(flash, "Fridge");
            var pill = Node("Fridge", flash);
            Place(pill, BottomRight, BottomRight, -FridgeFlashRight, FridgeFlashBottom, 260, FridgeFlashHeight);
            pill.localScale = Vector3.one * FridgeFlashScale;
            Group<HorizontalLayoutGroup>(pill, 20, 20, 0, 0, 12, TextAnchor.MiddleLeft, false, false);
            pill.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            ChromePlate(pill, "Plate", FridgeFlashHeight * .5f, 4, 6, Cream, 24, 12, .35f);
            var lamp = Node("Lamp", pill);
            Size(lamp, 14, 14);
            var lampOff = Sticker(lamp, "Off", circle, BulbOff);
            Stretch(lampOff.rectTransform);
            var lampOn = Node("On", lamp);
            Stretch(lampOn);
            Place(Sticker(lampOn, "Glow", glow, new Color(BulbOn.r, BulbOn.g, BulbOn.b, .85f)).rectTransform, Center, Center, 0, 0, 46, 46);
            Stretch(Sticker(lampOn, "Bulb", circle, BulbOn).rectTransform);
            var onLabel = Words(pill, "On Label", "Flashlight [F]: on", FridgeFlashText, FontRole.Strong, Cocoa);
            var offLabel = Words(pill, "Off Label", "Flashlight [F]: off", FridgeFlashText, FontRole.Strong, Cocoa);
            var state = flash.GetComponent<ProjectSvinChoice>();
            Configure(state, data =>
            {
                var on = Prop(data, "selectedParts"); var off = Prop(data, "idleParts");
                on.arraySize = 3; off.arraySize = 3;
                on.GetArrayElementAtIndex(0).objectReferenceValue = Child(contents, "Flashlight/Crib/State/On").gameObject;
                off.GetArrayElementAtIndex(0).objectReferenceValue = Child(contents, "Flashlight/Crib/State/Off").gameObject;
                on.GetArrayElementAtIndex(1).objectReferenceValue = lampOn.gameObject;
                off.GetArrayElementAtIndex(1).objectReferenceValue = lampOff.gameObject;
                on.GetArrayElementAtIndex(2).objectReferenceValue = onLabel.gameObject;
                off.GetArrayElementAtIndex(2).objectReferenceValue = offLabel.gameObject;
            });
            lampOff.gameObject.SetActive(false);
            offLabel.gameObject.SetActive(false);
            Variant(flash,
                new LookSpec { theme = crib, parts = new[] { Child(contents, "Flashlight/Crib").gameObject } },
                new LookSpec { theme = fridge, parts = new[] { pill.gameObject } });

            var toast = Child(contents, "Notification");
            ClearChildren(toast, "Plate");
            var toastPlate = Stretch(Node("Plate", toast));
            Ignore(toastPlate);
            toastPlate.SetSiblingIndex(0);
            SoftShadow(toastPlate, 26, 0, 12, .4f);
            Ignore(Plain(toastPlate, "Body", fill, Cherry, FridgeToastRadius));
            var toastText = Child(contents, "Notification/Text").GetComponent<TMP_Text>();
            Variant(toast,
                new LookSpec
                {
                    theme = crib, padding = CribToastPadding, parts = new[] { Child(contents, "Notification/Back").gameObject, Child(contents, "Notification/Border").gameObject },
                    texts = new[] { Wears(toastText, Role.Heading, FontRole.Strong, ToastTextSize, alignment: TextAlignmentOptions.Center) }
                },
                new LookSpec
                {
                    theme = fridge, padding = FridgeToastPadding, parts = new[] { toastPlate.gameObject },
                    texts = new[] { Wears(toastText, Role.PrimaryText, FontRole.Strong, FridgeToastSize, alignment: TextAlignmentOptions.Center) }
                });

            Settle(contents);
            RecordAll(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, GameHudPath);
            log.AppendLine("fridge game hud saved");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    static void WearFridge(GameObject root)
    {
        PrepareFridge();
        var worn = fridge;
        foreach (var scope in root.GetComponentsInChildren<ProjectSvinThemeScope>(true)) { scope.followSceneTheme = false; scope.theme = worn; }
        foreach (var element in root.GetComponentsInChildren<ProjectSvinElement>(true)) element.Rescope();
        var enable = typeof(ProjectSvinThemeVariant).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        foreach (var variant in root.GetComponentsInChildren<ProjectSvinThemeVariant>(true)) enable.Invoke(variant, null);
        foreach (var element in root.GetComponentsInChildren<ProjectSvinElement>(true)) element.Apply();
    }

    public static string ShotFridgeGameHud(string output, string background, bool english, string prompt, bool flashOn, string toast, int eaten, int total, float current)
    {
        return ShotOverlay(GameHudPath, 1920, 1080, output, background, english, item =>
        {
            item.GetComponent<GameHud>().enabled = false;
            foreach (var part in item.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 5;
            if (item.transform.Find("Character Portrait") is Transform portrait) portrait.gameObject.SetActive(false);
            Child(item, "Crosshair").gameObject.SetActive(true);
            WearFridge(item);
            Child(item, "Prompt").gameObject.SetActive(prompt != null);
            if (prompt != null)
            {
                var view = Child(item, "Prompt").GetComponent<HudPrompt>();
                var method = typeof(HudPrompt).GetMethod("Split", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var parts = new object[] { english ? prompt : Russian(prompt), null, null, null };
                method.Invoke(view, parts);
                string cap = (string)parts[1], action = (string)parts[2], detail = (string)parts[3];
                Child(item, "Prompt/Key").gameObject.SetActive(cap.Length > 0);
                foreach (var label in Child(item, "Prompt/Key/Magnet").GetComponentsInChildren<TMP_Text>(true))
                {
                    label.text = cap; label.fontSize = cap.Length <= 3 ? MagnetKeySize : MagnetKeySize * PromptLongKeyText / PromptKeyText;
                }
                Child(item, "Prompt/Text/Title").GetComponent<TMP_Text>().text = action;
                Child(item, "Prompt/Text/Note").GetComponent<TMP_Text>().text = detail;
                Child(item, "Prompt/Text/Note").gameObject.SetActive(detail.Length > 0);
                var bites = Child(item, "Prompt/Text/Bites").GetComponent<HudBites>();
                if (total > 0) bites.Show(eaten, total, current); else bites.Hide();
                if (current > 0)
                {
                    Child(item, "Prompt/Key/Magnet").localScale = new Vector3(MagnetPressScale, MagnetPressScale, 1);
                    ((RectTransform)Child(item, "Prompt/Key/Magnet/Label")).anchoredPosition += new Vector2(0, -MagnetPressDrop);
                    var shade = (RectTransform)Child(item, "Prompt/Key/Magnet/Shadow");
                    shade.anchoredPosition += new Vector2(0, MagnetPressShadowLift);
                    shade.localScale = new Vector3(MagnetPressShadowScale.x, MagnetPressShadowScale.y, 1);
                }
            }
            Child(item, "Flashlight").GetComponent<ProjectSvinChoice>().Select(flashOn);
            foreach (var label in Child(item, "Flashlight/Fridge").GetComponentsInChildren<TMP_Text>(true))
                Literal(label, english ? label.text : Russian(label.text));
            Child(item, "Notification").gameObject.SetActive(toast != null);
            if (toast != null) Literal(Child(item, "Notification/Text").GetComponent<TMP_Text>(), english ? toast : Russian(toast));
        });
    }
}
