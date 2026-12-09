using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string SettingSwitchPath = Kit + "/SettingSwitch.prefab";
    const string MusicStringsPath = "output/ui_tools/strings_music.json";
    const string StreamerRowName = "Music for streamers";

    public static float SettingsHeight = 906, SettingsMarginX = 40, SettingsMarginY = 24;
    public static float SwitchLabelDrop = 3, SwitchNoteRise = 2;

    public static string MusicStrings() => AddStrings(MusicStringsPath);

    static void SettingSwitch()
    {
        var root = Node("SettingSwitch", null); root.sizeDelta = new Vector2(968, 76);
        Size(root, -1, 76);
        Ignore(Layer(root, "Back", fill, 24, Role.Row));
        var hover = Layer(root, "Hover", fill, 24, Role.Heading, .03f);
        Ignore(hover);
        var left = Stretch(Node("Left", root), 26, 10, 132, 10);
        var label = Label(left, "Label", "Setting", 22, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, "", true);
        label.rectTransform.anchorMin = new Vector2(0, .5f); label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(0, -SwitchLabelDrop); label.rectTransform.offsetMax = new Vector2(0, -SwitchLabelDrop);
        var note = Label(left, "Note", "", 15, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "", true);
        note.rectTransform.anchorMin = Vector2.zero; note.rectTransform.anchorMax = new Vector2(1, .5f);
        note.rectTransform.offsetMin = new Vector2(0, SwitchNoteRise); note.rectTransform.offsetMax = new Vector2(0, SwitchNoteRise);
        var box = Node("Switch", root);
        Place(box, Right, Right, -26, 0, 80, 42);
        var on = Stretch(Node("On", box));
        Layer(on, "Track", fill, 21, Role.Good);
        Place(Disc(on, "Knob", Role.Knob).rectTransform, Right, Right, -5, 0, 32, 32);
        var off = Stretch(Node("Off", box));
        Layer(off, "Track", fill, 21, Role.Track, 2.4f);
        Layer(off, "Border", ringThick, 21, Role.Line);
        Place(Disc(off, "Knob", Role.MutedText).rectTransform, Left, Left, 5, 0, 32, 32);
        QuietButton(root.gameObject, hover);
        var choice = box.gameObject.AddComponent<ProjectSvinChoice>();
        Set(choice, "selectedParts", new[] { on.gameObject });
        Set(choice, "idleParts", new[] { off.gameObject });
        Set(choice, "selected", false);
        on.gameObject.SetActive(false);
        Save(root, SettingSwitchPath);
    }

    static GameObject StreamerSetting(Transform parent)
    {
        var item = Spawn(SettingSwitchPath, parent, StreamerRowName);
        SetLabel(item, "Left/Label", "Music for streamers");
        SetLabel(item, "Left/Note", "the radio finds and plays only free CC BY music");
        return item;
    }

    static void FitSettings(RectTransform window)
    {
        window.sizeDelta = new Vector2(window.sizeDelta.x, SettingsHeight);
        Configure(Ensure<ProjectSvinFit>(window), data => Prop(data, "margin").vector2Value = new Vector2(SettingsMarginX, SettingsMarginY));
    }

    public static string AddStreamerMusic()
    {
        var log = new StringBuilder();
        Prepare();
        try
        {
            SettingSwitch();
            var settings = PrefabUtility.LoadPrefabContents(SettingsPath);
            try
            {
                var window = Child(settings, "Window");
                var old = window.Find(StreamerRowName);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var row = StreamerSetting(window);
                row.transform.SetSiblingIndex(Child(settings, "Window/Music volume").GetSiblingIndex() + 1);
                FitSettings((RectTransform)window);
                PrefabUtility.SaveAsPrefabAsset(settings, SettingsPath);
                log.AppendLine("settings: streamer row added, window " + SettingsHeight);
            }
            finally { PrefabUtility.UnloadPrefabContents(settings); }

            var session = PrefabUtility.LoadPrefabContents(SessionPath);
            try
            {
                var menu = session.GetComponent<SessionMenu>();
                var row = Child(session, "Session Canvas/Settings/Window/" + StreamerRowName);
                Set(menu, "streamerMusic", row.GetComponent<Button>());
                Set(menu, "streamerMusicSwitch", Child(row.gameObject, "Switch").GetComponent<ProjectSvinChoice>());
                PrefabUtility.SaveAsPrefabAsset(session, SessionPath);
                log.AppendLine("session menu wired");
                Empty(menu, log);
            }
            finally { PrefabUtility.UnloadPrefabContents(session); }
        }
        finally { Finish(); }
        return log.ToString();
    }

    public static string RetextJukebox()
    {
        var log = new StringBuilder();
        Prepare();
        var contents = PrefabUtility.LoadPrefabContents(JukeboxPath);
        try
        {
            var main = Child(contents, "Stage/Main").gameObject;
            SetLabel(main, "Search/Text Area/Placeholder", "Song, artist or link");
            var note = Child(main, "Search/Source").GetComponent<TMP_Text>();
            Localize(note, "");
            note.text = "music from Audius";
            SetLabel(main, "Help", "Not found? Find it on YouTube and paste the link into the TV.");
            Child(main, "List Status").GetComponent<TMP_Text>().text = "Searching music…";
            var screen = contents.GetComponent<JukeboxScreen>();
            Set(screen, "catalogNote", note);
            Empty(screen, log);
            PrefabUtility.SaveAsPrefabAsset(contents, JukeboxPath);
            log.AppendLine("jukebox texts updated");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }
}
