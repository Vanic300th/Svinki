using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string TelevisionPath = Session + "/Television.prefab";
    const string DrawingPath = Session + "/Drawing.prefab";
    const string LockerPath = Session + "/Locker.prefab";
    const string ViewerPath = Session + "/LockerPhotoViewer.prefab";
    const string LockerSlotPath = Kit + "/LockerSlot.prefab";
    const string WindowStringsPath = "output/ui_tools/strings_windows.json";

    public static float ViewportRadius = 22, ViewportRing = .77f, LoadingDim = .6f, ZoomBack = .7f;

    public static string BuildWindows()
    {
        Prepare();
        try { LockerSlot(); TelevisionWindow(); DrawingWindow(); LockerWindow(); }
        finally { Finish(); }
        return "windows built";
    }

    public static string WindowStrings() => AddStrings(WindowStringsPath);

    static RectTransform Overlay(string name, out RectTransform stageRoot)
    {
        var root = Node(name, null); Stretch(root);
        root.gameObject.AddComponent<ProjectSvinThemeScope>();
        var dim = Stretch(Node("Shade", root));
        dim.gameObject.AddComponent<Image>().raycastTarget = true;
        Themed(dim.gameObject, Role.Shade, JukeboxShade);
        stageRoot = Node("Stage", root);
        Place(stageRoot, Center, Center, 0, 0, 1920, 1080);
        stageRoot.gameObject.AddComponent<ProjectSvinFit>();
        return root;
    }

    static void Heading(RectTransform card, float width, string title, string subtitle)
    {
        At(Label(card, "Title", title, 34, FontRole.Heading, Role.Heading, TextAlignmentOptions.MidlineLeft, title, true), 36, 30, width - 72, 40);
        At(Label(card, "Subtitle", subtitle, 23, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft, subtitle, true), 36, 79, width - 72, 30);
    }

    static Button Footer(RectTransform stageRoot, float left, float right)
    {
        var back = AddButton("Button", stageRoot, "Back", "Back", "Left");
        At((RectTransform)back.transform, left, 982, 240, 62);
        Retheme(Child(back, "Face/Body"), Role.Raised);
        var hint = Spawn(Kit + "/KeyHint.prefab", stageRoot, "Hint");
        Place((RectTransform)hint.transform, TopRight, TopRight, -right, -993, 420, 40);
        hint.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
        SetLabel(hint, "Label", "back to the lobby");
        var hintLabel = Child(hint, "Label").GetComponent<TMP_Text>();
        hintLabel.fontSize = 21;
        Retheme(hintLabel.transform, Role.Heading);
        return back.GetComponent<Button>();
    }

    static RectTransform Viewport(Transform parent, string name, float x, float y, float width, float height, out RectTransform inside)
    {
        var frame = Node(name, parent);
        At(frame, x, y, width, height);
        var clip = Layer(frame, "Clip", fill, ViewportRadius, Role.Ink);
        clip.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        inside = clip.rectTransform;
        Layer(frame, "Ring", ringThin, ViewportRadius, Role.Line, ViewportRing);
        return frame;
    }

    static RectTransform Tip(Transform parent, string name, string icon, string source)
    {
        var row = Node(name, parent);
        Size(row, -1, 52);
        var tile = Layer(row, "Icon Tile", fill, 14, Role.IconTile);
        Place(tile.rectTransform, Left, Left, 0, 0, 44, 44);
        Place(Picture(tile.transform, "Icon", Icon(icon), Role.MutedText).rectTransform, Center, Center, 0, 0, 22, 22);
        var label = Label(row, "Label", source, 17, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft, source, true);
        label.textWrappingMode = TextWrappingModes.Normal;
        Stretch(label.rectTransform, 60, 0, 0, 0);
        return row;
    }

    static RectTransform Tips(Transform parent, float x, float y, float width, params string[] items)
    {
        var list = Node("Tips", parent);
        int count = items.Length / 3;
        At(list, x, y, width, count * 52 + (count - 1) * 14);
        Group<VerticalLayoutGroup>(list, 0, 0, 0, 0, 14, TextAnchor.UpperLeft, true, false);
        for (int i = 0; i < count; i++) Tip(list, items[i * 3], items[i * 3 + 1], items[i * 3 + 2]);
        return list;
    }

    static RectTransform Notice(Transform parent, float x, float y, float width, float height, out TMP_Text text)
    {
        var notice = Node("Notice", parent);
        At(notice, x, y, width, height);
        Place(Picture(notice, "Icon", Icon("Warning"), Role.Gold).rectTransform, TopLeft, TopLeft, 0, -2, 24, 24);
        var label = Label(notice, "Label", "Problem", 17, FontRole.Strong, Role.Text, TextAlignmentOptions.TopLeft, "", true);
        label.textWrappingMode = TextWrappingModes.Normal; label.overflowMode = TextOverflowModes.Ellipsis;
        Stretch(label.rectTransform, 36, 0, 0, 0);
        text = label;
        notice.gameObject.SetActive(false);
        return notice;
    }

    static RectTransform EmptyState(Transform parent, string name, string icon, string title, string text, float width, float iconSize, float titleSize)
    {
        var empty = Stretch(Node(name, parent));
        var content = Node("Content", empty);
        Place(content, Center, Center, 0, 0, width, iconSize + 120);
        Group<VerticalLayoutGroup>(content, 0, 0, 0, 0, 10, TextAnchor.MiddleCenter, true, false);
        Size(Picture(content, "Icon", Icon(icon), Role.MutedText, .7f), -1, iconSize);
        Size(Label(content, "Title", title, titleSize, FontRole.Heading, Role.Heading, TextAlignmentOptions.Center, title, true), -1, titleSize + 10);
        var line = Label(content, "Text", text, titleSize * .72f, FontRole.Body, Role.MutedText, TextAlignmentOptions.Top, text, true);
        line.textWrappingMode = TextWrappingModes.Normal;
        Size(line, -1, titleSize * 2.1f);
        return empty;
    }

    static Image Rule(Transform parent, float x, float y, float width)
    {
        var rect = Node("Divider", parent);
        var image = rect.gameObject.AddComponent<Image>(); image.raycastTarget = false;
        Themed(rect.gameObject, Role.Line);
        At(image, x, y, width, 2);
        return image;
    }

    static Button PillButton(Transform parent, string name, string source, float width, float height)
    {
        var root = Node(name, parent);
        root.sizeDelta = new Vector2(width, height);
        float radius = height / 2;
        var underside = Layer(root, "Lip", fill, radius, Role.Lip);
        underside.rectTransform.offsetMin = new Vector2(0, -5); underside.rectTransform.offsetMax = new Vector2(0, -5);
        var face = Stretch(Node("Face", root));
        Layer(face, "Backing", fill, radius, Role.Ink);
        Layer(face, "Body", fill, radius, Role.Button, RoundFill);
        var hover = Layer(face, "Hover", fill, radius, Role.Heading, .04f);
        Layer(face, "Ring", ringThin, radius, Role.Line, RoundRing);
        Stretch(Label(face, "Label", source, 17, FontRole.Strong, Role.Text, TextAlignmentOptions.Center, source).rectTransform);
        return Pressable(root, face, hover);
    }

    static Button ToolChoice(Transform parent, string name, string icon, string title, string subtitle, out ProjectSvinChoice look)
    {
        var root = Node(name, parent);
        root.sizeDelta = new Vector2(448, 80);
        var idle = Stretch(Node("Idle", root));
        Layer(idle, "Back", fill, 20, Role.Row);
        Layer(idle, "Border", ringThin, 20, Role.Line);
        var lit = Stretch(Node("Lit", root));
        Layer(lit, "Back", fill, 20, Role.Row);
        Layer(lit, "Fill", fill, 20, Role.AccentSoft, TrackLitFill);
        Layer(lit, "Ring", ringThick, 20, Role.Accent);
        var check = Disc(lit, "Check", Role.Accent);
        Place(check.rectTransform, Right, Right, -18, 0, 30, 30);
        Place(Picture(check.transform, "Icon", Icon("Check"), Role.PrimaryText).rectTransform, Center, Center, 0, 0, 18, 18);
        var hover = Layer(root, "Hover", fill, 20, Role.Heading, .03f);
        var tile = Layer(root, "Icon Tile", fill, 14, Role.IconTile);
        Place(tile.rectTransform, Left, Left, 16, 0, 48, 48);
        Place(Picture(tile.transform, "Icon", Icon(icon), Role.Text).rectTransform, Center, Center, 0, 0, 26, 26);
        At(Label(root, "Label", title, 22, FontRole.Strong, Role.Heading, TextAlignmentOptions.MidlineLeft, title, true), 80, 14, 300, 28);
        At(Label(root, "Text", subtitle, 17, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft, subtitle, true), 80, 42, 300, 22);
        QuietButton(root.gameObject, hover);
        look = root.gameObject.AddComponent<ProjectSvinChoice>();
        Set(look, "selectedParts", new[] { lit.gameObject });
        Set(look, "idleParts", new[] { idle.gameObject });
        Set(look, "selected", false);
        lit.gameObject.SetActive(false);
        return root.GetComponent<Button>();
    }

    static GameObject LinkField(Transform parent, string placeholder, float x, float y, float width)
    {
        var field = Spawn(Kit + "/Input.prefab", parent, "Link");
        At((RectTransform)field.transform, x, y, width, 60);
        Child(field, "Body").GetComponent<Image>().pixelsPerUnitMultiplier = 32f / 18;
        var border = Child(field, "Border").GetComponent<Image>();
        border.sprite = ring; border.pixelsPerUnitMultiplier = 32f / 18;
        Stretch((RectTransform)Child(field, "Text Area"), 20, 4, 20, 4);
        SetLabel(field, "Text Area/Placeholder", placeholder);
        foreach (string part in new[] { "Text Area/Placeholder", "Text Area/Text" }) Child(field, part).GetComponent<TMP_Text>().fontSize = 21;
        field.GetComponent<TMP_InputField>().pointSize = 21;
        return field;
    }

    static void LockerSlot()
    {
        var root = Node("LockerSlot", null); root.sizeDelta = new Vector2(200, 133);
        var clip = Layer(root, "Clip", fill, 16, Role.Well);
        clip.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var photo = Stretch(Node("Photo", clip.transform)).gameObject.AddComponent<RawImage>();
        photo.raycastTarget = false;
        photo.gameObject.SetActive(false);
        var empty = Stretch(Node("Empty", clip.transform));
        Group<VerticalLayoutGroup>(empty, 0, 0, 0, 0, 6, TextAnchor.MiddleCenter, true, false);
        Size(Picture(empty, "Icon", Icon("Pin"), Role.MutedText, .6f), -1, 24);
        var emptyLabel = Label(empty, "Label", "Empty", 13, FontRole.Strong, Role.MutedText, TextAlignmentOptions.Center, "Empty", false, .8f);
        emptyLabel.fontStyle = FontStyles.UpperCase; emptyLabel.characterSpacing = 8;
        Size(emptyLabel, -1, 18);
        var idle = Stretch(Node("Idle", root));
        Layer(idle, "Border", ringThin, 16, Role.Line);
        var lit = Stretch(Node("Lit", root));
        Grow(Layer(lit, "Ring", ringThick, 20, Role.Accent).rectTransform, 5, 5, 5, 5);
        var hover = Layer(root, "Hover", fill, 16, Role.Heading, .05f);
        QuietButton(root.gameObject, hover);
        var clear = Node("Clear", root);
        Place(clear, TopRight, TopRight, -8, -8, 32, 32);
        Round(clear, "Back", Role.Ink, .85f);
        var clearHover = Round(clear, "Hover", Role.Heading, .12f);
        Place(Picture(clear, "Icon", Icon("Close"), Role.Heading).rectTransform, Center, Center, 0, 0, 14, 14);
        QuietButton(clear.gameObject, clearHover);
        clear.gameObject.SetActive(false);
        var look = root.gameObject.AddComponent<ProjectSvinChoice>();
        Set(look, "selectedParts", new[] { lit.gameObject });
        Set(look, "idleParts", new[] { idle.gameObject });
        Set(look, "selected", false);
        lit.gameObject.SetActive(false);
        var view = root.gameObject.AddComponent<LockerSlotView>();
        Set(view, "choose", root.GetComponent<Button>()); Set(view, "look", look); Set(view, "photo", photo);
        Set(view, "empty", empty.gameObject); Set(view, "clear", clear.GetComponent<Button>());
        Save(root, LockerSlotPath);
    }

    static void TelevisionWindow()
    {
        var root = Overlay("Television", out var stageRoot);
        var main = Card(stageRoot, "Main", 96, 70, 1160, 880);
        Heading(main, 1160, "Television", "Everyone in the lobby watches together");

        Viewport(main, "Screen", 36, 131, 1088, 612, out var inside);
        var picture = Stretch(Node("Picture", inside)).gameObject.AddComponent<RawImage>();
        picture.color = Color.white; picture.raycastTarget = true;
        picture.gameObject.AddComponent<YouTubePlayerInput>();
        picture.gameObject.SetActive(false);
        var idle = Stretch(Node("Idle", inside));
        var idleContent = Node("Content", idle);
        Place(idleContent, Center, Center, 0, 0, 640, 140);
        Group<VerticalLayoutGroup>(idleContent, 0, 0, 0, 0, 16, TextAnchor.MiddleCenter, true, false);
        Size(Picture(idleContent, "Icon", Icon("Tv"), Role.MutedText, .7f), -1, 72);
        Size(Label(idleContent, "Text", "Paste a video link on the right", 22, FontRole.Body, Role.MutedText, TextAlignmentOptions.Center,
            "Paste a video link on the right", true), -1, 30);
        var loading = Stretch(Node("Loading", inside));
        Layer(loading, "Dim", fill, ViewportRadius, Role.Ink, LoadingDim);
        var spinner = Spinner(loading, Role.Heading, 44);
        Place(spinner.rectTransform, Center, Center, 0, 20, 44, 44);
        var loadingText = Label(loading, "Label", "Loading video…", 20, FontRole.Strong, Role.Text, TextAlignmentOptions.Center, "Loading video…");
        Place(loadingText.rectTransform, Center, Center, 0, -28, 600, 26);
        loading.gameObject.SetActive(false);

        var play = RoundButton(main, "Play", "Play", 64, 28, true, out var playIcon);
        At(play, 36, 776, 64, 64);
        var pauseIcon = Picture(Child(play.gameObject, "Face"), "Pause Icon", Icon("Pause"), Role.PrimaryText);
        Place(pauseIcon.rectTransform, Center, Center, 0, 0, 28, 28);
        pauseIcon.gameObject.SetActive(false);
        var stop = RoundButton(main, "Stop", "Stop", 52, 22, false, out _);
        At(stop, 118, 782, 52, 52);
        var forward = PillButton(main, "Forward", "+10 s", 84, 52);
        At(forward, 186, 782, 84, 52);
        var elapsed = Label(main, "Elapsed", "0:00", 18, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineRight, "");
        At(elapsed, 284, 797, 80, 22);
        var bar = Layer(main, "Bar", fill, 7, Role.Track, BarTrack);
        At(bar, 378, 801, 658, 14);
        var progress = Layer(bar.transform, "Fill", fill, 7, Role.Accent);
        progress.rectTransform.anchorMax = new Vector2(.35f, 1);
        progress.gameObject.SetActive(false);
        var length = Label(main, "Length", "0:00", 18, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "");
        At(length, 1050, 797, 74, 22);

        var side = Card(stageRoot, "Now", 1316, 70, 508, 880);
        At(Caption(side, "Now Caption", "Now showing"), 36, 30, 436, 18);
        var title = Label(side, "Title", "Nothing on the TV yet", 26, FontRole.Heading, Role.Heading, TextAlignmentOptions.TopLeft, "", true);
        title.textWrappingMode = TextWrappingModes.Normal; title.overflowMode = TextOverflowModes.Ellipsis; title.maxVisibleLines = 2;
        At(title, 36, 60, 436, 68);
        var addedBy = Clipped(Label(side, "Added By", "added by Guest", 17, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft, "", false, .8f));
        At(addedBy, 36, 134, 436, 22);
        addedBy.gameObject.SetActive(false);

        At(Caption(side, "Volume Caption", "Volume · only for you"), 36, 186, 436, 18);
        var mute = Spawn(Kit + "/IconButton.prefab", side, "Mute");
        At((RectTransform)mute.transform, 36, 212, 52, 52);
        var sound = Child(mute, "Face/Icon");
        sound.GetComponent<Image>().sprite = Icon("Volume");
        var silent = Picture(Child(mute, "Face"), "Icon Muted", Icon("Mute"), Role.Danger);
        Place(silent.rectTransform, Center, Center, 0, 0, 24, 24);
        silent.gameObject.SetActive(false);
        var slider = Spawn(Kit + "/Slider.prefab", side, "Volume");
        At((RectTransform)slider.transform, 104, 222, 288, 32);
        var volumeValue = Label(side, "Volume Value", "35%", 19, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineRight, "");
        At(volumeValue, 400, 227, 72, 22);

        At(Caption(side, "Link Caption", "Put on a video"), 36, 312, 436, 18);
        var link = LinkField(side, "YouTube or video link", 36, 340, 436);
        var show = AddButton("Button_Primary", side, "Show", "Show on TV", "Play");
        At((RectTransform)show.transform, 36, 416, 436, 62);
        var tips = Tips(side, 36, 510, 436,
            "Copy", "Link", "Copy the link from the address bar on YouTube",
            "Together", "Users", "Everyone in the lobby sees the same video",
            "Visible", "Eye", "YouTube plays while the TV is on your screen");
        var notice = Notice(side, 36, 510, 436, 184, out var noticeText);

        var back = Footer(stageRoot, 96, 96);
        var screen = root.gameObject.AddComponent<TelevisionScreen>();
        Set(screen, "picture", picture); Set(screen, "idle", idle.gameObject); Set(screen, "loading", loading.gameObject);
        Set(screen, "title", title); Set(screen, "addedBy", addedBy);
        Set(screen, "progress", progress.rectTransform); Set(screen, "elapsed", elapsed); Set(screen, "length", length);
        Set(screen, "stop", stop); Set(screen, "playPause", play);
        Set(screen, "playIcon", playIcon.gameObject); Set(screen, "pauseIcon", pauseIcon.gameObject); Set(screen, "forward", forward);
        Set(screen, "volume", slider.GetComponent<Slider>()); Set(screen, "mute", mute.GetComponent<Button>());
        Set(screen, "soundIcon", sound.gameObject); Set(screen, "mutedIcon", silent.gameObject); Set(screen, "volumeValue", volumeValue);
        Set(screen, "link", link.GetComponent<TMP_InputField>()); Set(screen, "show", show.GetComponent<Button>());
        Set(screen, "help", tips.gameObject); Set(screen, "notice", notice.gameObject); Set(screen, "noticeText", noticeText);
        Set(screen, "back", back);
        Save(root, TelevisionPath);
    }

    static void DrawingWindow()
    {
        var root = Overlay("Drawing", out var stageRoot);
        const float left = 278, mainWidth = 784, sideWidth = 520, gap = 60;
        var main = Card(stageRoot, "Main", left, 70, mainWidth, 880);
        Heading(main, mainWidth, "Drawing board", "Everyone in the lobby draws together");
        Viewport(main, "Board", 36, 131, 712, 712, out var inside);
        var canvas = Stretch(Node("Canvas", inside)).gameObject.AddComponent<RawImage>();
        canvas.color = Color.white; canvas.raycastTarget = false;

        var side = Card(stageRoot, "Tools", left + mainWidth + gap, 70, sideWidth, 880);
        At(Caption(side, "Tool Caption", "Tool"), 36, 30, 448, 18);
        var pen = ToolChoice(side, "Pen", "Pen", "Pen", "A thin line", out var penLook);
        At(pen, 36, 58, 448, 80);
        var eraser = ToolChoice(side, "Eraser", "Eraser", "Eraser", "Wipes a wide line", out var eraserLook);
        At(eraser, 36, 150, 448, 80);
        At(Caption(side, "Board Caption", "Board"), 36, 270, 448, 18);
        var strokes = Label(side, "Strokes", "Strokes on the board: 0", 20, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, "");
        At(strokes, 36, 298, 448, 26);
        var clear = AddButton("Button", side, "Clear", "Clear the board", "Trash");
        At((RectTransform)clear.transform, 36, 342, 448, 62);
        var hostOnly = Node("Host Only", side);
        At(hostOnly, 36, 420, 448, 30);
        Place(Picture(hostOnly, "Icon", Icon("Crown"), Role.Gold).rectTransform, Left, Left, 0, 0, 20, 20);
        var hostText = Label(hostOnly, "Label", "Only the host can clear the board", 17, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft,
            "Only the host can clear the board", true);
        Stretch(hostText.rectTransform, 30, 0, 0, 0);
        hostOnly.gameObject.SetActive(false);
        Tips(side, 36, 726, 448,
            "Draw", "Mouse", "Hold the left mouse button and draw",
            "Together", "Users", "The drawing appears on the board in the lobby");

        var back = Footer(stageRoot, left, 1920 - (left + mainWidth + gap + sideWidth));
        var screen = root.gameObject.AddComponent<DrawingScreen>();
        Set(screen, "canvas", canvas);
        Set(screen, "pen", pen); Set(screen, "penLook", penLook); Set(screen, "eraser", eraser); Set(screen, "eraserLook", eraserLook);
        Set(screen, "clear", clear.GetComponent<Button>()); Set(screen, "hostOnly", hostOnly.gameObject); Set(screen, "strokes", strokes);
        Set(screen, "back", back);
        Save(root, DrawingPath);
    }

    static void LockerWindow()
    {
        var root = Overlay("Locker", out var stageRoot);
        var main = Card(stageRoot, "Photos", 96, 70, 960, 880);
        Heading(main, 960, "Your locker", "Pin photos from your album. Everyone in the lobby sees them.");
        var frame = Viewport(main, "Photo", 36, 131, 888, 592, out var inside);
        var photo = Stretch(Node("Picture", inside)).gameObject.AddComponent<RawImage>();
        photo.color = Color.white; photo.raycastTarget = false;
        var hover = Layer(inside, "Hover", fill, ViewportRadius, Role.Heading, .04f);
        QuietButton(frame.gameObject, hover);
        var noPhotos = EmptyState(inside, "No Photos", "Image", "No saved photos yet",
            "Take photos with the camera: K takes it out, the left mouse button shoots", 620, 64, 26);
        noPhotos.gameObject.SetActive(false);
        var controls = Stretch(Node("Controls", frame));
        var counterPill = Node("Counter", controls);
        Place(counterPill, TopLeft, TopLeft, 16, -16, 220, 44);
        Layer(counterPill, "Back", fill, 22, Role.Ink, ZoomBack);
        var counter = Label(counterPill, "Label", "Photo 1 of 3", 17, FontRole.Strong, Role.Heading, TextAlignmentOptions.Center, "");
        Stretch(counter.rectTransform, 12, 0, 12, 0);
        var zoom = Node("Zoom", controls);
        Place(zoom, TopRight, TopRight, -16, -16, 48, 48);
        Round(zoom, "Back", Role.Ink, ZoomBack);
        Place(Picture(zoom, "Icon", Icon("Expand"), Role.Heading).rectTransform, Center, Center, 0, 0, 22, 22);
        var previous = RoundButton(controls, "Previous Photo", "Left", 60, 28, false, out _);
        Place((RectTransform)previous.transform, Left, Left, 20, 0, 60, 60);
        var next = RoundButton(controls, "Next Photo", "Right", 60, 28, false, out _);
        Place((RectTransform)next.transform, Right, Right, -20, 0, 60, 60);
        var pin = AddButton("Button_Primary", main, "Pin", "Pin the photo", "Pin");
        At((RectTransform)pin.transform, 36, 751, 420, 62);
        var pinHint = Label(main, "Pin Hint", "Choose a slot on the right, then pin the photo", 17, FontRole.Body, Role.MutedText,
            TextAlignmentOptions.MidlineLeft, "Choose a slot on the right, then pin the photo", true);
        pinHint.textWrappingMode = TextWrappingModes.Normal;
        At(pinHint, 484, 751, 440, 62);

        var side = Card(stageRoot, "Locker", 1116, 70, 708, 880);
        At(Caption(side, "Slots Caption", "On the locker"), 36, 30, 380, 18);
        var door = Spawn(Kit + "/ChipButton.prefab", side, "Door");
        Place((RectTransform)door.transform, TopRight, TopRight, -36, -20, 200, 38);
        Child(door, "Icon").GetComponent<Image>().sprite = Icon("Door");
        var doorLabel = Child(door, "Label").GetComponent<TMP_Text>();
        Localize(doorLabel, "Open the door");
        var grid = Node("Slots", side);
        At(grid, 36, 72, 636, 284);
        var slotViews = new List<Object>();
        for (int i = 0; i < 6; i++)
        {
            var slot = Spawn(LockerSlotPath, grid, "Slot " + (i + 1));
            At((RectTransform)slot.transform, (i % 3) * 218, (i / 3) * 151, 200, 133);
            slotViews.Add(slot.GetComponent<LockerSlotView>());
        }
        var enlargePinned = AddButton("Button_Quiet", side, "Enlarge Pinned", "Enlarge", "Expand");
        At((RectTransform)enlargePinned.transform, 36, 378, 240, 52);
        var slotHint = Label(side, "Slot Hint", "Click a slot to choose it", 17, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft,
            "Click a slot to choose it", true);
        slotHint.textWrappingMode = TextWrappingModes.Normal;
        At(slotHint, 296, 378, 376, 52);
        Rule(side, 36, 456, 636);

        At(Caption(side, "Outfits Caption", "Outfit memories"), 36, 480, 636, 18);
        var box = Node("Outfit Box", side);
        At(box, 36, 508, 636, 190);
        Layer(box, "Back", fill, 24, Role.Row);
        var outfit = Stretch(Node("Outfit", box));
        var previousOutfit = RoundButton(outfit, "Previous Outfit", "Left", 52, 24, false, out _);
        Place((RectTransform)previousOutfit.transform, Left, Left, 18, 0, 52, 52);
        var nextOutfit = RoundButton(outfit, "Next Outfit", "Right", 52, 24, false, out _);
        Place((RectTransform)nextOutfit.transform, Right, Right, -18, 0, 52, 52);
        var outfitTitle = Label(outfit, "Title", "Outfit 1 of 3 · round 2", 20, FontRole.Strong, Role.Heading, TextAlignmentOptions.Center, "");
        At(outfitTitle, 90, 34, 456, 26);
        var outfitItems = Label(outfit, "Items", "Hat, Scarf", 18, FontRole.Body, Role.MutedText, TextAlignmentOptions.Top, "");
        outfitItems.textWrappingMode = TextWrappingModes.Normal; outfitItems.overflowMode = TextOverflowModes.Ellipsis;
        At(outfitItems, 90, 72, 456, 92);
        var noOutfits = EmptyState(box, "No Outfits", "Hanger", "No saved outfits yet", "Save your chosen outfits during the runway show", 560, 36, 20);
        noOutfits.gameObject.SetActive(false);
        var wear = AddButton("Button", side, "Wear", "Wear outfit", "Hanger");
        At((RectTransform)wear.transform, 36, 714, 636, 62);
        var help = Label(side, "Help", "Click a photo to enlarge it", 17, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft,
            "Click a photo to enlarge it", true);
        At(help, 36, 798, 636, 46);
        var notice = Notice(side, 36, 798, 636, 46, out var noticeText);

        var back = Footer(stageRoot, 96, 96);
        var screen = root.gameObject.AddComponent<LockerScreen>();
        Set(screen, "photo", photo); Set(screen, "enlarge", frame.GetComponent<Button>()); Set(screen, "noPhotos", noPhotos.gameObject);
        Set(screen, "photoControls", controls.gameObject); Set(screen, "counter", counter);
        Set(screen, "previousPhoto", previous); Set(screen, "nextPhoto", next); Set(screen, "pin", pin.GetComponent<Button>());
        Set(screen, "slots", slotViews.ToArray()); Set(screen, "door", door.GetComponent<Button>()); Set(screen, "doorLabel", doorLabel);
        Set(screen, "enlargePinned", enlargePinned.GetComponent<Button>());
        Set(screen, "outfit", outfit.gameObject); Set(screen, "outfitTitle", outfitTitle); Set(screen, "outfitItems", outfitItems);
        Set(screen, "noOutfits", noOutfits.gameObject); Set(screen, "previousOutfit", previousOutfit); Set(screen, "nextOutfit", nextOutfit);
        Set(screen, "wear", wear.GetComponent<Button>());
        Set(screen, "notice", notice.gameObject); Set(screen, "noticeText", noticeText); Set(screen, "help", help.gameObject);
        Set(screen, "back", back);
        Save(root, LockerPath);
    }

    public static string RestyleViewer()
    {
        Prepare();
        var contents = PrefabUtility.LoadPrefabContents(ViewerPath);
        try
        {
            var viewer = contents.GetComponent<LockerPhotoViewer>();
            for (int i = contents.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(contents.transform.GetChild(i).gameObject);
            var panel = Stretch(Node("Panel", contents.transform));
            panel.gameObject.AddComponent<ProjectSvinThemeScope>();
            var dim = panel.gameObject.AddComponent<Image>(); dim.raycastTarget = true;
            Themed(panel.gameObject, Role.Shade, JukeboxShade);
            var window = Node("Window", panel);
            Place(window, Center, Center, 0, 0, 1050, 800);
            LipLayer(window, 30, Role.Lip);
            Layer(window, "Backing", fill, 30, Role.Ink);
            Layer(window, "Body", fill, 30, Role.Panel).raycastTarget = true;
            Layer(window, "Border", ringThin, 30, Role.Line, .77f);
            var area = Stretch(Node("Photo Area", window), 28, 112, 28, 28);
            var clip = Layer(area, "Clip", fill, ViewportRadius, Role.Ink);
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var shape = clip.gameObject.AddComponent<AspectRatioFitter>();
            shape.aspectMode = AspectRatioFitter.AspectMode.FitInParent; shape.aspectRatio = 1.5f;
            var photo = Stretch(Node("Photo", clip.transform)).gameObject.AddComponent<RawImage>();
            photo.color = Color.white; photo.raycastTarget = false;
            var full = AddButton("Button", window, "Full Screen", "Full screen", "Expand");
            Place((RectTransform)full.transform, BottomLeft, BottomLeft, 28, 28, 280, 62);
            Retheme(Child(full, "Face/Body"), Role.Raised);
            var close = AddButton("Button", window, "Close", "Close", "Close");
            Place((RectTransform)close.transform, BottomRight, BottomRight, -28, 28, 220, 62);
            Retheme(Child(close, "Face/Body"), Role.Raised);
            var hint = Spawn(Kit + "/KeyHint.prefab", window, "Hint");
            Place((RectTransform)hint.transform, BottomRight, BottomRight, -264, 39, 120, 40);
            hint.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
            Child(hint, "Label").gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
            Set(viewer, "panel", panel.gameObject); Set(viewer, "window", window); Set(viewer, "photo", photo);
            Set(viewer, "photoShape", shape); Set(viewer, "fullScreen", full.GetComponent<Button>()); Set(viewer, "close", close.GetComponent<Button>());
            RecordAll(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, ViewerPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return "viewer restyled";
    }

    public static string WireWindows()
    {
        var log = new StringBuilder();
        var contents = PrefabUtility.LoadPrefabContents(PanelPath);
        try
        {
            var panel = contents.GetComponent<LobbyPanel>();
            var parent = Child(contents, "Social object panel");
            var television = Swap(parent, "Television", TelevisionPath, "Television", false);
            var drawing = Swap(parent, "Drawing Board", DrawingPath, "Drawing", false);
            var locker = Swap(parent, "Locker", LockerPath, "Locker", false);
            Set(panel, "televisionScreen", television.GetComponent<TelevisionScreen>());
            Set(panel, "drawingScreen", drawing.GetComponent<DrawingScreen>());
            Set(panel, "lockerScreen", locker.GetComponent<LockerScreen>());
            foreach (var view in new[] { television, drawing, locker }) RecordAll(view);
            Empty(panel, log);
            PrefabUtility.SaveAsPrefabAsset(contents, PanelPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        return log.Length == 0 ? "windows wired" : log.ToString();
    }
}
