using System;
using System.Collections.Generic;
using System.IO;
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
    const string GuidePath = Session + "/Guide.prefab";
    const string KeyCapPath = Kit + "/KeyCap.prefab";
    const string TabPath = Kit + "/Tab.prefab";
    const string GuideArt = Art + "/Guide";
    const string GuideSheetPath = "output/ui_tools/guide/guide_unity.json";
    const float CardWidth = 385.5f, CardGap = 26, DoorTravel = 67.857f;

    [Serializable]
    public sealed class GuidePart
    {
        public string tab, name, sprite;
        public int card;
        public bool native;
        public float rotation;
        public float[] size, pivot, position, scale, box, tone;
    }

    [Serializable]
    public sealed class GuideSheet { public GuidePart[] parts, numbers, faces; }

    sealed class KeyData { public string[] caps; public string label; }
    sealed class CardData { public string title, text; public KeyData[] keys = new KeyData[0]; public bool pill, eye; }
    sealed class PageData { public string id, name, tab, icon, goal, tip; public int columns; public CardData[] cards; public KeyData[] controls; }

    sealed class Spec
    {
        public float duration = 1, delay, rest = 1;
        public int repeats;
        public bool alternate;
        public ProjectSvinFill fill;
        public ProjectSvinEasing easing = ProjectSvinEasing.Named(ProjectSvinEase.Linear);
        public ProjectSvinHoverGroup hover;
        public Vector2 tone;
        public float[] move, turn, scale, stretch, alpha;
    }

    sealed class PoseSpec
    {
        public ProjectSvinHoverGroup group;
        public float duration = .2f, delay, restOpacity = 1, hoverOpacity = 1;
        public ProjectSvinEasing easing = ProjectSvinEasing.Named(ProjectSvinEase.Ease);
        public Vector2 offset, tone, restScale = Vector2.one, hoverScale = Vector2.one;
        public Graphic[] tinted = new Graphic[0];
        public Role hoverRole = Role.Text;
    }

    static readonly Color[] CardColours = { Rgb(82, 242, 192), Rgb(183, 164, 255), Rgb(255, 95, 210), Rgb(255, 208, 90) };
    static readonly float[] RaysOpacity = { .0375f, .0434f, .0434f, .0381f }, RingRestOpacity = { .126f, .148f, .145f, .129f },
        RingHoverOpacity = { .655f, .675f, .672f, .658f }, HaloOpacity = { .023f, .030f, .030f, .024f };
    static readonly HashSet<string> TranslatedCaps = new HashSet<string> { "Space", "LMB" };

    public static float GuideShade = 1, CardFill = 2f / 255, GoalPillFill = .0639f, GoalPillRing = .3216f, CardTextOpacity = .817f;
    public static float SignGlowOpacity = .38f, DotGlowOpacity = .5f, DotGlowSize = 20;
    public static Vector2 SignGlowSize = new Vector2(100, 28), DotTone = new Vector2(.82f, .12f);
    static Sprite ringHalo;

    static KeyData K(string label, params string[] caps) => new KeyData { label = label, caps = caps };

    static PageData[] GuidePages() => new[]
    {
        new PageData
        {
            id = "lobby", name = "Lobby", tab = "Lobby", icon = "Sofa", columns = 5,
            goal = "Gather your friends in the crib, pick a game and step into the lift together.",
            tip = "In the Esc menu you can restyle your pig and set each friend’s volume.",
            cards = new[]
            {
                new CardData { title = "Invite friends", text = "Give your friends the lobby code from the Esc menu. Up to 6 pigs fit in the crib.", keys = new[] { K("lobby code", "Esc") } },
                new CardData { title = "Hang out", text = "While everyone gathers, play air hockey, darts or hoops, or put on some music.", keys = new[] { K("play", "E"), K("throw", "LMB") } },
                new CardData { title = "Pick a game", text = "The host picks a game at the panel by the lift. Everyone sees the choice.", keys = new[] { K("lift panel", "E") } },
                new CardData { title = "All aboard", text = "When every pig is in the lift, the doors close and you are off to play.", pill = true }
            },
            controls = new[]
            {
                K("move", "W", "A", "S", "D"), K("run", "Shift"), K("jump", "Space"), K("crouch", "Ctrl"), K("grab, play", "E"),
                K("throw", "LMB"), K("emotes", "V"), K("voice", "B"), K("chat", "Enter"), K("menu", "Esc")
            }
        },
        new PageData
        {
            id = "model", name = "Model", tab = "Become a Model", icon = "Hanger", columns = 6,
            goal = "Build the most stylish look, get back to the lift and show it off on the runway.",
            tip = "A thief drags clothes off to its nest. Catch up with it and it drops the loot.",
            cards = new[]
            {
                new CardData { title = "Dress up", text = "Find a hat, a top, trousers and shoes in the store. Clothes move every round.", keys = new[] { K("pick up", "E"), K("inventory", "Tab") } },
                new CardData { title = "Keep watching", text = "An angry mannequin freezes while a living pig looks at it. Pick who keeps watch.", keys = new[] { K("keep it in sight") }, eye = true },
                new CardData { title = "Watch out", text = "The first hit knocks you down, the second takes you out for the round. A monkey toy stuns mannequins.",
                    keys = new[] { K("grab a monkey toy", "E"), K("hit: 30 s stun", "LMB") } },
                new CardData { title = "Back to the lift", text = "Put a knocked-out friend in a cart with clothes and roll it into the lift to revive them.",
                    keys = new[] { K("push a cart", "E"), K("cart storage", "G") } }
            },
            controls = new[]
            {
                K("move", "W", "A", "S", "D"), K("run", "Shift"), K("jump", "Space"), K("crouch", "Ctrl"), K("pick up", "E"), K("inventory", "Tab"),
                K("cart storage", "G"), K("camera", "K"), K("album", "P"), K("emotes", "V"), K("voice", "B"), K("menu", "Esc")
            }
        },
        new PageData
        {
            id = "grandpa", name = "Grandpa", tab = "Grandpa's Fridge", icon = "Fridge", columns = 5,
            goal = "Eat the food quota as a team and get out through the burrow before time runs out.",
            tip = "The top left of the screen shows what Grandpa is up to.",
            cards = new[]
            {
                new CardData { title = "Eat", text = "Food is hidden all over the house. The tastiest is in the fridge.", keys = new[] { K("take and eat", "E") } },
                new CardData { title = "Keep quiet", text = "Grandpa hears footsteps and chewing. Don’t wake him up!", keys = new[] { K("sneak quietly", "Ctrl"), K("run loudly", "Shift") } },
                new CardData { title = "Hide", text = "Spotted? Run and hide in a cupboard or under a table.", keys = new[] { K("crouch in a hiding spot", "Ctrl") } },
                new CardData { title = "Rescue", text = "Grandpa carries a caught pig off to cook. Friends can save it, and pepper helps it escape.",
                    keys = new[] { K("hold nearby: rescue", "E"), K("break free", "Space"), K("pepper in Grandpa's face", "E") } }
            },
            controls = new[]
            {
                K("move", "W", "A", "S", "D"), K("run", "Shift"), K("sneak", "Ctrl"), K("jump", "Space"), K("take, eat, open", "E"),
                K("flashlight", "F"), K("emotes", "V"), K("voice", "B"), K("chat", "Enter"), K("menu", "Esc")
            }
        }
    };

    static void ImportSprite(string path, float pixelsPerUnit, TextureImporterCompression compression, int maxSize, Vector4 border)
    {
        var importer = (TextureImporter)Need(AssetImporter.GetAtPath(path), path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = pixelsPerUnit;
        importer.mipmapEnabled = true;
        importer.alphaIsTransparency = true;
        importer.sRGBTexture = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Trilinear;
        importer.textureCompression = compression;
        importer.maxTextureSize = maxSize;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteGenerateFallbackPhysicsShape = false;
        settings.spriteBorder = border;
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }

    public static string ImportGuide()
    {
        var borders = new Dictionary<string, Vector4>
        {
            { "Card_Shadow", new Vector4(252, 224, 252, 280) }, { "Card_Shadow_Hover", new Vector4(316, 272, 316, 360) }
        };
        int count = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { GuideArt }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ImportSprite(path, 200, TextureImporterCompression.CompressedHQ, 2048,
                    borders.TryGetValue(Path.GetFileNameWithoutExtension(path), out var border) ? border : Vector4.zero);
                count++;
            }
            ImportSprite(Art + "/Sprites/Round_Ring_Halo.png", 200, TextureImporterCompression.Uncompressed, 512, new Vector4(66, 66, 66, 66));
            foreach (string icon in new[] { "Eye", "Fridge", "Sofa" })
                ImportSprite(Art + "/Icons/Icon_" + icon + ".png", 100, TextureImporterCompression.Uncompressed, 512, Vector4.zero);
        }
        finally { AssetDatabase.StopAssetEditing(); }
        return count + " guide sprites, the halo ring and 3 icons imported";
    }

    static Sprite GuideSprite(string name) => Need(Load<Sprite>(GuideArt + "/" + name + ".png"), name);

    static T Ensure<T>(Component item) where T : Component => item.TryGetComponent(out T found) ? found : item.gameObject.AddComponent<T>();

    static SerializedProperty Prop(SerializedObject data, string name) =>
        data.FindProperty(name) ?? throw new Exception(data.targetObject.GetType().Name + "." + name + " not found");

    static void Configure(UnityEngine.Object target, Action<SerializedObject> edit)
    {
        var data = new SerializedObject(target);
        edit(data);
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static ProjectSvinEasing Curve(float x1, float y1, float x2, float y2) => ProjectSvinEasing.Bezier(x1, y1, x2, y2);
    static ProjectSvinEasing Named(ProjectSvinEase kind) => ProjectSvinEasing.Named(kind);

    static void WriteEasing(SerializedProperty property, ProjectSvinEasing easing)
    {
        property.FindPropertyRelative("kind").enumValueIndex = (int)easing.kind;
        property.FindPropertyRelative("bezier").vector4Value = easing.bezier;
        property.FindPropertyRelative("steps").intValue = easing.steps;
    }

    static void WriteKeys(SerializedProperty list, float[] values, bool vector)
    {
        int stride = vector ? 3 : 2, count = values == null ? 0 : values.Length / stride;
        list.arraySize = count;
        for (int i = 0; i < count; i++)
        {
            var key = list.GetArrayElementAtIndex(i);
            key.FindPropertyRelative("at").floatValue = values[i * stride];
            if (vector) key.FindPropertyRelative("value").vector2Value = new Vector2(values[i * stride + 1], values[i * stride + 2]);
            else key.FindPropertyRelative("value").floatValue = values[i * stride + 1];
        }
    }

    static ProjectSvinMotion Animate(Component target, Spec spec)
    {
        if (spec.alpha != null) Ensure<CanvasGroup>(target).alpha = spec.rest;
        var motion = target.gameObject.AddComponent<ProjectSvinMotion>();
        Configure(motion, data =>
        {
            Prop(data, "duration").floatValue = spec.duration;
            Prop(data, "delay").floatValue = spec.delay;
            Prop(data, "repeats").intValue = spec.repeats;
            Prop(data, "alternate").boolValue = spec.alternate;
            Prop(data, "fill").enumValueIndex = (int)spec.fill;
            WriteEasing(Prop(data, "easing"), spec.easing);
            Prop(data, "hover").objectReferenceValue = spec.hover;
            WriteKeys(Prop(data, "move"), spec.move, true);
            WriteKeys(Prop(data, "turn"), spec.turn, false);
            WriteKeys(Prop(data, "scale"), spec.scale, false);
            WriteKeys(Prop(data, "stretch"), spec.stretch, true);
            WriteKeys(Prop(data, "alpha"), spec.alpha, false);
            Prop(data, "tone").vector2Value = spec.tone;
        });
        return motion;
    }

    static ProjectSvinHoverPose OnHover(Component target, PoseSpec spec)
    {
        if (!Mathf.Approximately(spec.restOpacity, spec.hoverOpacity))
            Ensure<CanvasGroup>(target).alpha = ProjectSvinMotion.Compensate(spec.restOpacity, spec.tone);
        if (spec.restScale != spec.hoverScale) target.transform.localScale = new Vector3(spec.restScale.x, spec.restScale.y, 1);
        var pose = target.gameObject.AddComponent<ProjectSvinHoverPose>();
        Configure(pose, data =>
        {
            Prop(data, "group").objectReferenceValue = spec.group;
            Prop(data, "duration").floatValue = spec.duration;
            Prop(data, "delay").floatValue = spec.delay;
            WriteEasing(Prop(data, "easing"), spec.easing);
            Prop(data, "offset").vector2Value = spec.offset;
            Prop(data, "restScale").vector2Value = spec.restScale;
            Prop(data, "hoverScale").vector2Value = spec.hoverScale;
            Prop(data, "restOpacity").floatValue = spec.restOpacity;
            Prop(data, "hoverOpacity").floatValue = spec.hoverOpacity;
            Prop(data, "tone").vector2Value = spec.tone;
            var tinted = Prop(data, "tinted");
            tinted.arraySize = spec.tinted.Length;
            for (int i = 0; i < spec.tinted.Length; i++) tinted.GetArrayElementAtIndex(i).objectReferenceValue = spec.tinted[i];
            Prop(data, "hoverRole").enumValueIndex = (int)spec.hoverRole;
        });
        return pose;
    }

    static ProjectSvinFlowLayout Flow(Component item, Vector2 spacing, int columns, TextAnchor align)
    {
        var flow = item.gameObject.AddComponent<ProjectSvinFlowLayout>();
        Configure(flow, data =>
        {
            Prop(data, "spacing").vector2Value = spacing;
            Prop(data, "columns").intValue = columns;
            Prop(data, "m_ChildAlignment").enumValueIndex = (int)align;
        });
        return flow;
    }

    static Image Plain(Transform parent, string name, Sprite sprite, Color colour, float radius = 0)
    {
        var rect = Stretch(Node(name, parent));
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite; image.color = colour; image.raycastTarget = false;
        if (radius > 0) { image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = 32f / radius; }
        return image;
    }

    static Image DropShadow(Transform parent, string name, string sprite, float reach)
    {
        var image = Plain(parent, name, GuideSprite(sprite), Color.white);
        image.type = Image.Type.Sliced; image.fillCenter = false;
        Grow(image.rectTransform, reach, reach, reach, reach);
        return image;
    }

    static Color Alpha(Color colour, float alpha) { colour.a = alpha; return colour; }

    static void Paint(Graphic graphic, Color colour)
    {
        if (graphic.TryGetComponent(out ProjectSvinElement element)) element.useThemeColor = false;
        graphic.color = colour;
    }

    static float Clean(float value) => Mathf.Round(value * 1000) / 1000;
    static Vector2 Tone(GuidePart part) => part.tone != null && part.tone.Length == 2 ? new Vector2(part.tone[0], part.tone[1]) : Vector2.zero;
    static string Stem(string name) => name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
    static int Digit(string name) { string stem = Stem(name); return stem.Length < name.Length ? int.Parse(name.Substring(stem.Length)) : 0; }
    static string Pretty(string name) => string.Join(" ", name.Split('_').Select(word => char.ToUpperInvariant(word[0]) + word.Substring(1)));

    static Image ArtPart(Transform parent, GuidePart part, string name, Vector2 shift = default, Vector2? anchor = null)
    {
        var rect = Node(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = GuideSprite(part.sprite); image.raycastTarget = false;
        rect.anchorMin = rect.anchorMax = anchor ?? TopLeft;
        rect.pivot = new Vector2(part.pivot[0], part.pivot[1]);
        rect.sizeDelta = new Vector2(part.size[0], part.size[1]);
        rect.anchoredPosition = new Vector2(part.position[0], part.position[1]) + shift;
        rect.localEulerAngles = new Vector3(0, 0, Clean(part.rotation));
        float scale = Mathf.Abs(part.scale[0] - 1) < .001f ? 1 : part.scale[0];
        rect.localScale = new Vector3(scale, scale, 1);
        return image;
    }

    static void PartMotion(GuidePart part, Component target, ProjectSvinHoverGroup hover)
    {
        int k = Digit(part.name);
        var tone = Tone(part);
        var inOut = Named(ProjectSvinEase.EaseInOut);
        float[] press = { 0, 0, 0, .6f, 0, 0, .7f, 0, -4, 1, 0, 0 };
        switch (part.name)
        {
            case "key_glow": Animate(target, new Spec { duration = 2.4f, easing = inOut, move = press, alpha = new[] { 0f, 1, .6f, 1, .7f, 0, 1, 1 }, tone = tone }); return;
            case "key_glow_hot": Animate(target, new Spec { duration = 2.4f, easing = inOut, move = press, alpha = new[] { 0f, 0, .6f, 0, .7f, 1, 1, 0 }, tone = tone, rest = 0 }); return;
            case "key_face": Animate(target, new Spec { duration = 2.4f, easing = inOut, move = press }); return;
            case "runner": Animate(target, new Spec { duration = .7f, easing = inOut, alternate = true, move = new[] { 0f, 0, 0, 1, 0, 6 }, turn = new[] { 0f, 3, 1, -3 } }); return;
            case "monkey": Animate(target, new Spec { duration = 1.4f, easing = inOut, alternate = true, turn = new[] { 0f, 6, 1, -10 } }); return;
            case "cart": Animate(target, new Spec { duration = 2.2f, easing = inOut, alternate = true, move = new[] { 0f, -4, 0, 1, 10, 0 }, turn = new[] { 0f, 1, 1, -1 } }); return;
            case "revive":
            case "sos": Animate(target, new Spec { duration = 1.2f, easing = inOut, scale = new[] { 0f, 1, .15f, 1.12f, .3f, 1, .45f, 1.08f, 1, 1 } }); return;
            case "food3": Animate(target, new Spec { duration = 2.6f, easing = inOut, alternate = true, move = new[] { 0f, 0, 0, 1, 0, 8 } }); return;
            case "bang": Animate(target, new Spec { duration = .5f, easing = inOut, alternate = true, turn = new[] { 0f, 4, 1, -4 } }); return;
            case "ball": Animate(target, new Spec { duration = .9f, easing = Curve(.45f, 0, .55f, 1), alternate = true, move = new[] { 0f, 0, 34, 1, 0, 0 } }); return;
            case "beam": OnHover(target, new PoseSpec { group = hover, duration = .16f, hoverOpacity = 0, tone = tone }); return;
            case "eye_lid": OnHover(target, new PoseSpec { group = hover, duration = .16f, easing = Named(ProjectSvinEase.EaseIn), restScale = new Vector2(1, 0) }); return;
            case "eye_lash": OnHover(target, new PoseSpec { group = hover, duration = .1f, delay = .1f, restOpacity = 0, tone = tone }); return;
        }
        switch (Stem(part.name))
        {
            case "tile":
                Animate(target, new Spec { duration = 3.4f, easing = Curve(.3f, 1.6f, .5f, 1), delay = (k - 1) * .07f + .7f,
                    move = new[] { 0f, 0, 0, .09f, 0, 10, .17f, 0, -1.5f, .26f, 0, 0 } });
                break;
            case "head":
                Animate(target, new Spec { duration = .5f, easing = Curve(.3f, 1.6f, .5f, 1), repeats = 1, hover = hover, move = new[] { .4f, 0, 12 } });
                break;
            case "note":
                Animate(target, new Spec { duration = 2.7f, easing = Named(ProjectSvinEase.EaseOut), delay = (k - 1) * .9f, move = new[] { 0f, -6, -30, 1, 10, 40 },
                    scale = new[] { 0f, .6f, 1, 1.1f }, turn = new[] { 0f, 0, 1, -14 }, alpha = new[] { 0f, 0, .18f, 1, 1, 0 }, tone = tone });
                break;
            case "pol":
                Animate(target, new Spec { duration = 3.4f, easing = inOut, alternate = true, delay = new[] { 0f, -1.2f, -2.1f }[k - 1],
                    turn = new[] { 0f, 0, 1, new[] { -15f, 7, -7 }[k - 1] } });
                break;
            case "spark":
                Animate(target, new Spec { duration = 1.8f, easing = inOut, alternate = true, delay = (k - 1) * .7f,
                    alpha = new[] { 0f, .35f, 1, 1 }, scale = new[] { 0f, .7f, 1, 1.15f }, tone = tone });
                break;
            case "check":
                Animate(target, new Spec { duration = .45f, easing = Curve(.3f, 1.8f, .5f, 1), repeats = 1, fill = ProjectSvinFill.Both,
                    delay = (k - 1) * .22f + .6f, scale = new[] { 0f, 0 } });
                break;
            case "speed":
                Animate(target, new Spec { duration = .8f, delay = (k - 1) * .25f, move = new[] { 0f, 10, 0, 1, -14, 0 }, alpha = new[] { 0f, 0, .3f, 1, 1, 0 }, tone = tone });
                break;
            case "z":
                Animate(target, new Spec { duration = 2.4f, easing = inOut, delay = (k - 1) * .4f, move = new[] { 0f, 0, 0, .5f, 0, 6, 1, 0, 0 },
                    alpha = new[] { 0f, .55f, .5f, 1, 1, .55f }, tone = tone });
                break;
        }
    }

    static void Sign(RectTransform picture, GuidePart part)
    {
        var centre = new Vector2(part.position[0], part.position[1]);
        var halo = Plain(picture, "Sign Glow", glow, Alpha(Rgb(95, 240, 255), SignGlowOpacity));
        Place(halo.rectTransform, TopLeft, Center, centre.x, centre.y, SignGlowSize.x, SignGlowSize.y);
        var sign = Label(picture, "Sign", "Lift", 15, FontRole.Heading, Role.Text, TextAlignmentOptions.Center, "Lift");
        sign.fontStyle = FontStyles.UpperCase; sign.characterSpacing = 22;
        Paint(sign, Rgb(127, 246, 255));
        Place(sign.rectTransform, TopLeft, Center, centre.x, centre.y, 140, 15);
    }

    static void Illustrate(RectTransform picture, PageData page, int index, GuideSheet sheet, ProjectSvinHoverGroup hover)
    {
        var parts = sheet.parts.Where(p => p.tab == page.id && p.card == index + 1).ToList();
        var clipOrigin = new Vector2(141.893f, -41.964f);
        RectTransform clip = null, mannequin = null;
        var centre = Vector2.zero;
        foreach (var part in parts)
        {
            string name = Pretty(part.name);
            switch (part.name)
            {
                case "door_clip":
                    clip = Node("Doors", picture);
                    Place(clip, TopLeft, TopLeft, clipOrigin.x, clipOrigin.y, 135.714f, 147.928f);
                    clip.gameObject.AddComponent<RectMask2D>();
                    continue;
                case "door_l":
                case "door_r":
                    float side = part.name == "door_l" ? -1 : 1;
                    var door = ArtPart(Need(clip, "door clip"), part, name, new Vector2(side * DoorTravel, 0) - clipOrigin);
                    Animate(door, new Spec { duration = 4.8f, easing = Curve(.6f, 0, .25f, 1),
                        move = new[] { 0f, 0, 0, .52f, 0, 0, .64f, -side * DoorTravel, 0, .82f, -side * DoorTravel, 0, 1, 0, 0 } });
                    continue;
                case "lift_sign":
                    Sign(picture, part);
                    continue;
                case "pow_text":
                    continue;
                case "pow":
                    var pow = ArtPart(picture, part, name);
                    Animate(pow, new Spec { duration = 1.4f, easing = Named(ProjectSvinEase.EaseInOut), scale = new[] { 0f, 1, .5f, 1.08f, 1, 1 }, turn = new[] { 0f, 0, .5f, -6, 1, 0 } });
                    var stamp = parts.First(p => p.name == "pow_text");
                    var text = Label(pow.transform, "Text", "30 s", 16, FontRole.Heading, Role.Text, TextAlignmentOptions.Center, "30 s");
                    Paint(text, Rgb(58, 35, 6));
                    Place(text.rectTransform, Center, Center, stamp.position[0] - part.position[0], stamp.position[1] - part.position[1], 96, 16);
                    text.rectTransform.localEulerAngles = new Vector3(0, 0, Clean(stamp.rotation));
                    continue;
                case "mq_glow":
                case "mq_glow_red":
                case "mq_body":
                    if (mannequin == null)
                    {
                        var body = parts.First(p => p.name == "mq_body");
                        centre = new Vector2(body.position[0], body.position[1]);
                        mannequin = Node("Mannequin", picture);
                        Place(mannequin, TopLeft, Center, centre.x, centre.y, 110.39f, 192);
                        OnHover(mannequin, new PoseSpec { group = hover, duration = .5f, easing = ProjectSvinEasing.Stepped(3), offset = new Vector2(-64, 0), hoverScale = new Vector2(1.12f, 1.12f) });
                    }
                    var layer = ArtPart(mannequin, part, name, -centre, Center);
                    bool calm = part.name == "mq_glow";
                    if (part.name != "mq_body") OnHover(layer, new PoseSpec { group = hover, duration = .3f, restOpacity = calm ? 1 : 0, hoverOpacity = calm ? 0 : 1, tone = Tone(part) });
                    continue;
            }
            PartMotion(part, ArtPart(picture, part, name), hover);
        }
    }

    static TextMeshProUGUI KeyLabel(Transform item, string source, float size, Color? tint, float gap)
    {
        var label = Label(item, "Label", source, size, FontRole.Strong, Role.Text, TextAlignmentOptions.Left, source);
        label.margin = new Vector4(gap, 0, 0, 0);
        if (tint.HasValue) Paint(label, tint.Value);
        return label;
    }

    static RectTransform KeyItem(Transform parent, KeyData key, float size, Color? tint, float gap)
    {
        var item = Node(key.label, parent);
        Group<HorizontalLayoutGroup>(item, 0, 0, 0, 0, 6, TextAnchor.MiddleLeft, false, false);
        foreach (string caption in key.caps)
        {
            var cap = Spawn(KeyCapPath, item, caption);
            SetLabel(cap, "Label", caption, !TranslatedCaps.Contains(caption));
        }
        KeyLabel(item, key.label, size, tint, gap);
        return item;
    }

    static void EyeKey(Transform parent, string label, Color tint)
    {
        var item = Node(label, parent);
        Group<HorizontalLayoutGroup>(item, 0, 0, 0, 0, 6, TextAnchor.MiddleLeft, false, false);
        var cap = Spawn(KeyCapPath, item, "Eye");
        Paint(Child(cap, "Body").GetComponent<Image>(), tint);
        Child(cap, "Label").gameObject.SetActive(false);
        Size(Picture(cap.transform, "Icon", Icon("Eye"), Role.Ink), 24, 24);
        KeyLabel(item, label, 18, tint, 6);
    }

    static void LiftPill(Transform parent, Color tint)
    {
        var pill = Node("In The Lift", parent);
        Group<HorizontalLayoutGroup>(pill, 12, 16, 0, 0, 11, TextAnchor.MiddleLeft, false, false);
        Size(pill, -1, 42);
        Ignore(Layer(pill, "Back", fill, 14, Role.Row));
        Ignore(Layer(pill, "Border", ringThick, 14, Role.Line));
        var icon = Picture(pill, "Icon", Icon("Lift"), Role.Text);
        Paint(icon, tint); Size(icon, 22, 22);
        Label(pill, "Label", "In the lift", 17, FontRole.Strong, Role.Text, TextAlignmentOptions.Left, "In the lift");
        var dots = Node("Dots", pill);
        Group<HorizontalLayoutGroup>(dots, 0, 0, 0, 0, 5, TextAnchor.MiddleLeft, false, false);
        for (int i = 0; i < 3; i++)
        {
            var dot = Node("Dot " + (i + 1), dots); Size(dot, 10, 10);
            var halo = Plain(dot, "Glow", glow, Alpha(tint, DotGlowOpacity));
            Place(halo.rectTransform, Center, Center, 0, 0, DotGlowSize, DotGlowSize);
            Plain(dot, "Fill", circle, tint);
            Animate(dot, new Spec { duration = 2.4f, easing = ProjectSvinEasing.Stepped(1), delay = i * .3f, alpha = new[] { 0f, .25f, .25f, 1, 1, 1 }, tone = DotTone });
            Animate(halo, new Spec { duration = 2.4f, easing = ProjectSvinEasing.Stepped(1), delay = i * .3f, alpha = new[] { 0f, 0, .25f, 1, 1, 1 } });
        }
        Paint(Label(pill, "Count", "3 / 3", 17, FontRole.Strong, Role.Text, TextAlignmentOptions.Left), tint);
    }

    static void KeyCapKit()
    {
        var root = Node("KeyCap", null); root.sizeDelta = new Vector2(40, 38);
        Group<HorizontalLayoutGroup>(root, 10, 10, 0, 0, 0, TextAnchor.MiddleCenter, false, false);
        Size(root, -1, 38).minWidth = 40;
        var keyLip = Layer(root, "Lip", fill, 10, Role.KeyLip); Ignore(keyLip);
        keyLip.rectTransform.offsetMin = new Vector2(0, -4); keyLip.rectTransform.offsetMax = new Vector2(0, -4);
        Ignore(Layer(root, "Body", fill, 10, Role.Key));
        Label(root, "Label", "E", 16, FontRole.Strong, Role.Ink, TextAlignmentOptions.Center, "");
        Save(root, KeyCapPath);
    }

    static void TabKit()
    {
        var root = Node("Tab", null); root.sizeDelta = new Vector2(140, 52);
        Group<HorizontalLayoutGroup>(root, 10, 22, 0, 0, 11, TextAnchor.MiddleLeft, false, false);
        Size(root, -1, 52);
        var hit = root.gameObject.AddComponent<Image>(); hit.color = Color.clear;
        var hoverGroup = root.gameObject.AddComponent<ProjectSvinHoverGroup>();
        var hover = Layer(root, "Hover", fill, 17, Role.Button); Ignore(hover);
        var selected = Stretch(Node("Selected", root)); Ignore(selected);
        Layer(selected, "Fill", fill, 17, Role.AccentSoft);
        Layer(selected, "Ring", ringThick, 17, Role.Accent);
        var tile = Node("Tile", root); Size(tile, 36, 36);
        var idle = Stretch(Node("Idle", tile));
        Layer(idle, "Ring", ringHalo, 12, Role.Line);
        var idleIcon = Picture(idle, "Icon", Icon("Sofa"), Role.MutedText);
        Place(idleIcon.rectTransform, Center, Center, 0, 0, 21, 21);
        var on = Stretch(Node("On", tile));
        Layer(on, "Fill", fill, 12, Role.Accent);
        Place(Picture(on, "Icon", Icon("Sofa"), Role.PrimaryText).rectTransform, Center, Center, 0, 0, 21, 21);
        var label = Label(root, "Label", "Tab", 20, FontRole.Strong, Role.MutedText, TextAlignmentOptions.Left, "");
        var labelOn = Label(root, "Label On", "Tab", 20, FontRole.Strong, Role.Heading, TextAlignmentOptions.Left, "");
        var button = root.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None; button.targetGraphic = hit;
        var navigation = button.navigation; navigation.mode = Navigation.Mode.None; button.navigation = navigation;
        OnHover(hover, new PoseSpec { group = hoverGroup, duration = .18f, restOpacity = 0, tinted = new Graphic[] { idleIcon, label } });
        var choice = root.gameObject.AddComponent<ProjectSvinChoice>();
        Set(choice, "selectedParts", new[] { selected.gameObject, on.gameObject, labelOn.gameObject });
        Set(choice, "idleParts", new[] { hover.gameObject, idle.gameObject, label.gameObject });
        Set(choice, "selected", false);
        selected.gameObject.SetActive(false); on.gameObject.SetActive(false); labelOn.gameObject.SetActive(false);
        Save(root, TabPath);
    }

    public static string BuildGuideKit()
    {
        Prepare();
        try
        {
            ringHalo = Shape("Round_Ring_Halo");
            KeyCapKit(); TabKit();
        }
        finally { Finish(); }
        return "key cap and tab built";
    }

    static GameObject BuildCard(Transform parent, PageData page, int index, GuideSheet sheet)
    {
        var data = page.cards[index];
        var tint = CardColours[index];
        var slot = Node("Card " + (index + 1), parent);
        At(slot, index * (CardWidth + CardGap), 0, CardWidth, 504);
        var hit = slot.gameObject.AddComponent<Image>(); hit.color = Color.clear;
        var hover = slot.gameObject.AddComponent<ProjectSvinHoverGroup>();
        var entrance = Stretch(Node("Entrance", slot));
        Animate(entrance, new Spec { duration = .6f, easing = Curve(.3f, 1.4f, .5f, 1), repeats = 1, fill = ProjectSvinFill.Both, delay = .11f + index * .085f,
            move = new[] { 0f, 0, -26 }, scale = new[] { 0f, .94f }, alpha = new[] { 0f, 0 } });
        var body = Stretch(Node("Body", entrance));
        OnHover(body, new PoseSpec { group = hover, duration = .28f, easing = Curve(.3f, 1.5f, .5f, 1), offset = new Vector2(0, 6) });

        OnHover(DropShadow(body, "Shadow", "Card_Shadow", 56), new PoseSpec { group = hover, duration = .28f, hoverOpacity = 0 });
        OnHover(DropShadow(body, "Shadow Hover", "Card_Shadow_Hover", 76), new PoseSpec { group = hover, duration = .28f, restOpacity = 0 });
        var halo = Plain(body, "Halo", ringHalo, Alpha(tint, HaloOpacity[index]), 34);
        Grow(halo.rectTransform, 6, 6, 6, 6);
        OnHover(halo, new PoseSpec { group = hover, duration = .28f, restOpacity = 0 });
        Plain(body, "Fill", fill, Alpha(Color.white, CardFill), 28);
        OnHover(Plain(body, "Ring", ringThin, Alpha(tint, RingRestOpacity[index]), 28), new PoseSpec { group = hover, duration = .28f, hoverOpacity = 0 });
        OnHover(Plain(body, "Ring Hover", ring, Alpha(tint, RingHoverOpacity[index]), 28), new PoseSpec { group = hover, duration = .28f, restOpacity = 0 });

        var picture = Node("Picture", body);
        At(picture, 12, 12, 361.5f, 190);
        var frame = picture.gameObject.AddComponent<Image>();
        frame.sprite = fill; frame.type = Image.Type.Sliced; frame.pixelsPerUnitMultiplier = 32f / 20; frame.raycastTarget = false;
        picture.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        Plain(picture, "Back", GuideSprite("Card_Back_" + (index + 1)), Color.white);
        var rays = Plain(picture, "Rays", GuideSprite("Rays"), Alpha(tint, RaysOpacity[index]));
        Place(rays.rectTransform, TopLeft, Center, 180.75f, -190, 820, 820);
        Animate(rays, new Spec { duration = 70, turn = new[] { 0f, 0, 1, -360 } });
        Illustrate(picture, page, index, sheet, hover);

        ArtPart(body, sheet.numbers.First(n => n.card == index + 1), "Number");
        var title = Label(body, "Title", data.title, 26, FontRole.Heading, Role.Heading, TextAlignmentOptions.Left, data.title, true);
        Paint(title, tint);
        At(title, 18, 218, 349.5f, 29.12f);
        var text = Label(body, "Text", data.text, 20, FontRole.Body, Role.Text, TextAlignmentOptions.TopLeft, data.text, false, CardTextOpacity);
        text.textWrappingMode = TextWrappingModes.Normal; text.lineSpacing = 19.5f;
        text.gameObject.AddComponent<ProjectSvinPrettyWrap>();
        At(text, 18, 257.06f, 349.5f, 84);
        var keys = Node("Keys", body);
        Place(keys, BottomLeft, BottomLeft, 18, 18, 349.5f, 140);
        Flow(keys, new Vector2(16, 9), 0, TextAnchor.LowerLeft);
        if (data.pill) LiftPill(keys, tint);
        else if (data.eye) EyeKey(keys, data.keys[0].label, tint);
        else foreach (var key in data.keys) KeyItem(keys, key, 18, tint, 6);
        return slot.gameObject;
    }

    static GameObject BuildPage(Transform parent, PageData page, GuideSheet sheet)
    {
        var root = Stretch(Node(page.name, parent));

        var goal = Node("Goal", root);
        At(goal, 0, 0, 1620, 53);
        Ignore(Layer(goal, "Back", fill, 20, Role.Row));
        Ignore(Layer(goal, "Border", ring, 20, Role.Line));
        Group<HorizontalLayoutGroup>(goal, 9, 24, 9, 9, 18, TextAnchor.MiddleLeft, false, false);
        var badge = Node("Badge", goal);
        Group<HorizontalLayoutGroup>(badge, 16, 16, 10, 9, 0, TextAnchor.MiddleLeft, false, false);
        Ignore(Layer(badge, "Fill", fill, 13, Role.Secondary, GoalPillFill));
        Ignore(Layer(badge, "Ring", ringThick, 13, Role.Secondary, GoalPillRing));
        var caption = Label(badge, "Label", "Goal", 16, FontRole.Strong, Role.Secondary, TextAlignmentOptions.Left, "Goal");
        caption.fontStyle = FontStyles.UpperCase; caption.characterSpacing = 12;
        Size(caption, -1, 16);
        Size(Label(goal, "Text", page.goal, 24, FontRole.Strong, Role.Heading, TextAlignmentOptions.Left, page.goal, true), -1, -1, 1);

        var cards = Node("Cards", root);
        At(cards, 0, 85, 1620, 504);
        for (int i = 0; i < page.cards.Length; i++) BuildCard(cards, page, i, sheet);

        var controls = Node("Controls", root);
        At(controls, 0, 609, 1620, 116);
        Ignore(Layer(controls, "Back", fill, 22, Role.Row));
        Group<HorizontalLayoutGroup>(controls, 26, 26, 14, 14, 28, TextAnchor.MiddleLeft, false, false);
        Label(controls, "Label", "Controls", 22, FontRole.Heading, Role.Heading, TextAlignmentOptions.Left, "Controls");
        var grid = Node("Grid", controls);
        Size(grid, -1, -1, 1);
        Flow(grid, new Vector2(20, 12), page.columns, TextAnchor.MiddleLeft);
        foreach (var key in page.controls) KeyItem(grid, key, 17, null, 4);

        var tip = Node("Tip", root);
        At(tip, 0, 743, 1020, 62);
        var faceSet = sheet.faces.First(f => f.tab == page.id);
        var faces = Node("Faces", tip);
        At(faces, 0, 2, faceSet.box[2], faceSet.box[3]);
        ArtPart(faces, faceSet, "Picture");
        float left = faceSet.box[2] + 18;
        var tipText = Label(tip, "Text", page.tip, 19, FontRole.Strong, Role.MutedText, TextAlignmentOptions.Left, page.tip);
        tipText.textWrappingMode = TextWrappingModes.Normal; tipText.lineSpacing = 11.5f;
        At(tipText, left, 0, 1020 - left, 62);
        return root.gameObject;
    }

    static GameObject Hint(Transform parent, string name, string key, string source)
    {
        var hint = Spawn(Kit + "/KeyHint.prefab", parent, name);
        SetLabel(hint, "Key/Label", key, true);
        SetLabel(hint, "Label", source);
        Child(hint, "Label").GetComponent<TMP_Text>().alignment = TextAlignmentOptions.Left;
        return hint;
    }

    static void MissingStrings(GameObject root, StringBuilder log)
    {
        Russian("");
        foreach (var binding in root.GetComponentsInChildren<GameLocalizedText>(true))
        {
            string source = new SerializedObject(binding).FindProperty("source").stringValue;
            if (source.Length > 0 && !russian.ContainsKey(source)) log.AppendLine("no translation: " + source);
        }
    }

    public static string BuildGuide()
    {
        var sheet = JsonUtility.FromJson<GuideSheet>(File.ReadAllText(GuideSheetPath));
        var pages = GuidePages();
        var log = new StringBuilder();
        Prepare();
        try
        {
            ringHalo = Shape("Round_Ring_Halo");
            var root = Node("How To Play", null); Stretch(root);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 200;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = .5f;
            root.gameObject.AddComponent<GraphicRaycaster>();
            root.gameObject.AddComponent<ProjectSvinThemeScope>();

            var screen = Stretch(Node("Screen", root));
            var shade = Stretch(Node("Shade", screen));
            shade.gameObject.AddComponent<Image>().raycastTarget = true;
            Themed(shade.gameObject, Role.Shade, GuideShade);
            var stageRect = Node("Stage", screen);
            Place(stageRect, Center, Center, 0, 0, 1700, 988);
            Configure(stageRect.gameObject.AddComponent<ProjectSvinFit>(), data => Prop(data, "margin").vector2Value = new Vector2(12, 12));

            var window = Spawn(Kit + "/Window.prefab", stageRect, "Window");
            Place((RectTransform)window.transform, new Vector2(.5f, 1), Center, 0, -467.5f, 1700, 935);
            Solid(window);
            var column = window.GetComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(40, 40, 24, 26); column.spacing = 16;
            Animate(window.transform, new Spec { duration = .5f, easing = Curve(.2f, .9f, .3f, 1.15f), repeats = 1, fill = ProjectSvinFill.Both,
                move = new[] { 0f, 0, -28 }, scale = new[] { 0f, .97f }, alpha = new[] { 0f, 0 } });

            var top = Node("Top", window.transform); Size(top, -1, 64);
            var tile = Layer(top, "Icon Tile", fill, 16, Role.IconTile);
            At(tile, 0, 6, 52, 52);
            Place(Picture(tile.transform, "Icon", Icon("Book"), Role.Heading).rectTransform, Center, Center, 0, 0, 28, 28);
            At(Label(top, "Title", "How to Play", 38, FontRole.Heading, Role.Heading, TextAlignmentOptions.Left, "How to Play"), 68, 0, 760, 64);
            var tabs = Node("Tabs", top);
            Place(tabs, TopRight, TopRight, -76, 0, 660, 64);
            Group<HorizontalLayoutGroup>(tabs, 6, 6, 6, 6, 6, TextAnchor.MiddleLeft, false, false);
            tabs.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            Ignore(Layer(tabs, "Back", fill, 22, Role.Row));
            var tabButtons = new List<UnityEngine.Object>();
            foreach (var page in pages)
            {
                var tab = Spawn(TabPath, tabs, page.name);
                SetLabel(tab, "Label", page.tab); SetLabel(tab, "Label On", page.tab);
                SetIcon(tab, "Tile/Idle/Icon", page.icon); SetIcon(tab, "Tile/On/Icon", page.icon);
                tab.GetComponent<ProjectSvinChoice>().Select(tabButtons.Count == 0);
                tabButtons.Add(tab.GetComponent<Button>());
            }
            var close = Spawn(Kit + "/IconButton.prefab", top, "Close");
            Place((RectTransform)close.transform, Right, Right, 0, 0, 52, 52);

            var area = Node("Pages", window.transform); Size(area, -1, 805);
            var pageObjects = pages.Select(page => BuildPage(area, page, sheet)).ToArray();
            for (int i = 1; i < pageObjects.Length; i++) pageObjects[i].SetActive(false);

            var actions = Node("Actions", area);
            Place(actions, BottomRight, Right, 0, 31, 600, 62);
            Group<HorizontalLayoutGroup>(actions, 0, 0, 0, 0, 26, TextAnchor.MiddleRight, false, false);
            actions.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            Hint(actions, "Guide Hint", "F1", "guide");
            Hint(actions, "Close Hint", "Esc", "close");
            var done = AddButton("Button_Primary", actions, "Continue", "Got it", "Check");
            Size(done.transform, 280, 62, 0);

            var guide = root.gameObject.AddComponent<HowToPlay>();
            Set(guide, "root", screen.gameObject);
            Set(guide, "tabs", tabButtons.ToArray());
            Set(guide, "pages", pageObjects.Cast<UnityEngine.Object>().ToArray());
            Set(guide, "closeButton", close.GetComponent<Button>());
            Set(guide, "continueButton", done.GetComponent<Button>());
            Set(guide, "continueLabel", Child(done, "Face/Label").GetComponent<TMP_Text>());
            screen.gameObject.SetActive(false);
            Empty(guide, log);
            MissingStrings(root.gameObject, log);
            Save(root, GuidePath);
        }
        finally { Finish(); }
        return log.Length == 0 ? "guide built" : log.ToString();
    }

    public static string WireGuide()
    {
        var log = new StringBuilder();
        var contents = PrefabUtility.LoadPrefabContents(SessionPath);
        try
        {
            var session = contents.GetComponent<SessionMenu>();
            var view = Swap(contents.transform, "How To Play", GuidePath, "How To Play", true);
            var guide = view.GetComponent<HowToPlay>();
            Set(session, "guide", guide);
            RecordAll(view);
            Empty(session, log);
            Empty(guide, log);
            PrefabUtility.SaveAsPrefabAsset(contents, SessionPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        return log.Length == 0 ? "guide wired" : log.ToString();
    }

    public static string ShotGuide(string folder)
    {
        var log = new StringBuilder();
        string[] names = { "lobby", "model", "grandpa" };
        for (int page = 0; page < names.Length; page++)
            foreach (bool english in new[] { false, true })
            {
                int index = page;
                log.AppendLine(Shot(GuidePath, 1920, 1080, folder + "/guide_" + names[page] + (english ? "_en" : "_ru") + ".png", "#17132B", english, item =>
                {
                    item.transform.localScale = Vector3.one;
                    Stretch((RectTransform)item.transform);
                    Child(item, "Screen").gameObject.SetActive(true);
                    item.GetComponent<HowToPlay>().SelectPage(index);
                }));
            }
        return log.ToString();
    }
}
