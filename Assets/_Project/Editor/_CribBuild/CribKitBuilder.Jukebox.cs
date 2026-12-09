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
    const string JukeboxPath = Session + "/Jukebox.prefab";
    const string TrackRowPath = Kit + "/JukeboxTrack.prefab";
    const string QueueRowPath = Kit + "/JukeboxQueueRow.prefab";
    const string JukeboxStringsPath = "output/ui_tools/strings_jukebox.json";

    public static float JukeboxShade = 1f, TrackLitFill = .53f, ListenLip = .2f, AddLip = .27f;
    public static float BarTrack = 1.33f, RoundFill = 1f, RoundRing = .55f, DiscRing = 1f;

    public static string BuildJukebox()
    {
        Prepare();
        try { TrackRow(); QueueRow(); JukeboxWindow(); }
        finally { Finish(); }
        return "jukebox built";
    }

    public static string JukeboxStrings() => AddStrings(JukeboxStringsPath);

    static Image Round(Transform parent, string name, Role role, float opacity = 1)
    {
        var image = Disc(parent, name, role, opacity);
        Stretch(image.rectTransform);
        return image;
    }

    static RectTransform Card(Transform parent, string name, float x, float y, float width, float height)
    {
        var card = Node(name, parent);
        At(card, x, y, width, height);
        LipLayer(card, 30, Role.Lip);
        Layer(card, "Backing", fill, 30, Role.Ink);
        Layer(card, "Body", fill, 30, Role.Panel);
        Layer(card, "Border", ringThin, 30, Role.Line, .77f);
        return card;
    }

    static TextMeshProUGUI Clipped(TextMeshProUGUI label)
    {
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.margin = new Vector4(label.margin.x, -4, label.margin.z, -4);
        return label;
    }

    static Image Spinner(Transform parent, Role role, float size)
    {
        var picture = Picture(parent, "Loading", Icon("Spinner"), role);
        Size(picture, size, size);
        picture.rectTransform.sizeDelta = new Vector2(size, size);
        Set(picture.gameObject.AddComponent<ProjectSvinSpin>(), "secondsPerTurn", .9f);
        return picture;
    }

    static RectTransform Centered(Transform parent, string name, float spacing)
    {
        var content = Stretch(Node(name, parent));
        Group<HorizontalLayoutGroup>(content, 0, 0, 0, 0, spacing, TextAnchor.MiddleCenter, false, false);
        return content;
    }

    static void TrackRow()
    {
        var root = Node("JukeboxTrack", null); root.sizeDelta = new Vector2(888, 80);
        Size(root, 888, 80);
        var hit = Stretch(Node("Hit", root)).gameObject.AddComponent<Image>();
        hit.color = Color.clear; hit.raycastTarget = true;
        var idle = Stretch(Node("Idle", root));
        Layer(idle, "Back", fill, 40, Role.Row);
        var lit = Stretch(Node("Lit", root));
        Layer(lit, "Back", fill, 40, Role.Row);
        Layer(lit, "Fill", fill, 40, Role.AccentSoft, TrackLitFill);
        Layer(lit, "Ring", ringThin, 40, Role.Accent);

        var listen = Node("Listen", root);
        At(listen, 10, 13, 54, 54);
        var listenIdle = Stretch(Node("Idle", listen));
        var listenLip = Round(listenIdle, "Lip", Role.Lip, ListenLip);
        listenLip.rectTransform.offsetMin = new Vector2(0, -3); listenLip.rectTransform.offsetMax = new Vector2(0, -3);
        Round(listenIdle, "Body", Role.Raised);
        Place(Picture(listenIdle, "Play", Icon("Play"), Role.Text).rectTransform, Center, Center, 0, 0, 22, 22);
        var listenLit = Stretch(Node("Lit", listen));
        Round(listenLit, "Body", Role.Accent);
        var pause = Picture(listenLit, "Pause", Icon("Pause"), Role.PrimaryText);
        Place(pause.rectTransform, Center, Center, 0, 0, 22, 22);
        var spinner = Spinner(listenLit, Role.PrimaryText, 22);
        Place(spinner.rectTransform, Center, Center, 0, 0, 22, 22);
        spinner.gameObject.SetActive(false);
        var listenHover = Round(listen, "Hover", Role.Heading, .06f);
        QuietButton(listen.gameObject, listenHover);

        var title = Clipped(Label(root, "Title", "Track", 21, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, ""));
        At(title, 84, 18, 450, 25);
        var artist = Clipped(Label(root, "Artist", "Artist", 17, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft, ""));
        At(artist, 84, 43, 450, 20);
        var duration = Label(root, "Duration", "3:24", 18, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineRight, "");
        At(duration, 592, 29, 76, 22);

        var web = Node("Web", root);
        At(web, 546, 22, 36, 36);
        Round(web, "Body", Role.Button);
        var webHover = Round(web, "Hover", Role.Heading, .08f);
        Place(Picture(web, "Icon", Icon("Link"), Role.Text).rectTransform, Center, Center, 0, 0, 18, 18);
        QuietButton(web.gameObject, webHover);
        web.gameObject.SetActive(false);

        var add = Node("Add", root);
        At(add, 684, 16, 190, 48);
        var addIdle = Stretch(Node("Idle", add));
        var idleLip = Layer(addIdle, "Lip", fill, 16, Role.Lip, AddLip);
        idleLip.rectTransform.offsetMin = new Vector2(0, -3); idleLip.rectTransform.offsetMax = new Vector2(0, -3);
        Layer(addIdle, "Body", fill, 16, Role.Raised);
        Layer(addIdle, "Border", ringThick, 16, Role.Line);
        var ready = Centered(addIdle, "Content", 8);
        var plus = Picture(ready, "Plus", Icon("Plus"), Role.Heading); Size(plus, 22, 22);
        var wait = Spinner(ready, Role.Heading, 20);
        wait.gameObject.SetActive(false);
        var readyLabel = Label(ready, "Label", "Queue", 14, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, "Queue");
        readyLabel.fontStyle = FontStyles.UpperCase; readyLabel.characterSpacing = 4;

        var addDone = Stretch(Node("Done", add));
        var doneLip = Layer(addDone, "Lip", fill, 16, Role.Ink, .18f);
        doneLip.rectTransform.offsetMin = new Vector2(0, -3); doneLip.rectTransform.offsetMax = new Vector2(0, -3);
        Layer(addDone, "Body", fill, 16, Role.Good);
        var done = Centered(addDone, "Content", 8);
        var check = Picture(done, "Check", Icon("Check"), Role.Ink); Size(check, 22, 22);
        var note = Picture(done, "Music", Icon("Music"), Role.Ink); Size(note, 20, 20);
        note.gameObject.SetActive(false);
        var doneLabel = Label(done, "Label", "Queued", 14, FontRole.Strong, Role.Ink, TextAlignmentOptions.MidlineLeft, "Queued");
        doneLabel.fontStyle = FontStyles.UpperCase; doneLabel.characterSpacing = 4;
        addDone.gameObject.SetActive(false);
        var addHover = Layer(add, "Hover", fill, 16, Role.Heading, .04f);
        QuietButton(add.gameObject, addHover);
        var addLook = add.gameObject.AddComponent<ProjectSvinChoice>();
        Set(addLook, "selectedParts", new[] { addDone.gameObject });
        Set(addLook, "idleParts", new[] { addIdle.gameObject });
        Set(addLook, "selected", false);

        var look = root.gameObject.AddComponent<ProjectSvinChoice>();
        Set(look, "selectedParts", new[] { lit.gameObject, listenLit.gameObject });
        Set(look, "idleParts", new[] { idle.gameObject, listenIdle.gameObject });
        Set(look, "selected", false);
        lit.gameObject.SetActive(false);
        listenLit.gameObject.SetActive(false);

        var row = root.gameObject.AddComponent<JukeboxTrackRow>();
        Set(row, "listen", listen.GetComponent<Button>()); Set(row, "look", look);
        Set(row, "listening", pause.gameObject); Set(row, "loading", spinner.gameObject);
        Set(row, "title", title); Set(row, "artist", artist); Set(row, "duration", duration);
        Set(row, "web", web.GetComponent<Button>());
        Set(row, "add", add.GetComponent<Button>()); Set(row, "addLook", addLook);
        Set(row, "readyLabel", readyLabel); Set(row, "readyIcon", plus.gameObject); Set(row, "waitIcon", wait.gameObject);
        Set(row, "doneLabel", doneLabel); Set(row, "queuedIcon", check.gameObject); Set(row, "playingIcon", note.gameObject);
        Save(root, TrackRowPath);
    }

    static void QueueRow()
    {
        var root = Node("JukeboxQueueRow", null); root.sizeDelta = new Vector2(636, 64);
        Size(root, -1, 64);
        Layer(root, "Back", fill, 32, Role.Row);
        var face = Face(root, 24);
        At(face, 8, 8, 48, 48);
        var title = Clipped(Label(root, "Title", "Track", 19, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, ""));
        At(title, 74, 10, 462, 24);
        var addedBy = Clipped(Label(root, "Added By", "added by Guest", 16, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft, ""));
        At(addedBy, 74, 34, 462, 20);
        var duration = Label(root, "Duration", "3:51", 17, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineRight, "");
        At(duration, 550, 22, 70, 20);
        var row = root.gameObject.AddComponent<JukeboxQueueRow>();
        Set(row, "face", face); Set(row, "title", title); Set(row, "addedBy", addedBy); Set(row, "duration", duration);
        Save(root, QueueRowPath);
    }

    static Button RoundButton(Transform parent, string name, string icon, float size, float iconSize, bool primary, out Image picture)
    {
        var root = Node(name, parent);
        root.sizeDelta = new Vector2(size, size);
        float drop = primary ? 6 : 5;
        var lipDisc = Disc(root, "Lip", primary ? Role.PrimaryLip : Role.Lip);
        Stretch(lipDisc.rectTransform, 0, -drop, 0, drop);
        var face = Stretch(Node("Face", root));
        if (!primary) Round(face, "Backing", Role.Ink);
        Round(face, "Body", primary ? Role.PrimaryButton : Role.Button, primary ? 1 : RoundFill);
        var hover = Round(face, "Hover", Role.Heading, primary ? .12f : .04f);
        if (!primary) Layer(face, "Ring", ringThin, size / 2, Role.Line, RoundRing);
        picture = Picture(face, "Icon", Icon(icon), primary ? Role.PrimaryText : Role.Text);
        Place(picture.rectTransform, Center, Center, 0, 0, iconSize, iconSize);
        return Pressable(root, face, hover);
    }

    static Button LinkChip(Transform parent, string name, string source, out TMP_Text label)
    {
        var chip = Node(name, parent);
        Group<HorizontalLayoutGroup>(chip, 14, 16, 0, 0, 8, TextAnchor.MiddleCenter, false, false);
        Size(chip, -1, 38);
        Ignore(Layer(chip, "Back", fill, 19, Role.Row));
        var hover = Layer(chip, "Hover", fill, 19, Role.Heading, .04f); Ignore(hover);
        Ignore(Layer(chip, "Border", ringThick, 19, Role.Line));
        Size(Picture(chip, "Icon", Icon("Link"), Role.MutedText), 16, 16);
        label = Label(chip, "Label", source, 15, FontRole.Strong, Role.Text, TextAlignmentOptions.Midline, source);
        QuietButton(chip.gameObject, hover);
        return chip.GetComponent<Button>();
    }

    static void JukeboxWindow()
    {
        var root = Node("Jukebox", null); Stretch(root);
        root.gameObject.AddComponent<ProjectSvinThemeScope>();
        var dim = Stretch(Node("Shade", root));
        dim.gameObject.AddComponent<Image>().raycastTarget = true;
        Themed(dim.gameObject, Role.Shade, JukeboxShade);

        var stage = Node("Stage", root);
        Place(stage, Center, Center, 0, 0, 1920, 1080);
        stage.gameObject.AddComponent<ProjectSvinFit>();

        var main = Card(stage, "Main", 96, 70, 960, 880);
        At(Label(main, "Title", "Jukebox", 34, FontRole.Heading, Role.Heading, TextAlignmentOptions.MidlineLeft, "Jukebox", true), 36, 30, 888, 40);
        At(Label(main, "Subtitle", "Everyone in the lobby hears the music", 23, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft,
            "Everyone in the lobby hears the music", true), 36, 79, 888, 30);

        var search = Spawn(Kit + "/Input.prefab", main, "Search");
        At((RectTransform)search.transform, 36, 131, 888, 60);
        Child(search, "Body").GetComponent<Image>().pixelsPerUnitMultiplier = 32f / 18;
        var searchBorder = Child(search, "Border").GetComponent<Image>();
        searchBorder.sprite = ring; searchBorder.pixelsPerUnitMultiplier = 32f / 18;
        Stretch((RectTransform)Child(search, "Text Area"), 68, 4, 264, 4);
        SetLabel(search, "Text Area/Placeholder", "Song, artist or link");
        foreach (string part in new[] { "Text Area/Placeholder", "Text Area/Text" }) Child(search, part).GetComponent<TMP_Text>().fontSize = 23;
        var field = search.GetComponent<TMP_InputField>();
        field.pointSize = 23;
        var magnifier = Node("Search Button", search.transform);
        Place(magnifier, Left, Left, 14, 0, 46, 46);
        var magnifierHover = Round(magnifier, "Hover", Role.Heading, .06f);
        Place(Picture(magnifier, "Icon", Icon("Search"), Role.MutedText).rectTransform, Center, Center, 0, 0, 24, 24);
        QuietButton(magnifier.gameObject, magnifierHover);
        var sourceNote = Label(search.transform, "Source", "music from Audius", 16, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineRight, "", true);
        Place(sourceNote.rectTransform, Right, Right, -20, 0, 240, 24);

        var list = Node("List", main);
        At(list, 36, 209, 888, 530);
        Group<VerticalLayoutGroup>(list, 0, 0, 0, 0, 10, TextAnchor.UpperLeft, false, false);
        var rows = new List<Object>();
        for (int i = 1; i <= 6; i++) rows.Add(Spawn(TrackRowPath, list, "Track " + i).GetComponent<JukeboxTrackRow>());
        var listStatus = Label(main, "List Status", "Searching music…", 20, FontRole.Strong, Role.MutedText, TextAlignmentOptions.Center, "");
        listStatus.textWrappingMode = TextWrappingModes.Normal;
        At(listStatus, 36, 209, 888, 80);
        listStatus.gameObject.SetActive(false);

        var help = Label(main, "Help", "Not found? Find it on YouTube and paste the link into the TV.", 17, FontRole.Body, Role.MutedText,
            TextAlignmentOptions.MidlineLeft, "Not found? Find it on YouTube and paste the link into the TV.", true);
        help.textWrappingMode = TextWrappingModes.Normal;
        At(help, 36, 774, 630, 52);
        var notice = Node("Notice", main);
        At(notice, 36, 774, 630, 52);
        Place(Picture(notice, "Icon", Icon("Warning"), Role.Gold).rectTransform, Left, Left, 0, 0, 24, 24);
        var noticeText = Label(notice, "Label", "Problem", 17, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, "", true);
        noticeText.textWrappingMode = TextWrappingModes.Normal;
        Stretch(noticeText.rectTransform, 36, 0, 0, 0);
        notice.gameObject.SetActive(false);
        var youtube = SmallButton(main, "YouTube", "Find on YouTube", "Search", 232);
        At((RectTransform)youtube.transform, 692, 776, 232, 48);

        var now = Card(stage, "Now", 1116, 70, 708, 880);
        At(Caption(now, "Now Caption", "Now playing"), 36, 30, 636, 18);
        var ringDisc = Disc(now, "Disc Ring", Role.Row, DiscRing);
        At(ringDisc, 31, 61, 180, 180);
        var discRoot = Node("Disc", now);
        Place(discRoot, TopLeft, Center, 36 + 85, -(66 + 85), 170, 170);
        var vinyl = discRoot.gameObject.AddComponent<Image>();
        vinyl.sprite = Shape("Vinyl"); vinyl.raycastTarget = false;
        Place(Disc(discRoot, "Label", Role.Accent).rectTransform, Center, Center, 0, 0, 64, 64);
        Place(Disc(discRoot, "Hole", Role.Ink).rectTransform, Center, Center, 0, 0, 11, 11);
        var spin = discRoot.gameObject.AddComponent<ProjectSvinSpin>();
        Set(spin, "secondsPerTurn", 3.2f);
        spin.enabled = false;

        var info = Node("Info", now);
        At(info, 232, 66, 440, 170);
        Group<VerticalLayoutGroup>(info, 0, 0, 0, 0, 6, TextAnchor.MiddleLeft, true, false);
        var title = Clipped(Label(info, "Title", "Nothing playing yet", 30, FontRole.Heading, Role.Heading, TextAlignmentOptions.MidlineLeft, "", true));
        Size(title, -1, 36);
        var artist = Clipped(Label(info, "Artist", "Find a track and add it to the queue", 21, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft, "", true));
        Size(artist, -1, 26);
        var addedBy = Clipped(Label(info, "Added By", "added by Guest", 17, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft, "", false, .8f));
        Size(addedBy, -1, 22);
        addedBy.gameObject.SetActive(false);
        var links = Node("Links", info);
        Size(links, -1, 48);
        Group<HorizontalLayoutGroup>(links, 0, 0, 10, 0, 10, TextAnchor.MiddleLeft, false, false);
        var license = LinkChip(links, "License", "", out var licenseText);
        licenseText.text = "CC BY 4.0";
        var source = LinkChip(links, "Source", "Track page", out _);
        links.gameObject.SetActive(false);

        var bar = Layer(now, "Bar", fill, 7, Role.Track, BarTrack);
        At(bar, 36, 260, 636, 14);
        var progress = Layer(bar.transform, "Fill", fill, 7, Role.Accent);
        progress.rectTransform.anchorMax = new Vector2(.35f, 1);
        progress.gameObject.SetActive(false);
        var elapsed = Label(now, "Elapsed", "0:00", 18, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "");
        At(elapsed, 36, 284, 200, 22);
        var length = Label(now, "Length", "0:00", 18, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineRight, "");
        At(length, 472, 284, 200, 22);

        var previous = RoundButton(now, "Previous", "Prev", 60, 28, false, out _);
        At(previous, 225, 337, 60, 60);
        var play = RoundButton(now, "Play", "Play", 86, 36, true, out var playIcon);
        At(play, 311, 324, 86, 86);
        var pauseIcon = Picture(Child(play.gameObject, "Face"), "Pause Icon", Icon("Pause"), Role.PrimaryText);
        Place(pauseIcon.rectTransform, Center, Center, 0, 0, 36, 36);
        pauseIcon.gameObject.SetActive(false);
        var skip = RoundButton(now, "Skip", "Next", 60, 28, false, out _);
        At(skip, 423, 337, 60, 60);
        var voted = Layer(skip.transform, "Voted", ring, 36, Role.Accent);
        Grow(voted.rectTransform, 6, 6, 6, 6);
        voted.transform.SetAsFirstSibling();
        voted.gameObject.SetActive(false);
        var votes = Label(now, "Votes", "Skip: 1 of 3", 19, FontRole.Strong, Role.MutedText, TextAlignmentOptions.Center, "");
        At(votes, 36, 422, 636, 23);
        votes.gameObject.SetActive(false);

        At(Caption(now, "Queue Caption", "Up next"), 36, 463, 636, 18);
        var queueList = Node("Queue", now);
        At(queueList, 36, 491, 636, 268);
        Group<VerticalLayoutGroup>(queueList, 0, 0, 0, 0, 10, TextAnchor.UpperLeft, true, false);
        var queueRows = new List<Object>();
        for (int i = 1; i <= 3; i++) queueRows.Add(Spawn(QueueRowPath, queueList, "Queued " + i).GetComponent<JukeboxQueueRow>());
        var queueStatus = Label(queueList, "Status", "The queue is empty", 18, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "");
        queueStatus.margin = new Vector4(10, 0, 0, 0);
        Size(queueStatus, -1, 30);

        At(Caption(now, "Volume Caption", "Volume · only for you"), 36, 768, 636, 18);
        var mute = Spawn(Kit + "/IconButton.prefab", now, "Mute");
        At((RectTransform)mute.transform, 36, 794, 52, 52);
        var sound = Child(mute, "Face/Icon");
        sound.GetComponent<Image>().sprite = Icon("Volume");
        var silent = Picture(Child(mute, "Face"), "Icon Muted", Icon("Mute"), Role.Danger);
        Place(silent.rectTransform, Center, Center, 0, 0, 24, 24);
        silent.gameObject.SetActive(false);
        var slider = Spawn(Kit + "/Slider.prefab", now, "Volume");
        At((RectTransform)slider.transform, 104, 804, 480, 32);
        var volumeValue = Label(now, "Volume Value", "35%", 19, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineRight, "");
        At(volumeValue, 592, 809, 80, 22);

        var back = AddButton("Button", stage, "Back", "Back", "Left");
        At((RectTransform)back.transform, 96, 982, 240, 62);
        Retheme(Child(back, "Face/Body"), Role.Raised);
        var hint = Spawn(Kit + "/KeyHint.prefab", stage, "Hint");
        Place((RectTransform)hint.transform, TopRight, TopRight, -96, -993, 420, 40);
        hint.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
        SetLabel(hint, "Label", "back to the lobby");
        var hintLabel = Child(hint, "Label").GetComponent<TMP_Text>();
        hintLabel.fontSize = 21;
        Retheme(hintLabel.transform, Role.Heading);

        var screen = root.gameObject.AddComponent<JukeboxScreen>();
        Set(screen, "search", field); Set(screen, "searchButton", magnifier.GetComponent<Button>()); Set(screen, "catalogNote", sourceNote);
        Set(screen, "rows", rows.ToArray()); Set(screen, "listStatus", listStatus);
        Set(screen, "notice", notice.gameObject); Set(screen, "noticeText", noticeText);
        Set(screen, "help", help.gameObject); Set(screen, "youtube", youtube.GetComponent<Button>());
        Set(screen, "disc", spin); Set(screen, "title", title); Set(screen, "artist", artist); Set(screen, "addedBy", addedBy);
        Set(screen, "links", links.gameObject); Set(screen, "license", license); Set(screen, "licenseText", licenseText); Set(screen, "source", source);
        Set(screen, "progress", progress.rectTransform); Set(screen, "elapsed", elapsed); Set(screen, "length", length);
        Set(screen, "previous", previous); Set(screen, "playPause", play);
        Set(screen, "playIcon", playIcon.gameObject); Set(screen, "pauseIcon", pauseIcon.gameObject);
        Set(screen, "skip", skip); Set(screen, "voted", voted.gameObject); Set(screen, "votes", votes);
        Set(screen, "volume", slider.GetComponent<Slider>()); Set(screen, "mute", mute.GetComponent<Button>());
        Set(screen, "soundIcon", sound.gameObject); Set(screen, "mutedIcon", silent.gameObject); Set(screen, "volumeValue", volumeValue);
        Set(screen, "queue", queueRows.ToArray()); Set(screen, "queueStatus", queueStatus);
        Set(screen, "back", back.GetComponent<Button>());
        root.gameObject.AddComponent<JukeboxPreview>();
        root.GetComponent<AudioSource>().playOnAwake = false;
        Save(root, JukeboxPath);
    }

    public static string WireJukebox()
    {
        var log = new StringBuilder();
        var contents = PrefabUtility.LoadPrefabContents(PanelPath);
        try
        {
            var panel = contents.GetComponent<LobbyPanel>();
            var view = Swap(Child(contents, "Social object panel"), "Jukebox", JukeboxPath, "Jukebox", false);
            Set(panel, "jukeboxScreen", view.GetComponent<JukeboxScreen>());
            Set(panel, "musicPreview", view.GetComponent<JukeboxPreview>());
            RecordAll(view);
            Empty(panel, log);
            PrefabUtility.SaveAsPrefabAsset(contents, PanelPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        return log.Length == 0 ? "jukebox wired" : log.ToString();
    }
}
