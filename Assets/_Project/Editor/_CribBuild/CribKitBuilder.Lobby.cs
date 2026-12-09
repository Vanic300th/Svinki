using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.UI;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    const string PausePath = Session + "/SessionPause.prefab";
    const string HudPath = Session + "/LobbyHud.prefab";
    const string GamesPath = Session + "/GameSelection.prefab";
    const string PanelPath = Session + "/LobbyPanel.prefab";
    const string StringsPath = "output/ui_tools/strings_stage2.json";

    public static float PauseShade = 1f, GamesShade = 1f;

    public static string StringsLobby()
    {
        var add = JsonUtility.FromJson<GameLanguage.Catalog>(File.ReadAllText(StringsPath)).entries;
        var collection = LocalizationEditorSettings.GetStringTableCollection(GameLanguage.Table);
        foreach (var table in collection.StringTables)
        {
            string code = table.LocaleIdentifier.Code;
            foreach (var entry in add) table.AddEntry(GameLanguage.Key(entry.source), code == "ru" ? entry.translation : entry.source);
            EditorUtility.SetDirty(table);
        }
        EditorUtility.SetDirty(collection); EditorUtility.SetDirty(collection.SharedData);
        AssetDatabase.SaveAssets();
        russian = null;
        return add.Count() + " strings; " + GameLanguageSetup.Validate();
    }

    public static string ImportModes()
    {
        var log = new StringBuilder();
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art + "/Modes" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.mipmapEnabled = true;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.maxTextureSize = 1024;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            log.Append(Path.GetFileNameWithoutExtension(path)).Append(' ');
        }
        return log.ToString();
    }

    public static string BuildLobbyKit()
    {
        Prepare();
        try { CodeTiles(); PlayerRow(); }
        finally { Finish(); }
        return "lobby kit built";
    }

    static void TopBar(RectTransform rect, float side, float top, float height)
    {
        rect.anchorMin = new Vector2(0, 1); rect.anchorMax = new Vector2(1, 1); rect.pivot = new Vector2(.5f, 1);
        rect.offsetMin = new Vector2(side, -top - height); rect.offsetMax = new Vector2(-side, -top);
    }

    static TextMeshProUGUI Caption(Transform parent, string name, string source, float size = 14)
    {
        var caption = Label(parent, name, source, size, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, source);
        caption.fontStyle = FontStyles.UpperCase; caption.characterSpacing = 12;
        return caption;
    }

    static void Glass(Transform root, float radius)
    {
        Ignore(LipLayer(root, radius, Role.Lip));
        Ignore(Layer(root, "Body", fill, radius, Role.Panel));
        Ignore(Layer(root, "Border", ringThin, radius, Role.Line, .77f));
    }

    static void Solid(GameObject window)
    {
        var backing = Layer(window.transform, "Backing", fill, 30, Role.Ink);
        Ignore(backing);
        backing.transform.SetSiblingIndex(Child(window, "Body").GetSiblingIndex());
    }

    static void CodeTiles()
    {
        var root = Node("CodeTiles", null); root.sizeDelta = new Vector2(294, 52);
        Group<HorizontalLayoutGroup>(root, 0, 0, 0, 0, 6, TextAnchor.MiddleLeft, false, false);
        var letters = new List<UnityEngine.Object>();
        foreach (char letter in "ABC123")
        {
            var tile = Node("Tile", root); Size(tile, 44, 52);
            Layer(tile, "Body", fill, 12, Role.Well);
            Layer(tile, "Border", ringThick, 12, Role.Line);
            var label = Label(tile, "Letter", letter.ToString(), 28, FontRole.Heading, Role.Heading, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
            letters.Add(label);
        }
        Set(root.gameObject.AddComponent<SessionCodeTiles>(), "letters", letters.ToArray());
        Save(root, Kit + "/CodeTiles.prefab");
    }

    static GameObject SmallButton(Transform parent, string name, string source, string icon, float width)
    {
        var item = AddButton("Button", parent, name, source, icon);
        Size(item.transform, width, 48, 0);
        Retheme(Child(item, "Face/Body"), Role.Secondary);
        Retheme(Child(item, "Face/Hover"), Role.Heading, .14f);
        Child(item, "Face/Border").gameObject.SetActive(false);
        var tile = (RectTransform)Child(item, "Face/Icon Tile");
        Place(tile, Left, Left, 8, 0, 32, 32);
        Retheme(tile, Role.Ink, .16f);
        tile.GetComponent<Image>().pixelsPerUnitMultiplier = 32f / 10;
        var picture = (RectTransform)Child(item, "Face/Icon Tile/Icon");
        picture.sizeDelta = new Vector2(18, 18);
        Retheme(picture, Role.Ink);
        var label = Child(item, "Face/Label").GetComponent<TMP_Text>();
        Themed(label.gameObject, Role.Ink, 1, FontRole.Strong);
        label.fontSize = 16;
        Stretch(label.rectTransform, 50, 0, 14, 0);
        return item;
    }

    public static string PatchMainMenu()
    {
        var contents = PrefabUtility.LoadPrefabContents(MenuPath);
        try
        {
            var layout = contents.GetComponent<ProjectSvinMenuLayout>();
            var logo = Child(contents, "Menu/Logo").gameObject;
            if (layout.homeOnly.Contains(logo)) return "logo already home only";
            layout.homeOnly = layout.homeOnly.Concat(new[] { logo }).ToArray();
            PrefabUtility.SaveAsPrefabAsset(contents, MenuPath);
            return "logo added to home only";
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
    }

    static GameObject Swap(Transform parent, string oldName, string prefabPath, string name, bool active)
    {
        var old = Need(parent.Find(oldName) ?? parent.Find(name), oldName);
        int place = old.GetSiblingIndex();
        UnityEngine.Object.DestroyImmediate(old.gameObject);
        var item = (GameObject)PrefabUtility.InstantiatePrefab(Need(Load<GameObject>(prefabPath), prefabPath), parent);
        item.name = name;
        item.transform.SetSiblingIndex(place);
        Stretch((RectTransform)item.transform);
        item.SetActive(active);
        return item;
    }

    static T Part<T>(GameObject root, string path) where T : Component => Need(Child(root, path).GetComponent<T>(), path);

    static void Empty(UnityEngine.Object owner, StringBuilder log)
    {
        var data = new SerializedObject(owner);
        var property = data.GetIterator();
        while (property.NextVisible(true))
            if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null)
                log.AppendLine("empty: " + owner.GetType().Name + "." + property.propertyPath);
    }
}
