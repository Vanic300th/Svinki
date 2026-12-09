using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string NameplatePath = Session + "/Nameplate.prefab";
    const string NameplateStringsPath = "output/ui_tools/strings_nameplate.json";

    public static float PlateHeight = 40, PlateRadius = 20, PlateFill = .82f, PlateNameSize = 20, PlateDistanceSize = 16, PlateBadge = 26, PlateMic = 15;

    public static string NameplateStrings() => AddStrings(NameplateStringsPath);

    public static string RestyleNameplate()
    {
        var log = new StringBuilder();
        Prepare();
        var contents = PrefabUtility.LoadPrefabContents(NameplatePath);
        try
        {
            var root = contents.transform;
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            Ensure<ProjectSvinThemeScope>(root);
            var scaler = Ensure<CanvasScaler>(root);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = .5f;

            var plate = Node("Plate", root);
            Place(plate, BottomLeft, new Vector2(.5f, 0), 0, 0, 160, PlateHeight);
            Group<HorizontalLayoutGroup>(plate, 16, 16, 0, 0, 8, TextAnchor.MiddleCenter, false, false);
            plate.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var fade = plate.gameObject.AddComponent<CanvasGroup>();
            fade.interactable = false; fade.blocksRaycasts = false;
            Ignore(Layer(plate, "Back", fill, PlateRadius, Role.Ink, PlateFill));
            Ignore(Layer(plate, "Ring", ringThin, PlateRadius, Role.Line));

            var nickname = Label(plate, "Name", "Pig", PlateNameSize, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, "");
            nickname.GetComponent<ProjectSvinElement>().useThemeColor = false;
            nickname.color = Color.white;
            var distance = Label(plate, "Distance", "0 m", PlateDistanceSize, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "");

            var talking = Node("Talking", plate);
            Size(talking, PlateBadge, PlateBadge);
            Round(talking, "Back", Role.PrimaryButton);
            var mic = Picture(talking, "Icon", Icon("Mic"), Role.PrimaryText);
            Place(mic.rectTransform, Center, Center, 0, 0, PlateMic, PlateMic);
            Animate(talking, new Spec { duration = .9f, easing = Named(ProjectSvinEase.EaseInOut), scale = new[] { 0f, 1, .5f, 1.12f, 1, 1 } });
            talking.gameObject.SetActive(false);

            var view = Ensure<PlayerNameplateView>(root);
            Set(view, "plate", plate);
            Set(view, "fade", fade);
            Set(view, "nickname", nickname);
            Set(view, "distance", distance);
            Set(view, "talking", talking.gameObject);

            RecordAll(contents);
            Empty(view, log);
            PrefabUtility.SaveAsPrefabAsset(contents, NameplatePath);
            log.AppendLine("nameplate restyled");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    public static string ShotNameplates(string output, string background, bool english)
    {
        var players = new[]
        {
            ("Pinky", new Color(1f, .45f, .7f), 12, true, new Vector2(700, 600)),
            ("Truffle", new Color(.35f, .8f, 1f), 27, false, new Vector2(1180, 560)),
            ("Snout", new Color(1f, .8f, .3f), 64, false, new Vector2(960, 420)),
            ("", new Color(.6f, 1f, .55f), 130, false, new Vector2(1420, 380)),
        };
        return ShotOverlay(NameplatePath, 1920, 1080, output, background, english, item =>
        {
            var source = Child(item, "Plate");
            for (int i = 0; i < players.Length; i++)
            {
                var (name, colour, meters, live, at) = players[i];
                var plate = i == 0 ? source : Object.Instantiate(source.gameObject, item.transform).transform;
                ((RectTransform)plate).anchoredPosition = at;
                var nickname = Child(plate.gameObject, "Name").GetComponent<TMP_Text>();
                nickname.text = name.Length > 0 ? name : english ? "Pig" : Russian("Pig");
                nickname.color = colour;
                Child(plate.gameObject, "Distance").GetComponent<TMP_Text>().text = meters + (english ? " m" : " м");
                Child(plate.gameObject, "Talking").gameObject.SetActive(live);
                plate.GetComponent<CanvasGroup>().alpha = Mathf.Lerp(1, .65f, meters / 180f);
            }
        });
    }
}
