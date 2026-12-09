using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string FridgeResultsStringsPath = "output/ui_tools/strings_fridge_results.json";
    const string FridgePhotos = FridgeArt + "/Photos";

    public static float ResultsTop = 56, ResultsWidth = 1200, ResultsRadius = 38, ResultsSide = 56, ResultsHeadTop = 38, ResultsFootBottom = 32;
    public static float ResultsTitle = 66, ResultsBarWidth = 780, ResultsBar = 28, PhotoWidth = 242, PhotoGap = 36, PhotoPicture = 236, PhotoHeight = 345, PhotoOverhang = 60, PhotoFace = 236, EatenDrop = 13;
    public static Color ResultsShade = new Color(.1f, .05f, .035f, .55f);

    static readonly float[] PhotoTilts = { -3, 2.2f, -1.6f, 2.8f, -2.4f, 1.8f };
    static readonly float[] StampTilts = { -12, 9, -7, 11, -9, 8 };
    static readonly float[] PlaceTilts = { 0, -9, 7, -6, 8, -7 };
    static readonly Vector2[] PhotoCrops = { new Vector2(.18f, .72f), new Vector2(.46f, .66f), new Vector2(.70f, .74f), new Vector2(.92f, .62f), new Vector2(.30f, .70f), new Vector2(.60f, .68f) };

    public static string FridgeResultsStrings() => AddStrings(FridgeResultsStringsPath);

    public static string ImportFridgePhotos()
    {
        var log = new StringBuilder();
        foreach (var path in Directory.GetFiles(FridgePhotos, "*.jpg"))
        {
            var unity = path.Replace('\\', '/');
            var importer = (TextureImporter)AssetImporter.GetAtPath(unity);
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            log.AppendLine("photo " + Path.GetFileName(unity));
        }
        return log.ToString();
    }

    static Texture Photo(string name) => Need(Load<Texture>(FridgePhotos + "/" + name + ".jpg"), name);

    static Rect Crop(Vector2 position)
    {
        float width = (PhotoWidth - 28) / ((PhotoWidth - 28) * 3.8f);
        float height = PhotoPicture / ((PhotoWidth - 28) * 3.8f * 1080f / 1920f);
        return new Rect((1 - width) * position.x, (1 - height) * (1 - position.y), width, height);
    }

    static RectTransform ResultsPanel(Transform root)
    {
        var panel = Node("Panel", root);
        Place(panel, new Vector2(.5f, 1), new Vector2(.5f, 1), 0, -ResultsTop, ResultsWidth, 0);
        Group<VerticalLayoutGroup>(panel, (int)ResultsSide, (int)ResultsSide, (int)ResultsHeadTop, (int)ResultsFootBottom, 0, TextAnchor.UpperCenter, false, false);
        panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Animate(panel, new Spec { duration = .55f, repeats = 1, fill = ProjectSvinFill.Backwards, easing = Curve(.2f, .9f, .3f, 1.15f), move = new[] { 0, 0, -30f, 1, 0, 0 }, scale = new[] { 0, .97f, 1, 1 }, alpha = new[] { 0, 0f, 1, 1 } });
        SoftShadow(panel, 56, 0, 28, .5f);
        Band(panel, "Steel", HudSteel, ResultsRadius, 10);
        Band(panel, "Chrome", Chrome, ResultsRadius, 7);
        var body = Band(panel, "Body", Color.white, ResultsRadius, 0);
        var enamel = EnamelFace(body, "White", 460, Hex("#FBF6EC", .74f));
        Stretch(enamel.rectTransform, 0, 0, 0, 3);
        Stretch((RectTransform)body.transform.Find("Veil"), 0, 0, 0, 3);
        var warm = Plain(body.transform, "Warm", null, WarmShade);
        warm.rectTransform.anchorMax = new Vector2(1, 0);
        warm.rectTransform.offsetMax = new Vector2(0, 48);
        Fade(warm, false, 0, 1);
        return panel;
    }

    static TMP_Text Line(Transform parent, string name, string text, float size, FontRole role, Color colour, float height)
    {
        var label = Words(parent, name, text, size, role, colour, TextAlignmentOptions.Center, false);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        Size(label, -1, height, 1);
        return label;
    }

    static RectTransform EatenTotal(Transform panel, out TMP_Text word, out TMP_Text count, out TMP_Text quota, out RectTransform fillBar)
    {
        var total = Node("Total", panel);
        Group<VerticalLayoutGroup>(total, 0, 0, 22, 0, 12, TextAnchor.UpperCenter, false, false);
        Size(total, ResultsBarWidth);
        var row = Node("Eaten", total);
        Group<HorizontalLayoutGroup>(row, 0, 0, 0, 0, 12, TextAnchor.MiddleCenter, false, false);
        Size(row, ResultsBarWidth, 52);
        word = Words(row, "Word", "Eaten", 30, FontRole.Body, Cocoa, TextAlignmentOptions.Baseline, false);
        count = Words(row, "Count", "0", 46, FontRole.Display, Cherry, TextAlignmentOptions.Baseline, false);
        Typeface(count, rubikBlack);
        quota = Words(row, "Quota", "/ 180", 30, FontRole.Body, Cocoa, TextAlignmentOptions.Baseline, false);
        foreach (var label in new[] { word, count, quota })
        {
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.GetComponent<ProjectSvinElement>().preserveFontSize = true;
            label.margin = new Vector4(0, EatenDrop, 0, -EatenDrop);
            Size(label, -1, 52);
        }
        var bar = Node("Bar", total);
        Size(bar, ResultsBarWidth, ResultsBar);
        var track = Plain(bar, "Track", fill, Parchment, ResultsBar * .5f);
        var shade = Plain(track.transform, "Inset", fill, Hex("#000000", .08f), ResultsBar * .5f);
        Fade(shade, false, 1, 0);
        fillBar = Node("Fill", bar);
        fillBar.anchorMin = Vector2.zero; fillBar.anchorMax = new Vector2(.4f, 1); fillBar.pivot = new Vector2(0, .5f);
        fillBar.offsetMin = fillBar.offsetMax = Vector2.zero;
        Plain(fillBar, "Dark", fill, Hex("#B81D24"), ResultsBar * .5f);
        var light = Plain(fillBar, "Light", fill, Hex("#EF4A50"), ResultsBar * .5f);
        Fade(light, false, 1, 0);
        return total;
    }

    static RectTransform PhotoCard(Transform row, int index, out GameObject[] first, out PigPortrait face, out RawImage photo, out Image place,
        out GameObject stamp, out TMP_Text stampText, out Graphic[] stampInk, out TMP_Text name, out TMP_Text eaten, out GameObject badge, out TMP_Text badgeText)
    {
        var card = Node("Photo " + (index + 1), row);
        Size(card, PhotoWidth, -1);
        var pop = Stretch(Node("Pop", card));
        Animate(pop, new Spec
        {
            duration = .65f, delay = index * .12f, repeats = 1, fill = ProjectSvinFill.Backwards, easing = Curve(.3f, 1.4f, .5f, 1),
            move = new[] { 0, 0, 40f, 1, 0, 0 }, turn = new[] { 0, 8f, 1, 0 }, alpha = new[] { 0, 0f, 1, 1 }
        });
        var tilt = Stretch(Node("Tilt", pop));
        Turned(tilt, PhotoTilts[index]);

        SoftShadow(tilt, 26, 0, 16, .38f);
        var gold = Band(tilt, "Gold", Gold, 5, 5);
        var paper = Band(tilt, "Paper", Hex("#FFFDF8"), 5, 0);
        var cream = Band(tilt, "Cream", Hex("#FFF8DE"), 5, 0);

        var content = Stretch(Node("Content", tilt));
        Ignore(content);
        Group<VerticalLayoutGroup>(content, 14, 14, 14, 16, 0, TextAnchor.UpperCenter, true, false);
        var picture = Node("Picture", content);
        Size(picture, -1, PhotoPicture, 1);
        picture.gameObject.AddComponent<RectMask2D>();
        photo = Stretch(Node("Photo", picture)).gameObject.AddComponent<RawImage>();
        photo.raycastTarget = false;
        photo.texture = Photo("Photo_Yard");
        photo.uvRect = Crop(PhotoCrops[index]);
        var warm = Plain(picture, "Warm", null, Hex("#FFF0C8", .18f));
        warm.rectTransform.anchorMin = new Vector2(0, .6f);
        Fade(warm, false, 1, 0);
        var dusk = Plain(picture, "Dusk", null, Hex("#1E0F00", .25f));
        dusk.rectTransform.anchorMax = new Vector2(1, .6f);
        Fade(dusk, false, 0, 1);
        var head = Node("Face", picture);
        Place(head, new Vector2(.5f, 0), new Vector2(.5f, 0), 0, -12, PhotoFace, PhotoFace);
        var placeholder = Sticker(head, "Placeholder", Piece("Magnet_Pig"), new Color(1, 1, 1, .85f));
        Place(placeholder.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), 0, 40, 130, 139);
        var drawn = Stretch(Node("Head", head)).gameObject.AddComponent<RawImage>();
        drawn.raycastTarget = false;
        face = head.gameObject.AddComponent<PigPortrait>();
        Set(face, "picture", drawn);
        Set(face, "placeholder", placeholder.gameObject);
        Set(face, "cutout", true);
        var line = Plain(picture, "Line", fill, Hex("#000000", .2f), 2);
        line.fillCenter = false;

        Gap(content, 12);
        name = Words(content, "Name", "Pig", 30, FontRole.Heading, Cocoa, TextAlignmentOptions.Center, false);
        Typeface(name, lobster);
        name.textWrappingMode = TextWrappingModes.NoWrap;
        name.overflowMode = TextOverflowModes.Ellipsis;
        name.margin = new Vector4(0, -6, 0, -6);
        Size(name, -1, 33, 1);
        Gap(content, 2);
        var ate = Node("Ate", content);
        Group<HorizontalLayoutGroup>(ate, 0, 0, 0, 0, 6, TextAnchor.MiddleCenter, false, false);
        Size(ate, -1, 32, 1);
        var word = Words(ate, "Word", "ate", 20, FontRole.Strong, Brown, TextAlignmentOptions.Baseline);
        eaten = Words(ate, "Count", "0", 30, FontRole.Display, Cherry, TextAlignmentOptions.Baseline, false);
        Typeface(eaten, rubikBlack);
        foreach (var label in new TMP_Text[] { word, eaten })
        {
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.GetComponent<ProjectSvinElement>().preserveFontSize = true;
            Size(label, -1, 32);
        }

        var ribbon = Node("Top Eater", tilt);
        Ignore(ribbon);
        ribbon.anchorMin = new Vector2(0, 1); ribbon.anchorMax = new Vector2(1, 1); ribbon.pivot = new Vector2(.5f, .5f);
        ribbon.offsetMin = new Vector2(-30, -266); ribbon.offsetMax = new Vector2(30, -206);
        var band = Sticker(ribbon, "Ribbon", Piece("Ribbon_Red"));
        Stretch(band.rectTransform);
        badgeText = Words(ribbon, "Text", "Top eater", 17, FontRole.Strong, Cream, TextAlignmentOptions.Center, false);
        badgeText.fontStyle = FontStyles.UpperCase;
        badgeText.characterSpacing = 8;
        badgeText.textWrappingMode = TextWrappingModes.NoWrap;
        badgeText.GetComponent<ProjectSvinElement>().preserveFontSize = true;
        Stretch(badgeText.rectTransform, 30, 14, 30, 10);
        badge = ribbon.gameObject;
        badge.SetActive(index == 0);

        var mark = Node("Stamp", tilt);
        Ignore(mark);
        mark.anchorMin = mark.anchorMax = new Vector2(.5f, 1); mark.pivot = Center;
        mark.anchoredPosition = new Vector2(0, index == 0 ? -172 : -194);
        Group<HorizontalLayoutGroup>(mark, 18, 18, 8, 7, 0, TextAnchor.MiddleCenter, false, false);
        var fit = mark.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Turned(mark, StampTilts[index]);
        Animate(mark, new Spec
        {
            duration = .45f, delay = index * .12f + .55f, repeats = 1, fill = ProjectSvinFill.Backwards, easing = Curve(.3f, 1.4f, .5f, 1),
            scale = new[] { 0, 2.2f, .6f, .94f, 1, 1 }, alpha = new[] { 0, 0f, .6f, 1, 1, 1 }
        });
        SoftShadow(mark, 14, 0, 8, .3f);
        var ink = Plain(mark, "Fill", fill, Hex("#FFFDF6", .86f), 12);
        Ignore(ink);
        var ring = Plain(mark, "Ring", Piece("Stamp_Ring"), Teal);
        ring.type = Image.Type.Sliced; ring.pixelsPerUnitMultiplier = 1;
        Grow(ring.rectTransform, 4, 4, 4, 4);
        Ignore(ring);
        stampText = Words(mark, "Text", "Escaped", 25, FontRole.Display, Teal, TextAlignmentOptions.Center, false);
        Typeface(stampText, rubikBlack);
        stampText.fontStyle = FontStyles.UpperCase;
        stampText.characterSpacing = 6;
        stampText.textWrappingMode = TextWrappingModes.NoWrap;
        stampText.GetComponent<ProjectSvinElement>().preserveFontSize = true;
        stamp = mark.gameObject;
        stampInk = new Graphic[] { ring, stampText };

        place = Sticker(tilt, "Place", Piece("Place_" + Mathf.Max(2, index + 1)));
        Place(place.rectTransform, new Vector2(.5f, 1), Center, 0, 13, 100, 110);
        Ignore(place);
        Turned(place, PlaceTilts[index]);
        Snap(place, index * .12f + .3f);
        var rosette = Sticker(tilt, "Rosette", Piece("Rosette"));
        Place(rosette.rectTransform, new Vector2(.5f, 1), Center, 0, -17, 160, 190);
        Ignore(rosette);
        Snap(rosette, .3f);
        place.gameObject.SetActive(index > 0);
        rosette.gameObject.SetActive(index == 0);
        gold.gameObject.SetActive(index == 0);
        cream.gameObject.SetActive(index == 0);
        first = new[] { gold.gameObject, cream.gameObject, rosette.gameObject };
        return card;
    }

    public static string BuildFridgeResults()
    {
        var log = new StringBuilder();
        PrepareFridge();
        var contents = PrefabUtility.LoadPrefabContents(GrandpaHudPath);
        try
        {
            var root = contents.transform;
            var old = root.Find("Results");
            int slot = old != null ? old.GetSiblingIndex() : root.childCount;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var results = Stretch(Node("Results", root));
            results.SetSiblingIndex(slot);
            var shade = Plain(results, "Shade", null, ResultsShade);
            Animate(shade, new Spec { duration = .4f, repeats = 1, fill = ProjectSvinFill.Backwards, alpha = new[] { 0, 0f, 1, 1 } });

            var panel = ResultsPanel(results);
            var level = Line(panel, "Level", "LEVEL 1", 22, FontRole.Body, Hex("#2A1714", .7f), 26);
            level.characterSpacing = 22;
            level.fontFeatures.Clear();
            level.GetComponent<ProjectSvinElement>().preserveFontSize = true;
            Gap(panel, 10);
            var title = Line(panel, "Title", "Level complete!", ResultsTitle, FontRole.Heading, Teal, 70);
            Typeface(title, lobster);
            title.margin = new Vector4(0, -12, 0, -12);
            title.enableAutoSizing = true; title.fontSizeMin = 44; title.fontSizeMax = ResultsTitle;
            Gap(panel, 10);
            var reason = Line(panel, "Reason", "The pigs got out through the burrow.", 24, FontRole.Strong, Brown, 29);
            EatenTotal(panel, out var eatenWord, out var eatenCount, out var eatenQuota, out var fillBar);

            var photos = Node("Photos", panel);
            Size(photos, ResultsWidth - ResultsSide * 2, PhotoOverhang + PhotoHeight);
            var row = Node("Row", photos);
            Place(row, new Vector2(.5f, 1), Center, 0, -PhotoOverhang - PhotoHeight * .5f, 0, PhotoHeight);
            Group<HorizontalLayoutGroup>(row, 0, 0, 0, 0, PhotoGap, TextAnchor.MiddleCenter, false, true);
            row.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var hud = contents.GetComponent<GrandpaRoundHud>();
            var cards = new RectTransform[6];
            var parts = new object[6][];
            for (int i = 0; i < 6; i++)
            {
                cards[i] = PhotoCard(row, i, out var first, out var face, out var photo, out var place, out var stamp, out var stampText, out var stampInk,
                    out var name, out var eaten, out var badge, out var badgeText);
                parts[i] = new object[] { first, face, photo, place, stamp, stampText, stampInk, name, eaten, badge, badgeText };
            }

            Gap(panel, 20);
            var countdown = Line(panel, "Countdown", "Back to the lobby in 9", 21, FontRole.Body, Hex("#2A1714", .75f), 25);

            Set(hud, "resultsRoot", results.gameObject);
            Set(hud, "resultsLevel", level); Set(hud, "resultsTitle", title); Set(hud, "resultsReason", reason);
            Set(hud, "resultsEaten", eatenWord); Set(hud, "resultsEatenCount", eatenCount); Set(hud, "resultsEatenQuota", eatenQuota);
            Set(hud, "resultsFill", fillBar); Set(hud, "resultsFillImage", null); Set(hud, "resultsHeader", null);
            Set(hud, "resultsCountdown", countdown);
            Set(hud, "resultsPhotos", row);
            Set(hud, "placeMagnets", new Object[] { Piece("Place_2"), Piece("Place_3"), Piece("Place_4"), Piece("Place_5"), Piece("Place_6") });
            Set(hud, "escapedPhoto", Photo("Photo_Yard")); Set(hud, "caughtPhoto", Photo("Photo_Oven")); Set(hud, "insidePhoto", Photo("Photo_Kitchen"));
            Configure(hud, data =>
            {
                Prop(data, "winColor").colorValue = Teal;
                Prop(data, "loseColor").colorValue = Wine;
                Prop(data, "escapedInk").colorValue = Teal;
                Prop(data, "caughtInk").colorValue = Cherry;
                Prop(data, "resultsPhotosRoom").floatValue = ResultsWidth - ResultsSide * 2;
                var list = Prop(data, "rows");
                list.arraySize = 6;
                for (int i = 0; i < 6; i++)
                {
                    var entry = list.GetArrayElementAtIndex(i);
                    var p = parts[i];
                    entry.FindPropertyRelative("root").objectReferenceValue = cards[i].gameObject;
                    entry.FindPropertyRelative("rank").objectReferenceValue = null;
                    entry.FindPropertyRelative("bar").objectReferenceValue = null;
                    entry.FindPropertyRelative("name").objectReferenceValue = (Object)p[7];
                    entry.FindPropertyRelative("eaten").objectReferenceValue = (Object)p[8];
                    entry.FindPropertyRelative("badge").objectReferenceValue = (Object)p[9];
                    entry.FindPropertyRelative("badgeText").objectReferenceValue = (Object)p[10];
                    entry.FindPropertyRelative("face").objectReferenceValue = (Object)p[1];
                    entry.FindPropertyRelative("photo").objectReferenceValue = (Object)p[2];
                    entry.FindPropertyRelative("place").objectReferenceValue = (Object)p[3];
                    entry.FindPropertyRelative("stamp").objectReferenceValue = (Object)p[4];
                    entry.FindPropertyRelative("stampText").objectReferenceValue = (Object)p[5];
                    var first = (GameObject[])p[0];
                    var firstList = entry.FindPropertyRelative("first");
                    firstList.arraySize = first.Length;
                    for (int k = 0; k < first.Length; k++) firstList.GetArrayElementAtIndex(k).objectReferenceValue = first[k];
                    var ink = (Graphic[])p[6];
                    var inkList = entry.FindPropertyRelative("stampInk");
                    inkList.arraySize = ink.Length;
                    for (int k = 0; k < ink.Length; k++) inkList.GetArrayElementAtIndex(k).objectReferenceValue = ink[k];
                }
            });
            Settle(contents);
            results.gameObject.SetActive(false);
            RecordAll(contents);
            Empty(hud, log);
            PrefabUtility.SaveAsPrefabAsset(contents, GrandpaHudPath);
            log.AppendLine("fridge results built");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    public static string ShotFridgeResults(string output, string background, bool english, int ending, int pigs, bool alone)
    {
        string[] names = { "MADE BY IVAN", "Pyatachok", "Guest", "Khryundel", "Porky", "Snout" };
        int[] ate = { 64, 51, 42, 35, 20, 12 };
        return ShotOverlay(GrandpaHudPath, 1920, 1080, output, background, english, hud =>
        {
            hud.GetComponent<GrandpaRoundHud>().enabled = false;
            foreach (var part in hud.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 5;
            foreach (Transform child in hud.transform) child.gameObject.SetActive(child.name == "Results");
            var results = Child(hud, "Results");
            foreach (var motion in results.GetComponentsInChildren<ProjectSvinMotion>(true)) motion.enabled = false;
            string Say(string text) => english ? text : Russian(text);
            bool won = ending == 0;
            Literal(Child(hud, "Results/Panel/Level").GetComponent<TMP_Text>(), english ? "LEVEL 1" : "УРОВЕНЬ 1");
            var title = Child(hud, "Results/Panel/Title").GetComponent<TMP_Text>();
            string heading = ending == 0 ? "Level complete!" : ending == 1 ? (alone ? "Grandpa caught you" : "Grandpa caught everyone") : "Quota missed";
            string headingRu = ending == 0 ? "Уровень пройден!" : ending == 1 ? (alone ? "Дед тебя поймал" : "Дед поймал всех") : "Норма не набрана";
            Literal(title, english ? heading : headingRu);
            title.color = won ? Teal : Wine;
            string why = ending == 0 ? "Свиньи ушли через нору." : ending == 1 ? "На свободе не осталось ни одной свиньи." : "Время вышло.";
            string whyEn = ending == 0 ? "The pigs got out through the burrow." : ending == 1 ? "Not a single pig is left free." : "Time is up.";
            Literal(Child(hud, "Results/Panel/Reason").GetComponent<TMP_Text>(), english ? whyEn : why);
            int total = 0;
            for (int i = 0; i < pigs; i++) total += ate[i];
            Literal(Child(hud, "Results/Panel/Total/Eaten/Word").GetComponent<TMP_Text>(), english ? "Eaten" : "Съедено");
            Literal(Child(hud, "Results/Panel/Total/Eaten/Count").GetComponent<TMP_Text>(), total.ToString());
            Literal(Child(hud, "Results/Panel/Total/Eaten/Quota").GetComponent<TMP_Text>(), "/ 180");
            var bar = (RectTransform)Child(hud, "Results/Panel/Total/Bar/Fill");
            bar.anchorMax = new Vector2(Mathf.Clamp01(total / 180f), 1);
            Literal(Child(hud, "Results/Panel/Countdown").GetComponent<TMP_Text>(), english ? "Back to the lobby in 9" : "В лобби через 9");
            var photo = ending == 0 ? Photo("Photo_Yard") : ending == 1 ? Photo("Photo_Oven") : Photo("Photo_Kitchen");
            for (int i = 0; i < 6; i++)
            {
                var card = Child(hud, "Results/Panel/Photos/Row/Photo " + (i + 1));
                card.gameObject.SetActive(i < pigs);
                if (i >= pigs) continue;
                string tilt = "Results/Panel/Photos/Row/Photo " + (i + 1) + "/Pop/Tilt/";
                Literal(Child(hud, tilt + "Content/Name").GetComponent<TMP_Text>(), names[i]);
                Literal(Child(hud, tilt + "Content/Ate/Count").GetComponent<TMP_Text>(), ate[i].ToString());
                Child(hud, tilt + "Content/Picture/Photo").GetComponent<RawImage>().texture = photo;
                string headPath = "output/ui_mockups/site/img/cut/gd_head" + (i + 1) + ".png";
                var headTexture = new Texture2D(2, 2);
                if (File.Exists(headPath)) headTexture.LoadImage(File.ReadAllBytes(headPath));
                var head = Child(hud, tilt + "Content/Picture/Face/Head").GetComponent<RawImage>();
                head.texture = headTexture;
                Child(hud, tilt + "Content/Picture/Face/Placeholder").gameObject.SetActive(!File.Exists(headPath));
                bool ranked = pigs > 1;
                Child(hud, tilt + "Gold").gameObject.SetActive(ranked && i == 0);
                Child(hud, tilt + "Cream").gameObject.SetActive(ranked && i == 0);
                Child(hud, tilt + "Rosette").gameObject.SetActive(ranked && i == 0);
                Child(hud, tilt + "Place").gameObject.SetActive(ranked && i > 0);
                Child(hud, tilt + "Top Eater").gameObject.SetActive(ranked && i == 0);
                Literal(Child(hud, tilt + "Top Eater/Text").GetComponent<TMP_Text>(), english ? "Top eater" : "Главный обжора");
                var stamp = Child(hud, tilt + "Stamp");
                stamp.gameObject.SetActive(ending != 2);
                var ink = ending == 1 ? Cherry : Teal;
                var stampText = Child(hud, tilt + "Stamp/Text").GetComponent<TMP_Text>();
                Literal(stampText, ending == 1 ? (english ? "Caught" : "Пойман") : (english ? "Escaped" : "Сбежал"));
                stampText.color = ink;
                Child(hud, tilt + "Stamp/Ring").GetComponent<Image>().color = ink;
            }
            Canvas.ForceUpdateCanvases();
            var row = (RectTransform)Child(hud, "Results/Panel/Photos/Row");
            LayoutRebuilder.ForceRebuildLayoutImmediate(row);
            float needed = LayoutUtility.GetPreferredWidth(row);
            float room = ResultsWidth - ResultsSide * 2;
            float scale = needed > room ? room / needed : 1;
            row.localScale = new Vector3(scale, scale, 1);
        });
    }
}
