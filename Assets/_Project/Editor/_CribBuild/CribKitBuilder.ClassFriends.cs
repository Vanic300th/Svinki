using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static partial class CribKitBuilder
{
    public static float FriendFace = 50, FriendRim = 4, FriendGap = 5, FriendTick = 24, FriendPad = 7;
    public static Vector2 FriendsCorner = new Vector2(12, 12), FriendTickShift = new Vector2(6, -4);

    static GameVoteBadge ClassFriends(Transform picture)
    {
        var old = picture.Find("Friends");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var badge = Node("Friends", picture);
        float height = FriendFace + FriendPad * 2;
        Place(badge, BottomLeft, BottomLeft, FriendsCorner.x, FriendsCorner.y, 120, height);
        Group<HorizontalLayoutGroup>(badge, (int)FriendPad, (int)FriendPad, (int)FriendPad, (int)FriendPad, FriendGap, TextAnchor.MiddleLeft, false, false);
        badge.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        var bright = badge.gameObject.AddComponent<CanvasGroup>();
        bright.ignoreParentGroups = true; bright.blocksRaycasts = false; bright.interactable = false;
        Ignore(Plain(badge, "Body", fill, Cream, height / 2));
        Ignore(Plain(badge, "Ring", ringThin, Alpha(Wine, .55f), height / 2));
        var faces = new List<PigPortrait>();
        var ticks = new List<GameObject>();
        for (int i = 1; i < NetworkLobby.Capacity; i++)
        {
            var slot = Node("Friend " + i, badge);
            Size(slot, FriendFace, FriendFace);
            var rim = slot.gameObject.AddComponent<Image>();
            rim.sprite = circle; rim.color = Enamel; rim.raycastTarget = false;
            slot.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var disc = Stretch(Node("Face", slot), FriendRim, FriendRim, FriendRim, FriendRim);
            var back = disc.gameObject.AddComponent<Image>();
            back.sprite = circle; back.color = Parchment; back.raycastTarget = false;
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var icon = Sticker(disc, "Icon", Icon("User"), Brown);
            Place(icon.rectTransform, Center, Center, 0, 0, FriendFace * .45f, FriendFace * .45f);
            var head = Stretch(Node("Picture", disc)).gameObject.AddComponent<RawImage>();
            head.raycastTarget = false; head.enabled = false;
            var portrait = slot.gameObject.AddComponent<PigPortrait>();
            Set(portrait, "picture", head); Set(portrait, "placeholder", icon.gameObject);
            var tick = Sticker(slot, "Tick", Piece("Check_Badge"));
            Place(tick.rectTransform, BottomRight, Center, FriendTickShift.x - FriendTick / 2, FriendTickShift.y + FriendTick / 2, FriendTick, FriendTick);
            tick.gameObject.SetActive(false);
            slot.gameObject.SetActive(i <= 2);
            faces.Add(portrait);
            ticks.Add(tick.gameObject);
        }
        var result = badge.gameObject.AddComponent<GameVoteBadge>();
        Set(result, "faces", faces.ToArray());
        Set(result, "ticks", ticks.ToArray());
        Configure(result, data => Prop(data, "undecidedOpacity").floatValue = .5f);
        badge.gameObject.SetActive(false);
        return result;
    }

    public static string BuildClassFriends()
    {
        PrepareFridge();
        var contents = PrefabUtility.LoadPrefabContents(ClassCardPath);
        try
        {
            var friends = ClassFriends(contents.transform.Find("Raise/Lift/Content/Picture"));
            Set(contents.GetComponent<PigClassCard>(), "friends", friends);
            PrefabUtility.SaveAsPrefabAsset(contents, ClassCardPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return "class friends built";
    }
}
