using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    public static float VoteFace = 30, VoteRim = 3, VoteHeight = 40, VoteOverlap = 10, VoteLift = 14, VoteLeft = 212;

    static GameVoteBadge VoteBadge(Transform look)
    {
        var old = look.Find("Votes");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var badge = Node("Votes", look);
        At(badge, VoteLeft, -VoteLift, 120, VoteHeight);
        Group<HorizontalLayoutGroup>(badge, 5, 16, 0, 0, -VoteOverlap, TextAnchor.MiddleLeft, false, false);
        badge.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        Ignore(LipLayer(badge, VoteHeight / 2, Role.Lip));
        Ignore(Layer(badge, "Body", fill, VoteHeight / 2, Role.Panel));
        Ignore(Layer(badge, "Border", ringThin, VoteHeight / 2, Role.Line, .77f));
        var faces = new List<Object>();
        float slotSize = VoteFace + VoteRim * 2;
        for (int i = 1; i <= NetworkLobby.Capacity; i++)
        {
            var slot = Node("Voter " + i, badge);
            Size(slot, slotSize, slotSize);
            var rim = slot.gameObject.AddComponent<Image>();
            rim.sprite = circle; rim.raycastTarget = false;
            Themed(slot.gameObject, Role.Panel);
            var disc = Face(slot, 16);
            Place((RectTransform)disc.transform, Center, Center, 0, 0, VoteFace, VoteFace);
            var head = disc.transform.Find("Picture").GetComponent<RawImage>();
            var placeholder = disc.transform.Find("Icon").gameObject;
            Object.DestroyImmediate(disc);
            var portrait = slot.gameObject.AddComponent<PigPortrait>();
            Set(portrait, "picture", head); Set(portrait, "placeholder", placeholder);
            slot.gameObject.SetActive(i <= 2);
            faces.Add(portrait);
        }
        var count = Label(badge, "Count", "2", 20, FontRole.Heading, Role.Heading, TextAlignmentOptions.Midline);
        count.margin = new Vector4(VoteOverlap + 8, 0, 0, 0);
        var result = badge.gameObject.AddComponent<GameVoteBadge>();
        Set(result, "faces", faces.ToArray());
        Set(result, "count", count);
        badge.gameObject.SetActive(false);
        return result;
    }

    public static string BuildModeRowVotes()
    {
        Prepare();
        var contents = PrefabUtility.LoadPrefabContents(RowPath);
        try
        {
            var badges = new[] { VoteBadge(contents.transform.Find("Idle")), VoteBadge(contents.transform.Find("Lit")) };
            Set(contents.GetComponent<GameModeEntry>(), "voteBadges", badges.Cast<Object>().ToArray());
            PrefabUtility.SaveAsPrefabAsset(contents, RowPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return "mode row votes built";
    }

    public static string BuildGameVoting()
    {
        Prepare();
        var contents = PrefabUtility.LoadPrefabContents(GamesPath);
        try
        {
            var screen = contents.GetComponent<GameSelectionScreen>();
            var footer = contents.transform.Find("Stage/Footer");
            Set(screen, "chooseLabel", footer.Find("Choose/Face/Label").GetComponent<TMP_Text>());
            var note = footer.Find("Guest Note") ?? footer.Find("Voted Note");
            note.name = "Voted Note";
            var clock = note.Find("Clock");
            if (clock != null) Object.DestroyImmediate(clock.gameObject);
            note.Find("Check").gameObject.SetActive(true);
            var noteLabel = note.Find("Label").GetComponent<TMP_Text>();
            noteLabel.text = "You voted for this game";
            Set(screen, "votedNote", note.gameObject);
            Set(screen, "votedText", noteLabel);
            RecordAll(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, GamesPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return "game voting wired";
    }
}
