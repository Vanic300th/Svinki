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
    public static float MapPaperTilt = -1.4f, MapPaperScale = .72f, MapPaperBottom = 48, MapPaperRaise = 9, MapTitleSize = 27;
    public static Vector2 MapPaperShift = new Vector2(-18, -31);
    public static float MapTitleClear = 78;

    public static float MapHeaderTop = 7, MapHeaderHeight = 40;

    static void MapHeader(RectTransform head, TMP_Text title)
    {
        At(head, 22, MapHeaderTop, MapWidth - 44, MapHeaderHeight);
        Size(title, -1, MapHeaderHeight, 1);
    }

    static Image PaperSheet(Transform parent, Color colour)
    {
        var body = Plain(parent, "Body", Piece("Paper_Sheet"), colour);
        body.type = Image.Type.Sliced;
        Grow(body.rectTransform, 3, 3, 3, 3);
        return body;
    }

    public static string FridgeMap()
    {
        var log = new StringBuilder();
        PrepareFridge();
        var crib = Need(Load<ProjectSvinTheme>(ThemePath), "crib theme");
        var contents = PrefabUtility.LoadPrefabContents(RoundHudPath);
        try
        {
            var map = (RectTransform)Child(contents, "Minimap");
            var scope = Ensure<ProjectSvinThemeScope>(map);
            scope.theme = crib; scope.followSceneTheme = true;
            var sheet = map.Find("Sheet") as RectTransform;
            if (sheet == null)
            {
                sheet = Stretch(Node("Sheet", map));
                sheet.pivot = TopRight;
                foreach (var part in map.Cast<Transform>().Where(c => c != sheet).ToList()) part.SetParent(sheet, false);
                log.AppendLine("sheet made");
            }
            ClearChildren(sheet, "Paper", "Magnet Lemon");
            var paper = Stretch(Node("Paper", sheet), 0, MapPaperBottom, 0, -MapPaperRaise);
            paper.SetAsFirstSibling();
            SoftShadow(paper, 24, 0, 14, .38f);
            PaperSheet(paper, Hex("#FFFDF3"));
            var magnet = Magnet(sheet, "Lemon", 60, -MapPaperRaise, 76, -14, .15f);

            var title = Child(contents, "Minimap/Sheet/Header/Title").GetComponent<TMP_Text>();
            MapHeader((RectTransform)title.transform.parent, title);
            var cribParts = new[] { "Lip", "Backing", "Body", "Border", "Header/Icon", "Viewport Ring", "Legend" }
                .Select(name => Child(sheet.gameObject, name).gameObject).ToArray();
            Variant(sheet,
                new LookSpec { theme = crib, parts = cribParts, texts = new[] { Wears(title, Role.MutedText, FontRole.Strong, 14, FontStyles.UpperCase, TextAlignmentOptions.MidlineLeft, 12) } },
                new LookSpec
                {
                    theme = fridge, parts = new[] { paper.gameObject, magnet.gameObject }, tilt = MapPaperTilt, scale = MapPaperScale, shift = MapPaperShift,
                    texts = new[] { Wears(title, Role.Secondary, FontRole.Heading, MapTitleSize, FontStyles.Normal, TextAlignmentOptions.MidlineRight, 0, MapTitleClear) }
                });

            var plan = Child(contents, "Minimap/Sheet/Map Viewport/Floorplan").GetComponent<StoreMinimapGraphic>();
            Configure(plan, data => Prop(data, "ownColors").boolValue = false);
            Settle(contents);
            RecordAll(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, RoundHudPath);
            log.AppendLine("fridge map saved");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); Finish(); }
        return log.ToString();
    }

    public static string ShotFridgeMap(string output, string background, bool english, string title)
    {
        PrepareFridge();
        var worn = fridge;
        return ShotOverlay(RoundHudPath, 1920, 1080, output, background, english, hud =>
        {
            var camera = hud.scene.GetRootGameObjects().Select(g => g.GetComponent<Camera>()).First(c => c != null);
            var canvas = hud.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10;
            var scaler = hud.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1;
            hud.GetComponent<PlayerRoundHud>().enabled = false;
            foreach (var part in new[] { "Status", "Spectator Banner", "Next Round" }) Child(hud, part).gameObject.SetActive(false);
            var scope = Child(hud, "Minimap").GetComponent<ProjectSvinThemeScope>();
            scope.followSceneTheme = false; scope.theme = worn;
            foreach (var element in hud.GetComponentsInChildren<ProjectSvinElement>(true)) element.Rescope();
            var variant = Child(hud, "Minimap/Sheet").GetComponent<ProjectSvinThemeVariant>();
            typeof(ProjectSvinThemeVariant).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(variant, null);
            Literal(Child(hud, "Minimap/Sheet/Header/Title").GetComponent<TMP_Text>(), english ? title : Russian(title));
        });
    }
}
