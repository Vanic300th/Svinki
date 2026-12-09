using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string ClassCardPath = "Assets/_Project/Prefabs/UI/Session/PigClassCard.prefab";
    const string SessionUiPath = "Assets/_Project/Prefabs/UI/Session/SessionUI.prefab";
    const string FridgeClassStringsPath = "output/ui_tools/strings_fridge_class.json";

    public static float ClassCardWidth = 529, ClassCardHeight = 648, RoleCardHeight = 540, ClassCardGap = 46, ClassCardsTop = 250, ClassSide = 120;
    public static float ClassHeadTop = 50, ClassCardRadius = 34, ClassConfirmBottom = 44, ClassConfirmWidth = 520, ClassConfirmHeight = 88;
    public static float ClassTitleLine = 54, ClassAboutSize = 22, ClassAboutLineSpacing = 6, ClassStatSize = 19, ClassStatCaption = 150, ClassBar = 16;
    public static Vector2 SizeMarkCorner = new Vector2(-57, 56), CheckCorner = new Vector2(46, 46);
    public static Color SelectionShade = new Color(.08f, .04f, .02f, .42f);

    sealed class CardLook
    {
        public string name, picture, size;
        public float tilt;
        public Color ring, dark, light;
    }

    static readonly CardLook[] ClassLooks =
    {
        new CardLook { name = "Class 1", picture = "Class_Mini", size = "Size_S", tilt = -12, ring = Hex("#F5B82E"), dark = Hex("#A86F00"), light = Hex("#FFF0C4") },
        new CardLook { name = "Class 2", picture = "Class_Pig", size = "Size_M", tilt = 8, ring = Hex("#4A8FE0"), dark = Hex("#1F5CAB"), light = Hex("#DFECFF") },
        new CardLook { name = "Class 3", picture = "Class_Boar", size = "Size_L", tilt = -6, ring = Hex("#2F9A5C"), dark = Hex("#18613A"), light = Hex("#DCF2E4") }
    };

    static readonly CardLook PigRoleLook = new CardLook { name = "Pig Role", picture = "Class_Pig", ring = Hex("#4A8FE0"), dark = Hex("#1F5CAB"), light = Hex("#DFECFF") };
    static readonly CardLook GrandpaClassLook = new CardLook { name = "Grandpa Class", picture = "Class_Grandpa", ring = Hex("#D7262E"), dark = Hex("#9E1B22"), light = Hex("#FFE3DC") };
    static readonly CardLook GrandpaRoleLook = new CardLook { name = "Grandpa Role", picture = "Class_Grandpa", ring = Hex("#D7262E"), dark = Hex("#9E1B22"), light = Hex("#FFE3DC") };

    public static string FridgeClassStrings() => AddStrings(FridgeClassStringsPath);

    static RectTransform Gap(Transform parent, float height)
    {
        var gap = Node("Gap", parent);
        Size(gap, -1, height);
        return gap;
    }

    static RectTransform StatRow(Transform parent, string caption, out Image track, out RectTransform fillBar, out Image dark, out Image light)
    {
        var row = Node(caption, parent);
        Group<HorizontalLayoutGroup>(row, 0, 0, 0, 0, 14, TextAnchor.MiddleLeft, false, false);
        Size(row, -1, 24, 1);
        var label = Words(row, "Caption", caption, ClassStatSize, FontRole.Strong, Brown);
        Size(label, ClassStatCaption, 24);
        var bar = Node("Bar", row);
        Size(bar, -1, ClassBar, 1);
        track = Plain(bar, "Track", fill, Cherry, ClassBar * .5f);
        fillBar = Node("Fill", bar);
        fillBar.anchorMin = Vector2.zero; fillBar.anchorMax = new Vector2(.6f, 1); fillBar.offsetMin = fillBar.offsetMax = Vector2.zero;
        dark = Plain(fillBar, "Dark", fill, Wine, ClassBar * .5f);
        light = Plain(fillBar, "Light", fill, Cherry, ClassBar * .5f);
        Fade(light, false, 1, 0);
        return row;
    }

    public static string BuildFridgeClassCard()
    {
        var log = new StringBuilder();
        PrepareFridge();
        var contents = PrefabUtility.LoadPrefabContents(ClassCardPath);
        try
        {
            var root = (RectTransform)contents.transform;
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            foreach (var component in contents.GetComponents<Component>())
                if (!(component is RectTransform) && !(component is PigClassCard)) Object.DestroyImmediate(component);
            root.sizeDelta = new Vector2(ClassCardWidth, ClassCardHeight);
            Size(root, ClassCardWidth, ClassCardHeight);
            var pointer = Ensure<ProjectSvinHoverGroup>(root);

            var picked = Node("Picked", root);
            Ignore(picked);
            var pickedLift = picked.gameObject.AddComponent<ProjectSvinHoverGroup>();

            var raise = Stretch(Node("Raise", root));
            Ignore(raise);
            OnHover(raise, new PoseSpec { group = pickedLift, duration = .4f, easing = Curve(.3f, 1.4f, .5f, 1), offset = new Vector2(0, 16) });
            var lift = Stretch(Node("Lift", raise));
            OnHover(lift, new PoseSpec { group = pointer, duration = .3f, easing = Curve(.3f, 1.4f, .5f, 1), offset = new Vector2(0, 6) });
            var fade = lift.gameObject.AddComponent<CanvasGroup>();

            SoftShadow(lift, 44, 0, 24, .45f);
            var ringDark = Band(lift, "Ring Dark", Wine, ClassCardRadius, 12);
            var ring = Band(lift, "Ring", Cherry, ClassCardRadius, 8);
            var body = Band(lift, "Body", Color.white, ClassCardRadius, 0);
            body.raycastTarget = true;
            var enamel = EnamelFace(body, "White", 460, Hex("#FBF6EC", .74f));
            Stretch(enamel.rectTransform, 0, 0, 0, 3);
            Stretch((RectTransform)body.transform.Find("Veil"), 0, 0, 0, 3);

            var content = Stretch(Node("Content", lift));
            Ignore(content);
            Group<VerticalLayoutGroup>(content, 30, 30, 24, 28, 0, TextAnchor.UpperLeft, false, false);
            var picture = Sticker(content, "Picture", Piece("Class_Pig"));
            Size(picture, -1, 290, 1);
            Gap(content, 16);
            var title = Words(content, "Title", "Pig", ClassTitleLine, FontRole.Heading, Wine, TextAlignmentOptions.MidlineLeft, false);
            Typeface(title, lobster);
            title.enableAutoSizing = true; title.fontSizeMin = 36; title.fontSizeMax = ClassTitleLine;
            title.margin = new Vector4(0, -9, 0, -9);
            Size(title, -1, ClassTitleLine, 1);
            Gap(content, 10);
            var about = Words(content, "Description", "What this pig is good at.", ClassAboutSize, FontRole.Body, Cocoa, TextAlignmentOptions.TopLeft, false);
            about.textWrappingMode = TextWrappingModes.Normal;
            about.lineSpacing = ClassAboutLineSpacing;
            Size(about, -1, -1, 1).minHeight = 58;
            Gap(content, 18);
            var stats = Node("Stats", content);
            Group<VerticalLayoutGroup>(stats, 0, 0, 0, 0, 11, TextAnchor.UpperLeft, true, false);
            Size(stats, -1, -1, 1);
            var fills = new RectTransform[4];
            string[] captions = { "Speed", "Stealth", "Appetite", "Strength" };
            for (int i = 0; i < captions.Length; i++) StatRow(stats, captions[i], out _, out fills[i], out _, out _);
            Size(Node("Spring", content), -1, 0, -1, 1);
            var plate = Node("Limit", content);
            Group<HorizontalLayoutGroup>(plate, 14, 14, 8, 8, 0, TextAnchor.MiddleLeft, false, false);
            Size(plate, -1, 35);
            Ignore(Plain(plate, "Body", fill, Hex("#FFE3DC"), 12));
            var footer = Words(plate, "Footer", "", ClassStatSize, FontRole.Strong, Wine, TextAlignmentOptions.MidlineLeft, false);

            var selected = Stretch(Node("Selected Frame", lift));
            Ignore(selected);
            var cream = Plain(selected, "Cream Ring", Piece("Ring_Cream"), Color.white);
            cream.type = Image.Type.Sliced; cream.pixelsPerUnitMultiplier = 1;
            Grow(cream.rectTransform, 21, 21, 21, 21);
            var check = Sticker(selected, "Check", Piece("Check_Badge"));
            Place(check.rectTransform, TopRight, TopRight, CheckCorner.x, CheckCorner.y, 120, 120);
            Snap(check, 0);

            var size = Sticker(lift, "Size", Piece("Size_M"));
            Place(size.rectTransform, TopLeft, Center, SizeMarkCorner.x + 60, SizeMarkCorner.y - 70, 120, 140);
            Snap(size, 0);

            var button = contents.AddComponent<Button>();
            button.targetGraphic = body;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            var card = contents.GetComponent<PigClassCard>();
            Set(card, "button", button); Set(card, "title", title); Set(card, "description", about); Set(card, "footer", footer);
            Set(card, "footerPlate", plate.gameObject); Set(card, "selectedFrame", selected.gameObject); Set(card, "pickedLift", pickedLift);
            Set(card, "stats", stats.gameObject); Set(card, "statFills", fills);
            Set(card, "fade", fade);
            Set(card, "friends", ClassFriends(picture.transform));
            Configure(card, data => Prop(data, "closedOpacity").floatValue = .55f);

            Settle(contents);
            selected.gameObject.SetActive(false);
            plate.gameObject.SetActive(false);
            RecordAll(contents);
            Empty(card, log);
            PrefabUtility.SaveAsPrefabAsset(contents, ClassCardPath);
            log.AppendLine("fridge class card built");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    static void Dress(PigClassCard card, CardLook look, float height)
    {
        card.name = look.name;
        var root = card.transform;
        var element = root.GetComponent<LayoutElement>();
        element.preferredHeight = element.minHeight = height;
        ((RectTransform)root).sizeDelta = new Vector2(ClassCardWidth, height);
        void Tint(string path, Color colour) => root.Find(path).GetComponent<Graphic>().color = colour;
        Tint("Raise/Lift/Ring Dark", look.dark);
        Tint("Raise/Lift/Ring", look.ring);
        Tint("Raise/Lift/Content/Title", look.dark);
        Tint("Raise/Lift/Content/Limit/Body", look.light);
        Tint("Raise/Lift/Content/Limit/Footer", look.dark);
        foreach (Transform row in root.Find("Raise/Lift/Content/Stats"))
        {
            row.Find("Bar/Track").GetComponent<Image>().color = look.light;
            row.Find("Bar/Fill/Dark").GetComponent<Image>().color = look.dark;
            row.Find("Bar/Fill/Light").GetComponent<Image>().color = look.ring;
        }
        root.Find("Raise/Lift/Content/Picture").GetComponent<Image>().sprite = Piece(look.picture);
        var size = root.Find("Raise/Lift/Size");
        if (look.size != null)
        {
            size.GetComponent<Image>().sprite = Piece(look.size);
            Turned(size, look.tilt);
        }
        size.gameObject.SetActive(look.size != null);
    }

    static RectTransform SelectionHead(Transform parent, string titleSource, out RectTransform head)
    {
        head = Node("Head", parent);
        Place(head, TopLeft, TopLeft, ClassSide, -ClassHeadTop, 900, 200);
        Group<VerticalLayoutGroup>(head, 0, 0, 0, 0, 12, TextAnchor.UpperLeft, false, false);
        head.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var title = Words(head, "Title", titleSource, 80, FontRole.Heading, Cream);
        Typeface(title, lobster, Preset(lobster, "Wine Drop"));
        title.margin = new Vector4(0, -12, 0, -12);
        Size(title, -1, 84);
        return head;
    }

    static RectTransform SelectionClock(Transform parent, string caption, out TMP_Text time, out TMP_Text label, out RectTransform handRect)
    {
        var clock = Node("Clock", parent);
        Place(clock, TopRight, TopRight, -ClassSide, -ClassHeadTop + 8, 320, 94);
        Group<HorizontalLayoutGroup>(clock, 66, 0, 0, 0, 0, TextAnchor.MiddleLeft, false, false);
        clock.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        var plate = Node("Plate", clock);
        Group<VerticalLayoutGroup>(plate, 46, 28, 10, 10, 0, TextAnchor.MiddleLeft, false, false);
        SoftShadow(plate, 18, 0, 8, .3f);
        Ignore(Plain(plate, "Body", fill, Cream, 24));
        label = Words(plate, "Label", caption, 15, FontRole.Strong, Wine);
        label.fontStyle = FontStyles.UpperCase; label.characterSpacing = 14;
        Size(label, -1, 15);
        time = Words(plate, "Time", "0:15", 46, FontRole.Display, Cocoa, TextAlignmentOptions.MidlineLeft, false);
        Size(time, -1, 48);

        var dial = Sticker(clock, "Dial", Piece("Clock_Dial"));
        Ignore(dial);
        Mid(dial, 47, 55, 160, 170);
        var hand = Rounded(clock, "Hand", Cherry, 3);
        Ignore(hand);
        handRect = hand.rectTransform;
        handRect.anchorMin = handRect.anchorMax = TopLeft; handRect.pivot = new Vector2(.5f, 0);
        handRect.anchoredPosition = new Vector2(47, -47); handRect.sizeDelta = new Vector2(6, 32);
        var pin = Dot(clock, "Pin", Cocoa);
        Ignore(pin);
        Mid(pin, 47, 47, 16, 16);
        return clock;
    }

    static RectTransform SelectionStage(Transform section)
    {
        var stage = Node("Stage", section);
        Place(stage, Center, Center, 0, 0, 1920, 1080);
        Set(stage.gameObject.AddComponent<ProjectSvinFit>(), "fillWidth", true);
        return stage;
    }

    static RectTransform CardRow(Transform parent, string name)
    {
        var row = Node(name, parent);
        Place(row, new Vector2(.5f, 1), new Vector2(.5f, 1), 0, -ClassCardsTop, 1680, ClassCardHeight);
        Group<HorizontalLayoutGroup>(row, 0, 0, 0, 0, ClassCardGap, TextAnchor.UpperCenter, false, false);
        return row;
    }

    static PigClassCard NewCard(Transform parent)
    {
        var item = (GameObject)PrefabUtility.InstantiatePrefab(Need(Load<GameObject>(ClassCardPath), ClassCardPath), parent);
        return item.GetComponent<PigClassCard>();
    }

    static Button ReadyButton(Transform parent)
    {
        var holder = Node("Confirm Row", parent);
        Place(holder, new Vector2(.5f, 0), new Vector2(.5f, 0), 0, ClassConfirmBottom, ClassConfirmWidth, ClassConfirmHeight);
        var root = Stretch(Node("Confirm", holder));
        var press = Ensure<ProjectSvinHoverGroup>(root);
        SoftShadow(root, 22, 0, 12, .3f);
        Band(root, "Lip", Wine, 18, 0, 5);
        var face = Stretch(Node("Face", root));
        var body = Plain(face, "Body", fill, Cherry, 18);
        body.raycastTarget = true;
        Stretch(Plain(face, "Ring", fill, Hex("#FFF3DA", .6f), 15).rectTransform, 3, 3, 3, 3);
        Stretch(Plain(face, "Inner", fill, Cherry, 13).rectTransform, 5, 5, 5, 5);
        var label = Words(face, "Label", "Ready!", 34, FontRole.Strong, Cream, TextAlignmentOptions.Center);
        Stretch(label.rectTransform, 24, 0, 24, 0);
        OnHover(face, new PoseSpec { group = press, duration = .22f, easing = Curve(.3f, 1.5f, .5f, 1), offset = new Vector2(0, 3) });
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = body;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colours = ColorBlock.defaultColorBlock;
        colours.normalColor = colours.highlightedColor = colours.selectedColor = Color.white;
        colours.pressedColor = new Color(.9f, .9f, .9f, 1);
        colours.disabledColor = new Color(.78f, .72f, .72f, 1);
        colours.fadeDuration = .15f;
        button.colors = colours;
        return button;
    }

    static RectTransform Footnote(Transform parent, string source, out TMP_Text label)
    {
        var note = Node("Details", parent);
        Place(note, new Vector2(.5f, 0), new Vector2(.5f, 0), 0, ClassConfirmBottom + 6, 900, 80);
        Group<HorizontalLayoutGroup>(note, 26, 26, 12, 12, 0, TextAnchor.MiddleCenter, false, false);
        var fit = note.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        SoftShadow(note, 20, 0, 10, .25f);
        Ignore(Plain(note, "Body", fill, Cream, 14));
        label = Words(note, "Label", source, 22, FontRole.Body, Cocoa, TextAlignmentOptions.Center);
        return note;
    }

    static void ClearSection(Transform section)
    {
        for (int i = section.childCount - 1; i >= 0; i--) Object.DestroyImmediate(section.GetChild(i).gameObject);
        foreach (var layout in section.GetComponents<LayoutGroup>()) Object.DestroyImmediate(layout);
        foreach (var fit in section.GetComponents<ContentSizeFitter>()) Object.DestroyImmediate(fit);
        Stretch((RectTransform)section);
    }

    public static string BuildFridgeSelection()
    {
        var log = new StringBuilder();
        PrepareFridge();
        var contents = PrefabUtility.LoadPrefabContents(SessionUiPath);
        try
        {
            Transform selection = null;
            foreach (var item in contents.GetComponentsInChildren<Transform>(true))
                if (item.name == "Grandpa Selection") selection = item;
            Need(selection, "Grandpa Selection");
            var shade = selection.GetComponent<Image>();
            var shadeElement = selection.GetComponent<ProjectSvinElement>();
            if (shadeElement != null) Object.DestroyImmediate(shadeElement);
            shade.sprite = null; shade.color = SelectionShade; shade.raycastTarget = true;
            var scope = Ensure<ProjectSvinThemeScope>(selection);
            scope.theme = fridge;
            scope.followSceneTheme = false;

            var roleSection = selection.Find("Role Choices");
            ClearSection(roleSection);
            var roles = SelectionStage(roleSection);
            SelectionHead(roles, "Choose your role", out _);
            SelectionClock(roles, "Roles are drawn in", out var roleTime, out var roleLabel, out var roleHand);
            var roleRow = CardRow(roles, "Choices");
            var pigRole = NewCard(roleRow);
            Dress(pigRole, PigRoleLook, RoleCardHeight);
            var grandpaRole = NewCard(roleRow);
            Dress(grandpaRole, GrandpaRoleLook, RoleCardHeight);
            Footnote(roles, "A draw picks one volunteer.\nWith no volunteers, anyone can become Grandpa.", out _);

            var classSection = selection.Find("Class Choices");
            ClearSection(classSection);
            var classes = SelectionStage(classSection);
            SelectionHead(classes, "Choose your class", out var classHead);
            Notice(classHead, "Role", "Role: pig", Cocoa, 22, null, out var role);
            var classClock = SelectionClock(classes, "Starts in", out var classTime, out var classLabel, out var classHand);
            var classRow = CardRow(classes, "Cards");
            var cards = new PigClassCard[ClassLooks.Length];
            for (int i = 0; i < ClassLooks.Length; i++)
            {
                cards[i] = NewCard(classRow);
                Dress(cards[i], ClassLooks[i], ClassCardHeight);
            }
            var grandpaClass = NewCard(classRow);
            Dress(grandpaClass, GrandpaClassLook, RoleCardHeight);
            grandpaClass.gameObject.SetActive(false);
            var confirm = ReadyButton(classes);

            var menu = contents.GetComponentInChildren<SessionMenu>(true);
            Set(menu, "roleTimer", roleTime); Set(menu, "roleTimerLabel", roleLabel); Set(menu, "roleHand", roleHand);
            Set(menu, "pigRole", pigRole); Set(menu, "grandpaRole", grandpaRole);
            Set(menu, "classRole", role); Set(menu, "classCards", cards);
            Set(menu, "grandpaClass", grandpaClass);
            Set(menu, "classClock", classClock.gameObject); Set(menu, "classTimer", classTime); Set(menu, "classTimerLabel", classLabel); Set(menu, "classHand", classHand);
            Set(menu, "confirmClass", confirm);

            Settle(contents);
            foreach (var card in new[] { pigRole, grandpaRole, grandpaClass }) card.transform.Find("Raise/Lift/Content/Stats").gameObject.SetActive(false);
            RecordAll(contents);
            Empty(menu, log);
            PrefabUtility.SaveAsPrefabAsset(contents, SessionUiPath);
            log.AppendLine("fridge selection built");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    public static string ShotFridgeSelection(string output, string background, bool english, bool choosingRole, int picked, bool hunter, int taken, string time)
    {
        return ShotOverlay(SessionUiPath, 1920, 1080, output, background, english, ui =>
        {
            foreach (var part in ui.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 5;
            foreach (var motion in ui.GetComponentsInChildren<ProjectSvinMotion>(true)) motion.enabled = false;
            string Say(string text) => english ? text : Russian(text);
            Transform selection = null;
            foreach (var item in ui.GetComponentsInChildren<Transform>(true))
                if (item.name == "Grandpa Selection") selection = item;
            foreach (Transform sibling in selection.parent) sibling.gameObject.SetActive(sibling == selection);
            selection.gameObject.SetActive(true);
            selection.Find("Role Choices").gameObject.SetActive(choosingRole);
            selection.Find("Class Choices").gameObject.SetActive(!choosingRole);
            var menu = ui.GetComponentInChildren<SessionMenu>(true);
            var data = new SerializedObject(menu);
            T Field<T>(string name) where T : Object => (T)data.FindProperty(name).objectReferenceValue;
            float[][] stats = { new[] { .82f, .9f, .4f, .1f }, new[] { .62f, .6f, .6f, .55f }, new[] { .45f, .28f, .9f, .95f } };
            string[] names = { "Mini pig", "Pig", "Boar" };
            string[] namesRu = { "Мини-свин", "Свинья", "Кабан" };
            string[] about = { "Fast and quiet. Eats slower, cannot lift heavy food.", "Middle of the road. Carries heavy food slowly.", "Eats fast, carries heavy food easily. Slow and loud." };
            string[] aboutRu = { "Быстрый и тихий. Ест дольше, тяжёлое не поднимает.", "Середина во всём. Тяжёлое носит медленно.", "Быстро ест, легко несёт тяжёлое. Медленный и шумный." };
            Literal(Field<TMP_Text>(choosingRole ? "roleTimer" : "classTimer"), time);
            Literal(Field<TMP_Text>(choosingRole ? "roleTimerLabel" : "classTimerLabel"), Say(choosingRole ? "Roles are drawn in" : "Starts in"));
            if (choosingRole)
            {
                Field<PigClassCard>("pigRole").Show(Say("Play as a pig"), Say("Sneak in, eat everything on the shopping list and save your friends."), "", null, picked == 0, true);
                Field<PigClassCard>("grandpaRole").Show(Say("Volunteer for Grandpa"), Say("Catch the pigs before they eat everything on the shopping list."), "", null, picked == 1, true);
                return;
            }
            Literal(Field<TMP_Text>("classRole"), Say(hunter ? "Role: grandpa" : "Role: pig"));
            var grandpaCard = Field<PigClassCard>("grandpaClass");
            if (hunter) grandpaCard.Show(Say("Standard Grandpa"), Say("Catch the pigs before they eat everything on the shopping list."), "", null, true, false);
            else grandpaCard.Hide();
            var cards = data.FindProperty("classCards");
            for (int i = 0; i < cards.arraySize; i++)
            {
                var card = (PigClassCard)cards.GetArrayElementAtIndex(i).objectReferenceValue;
                if (hunter) { card.Hide(); continue; }
                string limit = i == 2 ? "At most 2 · " + taken + " of 2 taken" : "";
                card.Show(english ? names[i] : namesRu[i], english ? about[i] : aboutRu[i], limit, stats[i], picked == i, !(i == 2 && taken >= 2 && picked != 2));
                var footer = card.transform.Find("Raise/Lift/Content/Limit/Footer").GetComponent<TMP_Text>();
                Literal(footer, Say(limit));
            }
            Literal(Field<Button>("confirmClass").GetComponentInChildren<TMP_Text>(true), Say("Ready!"));
        });
    }
}
