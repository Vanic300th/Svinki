using System;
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
    static Image Disc(Transform parent, string name, Role role, float opacity = 1)
    {
        var rect = Node(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = circle; image.raycastTarget = false;
        Themed(rect.gameObject, role, opacity);
        return image;
    }

    static PigPortrait Face(Transform parent, float iconSize)
    {
        var disc = Disc(parent, "Face", Role.IconTile);
        disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var icon = Picture(disc.transform, "Icon", Icon("User"), Role.Text);
        Place(icon.rectTransform, Center, Center, 0, 0, iconSize, iconSize);
        var head = Stretch(Node("Picture", disc.transform)).gameObject.AddComponent<RawImage>();
        head.raycastTarget = false; head.enabled = false;
        var portrait = disc.gameObject.AddComponent<PigPortrait>();
        Set(portrait, "picture", head); Set(portrait, "placeholder", icon.gameObject);
        return portrait;
    }

    static GameObject HostBadge(Transform parent, float height, float iconSize, float textSize)
    {
        var host = Node("Host Badge", parent); Size(host, -1, height);
        Group<HorizontalLayoutGroup>(host, 11, 12, 0, 0, 6, TextAnchor.MiddleCenter, false, false);
        Ignore(Layer(host, "Back", fill, height / 2, Role.Gold));
        Size(Picture(host, "Icon", Icon("Crown"), Role.Ink), iconSize, iconSize);
        var label = Label(host, "Label", "Host", textSize, FontRole.Strong, Role.Ink, TextAlignmentOptions.Midline, "Host");
        label.fontStyle = FontStyles.UpperCase; label.characterSpacing = 6;
        Size(label, 34);
        return host.gameObject;
    }

    static void PlayerRow()
    {
        var root = Node("PlayerRow", null); root.sizeDelta = new Vector2(996, 86);
        Size(root, -1, 86, 1);
        Layer(root, "Back", fill, 43, Role.Row);
        var own = Layer(root, "Own Ring", ring, 43, Role.Accent);
        own.gameObject.SetActive(false);

        var face = Face(root, 28);
        Place((RectTransform)face.transform, Left, Left, 12, 0, 56, 56);

        var who = Node("Who", root);
        Place(who, Left, Left, 92, 0, 402, 40);
        Group<HorizontalLayoutGroup>(who, 0, 0, 0, 0, 12, TextAnchor.MiddleLeft, false, false);
        var name = Label(who, "Name", "Player", 22, FontRole.Strong, Role.Text);
        name.overflowMode = TextOverflowModes.Ellipsis;
        var host = HostBadge(who, 26, 14, 13);
        var state = Label(who, "State", "reconnecting", 17, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "");

        var note = Label(root, "Own Note", "this is you", 21, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "this is you");
        Place(note.rectTransform, Left, Left, 510, 0, 400, 28);
        note.gameObject.SetActive(false);

        var voice = Stretch(Node("Voice", root));
        var level = Stretch(Node("Level", voice));
        var group = level.gameObject.AddComponent<CanvasGroup>();
        var slider = Spawn(Kit + "/Slider.prefab", level, "Volume");
        Place((RectTransform)slider.transform, Left, Left, 510, 0, 270, 32);
        var control = slider.GetComponent<Slider>();
        control.wholeNumbers = true; control.minValue = 0; control.maxValue = 100; control.value = 100;
        var value = Label(level, "Value", "100", 19, FontRole.Strong, Role.Text, TextAlignmentOptions.Center);
        Place(value.rectTransform, Left, Left, 788, 0, 58, 26);
        var mute = Spawn(Kit + "/IconButton.prefab", voice, "Mute");
        Place((RectTransform)mute.transform, Left, Left, 856, 0, 52, 52);
        var sound = Child(mute, "Face/Icon");
        sound.GetComponent<Image>().sprite = Icon("Volume");
        var silent = Picture(Child(mute, "Face"), "Icon Muted", Icon("Mute"), Role.Danger);
        Place(silent.rectTransform, Center, Center, 0, 0, 24, 24);
        var look = mute.AddComponent<ProjectSvinChoice>();
        Set(look, "selectedParts", new[] { silent.gameObject });
        Set(look, "idleParts", new[] { sound.gameObject });
        Set(look, "selected", false);
        silent.gameObject.SetActive(false);

        var kick = Spawn(Kit + "/IconButton.prefab", root, "Kick");
        Place((RectTransform)kick.transform, Left, Left, 926, 0, 52, 52);
        Retheme(Child(kick, "Face/Icon"), Role.Danger);
        ((RectTransform)Child(kick, "Face/Icon")).sizeDelta = new Vector2(20, 20);

        var row = root.gameObject.AddComponent<SessionPlayerRow>();
        Set(row, "face", face); Set(row, "playerName", name); Set(row, "state", state); Set(row, "hostBadge", host);
        Set(row, "ownRing", own.gameObject); Set(row, "ownNote", note.gameObject);
        Set(row, "voice", voice.gameObject); Set(row, "volume", control); Set(row, "volumeValue", value); Set(row, "volumeGroup", group);
        Set(row, "mute", mute.GetComponent<Button>()); Set(row, "muteLook", look);
        Set(row, "kick", kick.GetComponent<Button>());
        Save(root, Kit + "/PlayerRow.prefab");
    }

    static GameObject MenuButton(Transform parent, string prefab, string name, string source, string icon)
    {
        var item = AddButton(prefab, parent, name, source, icon);
        Size(item.transform, -1, 56, 1);
        Place((RectTransform)Child(item, "Face/Icon Tile"), Left, Left, 9, 0, 40, 40);
        var label = Child(item, "Face/Label").GetComponent<TMP_Text>();
        label.fontSize = 20;
        Stretch(label.rectTransform, 63, 0, 18, 0);
        return item;
    }

    static GameObject EntrySwitch(Transform parent, out ProjectSvinChoice choice)
    {
        var root = Node("Admission", parent);
        Group<HorizontalLayoutGroup>(root, 0, 0, 0, 0, 14, TextAnchor.MiddleLeft, false, false);
        Size(root, -1, 42);
        var hover = Layer(root, "Hover", fill, 21, Role.Heading, .02f); Ignore(hover);
        Grow(hover.rectTransform, 8, 6, 12, 6);
        var box = Node("Switch", root); Size(box, 80, 42);
        var on = Stretch(Node("On", box));
        Layer(on, "Track", fill, 21, Role.Good);
        Place(Disc(on, "Knob", Role.Knob).rectTransform, Right, Right, -5, 0, 32, 32);
        var off = Stretch(Node("Off", box));
        Layer(off, "Track", fill, 21, Role.Track, 2.4f);
        Layer(off, "Border", ringThick, 21, Role.Line);
        Place(Disc(off, "Knob", Role.MutedText).rectTransform, Left, Left, 5, 0, 32, 32);
        Label(root, "Label", "Entry open", 19, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, "");
        QuietButton(root.gameObject, hover);
        choice = box.gameObject.AddComponent<ProjectSvinChoice>();
        Set(choice, "selectedParts", new[] { on.gameObject });
        Set(choice, "idleParts", new[] { off.gameObject });
        Set(choice, "selected", true);
        off.gameObject.SetActive(false);
        return root.gameObject;
    }

    public static string BuildPause()
    {
        Prepare();
        try
        {
            PlayerRow();
            var root = Node("In Session", null); Stretch(root);
            root.gameObject.AddComponent<ProjectSvinThemeScope>();
            var dim = Stretch(Node("Shade", root));
            dim.gameObject.AddComponent<Image>().raycastTarget = true;
            Themed(dim.gameObject, Role.Shade, PauseShade);

            var stage = Node("Stage", root);
            Place(stage, Center, Center, 0, 0, 1920, 1080);
            stage.gameObject.AddComponent<ProjectSvinFit>();

            var menu = Spawn(Kit + "/Window.prefab", stage, "Menu");
            Place((RectTransform)menu.transform, TopLeft, TopLeft, 96, -80, 600, 639);
            Solid(menu);
            var menuGroup = menu.GetComponent<VerticalLayoutGroup>(); menuGroup.padding = new RectOffset(34, 34, 34, 38); menuGroup.spacing = 12;
            var heading = Node("Heading", menu.transform); Size(heading, -1, 91);
            var title = Label(heading, "Title", "Lobby menu", 36, FontRole.Heading, Role.Heading, TextAlignmentOptions.MidlineLeft, "");
            At(title, 0, 0, 532, 40);
            var note = Label(heading, "Note", "The game is not paused: friends can see you", 23, FontRole.Body, Role.MutedText, TextAlignmentOptions.MidlineLeft, "");
            note.enableAutoSizing = true; note.fontSizeMin = 16; note.fontSizeMax = 23;
            At(note, 0, 50, 532, 30);
            MenuButton(menu.transform, "Button", "Cancel Connection", "Cancel Connection", "Close");
            MenuButton(menu.transform, "Button_Primary", "Resume", "Resume", "Play");
            MenuButton(menu.transform, "Button_Primary", "Enter Friendslop Lobby", "Resume", "Play");
            MenuButton(menu.transform, "Button", "Choose Game", "Choose a game", "Map");
            MenuButton(menu.transform, "Button", "Customize Avatar", "Customize pig", "Hanger");
            MenuButton(menu.transform, "Button", "How to Play", "How to Play", "Book");
            MenuButton(menu.transform, "Button", "Settings", "Settings", "Settings");
            MenuButton(menu.transform, "Button", "Return to Lobby", "Return to Lobby", "Lift");
            MenuButton(menu.transform, "Button_Quiet", "Leave", "Exit to main menu", "Door");
            MenuButton(menu.transform, "Button_Quiet", "Main Menu", "Exit to main menu", "Door");
            MenuButton(menu.transform, "Button_Quiet", "Quit", "Quit game", "Power");
            var status = Label(menu.transform, "Status", "Status of the session", 17, FontRole.Body, Role.MutedText, TextAlignmentOptions.TopLeft, "", false, .85f);
            status.textWrappingMode = TextWrappingModes.Normal; status.margin = new Vector4(4, 4, 4, 0);

            var players = Spawn(Kit + "/Window.prefab", stage, "Players");
            Place((RectTransform)players.transform, TopLeft, TopLeft, 760, -80, 1064, 762);
            Solid(players);
            var playersGroup = players.GetComponent<VerticalLayoutGroup>(); playersGroup.padding = new RectOffset(34, 34, 30, 36); playersGroup.spacing = 0;

            var codeRow = Node("Code Row", players.transform); Size(codeRow, -1, 76);
            Group<HorizontalLayoutGroup>(codeRow, 0, 0, 0, 20, 16, TextAnchor.MiddleLeft, false, false);
            Caption(codeRow, "Caption", "Lobby code");
            Spawn(Kit + "/CodeTiles.prefab", codeRow, "Code");
            var copy = SmallButton(codeRow, "Copy Code", "Copy", "Copy", 177);
            Size(copy.transform, 177, 52, 0);
            Size(Node("Gap", codeRow), 0, -1, 1);
            EntrySwitch(codeRow, out _);

            var divider = Node("Divider", players.transform); Size(divider, -1, 2);
            divider.gameObject.AddComponent<Image>().raycastTarget = false;
            Themed(divider.gameObject, Role.Line);

            var header = Node("Header", players.transform); Size(header, -1, 52);
            var titleRow = Node("Title Row", header);
            At(titleRow, 18, 14, 460, 30);
            Group<HorizontalLayoutGroup>(titleRow, 0, 0, 0, 0, 12, TextAnchor.LowerLeft, false, false);
            Label(titleRow, "Title", "Players", 21, FontRole.Heading, Role.Heading, TextAlignmentOptions.BottomLeft, "Players");
            var count = Label(titleRow, "Count", "6 / 6", 18, FontRole.Strong, Role.MutedText, TextAlignmentOptions.BottomLeft);
            count.margin = new Vector4(0, 0, 0, 1);
            var volume = Caption(header, "Volume", "Volume");
            volume.characterSpacing = 18;
            At(volume, 510, 32, 330, 18);

            var list = Node("List", players.transform);
            Group<VerticalLayoutGroup>(list, 0, 0, 0, 0, 10, TextAnchor.UpperLeft, true, false);
            for (int i = 1; i <= 6; i++) Spawn(Kit + "/PlayerRow.prefab", list, "Player " + i);

            var hint = Spawn(Kit + "/KeyHint.prefab", stage, "Hint");
            At((RectTransform)hint.transform, 96, 1000, 320, 40);
            SetLabel(hint, "Label", "Resume");
            var hintLabel = Child(hint, "Label").GetComponent<TMP_Text>();
            hintLabel.fontSize = 20;
            Retheme(hintLabel.transform, Role.Text, .9f);
            Save(root, PausePath);
        }
        finally { Finish(); }
        return "pause built";
    }

    public static string WirePause()
    {
        var log = new StringBuilder();
        var contents = PrefabUtility.LoadPrefabContents(SessionPath);
        try
        {
            var canvas = contents.transform.Find("Session Canvas");
            var session = contents.GetComponent<SessionMenu>();
            var pause = Swap(canvas, "In Session", PausePath, "In Session", true);
            const string menu = "Stage/Menu/", players = "Stage/Players/";
            Set(session, "sessionRoot", pause);
            Set(session, "sessionTitle", Part<TMP_Text>(pause, menu + "Heading/Title"));
            Set(session, "sessionNote", Part<TMP_Text>(pause, menu + "Heading/Note"));
            Set(session, "sessionStatus", Part<TMP_Text>(pause, menu + "Status"));
            Set(session, "cancelConnection", Part<Button>(pause, menu + "Cancel Connection"));
            Set(session, "resume", Part<Button>(pause, menu + "Resume"));
            Set(session, "enterLobby", Part<Button>(pause, menu + "Enter Friendslop Lobby"));
            Set(session, "chooseGame", Part<Button>(pause, menu + "Choose Game"));
            Set(session, "customizeAvatar", Part<Button>(pause, menu + "Customize Avatar"));
            Set(session, "howToPlay", Part<Button>(pause, menu + "How to Play"));
            Set(session, "returnToLobby", Part<Button>(pause, menu + "Return to Lobby"));
            Set(session, "openSettings", Part<Button>(pause, menu + "Settings"));
            Set(session, "leave", Part<Button>(pause, menu + "Leave"));
            Set(session, "mainMenu", Part<Button>(pause, menu + "Main Menu"));
            Set(session, "quit", Part<Button>(pause, menu + "Quit"));
            Set(session, "copyCode", Part<Button>(pause, players + "Code Row/Copy Code"));
            Set(session, "admission", Part<Button>(pause, players + "Code Row/Admission"));
            Set(session, "admissionSwitch", Part<ProjectSvinChoice>(pause, players + "Code Row/Admission/Switch"));
            Set(session, "menuCode", Part<SessionCodeTiles>(pause, players + "Code Row/Code"));
            Set(session, "playersPanel", Child(pause, "Stage/Players").gameObject);
            Set(session, "playersSummary", Part<TMP_Text>(pause, players + "Header/Title Row/Count"));
            Set(session, "volumeCaption", Child(pause, players + "Header/Volume").gameObject);
            Set(session, "playerRows", Enumerable.Range(1, 6).Select(i => (UnityEngine.Object)Part<SessionPlayerRow>(pause, players + "List/Player " + i)).ToArray());
            RecordAll(pause);
            Empty(session, log);
            PrefabUtility.SaveAsPrefabAsset(contents, SessionPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        return log.Length == 0 ? "pause wired" : log.ToString();
    }
}
