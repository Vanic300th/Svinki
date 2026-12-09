using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string CaptureHudPath = "Assets/_Project/Prefabs/UI/GrandpaCaptureHUD.prefab";
    const string FridgeCaptureStringsPath = "output/ui_tools/strings_fridge_capture.json";

    public static float CaptiveTop = 46, CaptiveTitleSize = 80, CaptiveTitleLine = 84, CaptiveTimerSize = 92, CaptiveCountSize = 22;
    public static Vector4 CaptiveGlowReach = new Vector4(50, 26, 50, 26);
    public static float EscapeBottom = 150, EscapeWidth = 1320, EscapeRadius = 38, EscapeTitleWidth = 300, EscapeGap = 36;
    public static float FlashRaise = 35;
    public static float SoftDropAlpha = .55f, SoftDropOffset = .45f, SoftDropSoftness = .9f, SoftDropDilate = .1f;
    public static int ArrowPips = 6;
    static readonly Color CaptiveGlow = Hex("#FF5A28", .16f), PipOff = Hex("#E7D6B4"), KeyLip = Hex("#D4BC92"), Gold = Hex("#F2B530"),
        HitGreen = Hex("#7DFFB0"), MissRed = Hex("#FF8A7A"), LastRed = Hex("#FF7A7A"), WarmShade = new Color(120 / 255f, 80 / 255f, 40 / 255f, .12f);

    public static string FridgeCaptureStrings() => AddStrings(FridgeCaptureStringsPath);

    static Material SoftDrop(TMP_FontAsset font) => TextPreset(font, "Soft Drop", material =>
    {
        material.DisableKeyword("OUTLINE_ON");
        material.EnableKeyword("UNDERLAY_ON");
        material.SetFloat("_FaceDilate", 0);
        material.SetColor("_UnderlayColor", new Color(0, 0, 0, SoftDropAlpha));
        material.SetFloat("_UnderlayOffsetX", 0);
        material.SetFloat("_UnderlayOffsetY", -SoftDropOffset);
        material.SetFloat("_UnderlayDilate", SoftDropDilate);
        material.SetFloat("_UnderlaySoftness", SoftDropSoftness);
    });

    static Image Groove(Transform parent, string name, float radius)
    {
        var image = Plain(parent, name, Piece("Groove"), Color.white);
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 29f / radius;
        return image;
    }

    static RectTransform Meter(Transform parent, string name, float height, out RectTransform fillBar)
    {
        var meter = Node(name, parent);
        Size(meter, -1, height, 1);
        var groove = Groove(meter, "Groove", height * .5f);
        groove.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        fillBar = Stretch(Node("Fill", groove.transform));
        Plain(fillBar, "Gold", null, Gold);
        Fade(Plain(fillBar, "Cherry", null, Cherry), true, 0, 1);
        fillBar.anchorMax = new Vector2(.4f, 1);
        return meter;
    }

    static RectTransform Keycap(Transform parent, string name, string text, float width, float height, bool translated, out Image face, out ProjectSvinHoverGroup press)
    {
        var key = Node(name, parent);
        Size(key, width, height);
        press = Ensure<ProjectSvinHoverGroup>(key);
        var shade = SoftShadow(key, 18, 0, 12, .25f);
        OnHover(shade, new PoseSpec { group = press, duration = .08f, offset = new Vector2(0, 5), hoverScale = new Vector2(.96f, .92f) });
        Band(key, "Lip", KeyLip, 14, 0, 7);
        var top = Stretch(Node("Face", key));
        Ignore(top);
        face = Plain(top, "Body", fill, Cream, 14);
        var label = Words(top, "Label", text, 34, FontRole.Strong, Wine, TextAlignmentOptions.Center, translated);
        Stretch(label.rectTransform, 12, 0, 12, 0);
        OnHover(top, new PoseSpec { group = press, duration = .08f, offset = new Vector2(0, -5) });
        return key;
    }

    static RectTransform HitButton(Transform parent, out ProjectSvinHoverGroup press)
    {
        var button = Node("Space Button", parent);
        Size(button, 260, 74);
        press = Ensure<ProjectSvinHoverGroup>(button);
        SoftShadow(button, 22, 0, 12, .3f);
        Band(button, "Lip", Wine, 18, 0, 5);
        var top = Stretch(Node("Face", button));
        Ignore(top);
        Plain(top, "Body", fill, Cherry, 18);
        Stretch(Plain(top, "Ring", fill, Hex("#FFF3DA", .6f), 15).rectTransform, 3, 3, 3, 3);
        Stretch(Plain(top, "Inner", fill, Cherry, 13).rectTransform, 5, 5, 5, 5);
        var label = Words(top, "Label", "Space", 27, FontRole.Strong, Cream, TextAlignmentOptions.Center);
        Stretch(label.rectTransform, 20, 0, 20, 0);
        OnHover(top, new PoseSpec { group = press, duration = .1f, offset = new Vector2(0, -3), hoverScale = new Vector2(.98f, .98f) });
        return button;
    }

    static RectTransform PipRow(Transform parent, out HudBites view)
    {
        var row = Node("Pips", parent);
        Group<HorizontalLayoutGroup>(row, 0, 0, 0, 0, 16, TextAnchor.MiddleCenter, false, false);
        var roots = new GameObject[ArrowPips];
        var lit = new GameObject[ArrowPips];
        for (int i = 0; i < ArrowPips; i++)
        {
            var pip = Node("Pip " + (i + 1), row);
            Size(pip, 32, 32);
            Stretch(Dot(pip, "Off", PipOff).rectTransform);
            var on = Dot(pip, "On", Cherry);
            Stretch(on.rectTransform);
            on.transform.localScale = new Vector3(1.2f, 1.2f, 1);
            Animate(on, new Spec { duration = .25f, repeats = 1, easing = Curve(.3f, 1.6f, .5f, 1), scale = new[] { 0, .5f, 1, 1 } });
            on.gameObject.SetActive(i < 1);
            roots[i] = pip.gameObject;
            lit[i] = on.gameObject;
            pip.gameObject.SetActive(i < 4);
        }
        view = row.gameObject.AddComponent<HudBites>();
        Configure(view, data =>
        {
            var list = Prop(data, "pips");
            list.arraySize = ArrowPips;
            for (int i = 0; i < ArrowPips; i++)
            {
                var pip = list.GetArrayElementAtIndex(i);
                pip.FindPropertyRelative("root").objectReferenceValue = roots[i];
                pip.FindPropertyRelative("fill").objectReferenceValue = null;
                pip.FindPropertyRelative("eaten").objectReferenceValue = lit[i];
            }
        });
        return row;
    }

    static RectTransform ArrowGame(Transform parent, out RectTransform zone, out RectTransform needle, out HudBites pips, out ProjectSvinHoverGroup press)
    {
        var game = Node("Arrow", parent);
        Size(game, -1, -1, 1);
        Group<HorizontalLayoutGroup>(game, 0, 0, 0, 0, EscapeGap, TextAnchor.MiddleLeft, false, false);
        var column = Node("Column", game);
        Size(column, -1, -1, 1);
        Group<VerticalLayoutGroup>(column, 0, 0, 0, 0, 14, TextAnchor.UpperCenter, true, false);
        var track = Node("Track", column);
        Size(track, -1, 58);
        var groove = Groove(track, "Groove", 29);
        groove.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        zone = Plain(groove.transform, "Zone", null, Mint).rectTransform;
        zone.anchorMin = new Vector2(.56f, 0);
        zone.anchorMax = new Vector2(.72f, 1);
        zone.offsetMin = zone.offsetMax = Vector2.zero;
        needle = Node("Needle", groove.transform);
        Place(needle, new Vector2(.31f, .5f), Center, 0, 0, 12, 48);
        Band(needle, "Ring", new Color(1, 1, 1, .7f), 6, 3);
        Plain(needle, "Body", fill, Cherry, 6);
        PipRow(column, out pips);
        HitButton(game, out press);
        return game;
    }

    static RectTransform MashGame(Transform parent, out RectTransform fillBar, out ProjectSvinHoverGroup press)
    {
        var game = Node("Mash", parent);
        Size(game, -1, -1, 1);
        Group<HorizontalLayoutGroup>(game, 0, (int)EscapeGap, 0, 0, 28, TextAnchor.MiddleLeft, false, false);
        Meter(game, "Meter", 46, out fillBar);
        Keycap(game, "Key", "Space", 170, 86, true, out _, out press);
        return game;
    }

    static RectTransform RockGame(Transform parent, out RectTransform swing, out RectTransform fillBar, out Image left, out Image right,
        out ProjectSvinHoverGroup leftPress, out ProjectSvinHoverGroup rightPress)
    {
        var game = Node("Rock", parent);
        Size(game, -1, -1, 1);
        Group<VerticalLayoutGroup>(game, 0, (int)EscapeGap, 0, 0, 20, TextAnchor.UpperCenter, true, false);
        var row = Node("Row", game);
        Group<HorizontalLayoutGroup>(row, 0, 0, 0, 0, 20, TextAnchor.MiddleCenter, false, false);
        Keycap(row, "A", "A", 76, 76, false, out left, out leftPress);
        var area = Node("Swing", row);
        Size(area, -1, 170, 1);
        swing = Node("Pig", area);
        Place(swing, new Vector2(.5f, 1), new Vector2(.5f, 168f / 184), 0, 0, 160, 184);
        Stretch(Sticker(swing, "Picture", Piece("Pig_Hanging")).rectTransform);
        Keycap(row, "D", "D", 76, 76, false, out right, out rightPress);
        Meter(game, "Meter", 20, out fillBar);
        return game;
    }

    static RectTransform EscapePanel(Transform root, out TMP_Text hint)
    {
        var panel = Node("Breaking free", root);
        Place(panel, new Vector2(.5f, 0), new Vector2(.5f, 0), 0, EscapeBottom, EscapeWidth, 160);
        Group<HorizontalLayoutGroup>(panel, 44, 40, 26, 26, EscapeGap, TextAnchor.MiddleLeft, false, false);
        panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Animate(panel, new Spec { duration = .55f, repeats = 1, easing = Curve(.2f, .9f, .3f, 1.15f), move = new[] { 0, 0, -30f }, scale = new[] { 0, .97f }, alpha = new[] { 0, 0f } });

        SoftShadow(panel, 56, 0, 28, .5f);
        Band(panel, "Steel", HudSteel, EscapeRadius, 10);
        Band(panel, "Chrome", Chrome, EscapeRadius, 7);
        var body = Band(panel, "Body", Color.white, EscapeRadius, 0);
        var enamel = EnamelFace(body, "White", 460, Hex("#FBF6EC", .74f));
        Stretch(enamel.rectTransform, 0, 0, 0, 3);
        Stretch((RectTransform)body.transform.Find("Veil"), 0, 0, 0, 3);
        var warm = Plain(body.transform, "Warm", null, WarmShade);
        warm.rectTransform.anchorMax = new Vector2(1, 0);
        warm.rectTransform.offsetMax = new Vector2(0, 40);
        Fade(warm, false, 0, 1);

        var column = Node("Title", panel);
        Size(column, EscapeTitleWidth, -1, 0);
        Group<VerticalLayoutGroup>(column, 0, 0, 0, 0, 6, TextAnchor.MiddleLeft, true, false);
        var title = Words(column, "Label", "Break free!", 58, FontRole.Heading, Cherry);
        Typeface(title, lobster);
        title.enableAutoSizing = true;
        title.fontSizeMin = 40;
        title.fontSizeMax = 58;
        Size(title, -1, 58);
        title.margin = new Vector4(0, -9, 0, -9);
        hint = Words(column, "Hint", "", 24, FontRole.Body, Hex("#2A1714", .85f), TextAlignmentOptions.TopLeft, false);
        hint.textWrappingMode = TextWrappingModes.Normal;
        hint.text = "Stop the arrow in the zone — Space";
        return panel;
    }

    static TMP_Text FlashText(Transform root)
    {
        var anchor = Node("Flash", root);
        Place(anchor, new Vector2(.5f, 0), Center, 0, EscapeBottom + 180, 0, 0);
        var label = Words(anchor, "Text", "Got it!", 66, FontRole.Display, HitGreen, TextAlignmentOptions.Center, false);
        Typeface(label, rubikBlack, SoftDrop(rubikBlack));
        label.GetComponent<ProjectSvinElement>().preserveFontSize = true;
        Place(label.rectTransform, Center, Center, 0, FlashRaise, 800, 78);
        Animate(label, new Spec
        {
            duration = .7f, repeats = 1, rest = 0, easing = Named(ProjectSvinEase.EaseOut),
            move = new[] { 0, 0, -10f, .25f, 0, 0, .7f, 0, 6, 1, 0, 26 },
            scale = new[] { 0, .6f, .25f, 1.12f, .7f, 1, 1, .96f },
            alpha = new[] { 0, 0, .25f, 1, .7f, 1, 1, 0 }
        });
        label.gameObject.SetActive(false);
        return label;
    }

    static RectTransform CaptiveHeading(Transform root, out TMP_Text title, out TMP_Text hint, out GameObject clock, out TMP_Text timer, out TMP_Text count,
        out ProjectSvinMotion pulse, out GameObject rescue, out RectTransform rescueFill)
    {
        var top = Node("Captive", root);
        Place(top, new Vector2(.5f, 1), new Vector2(.5f, 1), 0, -CaptiveTop, 1400, 400);
        Group<VerticalLayoutGroup>(top, 0, 0, 0, 0, 20, TextAnchor.UpperCenter, false, false);
        top.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Animate(top, new Spec { duration = .5f, repeats = 1, easing = Named(ProjectSvinEase.Ease), move = new[] { 0, 0, 30f }, scale = new[] { 0, .97f }, alpha = new[] { 0, 0f } });

        var head = Node("Head", top);
        Group<VerticalLayoutGroup>(head, 0, 0, 0, 0, 10, TextAnchor.UpperCenter, false, false);
        var holder = Node("Title", head);
        Group<HorizontalLayoutGroup>(holder, 0, 0, 0, 0, 0, TextAnchor.MiddleCenter, false, false);
        var heat = Sticker(holder, "Glow", glow, CaptiveGlow);
        Ignore(heat);
        Stretch(heat.rectTransform, -CaptiveGlowReach.x, -CaptiveGlowReach.y, -CaptiveGlowReach.z, -CaptiveGlowReach.w);
        title = Words(holder, "Label", "", CaptiveTitleSize, FontRole.Heading, Cream, TextAlignmentOptions.Center, false);
        Typeface(title, lobster, Preset(lobster, "Wine Drop"));
        Size(title, -1, CaptiveTitleLine);
        title.text = "You are in the oven";
        Notice(head, "Hint", "", Cocoa, 24, Hex("#9E1B22", .25f), out hint);
        hint.text = "Friends can free you. Then the last countdown begins.";

        var clockNode = Node("Clock", top);
        Group<VerticalLayoutGroup>(clockNode, 0, 0, 0, 0, 4, TextAnchor.UpperCenter, false, false);
        timer = Words(clockNode, "Timer", "", CaptiveTimerSize, FontRole.Display, Color.white, TextAlignmentOptions.Center, false);
        Typeface(timer, rubikBlack, SoftDrop(rubikBlack));
        Size(timer, -1, CaptiveTimerSize);
        timer.text = "0:41";
        pulse = Animate(timer, new Spec { duration = 1, scale = new[] { 0, 1, .1f, 1.12f, 1, 1 } });
        pulse.enabled = false;
        var body = CribFont("Rubik-Medium SDF");
        count = Words(clockNode, "Count", "", CaptiveCountSize, FontRole.Body, new Color(1, 1, 1, .9f), TextAlignmentOptions.Center, false);
        Typeface(count, body, Need(Load<Material>(ShadowPath(body)), "body shadow"));
        count.fontStyle = FontStyles.UpperCase;
        count.characterSpacing = 12;
        Size(count, -1, 26);
        count.text = "Capture 1 of 3";

        var rescueNode = Node("Rescue", clockNode);
        Size(rescueNode, 360, 32);
        var bar = Stretch(Node("Bar", rescueNode), 0, 0, 0, 10);
        Plain(bar, "Track", Piece("Bar_Track"), Color.white).type = Image.Type.Sliced;
        var fillImage = Plain(bar, "Fill", Piece("Bar_Fill"), BarTeal);
        fillImage.type = Image.Type.Sliced;
        rescueFill = fillImage.rectTransform;
        rescueFill.anchorMax = new Vector2(.45f, 1);
        rescue = rescueNode.gameObject;
        rescue.SetActive(false);
        clock = clockNode.gameObject;
        return top;
    }

    static GameObject PepperBadge(Transform root)
    {
        var badge = Sticker(root, "Pepper", Piece("Pepper_Badge"));
        Place(badge.rectTransform, BottomRight, Center, -90, 75, 140, 150);
        Animate(badge, new Spec { duration = .5f, repeats = 1, easing = Curve(.3f, 1.5f, .5f, 1), scale = new[] { 0, .6f, 1, 1 }, alpha = new[] { 0, 0f } });
        return badge.gameObject;
    }

    static GameObject PepperButton(Transform root)
    {
        var button = Node("Pepper Throw", root);
        Place(button, new Vector2(.5f, 0), new Vector2(.5f, 0), 0, 34, 440, 84);
        Group<HorizontalLayoutGroup>(button, 22, 34, 0, 0, 14, TextAnchor.MiddleLeft, false, false);
        button.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        Animate(button, new Spec { duration = .45f, repeats = 1, easing = Curve(.2f, .9f, .3f, 1.3f), move = new[] { 0, 0, -30f }, alpha = new[] { 0, 0f } });
        ChromePlate(button, "Plate", 18, 5, 8, Cream, 24, 14, .4f);
        var tin = Node("Tin", button);
        Size(tin, 70, 70);
        Stretch(Sticker(tin, "Picture", Piece("Tin_Shadowed")).rectTransform, -17, -17, -17, -17);
        Words(button, "Label", "E — pepper in Grandpa's face!", 27, FontRole.Strong, Wine);
        return button.gameObject;
    }

    public static string BuildFridgeCapture()
    {
        var log = new StringBuilder();
        PrepareFridge();
        var contents = PrefabUtility.LoadPrefabContents(CaptureHudPath);
        try
        {
            var root = contents.transform;
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            var scope = Ensure<ProjectSvinThemeScope>(root);
            scope.theme = fridge;
            scope.followSceneTheme = false;

            var captive = CaptiveHeading(root, out var title, out var hint, out var clock, out var timer, out var count, out var pulse, out var rescue, out var rescueFill);
            var panel = EscapePanel(root, out var gameHint);
            var arrow = ArrowGame(panel, out var zone, out var needle, out var pips, out var hitPress);
            var mash = MashGame(panel, out var mashFill, out var mashPress);
            var rock = RockGame(panel, out var swing, out var rockFill, out var left, out var right, out var leftPress, out var rightPress);
            var flash = FlashText(root);
            var badge = PepperBadge(root);
            var throwButton = PepperButton(root);

            var hud = contents.GetComponent<CaptureHud>();
            Set(hud, "heldRoot", captive.gameObject); Set(hud, "heldTitle", title); Set(hud, "heldHint", hint);
            Set(hud, "timerRoot", clock); Set(hud, "heldTimer", timer); Set(hud, "captureCount", count); Set(hud, "lastCountdown", pulse);
            Set(hud, "rescueRoot", rescue); Set(hud, "rescueFill", rescueFill);
            Set(hud, "gameRoot", panel.gameObject); Set(hud, "gameHint", gameHint); Set(hud, "flash", flash);
            Set(hud, "arrowRoot", arrow.gameObject); Set(hud, "arrowZone", zone); Set(hud, "arrowMarker", needle); Set(hud, "arrowHits", pips);
            Set(hud, "mashRoot", mash.gameObject); Set(hud, "mashFill", mashFill);
            Set(hud, "rockRoot", rock.gameObject); Set(hud, "rockSwing", swing); Set(hud, "rockFill", rockFill);
            Set(hud, "rockLeft", left); Set(hud, "rockRight", right);
            Set(hud, "spaceKeys", new Object[] { hitPress, mashPress });
            Set(hud, "leftKey", leftPress); Set(hud, "rightKey", rightPress);
            Set(hud, "pepperRoot", badge); Set(hud, "pepperThrowRoot", throwButton);
            Configure(hud, data =>
            {
                Prop(data, "firstTimerColor").colorValue = Color.white;
                Prop(data, "secondTimerColor").colorValue = LastRed;
                Prop(data, "hitColor").colorValue = HitGreen;
                Prop(data, "missColor").colorValue = MissRed;
                Prop(data, "sideIdleColor").colorValue = Cream;
                Prop(data, "sideDueColor").colorValue = Gold;
            });

            mash.gameObject.SetActive(false);
            rock.gameObject.SetActive(false);
            Settle(contents);
            captive.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
            badge.SetActive(false);
            throwButton.SetActive(false);
            RecordAll(contents);
            Empty(hud, log);
            PrefabUtility.SaveAsPrefabAsset(contents, CaptureHudPath);
            log.AppendLine("fridge capture hud built");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    public static string FridgeSpectator()
    {
        var log = new StringBuilder();
        PrepareFridge();
        var contents = PrefabUtility.LoadPrefabContents(RoundHudPath);
        try
        {
            var crib = Need(Load<ProjectSvinTheme>(ThemePath), "crib theme");
            var banner = Child(contents, "Spectator Banner");
            ClearChildren(banner, "Plate");
            var plate = ChromePlate(banner, "Plate", 26, 4, 6, Cream, 24, 12, .35f);
            plate.SetSiblingIndex(Child(contents, "Spectator Banner/Label").GetSiblingIndex());
            var scope = Ensure<ProjectSvinThemeScope>(banner);
            scope.theme = crib;
            scope.followSceneTheme = true;
            var cribParts = new[] { "Lip", "Body", "Border", "Backing" };
            var parts = new System.Collections.Generic.List<GameObject>();
            foreach (string name in cribParts)
                if (banner.Find(name) is Transform part) parts.Add(part.gameObject);
            Variant(banner,
                new LookSpec { theme = crib, parts = parts.ToArray() },
                new LookSpec { theme = fridge, parts = new[] { plate.gameObject } });
            var restart = Child(contents, "Next Round");
            var restartScope = Ensure<ProjectSvinThemeScope>(restart);
            restartScope.theme = crib;
            restartScope.followSceneTheme = true;
            Settle(contents);
            RecordAll(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, RoundHudPath);
            log.AppendLine("fridge spectator saved");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    public static string ShotFridgeCapture(string output, string background, bool english, int game, int streak, float share, bool pepperThrow,
        bool rescued, bool last, bool executed, string title, string hint, string flashText)
    {
        return ShotOverlay(CaptureHudPath, 1920, 1080, output, background, english, hud =>
        {
            hud.GetComponent<CaptureHud>().enabled = false;
            foreach (var part in hud.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 5;
            string Say(string text) => english ? text : Russian(text);
            Child(hud, "Captive").gameObject.SetActive(true);
            foreach (var motion in hud.GetComponentsInChildren<ProjectSvinMotion>(true)) motion.enabled = false;
            Literal(Child(hud, "Captive/Head/Title/Label").GetComponent<TMP_Text>(), Say(title));
            Literal(Child(hud, "Captive/Head/Hint/Label").GetComponent<TMP_Text>(), Say(hint));
            Child(hud, "Captive/Clock").gameObject.SetActive(!executed);
            var timer = Child(hud, "Captive/Clock/Timer").GetComponent<TMP_Text>();
            Literal(timer, last ? "0:12" : "0:41");
            timer.color = last ? LastRed : Color.white;
            Literal(Child(hud, "Captive/Clock/Count").GetComponent<TMP_Text>(), Say("Capture " + (last ? 2 : 1) + " of 3"));
            Child(hud, "Captive/Clock/Rescue").gameObject.SetActive(rescued);
            var panel = Child(hud, "Breaking free");
            panel.gameObject.SetActive(game > 0 && !executed);
            Child(hud, "Breaking free/Arrow").gameObject.SetActive(game == 1);
            Child(hud, "Breaking free/Mash").gameObject.SetActive(game == 2);
            Child(hud, "Breaking free/Rock").gameObject.SetActive(game == 3);
            string gameText = game == 1 ? "Stop the arrow in the zone — Space" : game == 2 ? "Mash Space as fast as you can" : "Rock it: A and D in turn";
            Literal(Child(hud, "Breaking free/Title/Hint").GetComponent<TMP_Text>(), Say(gameText));
            Child(hud, "Breaking free/Arrow/Column/Pips").GetComponent<HudBites>().Show(streak, 4, 0);
            foreach (string path in new[] { "Breaking free/Mash/Meter/Groove/Fill", "Breaking free/Rock/Meter/Groove/Fill" })
            {
                var bar = (RectTransform)Child(hud, path);
                bar.anchorMax = new Vector2(share, 1);
                bar.offsetMin = bar.offsetMax = Vector2.zero;
            }
            Child(hud, "Pepper").gameObject.SetActive(!pepperThrow && !executed);
            Child(hud, "Pepper Throw").gameObject.SetActive(pepperThrow && !executed);
            Literal(Child(hud, "Pepper Throw/Label").GetComponent<TMP_Text>(), Say("E — pepper in Grandpa's face!"));
            var flash = Child(hud, "Flash/Text").GetComponent<TMP_Text>();
            flash.gameObject.SetActive(flashText != null && game > 0);
            if (flashText != null)
            {
                Literal(flash, Say(flashText));
                flash.color = flashText == "Miss!" ? MissRed : HitGreen;
                flash.GetComponent<CanvasGroup>().alpha = 1;
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)panel);
                var box = ((RectTransform)panel).rect;
                Child(hud, "Flash").position = panel.TransformPoint(new Vector3(box.center.x, box.yMax, 0));
            }
        });
    }
}
