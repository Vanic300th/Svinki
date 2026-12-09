using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string GrandpaHudPath = "Assets/_Project/Prefabs/UI/GrandpaRoundHUD.prefab";
    const string FridgeHudStringsPath = "output/ui_tools/strings_fridge_hud.json";

    public static float HudScaleLeft = .74f, HudScaleCard = .62f, HudScaleBurrow = .82f;
    static readonly Color BarRed = Hex("#EF4A50"), BarTeal = Hex("#2BA391");

    static readonly (GrandpaMood mood, string frame, string dark, string light)[] Moods =
    {
        (GrandpaMood.Sleep, "#7586D2", "#34418A", "#C7D0FF"),
        (GrandpaMood.Calm, "#9ED9C3", "#1F8A7A", "#EFFCF6"),
        (GrandpaMood.Alert, "#F2B530", "#A06700", "#FFF4CF"),
        (GrandpaMood.Search, "#F08A24", "#A84A00", "#FFE6C8"),
        (GrandpaMood.Chase, "#E0362C", "#A3161D", "#FFC2B0"),
        (GrandpaMood.Rage, "#A8121B", "#850C13", "#FF8A3C"),
        (GrandpaMood.Carry, "#9B6BD6", "#5B3594", "#EFE3FF"),
        (GrandpaMood.Lost, "#9FB0C2", "#45596D", "#F1F5F9")
    };

    public static string FridgeHudStrings() => AddStrings(FridgeHudStringsPath);

    static RectTransform ClockFace(Transform root, out TMP_Text time, out RectTransform hand)
    {
        var clock = Node("Clock", root);
        Place(clock, TopLeft, TopLeft, 44, -36, 320, 94);
        clock.localScale = Vector3.one * HudScaleLeft;

        var plate = Node("Plate", clock);
        Place(plate, new Vector2(0, .5f), new Vector2(0, .5f), 66, 0, 200, 83);
        Group<VerticalLayoutGroup>(plate, 46, 28, 10, 10, 0, TextAnchor.MiddleLeft, false, false);
        plate.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        SoftShadow(plate, 18, 0, 8, .3f);
        Ignore(Plain(plate, "Body", fill, Cream, 24));
        var caption = Words(plate, "Label", "Time left", 15, FontRole.Strong, Wine);
        caption.fontStyle = FontStyles.UpperCase; caption.characterSpacing = 14;
        Size(caption, -1, 15);
        time = Words(plate, "Time", "8:36", 46, FontRole.Display, Cocoa, TextAlignmentOptions.MidlineLeft, false);
        Size(time, -1, 48);

        Mid(Sticker(clock, "Dial", Piece("Clock_Dial")), 47, 55, 160, 170);
        hand = Rounded(clock, "Hand", Cherry, 3).rectTransform;
        hand.anchorMin = hand.anchorMax = TopLeft; hand.pivot = new Vector2(.5f, 0);
        hand.anchoredPosition = new Vector2(47, -47); hand.sizeDelta = new Vector2(6, 32);
        Mid(Dot(clock, "Pin", Cocoa), 47, 47, 16, 16);
        return clock;
    }

    static RectTransform QuotaNote(Transform root, out TMP_Text title, out TMP_Text count, out TMP_Text total, out RectTransform fillBar, out Image fillImage)
    {
        var quota = Node("Quota", root);
        Place(quota, TopLeft, TopLeft, 44, -36 - 124 * HudScaleLeft, 340, 180);
        quota.localScale = Vector3.one * HudScaleLeft;

        var note = Node("Note", quota);
        Mid(note, 170, 90, 340, 180);
        Turned(note, -1.6f);
        Mid(Sticker(note, "Paper", Piece("Note_Quota")), 170, 101, 400, 250);
        title = At(Words(note, "Title", "Shopping list", 32, FontRole.Heading, Cherry), 58, 26, 230, 40);

        var row = Node("Count Row", note);
        At(row, 58, 88, 256, 64);
        Group<HorizontalLayoutGroup>(row, 0, 0, 0, 0, 8, TextAnchor.MiddleLeft, false, true);
        count = Words(row, "Count", "96", 64, FontRole.Display, Cocoa, TextAlignmentOptions.BaselineLeft, false);
        total = Words(row, "Total", "/ 180", 30, FontRole.Strong, Brown, TextAlignmentOptions.BaselineLeft, false);

        var bar = Node("Bar", note);
        At(bar, 58, 140, 256, 22);
        Plain(bar, "Track", Piece("Bar_Track"), Color.white).type = Image.Type.Sliced;
        fillImage = Plain(bar, "Fill", Piece("Bar_Fill"), BarRed);
        fillImage.type = Image.Type.Sliced;
        fillBar = fillImage.rectTransform;
        fillBar.anchorMax = new Vector2(.53f, 1);

        Magnet(note, "Cherry", 282, 0, 80, 10, .1f);
        return quota;
    }

    static Image Mark(Transform parent, string name, float x, float y, float fontSize, float cssDegrees, float delay, List<Graphic> marks)
    {
        float scale = fontSize / 60f;
        var holder = Node(name, parent);
        Mid(holder, x, y, 84 * scale, 104 * scale);
        Turned(holder, cssDegrees);
        Stretch(Sticker(holder, "Edge", Piece("Mark_Q_Edge")).rectTransform);
        var face = Sticker(holder, "Fill", Piece("Mark_Q_Fill"));
        Stretch(face.rectTransform);
        marks.Add(face);
        Bob(holder, 1.3f, delay);
        return face;
    }

    static void Bob(Component item, float duration, float delay) => Animate(item, new Spec
    {
        duration = duration, delay = delay, easing = Named(ProjectSvinEase.EaseInOut), move = new[] { 0, 0, 0f, .5f, 0, 8, 1, 0, 0 }
    });

    static GameObject Zzz(Transform parent)
    {
        var group = Stretch(Node("Zzz", parent));
        var letters = new[] { (145f, 9f, 26f, 0f), (167f, 31.5f, 33f, .8f), (195.5f, 59f, 42f, 1.6f) };
        int index = 0;
        foreach (var (x, y, size, delay) in letters)
        {
            float scale = size / 42f;
            var letter = Sticker(group, "Z" + ++index, Piece("Mark_Z"));
            Mid(letter, x, -y, 64 * scale, 68 * scale);
            Animate(letter, new Spec
            {
                duration = 2.4f, delay = delay, fill = ProjectSvinFill.Backwards, easing = Named(ProjectSvinEase.EaseIn), rest = 0,
                move = new[] { 0, 0, 0f, 1, 26, 40 }, scale = new[] { 0, .6f, 1, 1.2f }, alpha = new[] { 0, 0, .25f, 1, 1, 0 }
            });
        }
        return group.gameObject;
    }

    static GameObject Waves(Transform parent)
    {
        var group = Stretch(Node("Waves", parent));
        var rings = new[] { ("S", 38f, 0f), ("M", 56f, .2f), ("L", 74f, .4f) };
        foreach (var (size, box, delay) in rings)
        {
            var wave = Sticker(group, "Wave " + size, Piece("Fx_Wave_" + size));
            Mid(wave, 160, -20, box, box);
            Animate(wave, new Spec
            {
                duration = 1.2f, delay = delay, fill = ProjectSvinFill.Backwards, easing = Named(ProjectSvinEase.EaseOut), rest = 0,
                scale = new[] { 0, .7f, 1, 1.2f }, alpha = new[] { 0, 0, .35f, 1, 1, 0 }
            });
        }
        return group.gameObject;
    }

    static GameObject Steam(Transform parent)
    {
        var group = Stretch(Node("Steam", parent));
        var puffs = new[] { (23f, 85f, 1f, 0f), (155f, 85f, 1f, .35f), (81f, 105f, .765f, .7f) };
        int index = 0;
        foreach (var (x, y, scale, delay) in puffs)
        {
            var puff = Sticker(group, "Puff " + ++index, Piece("Fx_Steam"));
            Mid(puff, x - 1 * scale, -(y + 7 * scale), 80 * scale, 72 * scale);
            Animate(puff, new Spec
            {
                duration = 1.1f, delay = delay, fill = ProjectSvinFill.Backwards, easing = Named(ProjectSvinEase.EaseOut), rest = 0,
                move = new[] { 0, 0, -12f, 1, 0, 30 }, scale = new[] { 0, .5f, 1, 1.3f }, alpha = new[] { 0, 0, .3f, .95f, 1, 0 }
            });
        }
        return group.gameObject;
    }

    static Image Pulse(Image item, float duration, float peak)
    {
        Animate(item, new Spec { duration = duration, easing = Named(ProjectSvinEase.EaseInOut), scale = new[] { 0, 1, .5f, peak, 1, 1 } });
        return item;
    }

    static GameObject Rescue(Transform card, out PigPortrait face)
    {
        var sos = Node("SOS", card);
        Ignore(sos);
        Place(sos, TopRight, TopRight, 32, 42, 86, 112);
        var badge = Stretch(Node("Badge", sos));
        badge.pivot = new Vector2(.5f, .567f);
        Animate(badge, new Spec { duration = .9f, easing = Named(ProjectSvinEase.EaseInOut), scale = new[] { 0, 1, .5f, 1.08f, 1, 1 } });
        Mid(Sticker(badge, "Shadow", glow, new Color(0, 0, 0, .55f)), 43, 51, 118, 118);
        Mid(Dot(badge, "Red Ring", Cherry), 43, 43, 86, 86);
        Mid(Dot(badge, "Cream Ring", Cream), 43, 43, 78, 78);
        var disc = Dot(badge, "Face", Hex("#F6E7CD"));
        Mid(disc, 43, 43, 70, 70);
        disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var placeholder = Sticker(disc.transform, "Placeholder", Piece("Magnet_Pig"));
        Mid(placeholder, 35, 38, 74, 79);
        var picture = Stretch(Node("Picture", disc.transform)).gameObject.AddComponent<RawImage>();
        picture.raycastTarget = false; picture.enabled = false;
        face = disc.gameObject.AddComponent<PigPortrait>();
        Set(face, "picture", picture); Set(face, "placeholder", placeholder.gameObject);

        var tag = Node("Tag", badge);
        Mid(tag, 43, 77.5f, 60, 23);
        Band(tag, "Ring", Cream, 9, 3);
        Ignore(Plain(tag, "Body", fill, Cherry, 9));
        var label = Words(tag, "Label", "SOS", 16, FontRole.Display, Cream, TextAlignmentOptions.Center, false);
        label.characterSpacing = 10;
        Stretch(label.rectTransform, 0, 1, 0, 0);
        return sos.gameObject;
    }

    static RectTransform Card(Transform root, out GrandpaCard card)
    {
        var holder = Node("Grandpa", root);
        Place(holder, new Vector2(.5f, 1), new Vector2(.5f, 1), 0, -22, 900, 260);
        holder.localScale = Vector3.one * HudScaleCard;

        var body = Node("Card", holder);
        Place(body, new Vector2(.5f, 1), Center, 0, -96 - 59, 580, 118);
        Group<HorizontalLayoutGroup>(body, 0, 0, 0, 0, 0, TextAnchor.MiddleLeft, false, true);
        body.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        var cardIn = Animate(body, new Spec { duration = .5f, repeats = 1, easing = Curve(.3f, 1.5f, .5f, 1), scale = new[] { 0, .9f, .55f, 1.04f, 1, 1 } });

        SoftShadow(body, 34, 0, 18, .45f);
        var frame = Band(body, "Frame", Mint, 30, 16);
        Band(body, "Steel", Steel, 30, 9);
        Band(body, "Chrome", Chrome, 30, 6);
        Band(body, "Highlight", Color.white, 30, 0);
        var face = Band(body, "Body", Enamel, 30, 0);
        face.rectTransform.offsetMax = new Vector2(0, -3);
        EnamelFace(face, "White", 460, new Color(Enamel.r, Enamel.g, Enamel.b, .74f));

        var window = Node("Window", body);
        Size(window, 178, 118, 0);
        var shake = Stretch(Node("Shake", window));
        var shaking = Animate(shake, new Spec
        {
            duration = .32f, move = new[] { 0, 0, 0f, .25f, -2, -1, .5f, 2, 1, .75f, -1, 1, 1, 0, 0 },
            turn = new[] { 0, 0, .25f, .8f, .5f, -.4f, .75f, -.6f, 1, 0 }
        });
        shaking.enabled = false;

        var clip = Stretch(Node("Clip", shake));
        clip.gameObject.AddComponent<RectMask2D>();
        var round = Plain(clip, "Round", fill, Color.white, 30);
        round.rectTransform.offsetMax = new Vector2(40, 0);
        round.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var picture = Stretch(Node("Picture", round.transform));
        picture.offsetMax = new Vector2(-40, 0);
        var backdrop = Plain(picture, "Backdrop", null, Mint);
        var light = Mid(Sticker(picture, "Glow", glow, Hex("#EFFCF6")), 89, 96.8f, 250, 250);
        var rays = Turned(Mid(Sticker(picture, "Rays", Piece("Card_Rays"), new Color(1, 1, 1, .2f)), 89, 83, 420, 420), 0);
        Set(rays.gameObject.AddComponent<ProjectSvinSpin>(), "secondsPerTurn", 40f);
        var raysFast = Mid(Sticker(picture, "Rays Fast", Piece("Card_Rays"), new Color(1, 1, 1, .2f)), 89, 83, 420, 420);
        Set(raysFast.gameObject.AddComponent<ProjectSvinSpin>(), "secondsPerTurn", 6f);
        var night = Stretch(Sticker(picture, "Night", Piece("Card_Night")).rectTransform);
        var fire = Stretch(Sticker(picture, "Fire", Piece("Card_Fire")).rectTransform);
        var speed = Mid(Sticker(picture, "Speed", Piece("Card_Speed"), new Color(1, 1, 1, .3f)), 170, 59, 340, 118);
        Animate(speed, new Spec { duration = .5f, move = new[] { 0, 0, 0f, 1, -84, 0 } });
        var flames = Foot(Sticker(picture, "Flames", Piece("Card_Flames")), 89, 124, 214, 58);
        Animate(flames, new Spec { duration = .5f, alternate = true, easing = Named(ProjectSvinEase.EaseInOut), scale = new[] { 0, .9f, 1, 1.08f } });
        var inside = Foot(Sticker(picture, "Face", GrandpaFace(GrandpaMood.Calm)), 89, 132, 236, 236);
        var insideIn = FaceIn(inside);
        At(Plain(picture, "Edge", null, new Color(0, 0, 0, .1f)), 175, 0, 3, 118);

        var above = Node("Above", shake);
        At(above, -40, -132, 258, 132);
        var soft = above.gameObject.AddComponent<RectMask2D>();
        soft.padding = new Vector4(10, 0, 10, 0); soft.softness = new Vector2Int(30, 0);
        var outside = Foot(Sticker(above, "Face", GrandpaFace(GrandpaMood.Calm)), 129, 264, 236, 236);
        var outsideIn = FaceIn(outside);

        var fx = Stretch(Node("Effects", shake));
        var marks = new List<Graphic>();
        var zzz = Zzz(fx);
        var waves = Waves(fx);
        var alertMark = Mark(fx, "Mark Alert", 7, -58, 60, -12, 0, marks).transform.parent.gameObject;
        var searchMark = Mark(fx, "Mark Search", 167, -70, 60, 12, 0, marks).transform.parent.gameObject;
        var searchMark2 = Mark(fx, "Mark Search 2", -3, -54, 44, -16, .45f, marks).transform.parent.gameObject;
        var lostMark = Mark(fx, "Mark Lost", 167, -70, 60, 12, 0, marks).transform.parent.gameObject;
        var bang = Turned(Mid(Sticker(fx, "Bang", Piece("Mark_Bang")), 164, -65, 84, 116), 12);
        Bob(bang, .5f, 0);
        var steam = Steam(fx);
        var vein = Pulse(Mid(Sticker(fx, "Vein", Piece("Fx_Vein")), 176, -66, 48, 48), .5f, 1.18f);

        var text = Node("Text", body);
        var textGroup = Group<VerticalLayoutGroup>(text, 28, 36, 0, 4, 9, TextAnchor.MiddleLeft, false, false);
        Ensure<LayoutElement>(text).minWidth = 402;
        var title = Words(text, "Title", "Grandpa is wandering", 48, FontRole.Heading, Teal);
        Size(title, -1, 48);
        var hint = Words(text, "Hint", "Stay out of his sight", 24, FontRole.Strong, Brown);
        Size(hint, -1, 27.6f);
        var textIn = Animate(text, new Spec { duration = .45f, repeats = 1, easing = Curve(.2f, .9f, .3f, 1.2f), alpha = new[] { 0, 0, 1, 1f } });
        var spacer = Node("SOS Space", body);
        Size(spacer, 38, -1, 0);
        var sos = Rescue(body, out var rescueFace);

        card = holder.gameObject.AddComponent<GrandpaCard>();
        Set(card, "frame", frame); Set(card, "backdrop", backdrop); Set(card, "glow", light);
        Set(card, "marks", marks.Cast<Object>().ToArray());
        Set(card, "faceInside", inside); Set(card, "faceAbove", outside);
        Set(card, "title", title); Set(card, "hint", hint);
        Set(card, "rescue", sos); Set(card, "rescueFace", rescueFace);
        Set(card, "changeMotions", new Object[] { cardIn, insideIn, outsideIn, textIn });

        var parts = new Dictionary<GrandpaMood, GameObject[]>
        {
            { GrandpaMood.Sleep, new[] { night.gameObject, zzz } },
            { GrandpaMood.Calm, new[] { rays.gameObject } },
            { GrandpaMood.Alert, new[] { rays.gameObject, waves, alertMark } },
            { GrandpaMood.Search, new[] { rays.gameObject, searchMark, searchMark2 } },
            { GrandpaMood.Chase, new[] { raysFast.gameObject, speed.gameObject, bang.gameObject } },
            { GrandpaMood.Rage, new[] { fire.gameObject, raysFast.gameObject, flames.gameObject, steam, vein.gameObject } },
            { GrandpaMood.Carry, new[] { rays.gameObject, spacer.gameObject } },
            { GrandpaMood.Lost, new[] { lostMark } }
        };
        var data = new SerializedObject(card);
        var looks = data.FindProperty("looks");
        looks.arraySize = Moods.Length;
        for (int i = 0; i < Moods.Length; i++)
        {
            var (mood, frameHex, darkHex, lightHex) = Moods[i];
            var look = looks.GetArrayElementAtIndex(i);
            look.FindPropertyRelative("mood").enumValueIndex = (int)mood;
            look.FindPropertyRelative("face").objectReferenceValue = GrandpaFace(mood);
            look.FindPropertyRelative("frame").colorValue = Hex(frameHex);
            look.FindPropertyRelative("dark").colorValue = Hex(darkHex);
            look.FindPropertyRelative("light").colorValue = Hex(lightHex);
            var list = look.FindPropertyRelative("parts");
            list.arraySize = parts[mood].Length;
            for (int j = 0; j < parts[mood].Length; j++) list.GetArrayElementAtIndex(j).objectReferenceValue = parts[mood][j];
            var effects = look.FindPropertyRelative("effects");
            effects.arraySize = mood == GrandpaMood.Rage ? 1 : 0;
            if (mood == GrandpaMood.Rage) effects.GetArrayElementAtIndex(0).objectReferenceValue = shaking;
        }
        data.ApplyModifiedPropertiesWithoutUndo();

        foreach (var part in parts.Values.SelectMany(p => p).Distinct()) part.SetActive(parts[GrandpaMood.Calm].Contains(part));
        sos.SetActive(false);
        return holder;
    }

    static ProjectSvinMotion FaceIn(Component face) => Animate(face, new Spec
    {
        duration = .6f, repeats = 1, easing = Curve(.3f, 1.5f, .5f, 1),
        move = new[] { 0, 0, -46f, .6f, 0, 6, 1, 0, 0 }, scale = new[] { 0, .88f, .6f, 1.03f, 1, 1 }
    });

    static RectTransform Notice(Transform parent, string name, string source, Color ink, float size, Color? lip, out TMP_Text label)
    {
        var pill = Node(name, parent);
        Group<HorizontalLayoutGroup>(pill, 20, 20, 10, 10, 0, TextAnchor.MiddleCenter, false, false);
        SoftShadow(pill, 20, 0, 10, .25f);
        if (lip.HasValue) Band(pill, "Lip", lip.Value, 12, 0, 6);
        Ignore(Plain(pill, "Body", fill, Cream, 12));
        label = Words(pill, "Label", source, size, FontRole.Strong, ink, TextAlignmentOptions.Center, source.Length > 0);
        return pill;
    }

    static RectTransform BurrowBanner(Transform root, out TMP_Text hint)
    {
        var burrow = Node("Burrow", root);
        Place(burrow, new Vector2(.5f, 1), new Vector2(.5f, 1), 0, -186, 900, 200);
        burrow.localScale = Vector3.one * HudScaleBurrow;

        var banner = Node("Banner", burrow);
        Place(banner, new Vector2(.5f, 1), new Vector2(.5f, 1), 0, 0, 700, 150);
        Group<VerticalLayoutGroup>(banner, 36, 36, 14, 16, 10, TextAnchor.UpperCenter, false, false);
        var fit = banner.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Animate(banner, new Spec { duration = .6f, repeats = 1, easing = Curve(.2f, .9f, .3f, 1.3f), move = new[] { 0, 0, 40f }, alpha = new[] { 0, 0f } });

        SoftShadow(banner, 30, 0, 16, .4f);
        Band(banner, "Steel", Steel, 26, 9);
        Band(banner, "Chrome", Chrome, 26, 6);
        var body = Band(banner, "Body", Hex("#1E6E58"), 26, 0);
        EnamelFace(body, "Green", 400, Color.clear);

        var title = Words(banner, "Title", "Burrow open — everyone to the burrow", 52, FontRole.Heading, Color.white, TextAlignmentOptions.Center);
        Typeface(title, lobster, Preset(lobster, "Teal Drop"));
        Size(title, -1, 54.6f);
        Notice(banner, "Sub", "", Cocoa, 24, Hex("#9E1B22", .25f), out hint);
        hint.text = "At the burrow: 1 of 4";
        return burrow;
    }

    static RectTransform HiddenHeading(Transform root)
    {
        var hidden = Node("Hidden", root);
        Place(hidden, new Vector2(.5f, 0), new Vector2(.5f, 0), 0, 190, 900, 160);
        var stack = Node("Stack", hidden);
        Place(stack, new Vector2(.5f, 0), new Vector2(.5f, 0), 0, 0, 600, 160);
        Group<VerticalLayoutGroup>(stack, 0, 0, 0, 0, 10, TextAnchor.LowerCenter, false, false);
        var fit = stack.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Animate(stack, new Spec { duration = .5f, repeats = 1, easing = Named(ProjectSvinEase.Ease), move = new[] { 0, 0, -30f }, scale = new[] { 0, .97f }, alpha = new[] { 0, 0f } });
        var title = Words(stack, "Title", "You are hidden", 80, FontRole.Heading, Cream, TextAlignmentOptions.Center);
        Typeface(title, lobster, Preset(lobster, "Wine Drop"));
        Size(title, -1, 84);
        Notice(stack, "Sub", "Stay quiet while grandpa is near", Cocoa, 24, Hex("#9E1B22", .25f), out _);
        return hidden;
    }

    public static string BuildGrandpaHud()
    {
        var log = new StringBuilder();
        PrepareFridge();
        var contents = PrefabUtility.LoadPrefabContents(GrandpaHudPath);
        try
        {
            var root = contents.transform;
            ClearChildren(root, "Clock", "Quota", "Grandpa", "Burrow", "Hidden");
            Ensure<ProjectSvinThemeScope>(root).theme = fridge;
            Set(Ensure<ProjectSvinSceneTheme>(root), "theme", fridge);
            contents.GetComponent<CanvasScaler>().matchWidthOrHeight = 1;

            var clock = ClockFace(root, out var time, out var hand);
            var quota = QuotaNote(root, out var quotaTitle, out var count, out var total, out var fillBar, out var fillImage);
            var grandpa = Card(root, out var card);
            var burrow = BurrowBanner(root, out var burrowHint);
            var hidden = HiddenHeading(root);
            var results = root.Find("Results");
            if (results != null) results.SetAsLastSibling();

            var hud = contents.GetComponent<GrandpaRoundHud>();
            Set(hud, "clockRoot", clock.gameObject); Set(hud, "clockTime", time); Set(hud, "clockHand", hand);
            Set(hud, "grandpaRoot", grandpa.gameObject); Set(hud, "card", card);
            Set(hud, "quotaRoot", quota.gameObject); Set(hud, "quotaTitle", quotaTitle); Set(hud, "quotaCount", count); Set(hud, "quotaTotal", total);
            Set(hud, "quotaFill", fillBar); Set(hud, "quotaFillImage", fillImage);
            Set(hud, "burrowRoot", burrow.gameObject); Set(hud, "burrowHint", burrowHint);
            Set(hud, "hiddenRoot", hidden.gameObject);
            Configure(hud, data =>
            {
                Prop(data, "fillingColor").colorValue = BarRed;
                Prop(data, "metColor").colorValue = BarTeal;
            });
            Settle(contents);
            RecordAll(contents);
            Empty(hud, log);
            Empty(card, log);
            PrefabUtility.SaveAsPrefabAsset(contents, GrandpaHudPath);
            log.AppendLine("grandpa round hud built");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    static void Literal(TMP_Text label, string text)
    {
        foreach (var binding in label.GetComponents<GameLocalizedText>()) Object.DestroyImmediate(binding);
        foreach (var binding in label.GetComponents<UnityEngine.Localization.Components.LocalizeStringEvent>()) Object.DestroyImmediate(binding);
        label.text = text;
    }

    public static string ShotGrandpaHud(string output, string background, bool english, int mood, string title, string hint,
        bool caught, bool burrow, bool hidden, int eaten, int quota, string time)
    {
        return ShotOverlay(GrandpaHudPath, 1920, 1080, output, background, english, hud =>
        {
            hud.GetComponent<GrandpaRoundHud>().enabled = false;
            foreach (var part in hud.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 5;
            Child(hud, "Results").gameObject.SetActive(false);
            Child(hud, "Burrow").gameObject.SetActive(burrow);
            Child(hud, "Hidden").gameObject.SetActive(hidden);
            var card = hud.GetComponentInChildren<GrandpaCard>(true);
            card.Show((GrandpaMood)mood, title, hint, null);
            Child(hud, "Grandpa/Card/SOS").gameObject.SetActive(caught);
            Literal(Child(hud, "Grandpa/Card/Text/Title").GetComponent<TMP_Text>(), english ? title : Russian(title));
            Literal(Child(hud, "Grandpa/Card/Text/Hint").GetComponent<TMP_Text>(), english ? hint : Russian(hint));
            foreach (var group in Child(hud, "Grandpa/Card/Window/Shake/Effects").GetComponentsInChildren<CanvasGroup>(true))
                if (group.alpha < .01f) group.alpha = .9f;
            Literal(Child(hud, "Clock/Plate/Time").GetComponent<TMP_Text>(), time);
            Child(hud, "Clock/Hand").localEulerAngles = new Vector3(0, 0, 216);
            Literal(Child(hud, "Quota/Note/Count Row/Count").GetComponent<TMP_Text>(), eaten.ToString());
            Literal(Child(hud, "Quota/Note/Count Row/Total").GetComponent<TMP_Text>(), "/ " + quota);
            var fillBar = (RectTransform)Child(hud, "Quota/Note/Bar/Fill");
            fillBar.anchorMax = new Vector2(Mathf.Clamp01(eaten / (float)quota), 1);
            fillBar.offsetMin = fillBar.offsetMax = Vector2.zero;
            bool met = eaten >= quota;
            fillBar.GetComponent<Image>().color = met ? BarTeal : BarRed;
            var quotaTitle = Child(hud, "Quota/Note/Title").GetComponent<TMP_Text>();
            Literal(quotaTitle, english ? (met ? "Quota met!" : "Shopping list") : Russian(met ? "Quota met!" : "Shopping list"));
            string burrowText = "At the burrow: 1 of 4";
            Literal(Child(hud, "Burrow/Banner/Sub/Label").GetComponent<TMP_Text>(), english ? burrowText : Russian(burrowText));
        });
    }
}
