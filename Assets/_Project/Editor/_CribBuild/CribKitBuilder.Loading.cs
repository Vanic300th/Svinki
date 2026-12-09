using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string LoadingPath = Session + "/Loading.prefab";
    const string ProblemPath = Session + "/SessionProblem.prefab";
    const string LoadingStringsPath = "output/ui_tools/strings_loading.json";

    static readonly string[] LoadingTips =
    {
        "Hold V to open the emote wheel and release it to choose.",
        "Hold B to talk. Pigs within 25 m hear you.",
        "Press Enter to write in the chat.",
        "Esc opens the menu, but the game goes on: friends can still see you.",
        "To start a game, the host picks it and everyone rides the freight lift.",
        "Put a song on the jukebox in the lobby. Everyone hears it.",
        "You can change your pig's look in the lobby menu.",
        "Become a Model: mannequins freeze while someone looks at them.",
        "Grandpa's Fridge: Grandpa hears noise. Keep quiet and hide when he comes.",
        "Grandpa's Fridge: heavy food is easier to carry together.",
        "Grandpa's Fridge: leftovers leave traces, and Grandpa notices them.",
    };

    public static float LoadingGlow = .06f, LoadingStatusSize = 36, TipCardWidth = 1040, TipCardHeight = 128, TipBottom = 90;
    public static float ProblemWidth = 760, ProblemHeight = 404, CancelWidth = 460;

    public static string LoadingStrings() => AddStrings(LoadingStringsPath);

    static RectTransform OverlayRoot(string name, int order)
    {
        var root = Node(name, null); Stretch(root);
        var canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = order;
        var scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = .5f;
        root.gameObject.AddComponent<GraphicRaycaster>();
        root.gameObject.AddComponent<ProjectSvinThemeScope>();
        return root;
    }

    static RectTransform FittedStage(Transform parent)
    {
        var stage = Node("Stage", parent);
        Place(stage, Center, Center, 0, 0, 1920, 1080);
        stage.gameObject.AddComponent<ProjectSvinFit>();
        return stage;
    }

    static GameObject BackedButton(string prefab, Transform parent, string name, string source, string icon)
    {
        var button = AddButton(prefab, parent, name, source, icon);
        if (prefab != "Button_Primary")
        {
            var backing = Layer(button.transform, "Backing", fill, 20, Role.Ink);
            backing.transform.SetSiblingIndex(Child(button, "Face").GetSiblingIndex());
        }
        return button;
    }

    static void LoadingScreenPrefab()
    {
        var root = OverlayRoot("Loading", 180);
        var screen = Stretch(Node("Screen", root));
        var backdrop = screen.gameObject.AddComponent<Image>();
        backdrop.raycastTarget = true;
        Themed(screen.gameObject, Role.Ink);
        var halo = Picture(screen, "Glow", glow, Role.Accent, LoadingGlow);
        halo.preserveAspect = false;
        Place(halo.rectTransform, Center, Center, 0, 60, 1500, 1500);

        var stage = FittedStage(screen);
        var spinner = Spinner(stage, Role.Accent, 64);
        Place(spinner.rectTransform, Center, Center, 0, 100, 64, 64);
        var status = Label(stage, "Status", "Connecting to the host…", LoadingStatusSize, FontRole.Heading, Role.Heading, TextAlignmentOptions.Midline, "", true);
        status.enableAutoSizing = true; status.fontSizeMin = 22; status.fontSizeMax = LoadingStatusSize;
        Place(status.rectTransform, Center, Center, 0, 18, 1400, 56);
        var cancel = BackedButton("Button", stage, "Cancel", "Cancel Connection", "Close");
        Place((RectTransform)cancel.transform, Center, Center, 0, -74, CancelWidth, 62);

        var card = Card(stage, "Tip", (1920 - TipCardWidth) / 2, 1080 - TipBottom - TipCardHeight, TipCardWidth, TipCardHeight);
        var caption = Label(card, "Caption", "Tip", 17, FontRole.Strong, Role.Accent, TextAlignmentOptions.MidlineLeft, "Tip");
        At(caption, 36, 22, 600, 24);
        var tip = Label(card, "Text", LoadingTips[0], 24, FontRole.Body, Role.Text, TextAlignmentOptions.TopLeft, "", true);
        tip.textWrappingMode = TextWrappingModes.Normal;
        tip.enableAutoSizing = true; tip.fontSizeMin = 18; tip.fontSizeMax = 24;
        At(tip, 36, 54, TipCardWidth - 72, 60);

        var loading = root.gameObject.AddComponent<LoadingScreen>();
        Set(loading, "screen", screen.gameObject);
        Set(loading, "status", status);
        Set(loading, "cancel", cancel.GetComponent<Button>());
        Set(loading, "tipCard", card.gameObject);
        Set(loading, "tip", tip);
        Configure(loading, data =>
        {
            var list = Prop(data, "tips");
            list.arraySize = LoadingTips.Length;
            for (int i = 0; i < LoadingTips.Length; i++) list.GetArrayElementAtIndex(i).stringValue = LoadingTips[i];
        });
        screen.gameObject.SetActive(false);
        Save(root, LoadingPath);
    }

    static void ProblemWindowPrefab()
    {
        var root = OverlayRoot("Session Problem", 185);
        var shade = Stretch(Node("Window Shade", root));
        shade.gameObject.AddComponent<Image>().raycastTarget = true;
        Themed(shade.gameObject, Role.Shade);
        var stage = FittedStage(shade);
        var card = Card(stage, "Window", (1920 - ProblemWidth) / 2, (1080 - ProblemHeight) / 2, ProblemWidth, ProblemHeight);

        var badge = Node("Badge", card);
        At(badge, (ProblemWidth - 84) / 2, 40, 84, 84);
        Round(badge, "Back", Role.Danger);
        var mark = Label(badge, "Mark", "!", 46, FontRole.Heading, Role.Heading, TextAlignmentOptions.Midline);
        Stretch(mark.rectTransform, 0, 2, 0, 0);

        var title = Label(card, "Title", "Could not connect", 32, FontRole.Heading, Role.Heading, TextAlignmentOptions.Midline, "", true);
        title.enableAutoSizing = true; title.fontSizeMin = 22; title.fontSizeMax = 32;
        At(title, 40, 146, ProblemWidth - 80, 44);
        var message = Label(card, "Message", "The lobby is full or changing rounds. Try again later.", 23, FontRole.Body, Role.MutedText, TextAlignmentOptions.Top, "", true);
        message.textWrappingMode = TextWrappingModes.Normal;
        message.enableAutoSizing = true; message.fontSizeMin = 16; message.fontSizeMax = 23;
        At(message, 60, 202, ProblemWidth - 120, 92);
        var ok = AddButton("Button_Primary", card, "OK", "Got it", "Check");
        At((RectTransform)ok.transform, (ProblemWidth - 300) / 2, ProblemHeight - 40 - 62, 300, 62);

        var window = root.gameObject.AddComponent<SessionProblemWindow>();
        Set(window, "window", shade.gameObject);
        Set(window, "title", title);
        Set(window, "message", message);
        Set(window, "ok", ok.GetComponent<Button>());
        shade.gameObject.SetActive(false);
        Save(root, ProblemPath);
    }

    public static string BuildLoading()
    {
        var log = new StringBuilder();
        Prepare();
        try
        {
            LoadingScreenPrefab();
            ProblemWindowPrefab();
            var session = PrefabUtility.LoadPrefabContents(SessionPath);
            try
            {
                var menu = session.GetComponent<SessionMenu>();
                var loading = session.transform.Find("Loading") ?? Spawn(LoadingPath, session.transform, "Loading").transform;
                var problem = session.transform.Find("Session Problem") ?? Spawn(ProblemPath, session.transform, "Session Problem").transform;
                Set(menu, "loading", loading.GetComponent<LoadingScreen>());
                Set(menu, "problemWindow", problem.GetComponent<SessionProblemWindow>());
                RecordAll(session);
                MissingStrings(session, log);
                Empty(menu, log);
                PrefabUtility.SaveAsPrefabAsset(session, SessionPath);
                log.AppendLine("loading screen and problem window added");
            }
            finally { PrefabUtility.UnloadPrefabContents(session); }
        }
        finally { Finish(); }
        return log.ToString();
    }

    public static string ShotLoading(string output, bool english, int tip, bool cancel)
    {
        return ShotOverlay(LoadingPath, 1920, 1080, output, null, english, item =>
        {
            Child(item, "Screen").gameObject.SetActive(true);
            Child(item, "Screen/Stage/Cancel").gameObject.SetActive(cancel);
            var status = Child(item, "Screen/Stage/Status").GetComponent<TMP_Text>();
            status.text = english ? "Connecting to the host…" : Russian("Connecting to the host…");
            var text = Child(item, "Screen/Stage/Tip/Text").GetComponent<TMP_Text>();
            text.text = english ? LoadingTips[tip] : Russian(LoadingTips[tip]);
        });
    }

    public static string ShotProblem(string output, string background, bool english, bool afterSession, string message)
    {
        return ShotOverlay(ProblemPath, 1920, 1080, output, background, english, item =>
        {
            Child(item, "Window Shade").gameObject.SetActive(true);
            string title = afterSession ? "The game was interrupted" : "Could not connect";
            Child(item, "Window Shade/Stage/Window/Title").GetComponent<TMP_Text>().text = english ? title : Russian(title);
            Child(item, "Window Shade/Stage/Window/Message").GetComponent<TMP_Text>().text = english ? message : Russian(message);
        });
    }
}
