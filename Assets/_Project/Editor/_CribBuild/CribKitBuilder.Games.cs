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
    const string RowPath = Kit + "/ModeRow.prefab";

    static T At<T>(T item, float x, float y, float width, float height) where T : Component
    {
        var rect = (RectTransform)item.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = TopLeft;
        rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
        return item;
    }

    static RectTransform Grow(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.offsetMin = new Vector2(-left, -bottom); rect.offsetMax = new Vector2(right, top);
        return rect;
    }

    static Sprite ModeArt(string name) =>
        Need(Load<Sprite>(Art + "/Modes/" + name + ".jpg") ?? Load<Sprite>(Art + "/Modes/" + name + ".png"), name);

    static RectTransform Masked(Transform parent, string name, float radius, out Image picture)
    {
        var frame = Layer(parent, name, fill, radius, Role.Ink);
        frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var inner = Stretch(Node("Picture", frame.transform));
        picture = inner.gameObject.AddComponent<Image>(); picture.raycastTarget = false;
        return frame.rectTransform;
    }

    static GameObject Badge(Transform parent, string name, float size, Role back, Role mark, string icon, float iconSize)
    {
        var badge = Node(name, parent);
        var circleImage = badge.gameObject.AddComponent<Image>();
        circleImage.sprite = circle; circleImage.raycastTarget = false;
        Themed(badge.gameObject, back);
        Place(Picture(badge, "Icon", Icon(icon), mark).rectTransform, Center, Center, 0, 0, iconSize, iconSize);
        badge.sizeDelta = new Vector2(size, size);
        return badge.gameObject;
    }

    static GameObject RowLook(Transform root, bool lit)
    {
        var ink = lit ? Role.PrimaryText : Role.Heading;
        var quiet = lit ? Role.PrimaryText : Role.MutedText;
        var tile = Layer(root, "Number", fill, 26, lit ? Role.Heading : Role.Row, lit ? RowTileLit : 1);
        At(tile, 16, 25, 86, 86);
        var caption = Label(tile.transform, "Caption", "Game", 11, FontRole.Strong, quiet, TextAlignmentOptions.Center, "Game", false, lit ? .72f : 1);
        caption.fontStyle = FontStyles.UpperCase; caption.characterSpacing = 8;
        At(caption, 0, 17, 86, 14);
        var number = Label(tile.transform, "Value", "1", 34, FontRole.Heading, ink, TextAlignmentOptions.Center);
        At(number, 0, 31, 86, 40);

        At(Masked(root, "Portrait", 26, out var face), 120, 26, 84, 84);
        face.sprite = ModeArt("Portrait_Model");
        var unknown = Layer(root, "Unknown", fill, 26, Role.Heading, UnknownTile);
        At(unknown, 120, 26, 84, 84);
        Stretch(Label(unknown.transform, "Mark", "?", 44, FontRole.Heading, Role.Ink, TextAlignmentOptions.Center, null, false, .8f).rectTransform);
        unknown.gameObject.SetActive(false);

        var title = Label(root, "Title", "Mode", 25, FontRole.Heading, ink, TextAlignmentOptions.MidlineLeft, "", true);
        At(title, 222, 39, 340, 32);
        var place = Label(root, "Place", "Place", 19, FontRole.Body, quiet, TextAlignmentOptions.MidlineLeft, "", false, lit ? .78f : 1);
        At(place, 222, 72, 340, 26);

        var locked = Picture(root, "Lock", Icon("Lock"), quiet, lit ? .6f : 1);
        Place(locked.rectTransform, Right, Right, -26, 0, 30, 30);
        locked.gameObject.SetActive(false);

        var tag = Node("New", root);
        Place(tag, TopRight, TopRight, -6, 9, 81, 28);
        Group<HorizontalLayoutGroup>(tag, 14, 14, 0, 1, 0, TextAnchor.MiddleCenter, false, false);
        tag.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        var tagLip = Layer(tag, "Lip", fill, 14, Role.Secondary); Ignore(tagLip);
        tagLip.rectTransform.offsetMin = new Vector2(0, -3); tagLip.rectTransform.offsetMax = new Vector2(0, -3);
        var tagShade = Layer(tag, "Lip Shade", fill, 14, Role.Ink, .3f); Ignore(tagShade);
        tagShade.rectTransform.offsetMin = new Vector2(0, -3); tagShade.rectTransform.offsetMax = new Vector2(0, -3);
        Ignore(Layer(tag, "Body", fill, 14, Role.Secondary));
        var tagLabel = Label(tag, "Label", "New", 13, FontRole.Strong, Role.Ink, TextAlignmentOptions.Midline, "New");
        tagLabel.fontStyle = FontStyles.UpperCase; tagLabel.characterSpacing = 10;
        tag.gameObject.SetActive(false);

        var chosen = Node("Chosen", root);
        At(chosen, 84, 13, 30, 30);
        var rim = chosen.gameObject.AddComponent<Image>(); rim.sprite = circle; rim.raycastTarget = false;
        Themed(chosen.gameObject, lit ? Role.PrimaryButton : Role.Ink);
        var badge = Badge(chosen, "Badge", 24, lit ? Role.PrimaryText : Role.Accent, lit ? Role.Accent : Role.PrimaryText, "Check", 13);
        Place((RectTransform)badge.transform, Center, Center, 0, 0, 24, 24);
        chosen.gameObject.SetActive(false);
        return chosen.gameObject;
    }

    public static float RowTileLit = .2f, UnknownTile = .45f;

    public static string BuildModeRow()
    {
        Prepare();
        try
        {
            var root = Node("ModeRow", null); root.sizeDelta = new Vector2(580, 136);
            Size(root, 580, 136);
            var idle = Stretch(Node("Idle", root));
            LipLayer(idle, 30, Role.Lip);
            Layer(idle, "Body", fill, 30, Role.Panel);
            Layer(idle, "Border", ringThin, 30, Role.Line, .77f);
            var idleMark = RowLook(idle, false);

            var lit = Stretch(Node("Lit", root), 14, 0, -14, 0);
            var lip = Layer(lit, "Lip", fill, 34, Role.PrimaryLip);
            lip.rectTransform.offsetMin = new Vector2(-4, -14); lip.rectTransform.offsetMax = new Vector2(4, -6);
            Grow(Layer(lit, "Rim", fill, 34, Role.Ink).rectTransform, 4, 4, 4, 4);
            Layer(lit, "Body", fill, 30, Role.PrimaryButton);
            var litMark = RowLook(lit, true);

            var hover = Layer(root, "Hover", fill, 30, Role.Heading, .03f);
            QuietButton(root.gameObject, hover);
            var choice = root.gameObject.AddComponent<ProjectSvinChoice>();
            Set(choice, "selectedParts", new[] { lit.gameObject });
            Set(choice, "idleParts", new[] { idle.gameObject });
            Set(choice, "selected", false);
            lit.gameObject.SetActive(false);
            var entry = root.gameObject.AddComponent<GameModeEntry>();
            Set(entry, "button", root.GetComponent<Button>());
            Set(entry, "choice", choice);
            Set(entry, "chosenMarks", new[] { idleMark, litMark });
            Save(root, RowPath);
        }
        finally { Finish(); }
        return "mode row built";
    }

    sealed class ModeData
    {
        public string name, number, title, place, about, description, time, picture, portrait;
        public SessionGameMode mode; public bool locked, fresh; public int difficulty;
    }

    static GameModeEntry AddRow(Transform list, ModeData data)
    {
        var row = Spawn(RowPath, list, data.name);
        foreach (string look in new[] { "Idle", "Lit" })
        {
            SetLabel(row, look + "/Number/Value", data.number, true);
            SetLabel(row, look + "/Title", data.title);
            SetLabel(row, look + "/Place", data.place);
            if (data.portrait != null) Child(row, look + "/Portrait/Picture").GetComponent<Image>().sprite = ModeArt(data.portrait);
            Child(row, look + "/Portrait").gameObject.SetActive(data.portrait != null);
            Child(row, look + "/Unknown").gameObject.SetActive(data.portrait == null);
            Child(row, look + "/Lock").gameObject.SetActive(data.locked);
            Child(row, look + "/New").gameObject.SetActive(data.fresh);
        }
        if (data.locked) row.AddComponent<CanvasGroup>().alpha = .62f;
        var entry = row.GetComponent<GameModeEntry>();
        Set(entry, "mode", (int)data.mode); Set(entry, "locked", data.locked);
        Set(entry, "kicker", data.locked ? "Game ?" : "Game " + data.number);
        Set(entry, "title", data.title); Set(entry, "about", data.about); Set(entry, "description", data.description);
        Set(entry, "time", data.time ?? ""); Set(entry, "difficulty", data.difficulty);
        Set(entry, "picture", ModeArt(data.picture));
        return entry;
    }

    static RectTransform Chip(Transform parent, string name, string icon, string source, out TMP_Text label)
    {
        var chip = Node(name, parent);
        Group<HorizontalLayoutGroup>(chip, 18, 18, 0, 0, 10, TextAnchor.MiddleCenter, false, false);
        Size(chip, -1, 44);
        Ignore(Layer(chip, "Back", fill, 22, Role.Row));
        if (icon != null) Size(Picture(chip, "Icon", Icon(icon), Role.MutedText), 22, 22);
        label = Label(chip, "Label", source, 18, FontRole.Strong, Role.Text, TextAlignmentOptions.Midline, source);
        return chip;
    }

    static GameObject Note(Transform parent, string name, string source, out TMP_Text label, params string[] icons)
    {
        var note = Node(name, parent);
        Place(note, Right, Right, 0, 0, 397, 52);
        Group<HorizontalLayoutGroup>(note, 24, 24, 0, 0, 12, TextAnchor.MiddleCenter, false, false);
        note.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        Ignore(LipLayer(note, 26, Role.Lip));
        Ignore(Layer(note, "Backing", fill, 26, Role.Ink));
        Ignore(Layer(note, "Body", fill, 26, Role.Panel));
        Ignore(Layer(note, "Border", ringThin, 26, Role.Line, .77f));
        foreach (string icon in icons) Size(Picture(note, icon, Icon(icon), icon == "Check" ? Role.Accent : Role.Text), 24, 24);
        label = Label(note, "Label", source, 20, FontRole.Strong, Role.Text, TextAlignmentOptions.Midline, source);
        return note.gameObject;
    }

    public static string BuildGameSelection()
    {
        Prepare();
        try
        {
            var root = Node("Game Selection", null); Stretch(root);
            root.gameObject.AddComponent<ProjectSvinThemeScope>();
            var dim = Stretch(Node("Shade", root));
            dim.gameObject.AddComponent<Image>().raycastTarget = true;
            Themed(dim.gameObject, Role.Shade, GamesShade);

            var stage = Node("Stage", root);
            Place(stage, Center, Center, 0, 0, 1920, 1080);
            stage.gameObject.AddComponent<ProjectSvinFit>();

            var heading = Label(stage, "Title", "What are we playing?", 42, FontRole.Heading, Role.Heading, TextAlignmentOptions.TopLeft, "What are we playing?", true);
            At(heading, 96, 62, 600, 52);
            var subtitle = Label(stage, "Subtitle", "The host chooses the game. The choice is shared by the whole group.", 23, FontRole.Body, Role.Heading,
                TextAlignmentOptions.TopLeft, "", false, .86f);
            subtitle.textWrappingMode = TextWrappingModes.Normal; subtitle.lineSpacing = 6;
            At(subtitle, 96, 120, 420, 96);

            var list = Node("List", stage);
            At(list, 96, 262, 580, 452);
            Group<VerticalLayoutGroup>(list, 0, 0, 0, 0, 22, TextAnchor.UpperLeft, false, false);
            var rows = new[]
            {
                AddRow(list, new ModeData { name = "Become a Model", number = "1", title = "Become a Model", place = "Mannequins & runway",
                    about = "Find your outfit. Own the runway.",
                    description = "Put an outfit together in the store and keep your eyes on the mannequins. Win your clothes back from the thief and show your look on the runway.",
                    picture = "Mode_Model", portrait = "Portrait_Model", mode = SessionGameMode.BecomeAModel, difficulty = 2 }),
                AddRow(list, new ModeData { name = "Grandpa's Fridge", number = "2", title = "Grandpa's Fridge", place = "Grandpa's house",
                    about = "Raid Grandpa's food. Don't get caught!",
                    description = "Sneak into the house, eat the food quota together and leave through the burrow. Grandpa roams the house and hates guests.",
                    time = "~10 min", picture = "Mode_Grandpa", portrait = "Portrait_Grandpa", mode = SessionGameMode.GrandpasFridge, difficulty = 2, fresh = true }),
                AddRow(list, new ModeData { name = "Coming soon", number = "?", title = "Coming soon", place = "New mode",
                    about = "The next game will appear here.", description = "A new game is in the works.",
                    picture = "Mode_Soon", mode = SessionGameMode.BecomeAModel, locked = true })
            };

            var preview = Node("Preview", stage);
            At(preview, 736, 64, 1088, 836);
            LipLayer(preview, 30, Role.Lip);
            Layer(preview, "Backing", fill, 30, Role.Ink);
            Layer(preview, "Body", fill, 30, Role.Panel);
            Layer(preview, "Border", ringThin, 30, Role.Line, .77f);
            At(Masked(preview, "Art", 22, out var picture), 24, 24, 1040, 468);
            picture.sprite = ModeArt("Mode_Model");
            var kicker = Label(preview, "Kicker", "Game 1", 15, FontRole.Strong, Role.MutedText, TextAlignmentOptions.MidlineLeft, "");
            kicker.fontStyle = FontStyles.UpperCase; kicker.characterSpacing = 14;
            At(kicker, 32, 514, 1024, 20);
            var title = Label(preview, "Title", "Become a Model", 42, FontRole.Heading, Role.Heading, TextAlignmentOptions.MidlineLeft, "", true);
            At(title, 32, 539, 1024, 50);
            var about = Label(preview, "About", "Find your outfit. Own the runway.", 24, FontRole.Strong, Role.Text, TextAlignmentOptions.MidlineLeft, "", true);
            At(about, 32, 594, 1024, 32);
            var description = Label(preview, "Description", "Description", 20, FontRole.Body, Role.Text, TextAlignmentOptions.TopLeft, "", false, .82f);
            description.textWrappingMode = TextWrappingModes.Normal; description.lineSpacing = 22;
            At(description, 32, 636, 1000, 66);

            var facts = Node("Facts", preview);
            At(facts, 32, 709, 1024, 44);
            Group<HorizontalLayoutGroup>(facts, 0, 0, 0, 0, 12, TextAnchor.MiddleLeft, false, false);
            Chip(facts, "Pigs", "Users", "1–6 pigs", out _);
            var timeChip = Chip(facts, "Time", "Clock", "~10 min", out var time);
            var hard = Chip(facts, "Difficulty", null, "Difficulty", out _);
            var dots = Node("Dots", hard);
            Group<HorizontalLayoutGroup>(dots, 4, 0, 0, 0, 6, TextAnchor.MiddleCenter, false, false);
            var dotList = new List<UnityEngine.Object>();
            for (int i = 1; i <= 3; i++)
            {
                var dot = Node("Dot " + i, dots); Size(dot, 14, 14);
                var on = Layer(dot, "On", fill, 7, Role.Accent);
                var off = Layer(dot, "Off", fill, 7, Role.Track, 2.4f);
                var choice = dot.gameObject.AddComponent<ProjectSvinChoice>();
                Set(choice, "selectedParts", new[] { on.gameObject });
                Set(choice, "idleParts", new[] { off.gameObject });
                Set(choice, "selected", i <= 2);
                (i <= 2 ? off : on).gameObject.SetActive(false);
                dotList.Add(choice);
            }
            var lockedFacts = Node("Locked Facts", preview);
            At(lockedFacts, 32, 709, 1024, 44);
            Group<HorizontalLayoutGroup>(lockedFacts, 0, 0, 0, 0, 12, TextAnchor.MiddleLeft, false, false);
            Chip(lockedFacts, "Locked", "Lock", "Locked for now", out _);
            lockedFacts.gameObject.SetActive(false);

            var footer = Node("Footer", stage);
            At(footer, 736, 930, 1088, 74);
            var back = AddButton("Button", footer, "Back", "Back", "Left");
            Place((RectTransform)back.transform, Left, Left, 0, 0, 190, 62);
            var backing = Layer(back.transform, "Backing", fill, 20, Role.Ink);
            backing.transform.SetSiblingIndex(Child(back, "Face").GetSiblingIndex());
            var choose = AddButton("Button_Primary", footer, "Choose", "Choose and go to the lift", "Lift");
            Place((RectTransform)choose.transform, Right, Right, 0, 0, 440, 74);
            var chooseTile = (RectTransform)Child(choose, "Face/Icon Tile");
            Place(chooseTile, Left, Left, 12, 0, 50, 50);
            ((RectTransform)Child(choose, "Face/Icon Tile/Icon")).sizeDelta = new Vector2(28, 28);
            var chooseLabel = Child(choose, "Face/Label").GetComponent<TMP_Text>();
            chooseLabel.fontSize = 23;
            Stretch(chooseLabel.rectTransform, 78, 0, 20, 0);
            var guest = Note(footer, "Guest Note", "Waiting for the host to choose", out var guestText, "Clock", "Check");
            Localize(guestText, "");
            guestText.text = "Waiting for the host to choose";
            Child(guest, "Check").gameObject.SetActive(false);
            var lockedNote = Note(footer, "Locked Note", "Locked for now", out _, "Lock");
            guest.SetActive(false); lockedNote.SetActive(false);

            var screen = root.gameObject.AddComponent<GameSelectionScreen>();
            Set(screen, "subtitle", subtitle);
            Set(screen, "entries", rows.Cast<UnityEngine.Object>().ToArray());
            Set(screen, "picture", picture); Set(screen, "kicker", kicker); Set(screen, "title", title);
            Set(screen, "about", about); Set(screen, "description", description);
            Set(screen, "facts", facts.gameObject); Set(screen, "timeChip", timeChip.gameObject); Set(screen, "time", time);
            Set(screen, "difficulty", dotList.ToArray()); Set(screen, "lockedFacts", lockedFacts.gameObject);
            Set(screen, "back", back.GetComponent<Button>()); Set(screen, "choose", choose.GetComponent<Button>());
            Set(screen, "guestNote", guest); Set(screen, "guestText", guestText);
            Set(screen, "guestWaiting", Child(guest, "Clock").gameObject); Set(screen, "guestChosen", Child(guest, "Check").gameObject);
            Set(screen, "lockedNote", lockedNote);
            Save(root, GamesPath);
        }
        finally { Finish(); }
        return "game selection built";
    }

    public static string WireGames()
    {
        var log = new StringBuilder();
        var panelContents = PrefabUtility.LoadPrefabContents(PanelPath);
        try
        {
            var panel = panelContents.GetComponent<LobbyPanel>();
            var view = Swap(Child(panelContents, "Social object panel"), "Game Selection", GamesPath, "Game Selection", false);
            Set(panel, "games", view.GetComponent<GameSelectionScreen>());
            RecordAll(view);
            Empty(panel, log);
            PrefabUtility.SaveAsPrefabAsset(panelContents, PanelPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(panelContents); }
        return log.Length == 0 ? "games wired" : log.ToString();
    }

    public static string AddStrings(string path)
    {
        var add = JsonUtility.FromJson<GameLanguage.Catalog>(System.IO.File.ReadAllText(path)).entries;
        var collection = UnityEditor.Localization.LocalizationEditorSettings.GetStringTableCollection(GameLanguage.Table);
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

    public static string ImportArt()
    {
        var log = new StringBuilder();
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art + "/Modes" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            bool portrait = System.IO.Path.GetFileName(path).StartsWith("Portrait");
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.mipmapEnabled = true;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.maxTextureSize = portrait ? 512 : 2048;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            log.Append(System.IO.Path.GetFileNameWithoutExtension(path)).Append(' ');
        }
        return log.ToString();
    }
}
