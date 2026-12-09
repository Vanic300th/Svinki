using System;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string ChatPath = Session + "/Chat.prefab";
    const string ChatMessagePath = Session + "/ChatMessage.prefab";
    const string ChatBubblePath = Session + "/ChatBubble.prefab";
    const string EmoteWheelPath = Session + "/EmoteWheel.prefab";
    const string VoicePath = Session + "/Voice.prefab";
    const string SocialStringsPath = "output/ui_tools/strings_social.json";

    public static float ShadowAlpha = .85f, ShadowOffset = -.8f, ShadowSoftness = .7f, ShadowDilate = .15f;
    public static float ChatLeft = 40, HintsBottom = 36, LogBottom = 88, ChatRaise = 62, ChatWidth = 680;
    public static float InputWidth = 620, InputHeight = 54, InputShade = .88f, InputRing = .25f, PlaceholderOpacity = .55f;
    public static float ClosedHeight = 150, OpenHeight = 372, LineGap = 8.5f, LineSpacing = 11.5f, FadeHeight = 20, ShadowRoom = 10;
    public static float BubbleRadius = 26;

    static TMP_FontAsset CribFont(string name) => Need(Load<TMP_FontAsset>(Art + "/Fonts/" + name + ".asset"), name);
    static string ShadowPath(TMP_FontAsset font) => Art + "/Fonts/" + font.name + " Shadow.mat";

    static Material ShadowMaterial(TMP_FontAsset font)
    {
        string path = ShadowPath(font);
        var material = Load<Material>(path);
        if (material == null)
        {
            material = new Material(font.material) { name = font.name + " Shadow" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.EnableKeyword("UNDERLAY_ON");
        material.SetColor("_UnderlayColor", new Color(0, 0, 0, ShadowAlpha));
        material.SetFloat("_UnderlayOffsetX", 0);
        material.SetFloat("_UnderlayOffsetY", ShadowOffset);
        material.SetFloat("_UnderlayDilate", ShadowDilate);
        material.SetFloat("_UnderlaySoftness", ShadowSoftness);
        EditorUtility.SetDirty(material);
        return material;
    }

    public static string PrepareSocial()
    {
        var body = CribFont("Rubik-Medium SDF");
        var strong = CribFont("Rubik-Bold SDF");
        var data = new SerializedObject(body);
        data.FindProperty("m_FontWeightTable").GetArrayElementAtIndex(7).FindPropertyRelative("regularTypeface").objectReferenceValue = strong;
        data.ApplyModifiedPropertiesWithoutUndo();
        ShadowMaterial(body);
        ShadowMaterial(strong);
        AssetDatabase.SaveAssets();
        return AddStrings(SocialStringsPath);
    }

    public static string TuneShadow()
    {
        ShadowMaterial(CribFont("Rubik-Medium SDF"));
        ShadowMaterial(CribFont("Rubik-Bold SDF"));
        AssetDatabase.SaveAssets();
        return "shadow tuned";
    }

    static void SetTint(UnityEngine.Object target, string name, Color value)
    {
        var data = new SerializedObject(target);
        var property = data.FindProperty(name);
        if (property == null) throw new Exception(target.GetType().Name + "." + name + " not found");
        property.colorValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static void ChatMessageRow(Material shadow)
    {
        var contents = PrefabUtility.LoadPrefabContents(ChatMessagePath);
        try
        {
            var label = contents.GetComponent<TextMeshProUGUI>();
            Themed(contents, Role.Heading, 1, FontRole.Body);
            label.fontSize = 22; label.richText = true; label.color = Color.white; label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal; label.overflowMode = TextOverflowModes.Overflow;
            label.lineSpacing = LineSpacing; label.alignment = TextAlignmentOptions.TopLeft; label.margin = Vector4.zero;
            label.fontSharedMaterial = shadow;
            var layout = contents.GetComponent<LayoutElement>();
            if (layout != null)
            {
                layout.minWidth = layout.preferredWidth = layout.flexibleWidth = -1;
                layout.minHeight = layout.preferredHeight = layout.flexibleHeight = -1;
            }
            ((RectTransform)contents.transform).sizeDelta = new Vector2(ChatWidth, 26);
            PrefabUtility.SaveAsPrefabAsset(contents, ChatMessagePath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
    }

    static GameObject HintItem(Transform parent, string name, string key, string source, Material shadow, out TMP_Text label, bool translatedKey = false)
    {
        var hint = Spawn(Kit + "/KeyHint.prefab", parent, name);
        var keyLabel = Child(hint, "Key/Label").GetComponent<TMP_Text>();
        if (translatedKey) Localize(keyLabel, key); else keyLabel.text = key;
        keyLabel.fontSharedMaterial = Need(Load<Material>(ShadowPath(keyLabel.font)), "key shadow");
        hint.GetComponent<HorizontalLayoutGroup>().spacing = 9;
        Child(hint, "Key").GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(10, 10, 0, 0);
        SetLabel(hint, "Label", source);
        label = Child(hint, "Label").GetComponent<TMP_Text>();
        var element = label.GetComponent<ProjectSvinElement>();
        element.role = Role.Heading; element.opacity = .88f; element.fontRole = FontRole.Body;
        element.Apply();
        label.fontSize = 19; label.alignment = TextAlignmentOptions.Left;
        label.fontSharedMaterial = shadow;
        return hint;
    }

    static GameObject VoiceLive(GameObject hint)
    {
        var key = Child(hint, "Key");
        var live = Stretch(Node("Live", key));
        Ignore(live);
        live.SetSiblingIndex(Child(hint, "Key/Body").GetSiblingIndex() + 1);
        LipLayer(live, 11, Role.PrimaryLip);
        Layer(live, "Body", fill, 11, Role.Accent);
        live.gameObject.SetActive(false);
        return live.gameObject;
    }

    public static string BuildChat()
    {
        Prepare();
        var log = new StringBuilder();
        try
        {
            var body = CribFont("Rubik-Medium SDF");
            var shadow = Need(Load<Material>(ShadowPath(body)), "body shadow");
            ChatMessageRow(shadow);
            var contents = PrefabUtility.LoadPrefabContents(ChatPath);
            try
            {
                var historyCanvas = Child(contents, "Chat History Canvas");
                var inputCanvas = Child(contents, "Chat Input Canvas");
                var oldScroll = historyCanvas.GetComponentInChildren<ScrollRect>(true);
                float sensitivity = oldScroll != null ? oldScroll.scrollSensitivity : 28;
                foreach (var canvas in new[] { historyCanvas, inputCanvas })
                {
                    canvas.GetComponent<CanvasScaler>().matchWidthOrHeight = 1;
                    for (int i = canvas.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(canvas.GetChild(i).gameObject);
                }

                var root = Node("History", historyCanvas);
                Place(root, BottomLeft, BottomLeft, ChatLeft, LogBottom, ChatWidth, ClosedHeight);
                var viewport = Stretch(Node("Viewport", root));
                var catcher = viewport.gameObject.AddComponent<Image>();
                catcher.color = Color.clear; catcher.raycastTarget = false;
                var mask = viewport.gameObject.AddComponent<RectMask2D>();
                mask.softness = new Vector2Int(0, Mathf.RoundToInt(FadeHeight));
                mask.padding = new Vector4(-ShadowRoom, -FadeHeight, -ShadowRoom, 0);
                var content = Node("Content", viewport);
                content.anchorMin = Vector2.zero; content.anchorMax = new Vector2(1, 0); content.pivot = new Vector2(.5f, 0);
                content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
                Group<VerticalLayoutGroup>(content, 0, 0, 0, 0, LineGap, TextAnchor.LowerLeft, true, false);
                content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var scroll = root.gameObject.AddComponent<ScrollRect>();
                scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false; scroll.vertical = true;
                scroll.movementType = ScrollRect.MovementType.Clamped; scroll.inertia = true; scroll.scrollSensitivity = sensitivity;

                var history = contents.GetComponent<PlayerChatHistory>();
                Set(history, "root", root); Set(history, "scroll", scroll); Set(history, "content", content); Set(history, "viewportImage", catcher);
                Set(history, "messagePrefab", Need(Load<GameObject>(ChatMessagePath), ChatMessagePath).GetComponent<TextMeshProUGUI>());
                SetTint(history, "localColor", Color.white); SetTint(history, "otherColor", Color.white);
                Set(history, "closedHeight", ClosedHeight); Set(history, "openHeight", OpenHeight); Set(history, "openRaise", ChatRaise);

                var panel = Node("Chat Input", inputCanvas);
                Place(panel, BottomLeft, BottomLeft, ChatLeft, LogBottom, InputWidth, InputHeight);
                Ignore(Layer(panel, "Body", fill, 12, Role.Shade, InputShade));
                Ignore(Layer(panel, "Ring", ringThick, 12, Role.Heading, InputRing));
                Group<HorizontalLayoutGroup>(panel, 18, 18, 0, 0, 12, TextAnchor.MiddleLeft, false, false);
                var caption = Label(panel, "Caption", "chat", 17, FontRole.Strong, Role.Heading, TextAlignmentOptions.Left, "chat", false, .7f);
                caption.fontStyle = FontStyles.UpperCase; caption.characterSpacing = 10;
                var message = Node("Message", panel);
                Size(message, -1, InputHeight, 1);
                var hit = message.gameObject.AddComponent<Image>();
                hit.color = Color.clear; hit.raycastTarget = true;
                var area = Stretch(Node("Text Area", message));
                area.gameObject.AddComponent<RectMask2D>();
                var placeholder = Label(area, "Placeholder", "Say to everyone…", 22, FontRole.Body, Role.Heading, TextAlignmentOptions.Left, "Say to everyone…", false, PlaceholderOpacity);
                Stretch(placeholder.rectTransform);
                var text = Label(area, "Text", "", 22, FontRole.Body, Role.Heading, TextAlignmentOptions.Left);
                Stretch(text.rectTransform);
                var field = message.gameObject.AddComponent<TMP_InputField>();
                field.textViewport = area; field.textComponent = text; field.placeholder = placeholder; field.targetGraphic = hit;
                field.fontAsset = body; field.pointSize = 22;
                field.contentType = TMP_InputField.ContentType.Standard; field.lineType = TMP_InputField.LineType.SingleLine;
                field.characterLimit = PlayerChat.MessageLimit; field.richText = false;
                field.onFocusSelectAll = true; field.resetOnDeActivation = true; field.restoreOriginalTextOnEscape = true; field.shouldHideMobileInput = true;
                field.customCaretColor = true; field.caretColor = theme.primary; field.caretWidth = 2; field.caretBlinkRate = .85f;
                var pick = theme.primary; pick.a = .35f; field.selectionColor = pick;
                field.transition = Selectable.Transition.None;
                var navigation = field.navigation; navigation.mode = Navigation.Mode.None; field.navigation = navigation;
                panel.gameObject.SetActive(false);
                var chat = contents.GetComponent<PlayerChat>();
                Set(chat, "panel", panel.gameObject); Set(chat, "input", field);

                var hints = Node("Key Hints", historyCanvas);
                Place(hints, BottomLeft, BottomLeft, ChatLeft, HintsBottom, 1200, 40);
                Group<HorizontalLayoutGroup>(hints, 0, 0, 0, 0, 20, TextAnchor.MiddleLeft, false, false);
                TMP_Text unused, voiceLabel, chatLabel, menuLabel;
                var emotes = HintItem(hints, "Emotes", "V", "emotes", shadow, out unused);
                var voice = HintItem(hints, "Voice", "B", "voice · 25 m", shadow, out voiceLabel);
                var live = VoiceLive(voice);
                var chatHint = HintItem(hints, "Chat", "Enter", "chat", shadow, out chatLabel);
                HintItem(hints, "Menu", "Esc", "menu", shadow, out menuLabel);
                var historyHint = HintItem(hints, "History", "Wheel", "history", shadow, out unused, true);
                historyHint.SetActive(false);
                var keys = Ensure<PlayerKeyHints>(contents.transform);
                Set(keys, "row", hints.gameObject); Set(keys, "emotes", emotes); Set(keys, "voice", voice); Set(keys, "voiceLabel", voiceLabel);
                Set(keys, "voiceLive", live); Set(keys, "chat", chatHint); Set(keys, "chatLabel", chatLabel); Set(keys, "menuLabel", menuLabel);
                Set(keys, "history", historyHint);

                RecordAll(contents);
                MissingStrings(contents, log);
                Empty(chat, log); Empty(history, log); Empty(keys, log);
                PrefabUtility.SaveAsPrefabAsset(contents, ChatPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            ChatBubbleLook();
            log.Append(StripOldHints());
        }
        finally { Finish(); }
        return log.Length == 0 ? "chat built" : log.ToString();
    }

    static void ChatBubbleLook()
    {
        var contents = PrefabUtility.LoadPrefabContents(ChatBubblePath);
        try
        {
            var outline = contents.GetComponent<Outline>();
            if (outline != null) UnityEngine.Object.DestroyImmediate(outline);
            var image = contents.GetComponent<Image>();
            image.sprite = fill; image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = 32f / BubbleRadius;
            Themed(contents, Role.Panel);
            var old = contents.transform.Find("Ring");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var ring = Layer(contents.transform, "Ring", ringThin, BubbleRadius, Role.Line, .77f);
            ring.transform.SetSiblingIndex(0);
            var label = Child(contents, "Message").GetComponent<TextMeshProUGUI>();
            Themed(label.gameObject, Role.Heading, 1, FontRole.Body);
            label.richText = false; label.fontSize = 30;
            PrefabUtility.SaveAsPrefabAsset(contents, ChatBubblePath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
    }

    static string StripOldHints()
    {
        var log = new StringBuilder();
        var wheel = PrefabUtility.LoadPrefabContents(EmoteWheelPath);
        try
        {
            var old = wheel.transform.Find("Emotes Shortcut");
            if (old != null) { UnityEngine.Object.DestroyImmediate(old.gameObject); log.AppendLine("emotes shortcut removed"); }
            Set(wheel.GetComponent<EmoteWheel>(), "hint", null);
            PrefabUtility.SaveAsPrefabAsset(wheel, EmoteWheelPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(wheel); }
        var voice = PrefabUtility.LoadPrefabContents(VoicePath);
        try
        {
            var old = voice.transform.Find("Push To Talk Status");
            if (old != null) { UnityEngine.Object.DestroyImmediate(old.gameObject); log.AppendLine("push to talk status removed"); }
            Set(voice.GetComponent<ProximityVoice>(), "label", null);
            PrefabUtility.SaveAsPrefabAsset(voice, VoicePath);
        }
        finally { PrefabUtility.UnloadPrefabContents(voice); }
        return log.ToString();
    }

    public static string ShotOverlay(string prefabPath, int width, int height, string output, string background, bool english, Action<GameObject> prepare)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Texture2D backdrop = null;
        try
        {
            var camera = Blank(null, scene).AddComponent<Camera>();
            camera.scene = scene; camera.orthographic = true; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0, 0, 0, 0);
            camera.cullingMask = 1 << 5; camera.nearClipPlane = .1f; camera.farClipPlane = 100; camera.targetTexture = target;
            if (!string.IsNullOrEmpty(background))
            {
                backdrop = new Texture2D(2, 2);
                backdrop.LoadImage(File.ReadAllBytes(background));
                var back = Blank(null, scene);
                var backCanvas = back.AddComponent<Canvas>();
                backCanvas.renderMode = RenderMode.ScreenSpaceCamera; backCanvas.worldCamera = camera; backCanvas.planeDistance = 50; backCanvas.sortingOrder = -100;
                var picture = Blank(back.transform, scene).AddComponent<RawImage>();
                picture.texture = backdrop; picture.raycastTarget = false;
                Stretch(picture.rectTransform);
            }
            var item = (GameObject)PrefabUtility.InstantiatePrefab(Need(Load<GameObject>(prefabPath), prefabPath), scene);
            item.SetActive(true);
            foreach (var canvas in item.GetComponentsInChildren<Canvas>(true))
            {
                if (!canvas.isRootCanvas && canvas.transform.parent != item.transform && canvas.transform != item.transform) continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10;
            }
            prepare?.Invoke(item);
            if (!english)
                foreach (var label in item.GetComponentsInChildren<TMP_Text>(true))
                {
                    var binding = label.GetComponent<GameLocalizedText>();
                    if (binding == null) continue;
                    string source = new SerializedObject(binding).FindProperty("source").stringValue;
                    if (source.Length > 0) label.text = Russian(source);
                }
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (var rect in item.GetComponentsInChildren<RectTransform>(true)) LayoutRebuilder.MarkLayoutForRebuild(rect);
                Canvas.ForceUpdateCanvases();
            }
            camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = target;
            var picture2 = new Texture2D(width, height, TextureFormat.RGBA32, false);
            picture2.ReadPixels(new Rect(0, 0, width, height), 0, 0); picture2.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(output, picture2.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture2);
            return "saved " + output;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            if (blank != null) UnityEngine.Object.DestroyImmediate(blank);
            if (backdrop != null) UnityEngine.Object.DestroyImmediate(backdrop);
            target.Release(); UnityEngine.Object.DestroyImmediate(target);
        }
    }

    static void ChatSample(GameObject chat, bool open, bool english)
    {
        var history = new SerializedObject(chat.GetComponent<PlayerChatHistory>());
        var root = (RectTransform)history.FindProperty("root").objectReferenceValue;
        var content = (RectTransform)history.FindProperty("content").objectReferenceValue;
        var prefab = (TMP_Text)history.FindProperty("messagePrefab").objectReferenceValue;
        root.gameObject.SetActive(true);
        var lines = english
            ? new[] { new[] { "7FD6FF", "Guest:", "who's going to grandpa's?" }, new[] { "FFD36A", "Piglet:", "already in the lift, waiting for you" } }
            : new[] { new[] { "7FD6FF", "Guest:", "кто едет к деду?" }, new[] { "FFD36A", "Пятачок:", "я уже в лифте, жду вас" } };
        foreach (var line in lines)
        {
            var label = UnityEngine.Object.Instantiate(prefab, content, false);
            label.color = Color.white;
            label.text = "<color=#" + line[0] + "><b>" + line[1] + "</b></color> " + line[2];
        }
        if (!open) return;
        root.anchoredPosition += new Vector2(0, ChatRaise);
        root.sizeDelta = new Vector2(root.sizeDelta.x, OpenHeight);
        var input = new SerializedObject(chat.GetComponent<PlayerChat>());
        ((GameObject)input.FindProperty("panel").objectReferenceValue).SetActive(true);
        var keys = new SerializedObject(chat.GetComponent<PlayerKeyHints>());
        ((GameObject)keys.FindProperty("emotes").objectReferenceValue).SetActive(false);
        ((GameObject)keys.FindProperty("voice").objectReferenceValue).SetActive(false);
        ((GameObject)keys.FindProperty("history").objectReferenceValue).SetActive(true);
        Localize((TMP_Text)keys.FindProperty("chatLabel").objectReferenceValue, "send");
        Localize((TMP_Text)keys.FindProperty("menuLabel").objectReferenceValue, "close");
    }

    public static string ShotChat(string folder, string background)
    {
        var log = new StringBuilder();
        foreach (bool english in new[] { false, true })
            foreach (bool open in new[] { false, true })
            {
                string name = (open ? "open" : "closed") + (english ? "_en" : "_ru") + ".png";
                log.AppendLine(ShotOverlay(ChatPath, 1920, 1080, Path.Combine(folder, name), background, english, chat => ChatSample(chat, open, english)));
            }
        return log.ToString();
    }

    public static string ShotBubble(string output)
    {
        return Shot(ChatBubblePath, 1200, 400, output, "#6B5A8F", false, bubble =>
        {
            var rect = (RectTransform)bubble.transform;
            rect.localScale = Vector3.one * 2; rect.anchoredPosition = new Vector2(0, -70);
            var canvas = bubble.GetComponent<Canvas>(); canvas.enabled = true;
            foreach (var part in bubble.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 5;
            Child(bubble, "Message").GetComponent<TMP_Text>().text = "кто едет к деду?";
        });
    }
}
