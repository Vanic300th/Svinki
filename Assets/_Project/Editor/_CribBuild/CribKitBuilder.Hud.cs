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
    const string RosterRowPath = Kit + "/RosterRow.prefab";

    public static float HudWidth = 1500, LampOff = 2.4f, LampGlow = .5f, UnknownHud = 2.4f, HudTop = 14, RosterTop = 90, RosterLeft = 24;

    static GameObject RosterBadge(Transform parent, string name, Role back, string icon, float iconSize)
    {
        var badge = Badge(parent, name, 32, back, Role.Ink, icon, iconSize);
        Size(badge.transform, 32, 32, 0);
        return badge;
    }

    static void RosterRow()
    {
        var root = Node("RosterRow", null); root.sizeDelta = new Vector2(394, 48);
        Size(root, -1, 48, 1);
        var fade = root.gameObject.AddComponent<CanvasGroup>();
        fade.interactable = false; fade.blocksRaycasts = false;
        Ignore(Layer(root, "Back", fill, 24, Role.Row));
        var own = Layer(root, "Own Ring", ring, 24, Role.Accent); Ignore(own);
        own.gameObject.SetActive(false);
        Group<HorizontalLayoutGroup>(root, 5, 6, 0, 0, 12, TextAnchor.MiddleLeft, false, false);

        var face = Face(root, 20);
        Size(face, 38, 38, 0);

        var name = Label(root, "Name", "Player", 20, FontRole.Strong, Role.Text);
        name.overflowMode = TextOverflowModes.Ellipsis;
        Size(name, -1, 26, 1);

        var badges = Node("Badges", root);
        Group<HorizontalLayoutGroup>(badges, 0, 0, 0, 0, 6, TextAnchor.MiddleRight, false, false);
        var talk = RosterBadge(badges, "Talking", Role.Good, "Mic", 18);
        var lift = RosterBadge(badges, "In Lift", Role.Secondary, "Lift", 18);
        var host = RosterBadge(badges, "Host", Role.Gold, "Crown", 18);

        var row = root.gameObject.AddComponent<LobbyRosterRow>();
        Set(row, "face", face); Set(row, "playerName", name); Set(row, "ownRing", own.gameObject); Set(row, "hostBadge", host);
        Set(row, "talkBadge", talk); Set(row, "liftBadge", lift); Set(row, "fade", fade);
        Save(root, RosterRowPath);
    }

    static void SampleRow(GameObject row, string nickname, bool own, bool host, bool talking, bool inLift)
    {
        Child(row, "Name").GetComponent<TMP_Text>().text = nickname;
        Child(row, "Own Ring").gameObject.SetActive(own);
        Child(row, "Badges/Host").gameObject.SetActive(host);
        Child(row, "Badges/Talking").gameObject.SetActive(talking);
        Child(row, "Badges/In Lift").gameObject.SetActive(inLift);
    }

    public static string BuildLobbyHud()
    {
        Prepare();
        try
        {
            RosterRow();
            var root = Node("Lobby HUD", null); Stretch(root);
            root.gameObject.AddComponent<ProjectSvinThemeScope>();
            var stage = Node("Stage", root);
            Place(stage, new Vector2(.5f, 1), new Vector2(.5f, 1), 0, 0, HudWidth, 1080);
            Set(stage.gameObject.AddComponent<ProjectSvinFit>(), "fillWidth", true);

            var top = Node("Top", stage);
            Place(top, new Vector2(.5f, 1), new Vector2(.5f, 1), 0, -HudTop, 600, 120);
            Group<VerticalLayoutGroup>(top, 0, 0, 0, 0, 12, TextAnchor.UpperCenter, false, false);
            var fit = top.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var code = Node("Lobby Code", top);
            Group<HorizontalLayoutGroup>(code, 20, 10, 8, 8, 14, TextAnchor.MiddleLeft, false, false);
            HudGlass(code, 24);
            Caption(code, "Caption", "Lobby code");
            Spawn(Kit + "/CodeTiles.prefab", code, "Code");

            var mode = Node("Mode", top); Size(mode, 480, 192);
            HudGlass(mode, 30);
            var kicker = Caption(mode, "Kicker", "");
            kicker.text = "Chosen · Game 2";
            At(kicker, 22, 17, 436, 18);
            var frame = At(Masked(mode, "Portrait", 24, out var face), 22, 44, 76, 76);
            face.sprite = ModeArt("Portrait_Grandpa");
            var unknown = Layer(mode, "Unknown", fill, 24, Role.Track, UnknownHud);
            At(unknown, 22, 44, 76, 76);
            Stretch(Label(unknown.transform, "Mark", "?", 40, FontRole.Heading, Role.Heading, TextAlignmentOptions.Center, null, false, .85f).rectTransform);
            unknown.gameObject.SetActive(false);
            var game = Label(mode, "Game", "Grandpa's Fridge", 25, FontRole.Heading, Role.Heading, TextAlignmentOptions.MidlineLeft, "");
            game.enableAutoSizing = true; game.fontSizeMin = 16; game.fontSizeMax = 25;
            At(game, 114, 53, 344, 32);
            var place = Label(mode, "Place", "Grandpa's house", 19, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "");
            place.enableAutoSizing = true; place.fontSizeMin = 14; place.fontSizeMax = 19;
            At(place, 114, 86, 344, 26);

            var lift = Node("Lift", mode);
            At(lift, 22, 134, 436, 38);
            Ignore(Layer(lift, "Back", fill, 19, Role.Row));
            Group<HorizontalLayoutGroup>(lift, 14, 10, 0, 0, 8, TextAnchor.MiddleLeft, false, false);
            Size(Picture(lift, "Icon", Icon("Lift"), Role.Text), 18, 18);
            Label(lift, "Label", "in the lift", 16, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, "in the lift");
            Size(Node("Gap", lift), 0, -1, 1);
            var lamps = Node("Lamps", lift);
            Group<HorizontalLayoutGroup>(lamps, 0, 4, 0, 0, 8, TextAnchor.MiddleRight, false, false);
            var lampList = new List<UnityEngine.Object>();
            for (int i = 1; i <= 6; i++)
            {
                var lamp = Node("Lamp " + i, lamps); Size(lamp, 16, 16);
                var off = Disc(lamp, "Off", Role.Track, LampOff); Stretch(off.rectTransform);
                var on = Node("On", lamp); Stretch(on);
                Place(Picture(on, "Glow", glow, Role.Accent, LampGlow).rectTransform, Center, Center, 0, 0, 40, 40);
                Stretch(Disc(on, "Dot", Role.Accent).rectTransform);
                var choice = lamp.gameObject.AddComponent<ProjectSvinChoice>();
                Set(choice, "selectedParts", new[] { on.gameObject });
                Set(choice, "idleParts", new[] { off.gameObject });
                bool lit = i == 2 || i == 3;
                Set(choice, "selected", lit);
                (lit ? off.gameObject : on.gameObject).SetActive(false);
                lampList.Add(choice);
            }
            var inside = Label(lift, "Inside", "2 / 6", 18, FontRole.Heading, Role.Heading, TextAlignmentOptions.MidlineRight);
            inside.margin = new Vector4(4, 0, 4, 0);

            var countdown = Node("Departure", top); Size(countdown, 810, 216);
            Group<VerticalLayoutGroup>(countdown, 64, 64, 22, 26, 4, TextAnchor.UpperCenter, true, false);
            HudGlass(countdown, 30);
            var leaving = Caption(countdown, "Caption", "The lift is leaving", 18);
            leaving.alignment = TextAlignmentOptions.Center;
            Size(leaving, -1, 18);
            var seconds = Label(countdown, "Seconds", "5", 108, FontRole.Heading, Role.Accent, TextAlignmentOptions.Center);
            Size(seconds, -1, 114);
            var destination = Label(countdown, "Destination", "Everyone is in the lift. Next stop: “Grandpa's Fridge”", 23, FontRole.Strong, Role.Text, TextAlignmentOptions.Center, "");
            destination.enableAutoSizing = true; destination.fontSizeMin = 15; destination.fontSizeMax = 23;
            Size(destination, -1, 28);
            countdown.gameObject.SetActive(false);

            var roster = Node("Roster", stage);
            Place(roster, TopLeft, TopLeft, RosterLeft, -RosterTop, 430, 388);
            Group<VerticalLayoutGroup>(roster, 18, 18, 18, 16, 6, TextAnchor.UpperLeft, true, false);
            roster.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudGlass(roster, 30);
            var header = Node("Header", roster); Size(header, -1, 30);
            var titleRow = Node("Title Row", header);
            At(titleRow, 6, 0, 380, 26);
            Group<HorizontalLayoutGroup>(titleRow, 0, 0, 0, 0, 12, TextAnchor.LowerLeft, false, false);
            Label(titleRow, "Title", "Players", 21, FontRole.Heading, Role.Heading, TextAlignmentOptions.BottomLeft, "Players");
            var count = Label(titleRow, "Count", "6 / 6", 18, FontRole.Strong, Role.MutedText, TextAlignmentOptions.BottomLeft);
            count.margin = new Vector4(0, 0, 0, 1);
            var rows = new List<UnityEngine.Object>();
            var samples = new (string name, bool own, bool host, bool talking, bool inLift)[]
            {
                ("Player 1", true, true, false, false), ("Player 2", false, false, true, true), ("Player 3", false, false, false, true),
                ("Player 4", false, false, false, false), ("Player 5", false, false, false, false), ("Player 6", false, false, true, false)
            };
            for (int i = 0; i < samples.Length; i++)
            {
                var row = Spawn(RosterRowPath, roster, "Player " + (i + 1));
                SampleRow(row, samples[i].name, samples[i].own, samples[i].host, samples[i].talking, samples[i].inLift);
                rows.Add(row.GetComponent<LobbyRosterRow>());
            }

            var hud = root.gameObject.AddComponent<LobbyLiftHud>();
            Set(hud, "status", mode.gameObject); Set(hud, "kicker", kicker); Set(hud, "picture", frame.gameObject); Set(hud, "portrait", face);
            Set(hud, "unknown", unknown.gameObject); Set(hud, "game", game); Set(hud, "place", place);
            Set(hud, "lamps", lampList.ToArray()); Set(hud, "inside", inside);
            Set(hud, "countdown", countdown.gameObject); Set(hud, "seconds", seconds); Set(hud, "destination", destination);
            var data = new SerializedObject(hud);
            var looks = data.FindProperty("looks");
            var known = new (SessionGameMode mode, string portrait, string place)[]
            {
                (SessionGameMode.BecomeAModel, "Portrait_Model", "Mannequins & runway"), (SessionGameMode.GrandpasFridge, "Portrait_Grandpa", "Grandpa's house")
            };
            looks.arraySize = known.Length;
            for (int i = 0; i < known.Length; i++)
            {
                var look = looks.GetArrayElementAtIndex(i);
                look.FindPropertyRelative("mode").intValue = (int)known[i].mode;
                look.FindPropertyRelative("portrait").objectReferenceValue = ModeArt(known[i].portrait);
                look.FindPropertyRelative("place").stringValue = known[i].place;
            }
            data.ApplyModifiedPropertiesWithoutUndo();

            var list = root.gameObject.AddComponent<LobbyRoster>();
            Set(list, "panel", roster.gameObject); Set(list, "count", count); Set(list, "rows", rows.ToArray());
            Save(root, HudPath);
        }
        finally { Finish(); }
        return "lobby hud built";
    }

    public static string WireHud()
    {
        var log = new StringBuilder();
        var contents = PrefabUtility.LoadPrefabContents(SessionPath);
        try
        {
            var canvas = contents.transform.Find("Session Canvas");
            var session = contents.GetComponent<SessionMenu>();
            var hud = Swap(canvas, "Lobby HUD", HudPath, "Lobby HUD", true);
            Set(session, "lobbyCodeRoot", Child(hud, "Stage/Top/Lobby Code").gameObject);
            Set(session, "lobbyCode", Part<SessionCodeTiles>(hud, "Stage/Top/Lobby Code/Code"));
            RecordAll(hud);
            Empty(session, log);
            Empty(hud.GetComponent<LobbyLiftHud>(), log);
            Empty(hud.GetComponent<LobbyRoster>(), log);
            var portraits = contents.GetComponent<PigPortraits>() ?? contents.AddComponent<PigPortraits>();
            Set(portraits, "studioPrefab", Need(Load<GameObject>(Session + "/PigPreviewStudio.prefab"), "pig studio"));
            Set(portraits, "focus", 1.56f); Set(portraits, "distance", 2.4f);
            Empty(portraits, log);
            PrefabUtility.SaveAsPrefabAsset(contents, SessionPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        return log.Length == 0 ? "hud wired" : log.ToString();
    }
}
