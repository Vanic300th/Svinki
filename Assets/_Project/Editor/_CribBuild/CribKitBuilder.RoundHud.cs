using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string RoundHudPath = Session + "/RoundHUD.prefab";
    const string GameHudPath = "Assets/_Project/Prefabs/UI/GameHUD.prefab";
    const string LobbyScenePath = "Assets/_Project/Scenes/Lobby/FriendslopLobby.unity";
    const string HudStringsPath = "output/ui_tools/strings_hud.json";

    public static float MapWidth = 340, MapHeight = 400, MapInset = 14, MapTop = 50, MapBottom = 62, MapRadius = 30, MapViewRadius = 20, MapLegendSize = 14,
        StatusWidth = 390, StatusHeight = 49, StatusRadius = 22, StatusTextSize = 19,
        BannerWidth = 880, BannerHeight = 80, BannerY = 128, RestartWidth = 340, RestartY = 46, TrackingWidth = 380,
        CrossDot = 10, CrossShade = 15, CrossShadeOpacity = .45f,
        PromptX = 34, PromptY = -6, PromptKey = 58, PromptKeyRadius = 18, PromptRadius = 20, PromptTitleSize = 21, PromptNoteSize = 16, PromptKeyText = 26, PromptLongKeyText = 17, PromptGap = 14, PromptLip = 6, PromptTextGap = 1,
        FlashHeight = 44, FlashKey = 30, FlashTextSize = 17, FlashStateSize = 15, CribFlashRight = 44, CribFlashBottom = 34,
        ToastTop = 330, ToastHeight = 54, ToastTextSize = 22, ToastOpacity = .82f, HudBacking = .8f,
        PromptInTime = .4f, PromptInScale = .92f, ToastInTime = .276f, ToastInScale = .9f, ToastInRise = 24;

    public static Color MapFloor = new Color(1, 1, 1, .022f), MapWall = new Color(1, 1, 1, .3f);

    static void HudGlass(Transform root, float radius)
    {
        Glass(root, radius);
        var backing = Layer(root, "Backing", fill, radius, Role.Ink, HudBacking);
        Ignore(backing);
        backing.transform.SetSiblingIndex(Child(root.gameObject, "Body").GetSiblingIndex());
    }

    public static string HudStrings() => AddStrings(HudStringsPath);

    static void ClearChildren(Transform root, params string[] names)
    {
        foreach (string name in names)
        {
            var old = root.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }
    }

    static void Settle(GameObject root)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            foreach (var rect in root.GetComponentsInChildren<RectTransform>(true)) LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true)) label.ForceMeshUpdate(true, true);
        }
    }

    static void CodeColoured(TMP_Text label, Color colour)
    {
        label.GetComponent<ProjectSvinElement>().useThemeColor = false;
        label.color = colour;
    }

    static RectTransform Minimap(Transform root, out TMP_Text title, out TMP_Text legend, out StoreMinimapGraphic graphic)
    {
        var map = Node("Minimap", root);
        Place(map, TopRight, TopRight, -22, -22, MapWidth, MapHeight);
        HudGlass(map, MapRadius);
        var head = Node("Header", map);
        Group<HorizontalLayoutGroup>(head, 0, 0, 0, 0, 9, TextAnchor.MiddleLeft, false, false);
        Size(Picture(head, "Icon", Icon("Map"), Role.MutedText), 16, 16);
        title = Caption(head, "Title", "LOBBY MAP · NORTH");
        MapHeader(head, title);
        title.enableAutoSizing = true; title.fontSizeMin = 10; title.fontSizeMax = 14;

        float viewHeight = MapHeight - MapTop - MapBottom;
        var view = Layer(map, "Map Viewport", fill, MapViewRadius, Role.Well);
        At(view, MapInset, MapTop, MapWidth - MapInset * 2, viewHeight);
        view.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var floor = Stretch(Node("Floorplan", view.transform));
        graphic = floor.gameObject.AddComponent<StoreMinimapGraphic>();
        graphic.raycastTarget = false;
        var colours = new SerializedObject(graphic);
        colours.FindProperty("ownColors").boolValue = true;
        colours.FindProperty("floorColor").colorValue = MapFloor;
        colours.FindProperty("wallColor").colorValue = MapWall;
        colours.ApplyModifiedPropertiesWithoutUndo();
        var ringImage = Layer(map, "Viewport Ring", ringThin, MapViewRadius, Role.Line);
        At(ringImage, MapInset, MapTop, MapWidth - MapInset * 2, viewHeight);

        legend = Label(map, "Legend", "Players ▲ · Freight lift L\nEnter the lift together to start", MapLegendSize, FontRole.Strong, Role.MutedText, TextAlignmentOptions.TopLeft, "");
        legend.text = "Players ▲ · Freight lift L\nEnter the lift together to start";
        legend.enableAutoSizing = true; legend.fontSizeMin = 10; legend.fontSizeMax = MapLegendSize;
        legend.lineSpacing = 8;
        At(legend, 22, MapHeight - MapBottom + 12, MapWidth - 44, MapBottom - 22);
        return map;
    }

    static RectTransform StatusPill(Transform root, out TMP_Text label)
    {
        var status = Node("Status", root);
        Place(status, TopLeft, TopLeft, 22, -82, StatusWidth, StatusHeight);
        HudGlass(status, StatusRadius);
        label = Label(status, "Label", "HITS LEFT  2 / 2", StatusTextSize, FontRole.Strong, Role.Heading, TextAlignmentOptions.MidlineLeft, "");
        label.text = "HITS LEFT  2 / 2";
        Stretch(label.rectTransform, 22, 0, 18, 0);
        label.enableAutoSizing = true; label.fontSizeMin = 12; label.fontSizeMax = StatusTextSize;
        CodeColoured(label, theme.heading);
        return status;
    }

    static RectTransform SpectatorBanner(Transform root, out TMP_Text label)
    {
        var banner = Node("Spectator Banner", root);
        Place(banner, new Vector2(.5f, 0), Center, 0, BannerY, BannerWidth, BannerHeight);
        HudGlass(banner, 26);
        label = Label(banner, "Label", "Ghost flight · WASD — move · Space / Ctrl — up / down · Shift — faster", 19, FontRole.Strong, Role.Text, TextAlignmentOptions.Center, "");
        label.text = "Ghost flight · WASD — move · Space / Ctrl — up / down · Shift — faster";
        Stretch(label.rectTransform, 28, 8, 28, 8);
        label.enableAutoSizing = true; label.fontSizeMin = 13; label.fontSizeMax = 19;
        return banner;
    }

    public static string RestyleRoundHud()
    {
        var log = new StringBuilder();
        Prepare();
        var contents = PrefabUtility.LoadPrefabContents(RoundHudPath);
        try
        {
            var root = contents.transform;
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            Ensure<ProjectSvinThemeScope>(root);
            var map = Minimap(root, out var title, out var legend, out var graphic);
            var status = StatusPill(root, out var statusLabel);
            var banner = SpectatorBanner(root, out var spectating);
            var restart = AddButton("Button_Primary", root, "Next Round", "Next round", "Play");
            Place((RectTransform)restart.transform, new Vector2(.5f, 0), Center, 0, RestartY, RestartWidth, 62);
            var tracking = AddButton("Button", root, "Ghost Tracking", "Follow a player [T]", "Eye");
            Place((RectTransform)tracking.transform, new Vector2(.5f, 0), Center, 0, RestartY, TrackingWidth, 62);
            tracking.SetActive(false);

            var hud = contents.GetComponent<PlayerRoundHud>();
            Set(hud, "minimap", map); Set(hud, "mapTitle", title); Set(hud, "mapLegend", legend); Set(hud, "graphic", graphic);
            Set(hud, "statusRoot", status.gameObject); Set(hud, "status", statusLabel);
            Set(hud, "spectatorRoot", banner.gameObject); Set(hud, "spectating", spectating);
            Set(hud, "restart", restart.GetComponent<Button>());
            Set(hud, "tracking", tracking.GetComponent<Button>());
            Set(hud, "trackingLabel", Child(tracking, "Face/Label").GetComponent<TMP_Text>());
            Configure(hud, data =>
            {
                Prop(data, "statusColor").colorValue = theme.heading;
                Prop(data, "lastHitColor").colorValue = theme.gold;
                Prop(data, "cartMarkerColor").colorValue = theme.gold;
                Prop(data, "exitMarkerColor").colorValue = theme.good;
            });
            Settle(contents);
            RecordAll(contents);
            Empty(hud, log);
            PrefabUtility.SaveAsPrefabAsset(contents, RoundHudPath);
            log.AppendLine("round hud restyled");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log + FridgeMap();
    }

    static RectTransform Crosshair(Transform root)
    {
        var cross = Node("Crosshair", root);
        Place(cross, Center, Center, 0, 0, 40, 40);
        Place(Disc(cross, "Shade", Role.Ink, CrossShadeOpacity).rectTransform, Center, Center, 0, 0, CrossShade, CrossShade);
        Place(Disc(cross, "Dot", Role.Heading).rectTransform, Center, Center, 0, 0, CrossDot, CrossDot);
        return cross;
    }

    static RectTransform PromptPlate(Transform root, out HudPrompt view, out TMP_Text title)
    {
        var prompt = Node("Prompt", root);
        Place(prompt, Center, new Vector2(0, .5f), PromptX, PromptY, 420, PromptKey);
        Group<HorizontalLayoutGroup>(prompt, 0, 0, 0, (int)PromptLip, PromptGap, TextAnchor.MiddleLeft, false, false);
        var fit = prompt.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Animate(prompt, new Spec { duration = PromptInTime, repeats = 1, easing = Curve(.3f, 1.4f, .5f, 1), alpha = new[] { 0f, 0 }, scale = new[] { 0f, PromptInScale } });

        var key = Node("Key", prompt);
        Group<HorizontalLayoutGroup>(key, 0, 0, 0, 0, 0, TextAnchor.MiddleCenter, false, false);
        var cap = Node("Cap", key);
        Group<HorizontalLayoutGroup>(cap, 14, 14, 0, 0, 0, TextAnchor.MiddleCenter, false, false);
        var capSize = Size(cap, -1, PromptKey); capSize.minWidth = PromptKey;
        var keyLip = Layer(cap, "Lip", fill, PromptKeyRadius, Role.PrimaryLip); Ignore(keyLip);
        keyLip.rectTransform.offsetMin = new Vector2(0, -6); keyLip.rectTransform.offsetMax = new Vector2(0, -6);
        Ignore(Layer(cap, "Body", fill, PromptKeyRadius, Role.Accent));
        var keyLabel = Label(cap, "Label", "E", PromptKeyText, FontRole.Heading, Role.PrimaryText, TextAlignmentOptions.Center);

        var text = Node("Text", prompt);
        Group<VerticalLayoutGroup>(text, (int)CribPromptPadding.x, (int)CribPromptPadding.y, (int)CribPromptPadding.z, (int)CribPromptPadding.w, PromptTextGap, TextAnchor.MiddleLeft, false, false);
        Size(text, -1, PromptKey);
        Ignore(LipLayer(text, PromptRadius, Role.Lip));
        Ignore(Layer(text, "Body", fill, PromptRadius, Role.Raised));
        Ignore(Layer(text, "Border", ringThin, PromptRadius, Role.Line, .77f));
        title = Label(text, "Title", "Choose game", PromptTitleSize, FontRole.Heading, Role.Heading, TextAlignmentOptions.MidlineLeft);
        var note = Label(text, "Note", "Plans for tonight", PromptNoteSize, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft);

        view = prompt.gameObject.AddComponent<HudPrompt>();
        Set(view, "key", key.gameObject); Set(view, "keyLabels", new Object[] { keyLabel }); Set(view, "title", title); Set(view, "note", note);
        Set(view, "longKeyShare", PromptLongKeyText / PromptKeyText);
        return prompt;
    }

    static RectTransform StateChip(Transform parent, string name, string source, Role back, Role ink, bool glowing)
    {
        var chip = Node(name, parent);
        Group<HorizontalLayoutGroup>(chip, 9, 11, 0, 0, 7, TextAnchor.MiddleCenter, false, false);
        Ignore(Layer(chip, "Fill", fill, 13, back));
        var dot = Node("Dot", chip); Size(dot, 9, 9);
        if (glowing) Place(Picture(dot, "Glow", glow, Role.Accent, .55f).rectTransform, Center, Center, 0, 0, 26, 26);
        Stretch(Disc(dot, "Fill", ink).rectTransform);
        Label(chip, "Label", source, FlashStateSize, FontRole.Strong, ink, TextAlignmentOptions.MidlineLeft, source);
        return chip;
    }

    static RectTransform FlashlightPill(Transform root, out TMP_Text label, out ProjectSvinChoice state)
    {
        var holder = Stretch(Node("Flashlight", root));
        var flash = Node("Crib", holder);
        Place(flash, BottomRight, BottomRight, -CribFlashRight, CribFlashBottom, 220, FlashHeight);
        Group<HorizontalLayoutGroup>(flash, 7, 8, 0, 0, 10, TextAnchor.MiddleLeft, false, false);
        flash.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        HudGlass(flash, FlashHeight * .5f);

        var key = Node("Key", flash); Size(key, FlashKey, FlashKey);
        var keyLip = Layer(key, "Lip", fill, 9, Role.KeyLip); Ignore(keyLip);
        keyLip.rectTransform.offsetMin = new Vector2(0, -3); keyLip.rectTransform.offsetMax = new Vector2(0, -3);
        Layer(key, "Body", fill, 9, Role.Key);
        Stretch(Label(key, "Label", "F", 15, FontRole.Strong, Role.Ink, TextAlignmentOptions.Center).rectTransform);

        label = Label(flash, "Label", "Flashlight", FlashTextSize, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, "Flashlight");

        var chips = Node("State", flash);
        Group<HorizontalLayoutGroup>(chips, 0, 0, 0, 0, 0, TextAnchor.MiddleLeft, false, false);
        Size(chips, -1, 28);
        var on = StateChip(chips, "On", "On", Role.AccentSoft, Role.Accent, true);
        var off = StateChip(chips, "Off", "Off", Role.Row, Role.MutedText, false);
        state = holder.gameObject.AddComponent<ProjectSvinChoice>();
        Set(state, "selectedParts", new[] { on.gameObject });
        Set(state, "idleParts", new[] { off.gameObject });
        Set(state, "selected", true);
        off.gameObject.SetActive(false);
        return holder;
    }

    static RectTransform Toast(Transform root, out TMP_Text text)
    {
        var toast = Node("Notification", root);
        Place(toast, new Vector2(.5f, 1), new Vector2(.5f, 1), 0, -ToastTop, 400, ToastHeight);
        Group<HorizontalLayoutGroup>(toast, (int)CribToastPadding.x, (int)CribToastPadding.y, (int)CribToastPadding.z, (int)CribToastPadding.w, 0, TextAnchor.MiddleCenter, false, false);
        var fit = toast.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Animate(toast, new Spec { duration = ToastInTime, repeats = 1, easing = Curve(.2f, .9f, .3f, 1.2f), alpha = new[] { 0f, 0 }, scale = new[] { 0f, ToastInScale }, move = new[] { 0f, 0, -ToastInRise } });
        Ignore(Layer(toast, "Back", fill, ToastHeight * .5f, Role.Ink, ToastOpacity));
        Ignore(Layer(toast, "Border", ringThin, ToastHeight * .5f, Role.Line));
        text = Label(toast, "Text", "Thief stole: Hat", ToastTextSize, FontRole.Strong, Role.Heading, TextAlignmentOptions.Center);
        return toast;
    }

    static void BuildGameHudParts(Transform root, GameHud hud)
    {
        ClearChildren(root, "Crosshair", "Prompt", "Flashlight Status", "Flashlight", "Notification");
        Ensure<ProjectSvinThemeScope>(root).followSceneTheme = true;
        var cross = Crosshair(root);
        var prompt = PromptPlate(root, out var view, out var title);
        var flash = FlashlightPill(root, out var flashLabel, out var state);
        var toast = Toast(root, out var toastText);
        Set(hud, "crosshair", cross.gameObject);
        Set(hud, "prompt", prompt.gameObject); Set(hud, "promptText", title); Set(hud, "promptView", view);
        Set(hud, "flashlight", flash.gameObject); Set(hud, "flashlightText", flashLabel); Set(hud, "flashlightState", state);
        Set(hud, "notification", toast.gameObject); Set(hud, "notificationText", toastText);
    }

    public static string RestyleGameHud()
    {
        var log = new StringBuilder();
        Prepare();
        var contents = PrefabUtility.LoadPrefabContents(GameHudPath);
        try
        {
            var hud = contents.GetComponent<GameHud>();
            BuildGameHudParts(contents.transform, hud);
            Settle(contents);
            RecordAll(contents);
            Empty(hud, log);
            PrefabUtility.SaveAsPrefabAsset(contents, GameHudPath);
            log.AppendLine("game hud restyled");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log + FridgeGameHud();
    }

    static string Describe(Component item)
    {
        var data = new SerializedObject(item);
        var text = new StringBuilder();
        var property = data.GetIterator();
        while (property.NextVisible(true))
            if (property.propertyType == SerializedPropertyType.String || property.propertyType == SerializedPropertyType.ObjectReference || property.propertyType == SerializedPropertyType.Float)
                text.Append(property.propertyPath).Append('=').Append(property.propertyType == SerializedPropertyType.ObjectReference ? (property.objectReferenceValue != null ? property.objectReferenceValue.name : "null") :
                    property.propertyType == SerializedPropertyType.Float ? property.floatValue.ToString() : property.stringValue).Append("; ");
        return text.ToString();
    }

    public static string PatchLobbyHud()
    {
        var log = new StringBuilder();
        Prepare();
        var contents = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            foreach (string path in new[] { "Stage/Top/Lobby Code", "Stage/Top/Mode", "Stage/Top/Departure", "Stage/Roster" })
            {
                var card = Child(contents, path);
                if (card.Find("Backing") is Transform old) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var backing = Layer(card, "Backing", fill, 32f / card.Find("Body").GetComponent<Image>().pixelsPerUnitMultiplier, Role.Ink, HudBacking);
                Ignore(backing);
                backing.transform.SetSiblingIndex(card.Find("Body").GetSiblingIndex());
                log.AppendLine("backing " + path);
            }
            var roster = (RectTransform)Child(contents, "Stage/Roster");
            roster.anchoredPosition = new Vector2(roster.anchoredPosition.x, -RosterTop);
            RecordAll(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, HudPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    public static string LobbyHudReport()
    {
        var log = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Additive);
        try
        {
            var hud = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameHud>(true)).Single();
            log.AppendLine("path: " + AnimationUtility.CalculateTransformPath(hud.transform, null) + " prefab: " + PrefabUtility.IsPartOfPrefabInstance(hud));
            foreach (var component in hud.GetComponents<Component>()) log.AppendLine(component.GetType().Name + ": " + Describe(component));
            foreach (Transform child in hud.transform)
            {
                var rect = (RectTransform)child;
                log.AppendLine(child.name + " active=" + child.gameObject.activeSelf + " pos=" + rect.anchoredPosition + " size=" + rect.sizeDelta);
                foreach (var component in child.GetComponents<Component>()) if (!(component is RectTransform)) log.AppendLine("  " + component.GetType().Name + ": " + Describe(component));
            }
            var inside = new System.Collections.Generic.HashSet<Object>(hud.GetComponentsInChildren<Component>(true).Cast<Object>().Concat(hud.GetComponentsInChildren<Transform>(true).Select(t => (Object)t.gameObject)));
            foreach (var owner in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)))
            {
                if (owner == null || inside.Contains(owner)) continue;
                var data = new SerializedObject(owner);
                var property = data.GetIterator();
                while (property.NextVisible(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue != null && inside.Contains(property.objectReferenceValue))
                        log.AppendLine("outside ref: " + owner.GetType().Name + " on " + owner.name + "." + property.propertyPath);
            }
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
        return log.ToString();
    }

    public static string SwapLobbyGameHud()
    {
        var log = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Additive);
        try
        {
            var old = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameHud>(true)).Single();
            if (PrefabUtility.IsPartOfPrefabInstance(old)) return "lobby hud is already the prefab";
            var parent = old.transform.parent;
            int place = old.transform.GetSiblingIndex();
            var oldPortrait = (RectTransform)old.transform.Find("Character Portrait");
            var oldBackground = (RectTransform)old.transform.Find("Portrait Background");
            var item = (GameObject)PrefabUtility.InstantiatePrefab(Need(Load<GameObject>(GameHudPath), GameHudPath), scene);
            item.transform.SetParent(parent, false);
            item.transform.SetSiblingIndex(place);
            item.name = old.name;
            item.SetActive(old.gameObject.activeSelf);
            foreach (var (from, name) in new[] { (oldPortrait, "Character Portrait"), (oldBackground, "Portrait Background") })
            {
                if (from == null) continue;
                var to = (RectTransform)item.transform.Find(name);
                if (to.anchoredPosition != from.anchoredPosition || to.sizeDelta != from.sizeDelta)
                {
                    to.anchoredPosition = from.anchoredPosition; to.sizeDelta = from.sizeDelta;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(to);
                    log.AppendLine("kept lobby " + name + " at " + from.anchoredPosition + " size " + from.sizeDelta);
                }
                var oldImage = from.GetComponent<RawImage>(); var newImage = to.GetComponent<RawImage>();
                if (oldImage != null && newImage != null && oldImage.texture != newImage.texture)
                    log.AppendLine("texture differs: lobby " + (oldImage.texture ? oldImage.texture.name : "null") + " prefab " + (newImage.texture ? newImage.texture.name : "null"));
            }
            foreach (var owner in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)))
            {
                if (owner == null || owner.transform.IsChildOf(old.transform) || owner.transform.IsChildOf(item.transform)) continue;
                var data = new SerializedObject(owner);
                var property = data.GetIterator();
                bool changed = false;
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null) continue;
                    var target = property.objectReferenceValue;
                    var holder = target is Component part ? part.transform : target is GameObject go ? go.transform : null;
                    if (holder == null || !holder.IsChildOf(old.transform)) continue;
                    string relative = holder == old.transform ? "" : AnimationUtility.CalculateTransformPath(holder, old.transform);
                    var match = relative.Length == 0 ? item.transform : item.transform.Find(relative);
                    UnityEngine.Object replacement = match == null ? null : target is GameObject ? (UnityEngine.Object)match.gameObject : match.GetComponent(target.GetType());
                    if (replacement == null) { log.AppendLine("NO MATCH " + owner.GetType().Name + "." + property.propertyPath + " -> " + relative); continue; }
                    property.objectReferenceValue = replacement; changed = true;
                    log.AppendLine("repointed " + owner.GetType().Name + " on " + owner.name + "." + property.propertyPath);
                }
                if (changed) data.ApplyModifiedPropertiesWithoutUndo();
            }
            Object.DestroyImmediate(old.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("lobby hud swapped for the prefab");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
        return log.ToString();
    }

    public static string ShotRoundHud(string output, string background, bool english, string title, string legend, string status, bool spectator)
    {
        return ShotOverlay(RoundHudPath, 1920, 1080, output, background, english, hud =>
        {
            var camera = hud.scene.GetRootGameObjects().Select(g => g.GetComponent<Camera>()).First(c => c != null);
            var canvas = hud.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10;
            var scaler = hud.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1;
            hud.GetComponent<PlayerRoundHud>().enabled = false;
            Child(hud, "Status").gameObject.SetActive(!string.IsNullOrEmpty(status));
            Child(hud, "Spectator Banner").gameObject.SetActive(spectator);
            Child(hud, "Next Round").gameObject.SetActive(spectator);
            var mapTitle = Child(hud, "Minimap/Sheet/Header/Title").GetComponent<TMP_Text>();
            var mapLegend = Child(hud, "Minimap/Sheet/Legend").GetComponent<TMP_Text>();
            var statusLabel = Child(hud, "Status/Label").GetComponent<TMP_Text>();
            mapTitle.text = english ? title : Russian(title);
            mapLegend.text = english ? legend : Russian(legend);
            if (!string.IsNullOrEmpty(status)) statusLabel.text = english ? status : Russian(status);
            var banner = Child(hud, "Spectator Banner/Label").GetComponent<TMP_Text>();
            if (!english) banner.text = Russian(banner.text);
            foreach (var label in new[] { mapTitle, mapLegend, statusLabel, banner })
                if (label.GetComponent<GameLocalizedText>() is GameLocalizedText binding) UnityEngine.Object.DestroyImmediate(binding);
        });
    }

    public static string ShotGameHud(string output, string background, bool english, string prompt, bool flashOn, string toast)
    {
        return ShotOverlay(GameHudPath, 1920, 1080, output, background, english, item =>
        {
            item.GetComponent<GameHud>().enabled = false;
            Child(item, "Character Portrait").gameObject.SetActive(false);
            var view = Child(item, "Prompt").GetComponent<HudPrompt>();
            Child(item, "Prompt").gameObject.SetActive(prompt != null);
            if (prompt != null)
            {
                var method = typeof(HudPrompt).GetMethod("Split", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var parts = new object[] { english ? prompt : Russian(prompt), null, null, null };
                method.Invoke(view, parts);
                string cap = (string)parts[1], action = (string)parts[2], detail = (string)parts[3];
                Child(item, "Prompt/Key").gameObject.SetActive(cap.Length > 0);
                var keyLabel = Child(item, "Prompt/Key/Cap/Label").GetComponent<TMP_Text>();
                keyLabel.text = cap; keyLabel.fontSize = cap.Length <= 3 ? PromptKeyText : PromptLongKeyText;
                foreach (var magnetLabel in Child(item, "Prompt/Key/Magnet").GetComponentsInChildren<TMP_Text>(true))
                {
                    magnetLabel.text = cap; magnetLabel.fontSize = cap.Length <= 3 ? MagnetKeySize : MagnetKeySize * PromptLongKeyText / PromptKeyText;
                }
                Child(item, "Prompt/Text/Title").GetComponent<TMP_Text>().text = action;
                Child(item, "Prompt/Text/Note").GetComponent<TMP_Text>().text = detail;
                Child(item, "Prompt/Text/Note").gameObject.SetActive(detail.Length > 0);
            }
            var state = Child(item, "Flashlight").GetComponent<ProjectSvinChoice>();
            state.Select(flashOn);
            Child(item, "Notification").gameObject.SetActive(toast != null);
            if (toast != null) Child(item, "Notification/Text").GetComponent<TMP_Text>().text = english ? toast : Russian(toast);
        });
    }
}
