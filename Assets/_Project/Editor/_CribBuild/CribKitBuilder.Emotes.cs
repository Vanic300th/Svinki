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
    const string EmoteStringsPath = "output/ui_tools/strings_emotes.json";

    static readonly string[] EmoteNames = { "Wave", "Cheer", "Clap", "Dance", "Laugh", "Shrug", "Ball", "Kneel", "Lie Back" };
    static readonly string[] EmoteIcons = { "Wave", "Cheer", "Clap", "Dance", "Laugh", "Shrug", "Ball", "Kneel", "LieBack" };

    public static float EmoteShade = .55f, WheelRise = 34, WheelRadius = 350, WheelLipDrop = 10, WheelScale = 1;
    public static float HubRadius = 118, HubLipDrop = 6, SectorInner = 128, SectorOuter = 336, SectorGap = 8, SectorShading = .3f, SectorFill = 1.6f;
    public static float LitInner = 122, LitOuter = 346, LitGap = 6, LitShading = .14f, LitLipDrop = 6;
    public static float ContentRadius = 232, IconRise = 14, NameDrop = 24, IconSize = 44, NameSize = 17, NameWidth = 150;
    public static float HubIconSize = 60, HubIconRise = 28, HubNameSize = 25, HubNameDrop = 34, HubNameWidth = 196, EmoteDeadZone = 120;
    public static float HintsGap = 34;

    public static string EmoteStrings() => AddStrings(EmoteStringsPath);

    static EmoteWheelWedge Wedge(Transform parent, string name, int index, int count, float inner, float outer, float gap, float shading,
        Role role, float opacity = 1)
    {
        var rect = Stretch(Node(name, parent));
        var wedge = rect.gameObject.AddComponent<EmoteWheelWedge>();
        wedge.Index = index;
        wedge.Count = count;
        wedge.radius = new Vector2(inner, outer);
        wedge.gap = gap;
        wedge.shading = shading;
        wedge.raycastTarget = false;
        Themed(rect.gameObject, role, opacity);
        return wedge;
    }

    static EmoteWheelWedge Ring(Transform parent, string name, float radius, Role role, float opacity = 1, float width = 2) =>
        Wedge(parent, name, 0, 1, radius - width, radius, 0, 0, role, opacity);

    static EmoteWheelWedge Plate(Transform parent, string name, float radius, Role role, float drop = 0, float opacity = 1)
    {
        var plate = Wedge(parent, name, 0, 1, 0, radius, 0, 0, role, opacity);
        Stretch(plate.rectTransform, 0, -drop, 0, drop);
        return plate;
    }

    static Vector2 SectorCenter(int index, int count)
    {
        float angle = (90 - index * 360f / count) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ContentRadius;
    }

    static void SectorContent(Transform parent, string name, string icon, Vector2 at, Role role)
    {
        var picture = Picture(parent, "Icon", Icon(icon), role);
        Place(picture.rectTransform, Center, Center, at.x, at.y + IconRise, IconSize, IconSize);
        var label = Label(parent, "Name", name, NameSize, FontRole.Strong, role, TextAlignmentOptions.Midline, name, true);
        label.enableAutoSizing = true;
        label.fontSizeMin = 12;
        label.fontSizeMax = NameSize;
        Place(label.rectTransform, Center, Center, at.x, at.y - NameDrop, NameWidth, 24);
    }

    static ProjectSvinChoice Sector(Transform wheel, int index)
    {
        int count = EmoteNames.Length;
        string name = EmoteNames[index], icon = EmoteIcons[index];
        var root = Stretch(Node(name + " Sector", wheel));
        Vector2 at = SectorCenter(index, count);

        var idle = Stretch(Node("Idle", root));
        Wedge(idle, "Wedge", index, count, SectorInner, SectorOuter, SectorGap, SectorShading, Role.Track, SectorFill);
        SectorContent(idle, name, icon, at, Role.Text);

        var lit = Stretch(Node("Lit", root));
        var lip = Wedge(lit, "Lip", index, count, LitInner, LitOuter, LitGap, 0, Role.PrimaryLip);
        Stretch(lip.rectTransform, 0, -LitLipDrop, 0, LitLipDrop);
        Wedge(lit, "Wedge", index, count, LitInner, LitOuter, LitGap, LitShading, Role.PrimaryButton);
        SectorContent(lit, name, icon, at, Role.PrimaryText);
        Animate(lit, new Spec
        {
            duration = .18f,
            repeats = 1,
            fill = ProjectSvinFill.Both,
            easing = Curve(.3f, 1.6f, .5f, 1),
            scale = new[] { 0f, .92f, 1, 1 }
        });

        var choice = root.gameObject.AddComponent<ProjectSvinChoice>();
        Set(choice, "selectedParts", new[] { lit.gameObject });
        Set(choice, "idleParts", new[] { idle.gameObject });
        Set(choice, "selected", false);
        lit.gameObject.SetActive(false);
        return choice;
    }

    static void Hub(Transform wheel, out Image icon, out TextMeshProUGUI name)
    {
        var hub = Node("Hub", wheel);
        Place(hub, Center, Center, 0, 0, HubRadius * 2, HubRadius * 2);
        Plate(hub, "Lip", HubRadius, Role.Lip, HubLipDrop);
        Plate(hub, "Body", HubRadius, Role.Ink);
        Ring(hub, "Ring", HubRadius, Role.Line);
        icon = Picture(hub, "Icon", Icon("Smile"), Role.Text);
        Place(icon.rectTransform, Center, Center, 0, HubIconRise, HubIconSize, HubIconSize);
        name = Label(hub, "Name", "Emotes", HubNameSize, FontRole.Heading, Role.Heading, TextAlignmentOptions.Midline, "", true);
        name.enableAutoSizing = true;
        name.fontSizeMin = 16;
        name.fontSizeMax = HubNameSize;
        Place(name.rectTransform, Center, Center, 0, -HubNameDrop, HubNameWidth, 34);
    }

    public static string RestyleEmoteWheel()
    {
        var log = new StringBuilder();
        Prepare();
        var contents = PrefabUtility.LoadPrefabContents(EmoteWheelPath);
        try
        {
            var root = contents.transform;
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            Ensure<ProjectSvinThemeScope>(root);

            var overlay = Stretch(Node("Wheel Overlay", root));
            overlay.gameObject.AddComponent<Image>().raycastTarget = true;
            Themed(overlay.gameObject, Role.Shade, EmoteShade);

            var stage = Node("Stage", overlay);
            Place(stage, Center, Center, 0, 0, 1920, 1080);
            stage.gameObject.AddComponent<ProjectSvinFit>();

            var pop = Stretch(Node("Pop", stage));
            Animate(pop, new Spec
            {
                duration = .16f,
                repeats = 1,
                fill = ProjectSvinFill.Both,
                easing = Named(ProjectSvinEase.EaseOut),
                scale = new[] { 0f, .94f, 1, 1 },
                alpha = new[] { 0f, 0, 1, 1 }
            });

            var wheel = Node("Wheel", pop);
            Place(wheel, Center, Center, 0, WheelRise, WheelRadius * 2, WheelRadius * 2);
            wheel.localScale = Vector3.one * WheelScale;
            Plate(wheel, "Lip", WheelRadius, Role.Lip, WheelLipDrop);
            Plate(wheel, "Backing", WheelRadius, Role.Ink);
            Plate(wheel, "Plate", WheelRadius, Role.Panel);
            Ring(wheel, "Ring", WheelRadius, Role.Line);
            var sectors = Enumerable.Range(0, EmoteNames.Length).Select(i => Sector(wheel, i)).ToArray();
            Hub(wheel, out var hubIcon, out var hubName);

            var hints = Node("Hints", pop);
            Place(hints, Center, Center, 0, WheelRise - (WheelRadius + WheelLipDrop) * WheelScale - HintsGap - 20, 800, 40);
            Group<HorizontalLayoutGroup>(hints, 0, 0, 0, 0, 26, TextAnchor.MiddleCenter, false, false);
            Hint(hints, "Choose Hint", "V", "release to choose");
            Hint(hints, "Cancel Hint", "Esc", "cancel");

            overlay.gameObject.SetActive(false);
            var emotes = contents.GetComponent<EmoteWheel>();
            Set(emotes, "panel", overlay.gameObject);
            Set(emotes, "wheel", wheel);
            Set(emotes, "sectors", sectors);
            Set(emotes, "center", hubName);
            Set(emotes, "centerIcon", hubIcon);
            Set(emotes, "icons", EmoteIcons.Select(icon => (Object)Icon(icon)).ToArray());
            Set(emotes, "idleIcon", Icon("Smile"));
            Set(emotes, "hint", null);
            Set(emotes, "deadZone", EmoteDeadZone);

            RecordAll(contents);
            MissingStrings(contents, log);
            Empty(emotes, log);
            PrefabUtility.SaveAsPrefabAsset(contents, EmoteWheelPath);
            log.AppendLine("emote wheel restyled");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
            Finish();
        }
        return log.ToString();
    }

    public static string ShotEmoteWheel(string output, string background, bool english, int selected)
    {
        return ShotOverlay(EmoteWheelPath, 1920, 1080, output, background, english, item =>
        {
            Child(item, "Wheel Overlay").gameObject.SetActive(true);
            var sectors = item.GetComponentsInChildren<ProjectSvinChoice>(true);
            for (int i = 0; i < sectors.Length; i++) sectors[i].Select(i == selected);
            var wheel = item.GetComponent<EmoteWheel>();
            var data = new SerializedObject(wheel);
            var center = (TMP_Text)data.FindProperty("center").objectReferenceValue;
            var icon = (Image)data.FindProperty("centerIcon").objectReferenceValue;
            string name = selected >= 0 ? EmoteNames[selected] : "Emotes";
            center.text = english ? name : Russian(name);
            if (selected >= 0) icon.sprite = Icon(EmoteIcons[selected]);
            foreach (var motion in item.GetComponentsInChildren<ProjectSvinMotion>(true)) motion.enabled = false;
            foreach (var group in item.GetComponentsInChildren<CanvasGroup>(true)) group.alpha = 1;
        });
    }
}
