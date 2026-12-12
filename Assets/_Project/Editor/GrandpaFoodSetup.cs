using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class GrandpaFoodSetup
{
    public const string RootName = "House food";
    public const string SpotsName = "Food spots";
    public const string DefinitionFolder = SvinkiAssetPaths.Content + "/Food/Definitions";

    private const string MaterialPath = SvinkiAssetPaths.Environment + "/GrandpasHouse/Materials/Food orange.mat";
    private const string AudioFolder = SvinkiAssetPaths.Content + "/Audio";
    private const string AudioPrefabPath = AudioFolder + "/Prefabs/FoodAudio.prefab";
    private const string SoundFolder = AudioFolder + "/Sounds/Food";
    private const string ScrapeLoopPath = AudioFolder + "/Clips/Food/Cuts/food_drag_loop.wav";
    private const string MixerPath = AudioFolder + "/Mixer/Svinki.mixer";
    private const string AudioName = "Audio";
    private const string TrapFolder = SvinkiAssetPaths.Prefabs + "/Grandpa";
    private const string TrapsName = "House traps";
    private const string TrapSoundFolder = AudioFolder + "/Sounds/Traps";
    private const string ThudPath = AudioFolder + "/Sounds/Mannequin/Mannequin_Impact_Heavy_Low.asset";
    private const string SpillName = "Spill";
    private const float SpillRadius = 0.6f;
    private const string FridgeName = "Fridge";
    private const string ViewName = "Portion";
    private const string StandInFolder = GrandpaFoodModels.MaterialFolder + "/Stand-ins";
    private static readonly Vector3 CrumbShare = new Vector3(0.35f, 0.25f, 0.35f);
    private const int SmallStages = 3;
    private const int ExtraTierFirst = 2;
    private const int ExtraTiers = 5;
    private const int BigStages = 5;
    private const float CarryLinearDamping = 0.1f;
    private const float CarryAngularDamping = 2f;
    private const float CarryDepenetration = 1.5f;
    private const float SmallDensity = 60f;
    private const float SmallLoudness = 0.5f;
    private static readonly Vector2 SmallMass = new Vector2(0.3f, 2.5f);
    private const float ProbeLift = 0.6f;
    private const float FridgeLift = 0.3f;
    private const float ProbeDepth = 1.4f;
    private const float FlatTolerance = 0.03f;
    private const float RoomStep = 0.025f;
    private const float MostRoom = 0.5f;
    private const float LeastRoom = 0.09f;
    private const float RoomMargin = 0.015f;
    private const float MostHeadroom = 1.2f;
    private const float LeastHeadroom = 0.1f;
    private const float ColumnStart = 0.02f;
    private const float TallestColumn = 0.5f;
    private const float NearRenderers = 1.2f;
    private const float WideShell = 6f;
    private const float BedTurnStep = 97f;
    private const float PigRadius = 0.45f;
    private const float PigHeight = 2f;
    private const float PigEye = 1.65f;
    private const float CrouchedEye = 0.95f;
    private const float PigReach = 1.6f;
    private const float TargetLift = 0.1f;
    private const float TopLift = 0.22f;
    private const float NominalRadius = 0.12f;
    private const float SlatProbe = 0.03f;
    private const float FloorReach = 3f;
    private const float FloorSearch = 1f;
    private const float FloorMatch = 0.25f;
    private static readonly float[] StandRings = { 0.6f, 0.75f, 0.9f, 1.05f, 1.2f, 1.35f };
    private const FoodPlace Outdoors = FoodPlace.Garden | FoodPlace.GardenBed | FoodPlace.Greenhouse | FoodPlace.Yard | FoodPlace.Orchard;
    private const int StandAngles = 24;

    private readonly struct Dish
    {
        public readonly string Id, English, Russian;
        public readonly float Seconds, Satiety;
        public readonly int Stages, Copies;
        public readonly bool Heavy;
        public readonly FoodPlace Places;
        public readonly PrimitiveType Shape;
        public readonly Vector3 Size;
        public readonly Color Colour;
        public readonly float Weight;
        public readonly FoodTexture Texture;
        public readonly FoodSpill Spill;
        public readonly bool Snack;
        public readonly int Extra;
        public readonly string Model;

        public Dish(string id, string english, string russian, float seconds, float satiety, int stages, FoodPlace places, int copies,
            bool heavy, PrimitiveType shape, Vector3 size, Color colour, float weight = 0f, FoodTexture texture = FoodTexture.Soft,
            FoodSpill spill = FoodSpill.None, bool snack = false, int extra = 0, string model = null)
        {
            Id = id; English = english; Russian = russian; Seconds = seconds; Satiety = satiety; Stages = stages;
            Places = places; Copies = copies; Heavy = heavy; Shape = shape; Size = size; Colour = colour; Weight = weight;
            Texture = texture; Spill = spill; Snack = snack; Extra = extra; Model = string.IsNullOrEmpty(model) ? id : model;
        }

        public int Count => Copies + Extra;
    }

    private readonly struct Trap
    {
        public readonly FoodSpill Kind;
        public readonly string Id, Label, Laid, Slipped;
        public readonly float Thud;
        public readonly bool Shadows;

        public Trap(FoodSpill kind, string id, string label, string laid, string slipped, float thud, bool shadows)
        {
            Kind = kind; Id = id; Label = label; Laid = laid; Slipped = slipped; Thud = thud; Shadows = shadows;
        }
    }

    private static readonly Trap[] Traps =
    {
        new Trap(FoodSpill.Puddle, "Milk", "Milk puddle", "Trap_Milk_Pour", "Trap_Milk_Slip", 0.6f, false),
        new Trap(FoodSpill.Peas, "Peas", "Scattered peas", "Trap_Peas_Scatter", "Trap_Peas_Trip", 0.9f, true)
    };

    private static readonly Dish[] Dishes =
    {
        new Dish("Chicken", "Roast chicken", "Курица", 12f, 36f, BigStages, FoodPlace.Fridge, 1, true,
            PrimitiveType.Cube, new Vector3(0.8f, 0.3f, 0.56f), new Color(0.82f, 0.5f, 0.2f), 12f, snack: true),
        new Dish("Watermelon", "Watermelon", "Арбуз", 10f, 32f, BigStages,
            FoodPlace.Kitchen | FoodPlace.Pantry | FoodPlace.Garden | FoodPlace.GardenBed | FoodPlace.Greenhouse, 1, true,
            PrimitiveType.Sphere, new Vector3(0.59f, 0.45f, 0.45f), new Color(0.22f, 0.5f, 0.2f), 20f, FoodTexture.Crunchy, extra: 1),
        new Dish("Pasta", "Pasta", "Паста", 6f, 14f, SmallStages, FoodPlace.Fridge | FoodPlace.Kitchen | FoodPlace.Dining, 2, false,
            PrimitiveType.Cylinder, new Vector3(0.57f, 0.08f, 0.57f), new Color(0.95f, 0.8f, 0.5f), snack: true, extra: 1),
        new Dish("Beans", "Beans", "Фасоль", 4f, 11f, SmallStages,
            FoodPlace.Pantry | FoodPlace.Cellar | FoodPlace.Kitchen | FoodPlace.Workshop | FoodPlace.Boiler | FoodPlace.Stash, 3, false,
            PrimitiveType.Cylinder, new Vector3(0.2f, 0.14f, 0.2f), new Color(0.8f, 0.3f, 0.2f), snack: true, extra: 1),
        new Dish("Noodles", "Noodles", "Лапша", 4.5f, 11f, SmallStages,
            FoodPlace.Kitchen | FoodPlace.Pantry | FoodPlace.Study | FoodPlace.Workshop | FoodPlace.Stash, 2, false,
            PrimitiveType.Cube, new Vector3(0.36f, 0.21f, 0.29f), new Color(0.95f, 0.45f, 0.25f), snack: true, extra: 2),
        new Dish("Milk", "Milk", "Молоко", 3f, 9f, SmallStages, FoodPlace.Fridge | FoodPlace.Kitchen, 2, false,
            PrimitiveType.Cylinder, new Vector3(0.19f, 0.23f, 0.19f), new Color(0.95f, 0.95f, 0.92f), texture: FoodTexture.Drink,
            spill: FoodSpill.Puddle, extra: 1),
        new Dish("Apple", "Apple", "Яблоко", 2f, 5f, SmallStages,
            FoodPlace.Fridge | FoodPlace.Kitchen | FoodPlace.Dining | FoodPlace.Living | FoodPlace.Bedroom | FoodPlace.Hall | FoodPlace.Bathroom | FoodPlace.Stash, 2, false,
            PrimitiveType.Sphere, new Vector3(0.22f, 0.2f, 0.22f), new Color(0.87f, 0.21f, 0.16f), texture: FoodTexture.Crunchy, snack: true, extra: 1),
        new Dish("Cake", "Cake", "Торт", 7f, 27f, BigStages, FoodPlace.Fridge, 1, true,
            PrimitiveType.Cylinder, new Vector3(0.62f, 0.15f, 0.62f), new Color(1f, 0.63f, 0.7f), 10f, snack: true),
        new Dish("Sandwich", "Sandwich", "Бутерброд", 4f, 11f, SmallStages,
            FoodPlace.Fridge | FoodPlace.Kitchen | FoodPlace.Dining | FoodPlace.Living | FoodPlace.Study | FoodPlace.Bedroom | FoodPlace.Workshop, 3, false,
            PrimitiveType.Cube, new Vector3(0.35f, 0.13f, 0.24f), new Color(0.98f, 0.75f, 0.43f), snack: true, extra: 2),
        new Dish("Pie", "Pie", "Пирог", 6f, 18f, SmallStages, FoodPlace.Kitchen | FoodPlace.Dining | FoodPlace.Pantry, 2, false,
            PrimitiveType.Cylinder, new Vector3(0.47f, 0.12f, 0.47f), new Color(1f, 0.58f, 0.24f), snack: true, extra: 2),
        new Dish("Jam", "Jam", "Варенье", 4f, 9f, SmallStages, FoodPlace.Cellar | FoodPlace.Pantry | FoodPlace.Stash, 2, false,
            PrimitiveType.Cylinder, new Vector3(0.23f, 0.14f, 0.23f), new Color(0.66f, 0.19f, 0.36f)),
        new Dish("Cookie", "Cookie", "Печенье", 1.5f, 4f, SmallStages,
            FoodPlace.Kitchen | FoodPlace.Living | FoodPlace.Bedroom | FoodPlace.Study | FoodPlace.Workshop | FoodPlace.Stash | FoodPlace.Bathroom, 3, false,
            PrimitiveType.Cylinder, new Vector3(0.25f, 0.05f, 0.25f), new Color(0.92f, 0.63f, 0.39f), texture: FoodTexture.Crunchy, snack: true, extra: 3),
        new Dish("Pear", "Pear", "Груша", 2f, 5f, SmallStages,
            FoodPlace.Kitchen | FoodPlace.Pantry | FoodPlace.Dining | FoodPlace.Garden | FoodPlace.Greenhouse | FoodPlace.Bedroom | FoodPlace.Hall, 3, false,
            PrimitiveType.Sphere, new Vector3(0.21f, 0.27f, 0.21f), new Color(0.67f, 0.78f, 0.23f), texture: FoodTexture.Crunchy, snack: true, extra: 1),
        new Dish("Bun", "Bun", "Булочка", 3f, 7f, SmallStages,
            FoodPlace.Kitchen | FoodPlace.Pantry | FoodPlace.Dining | FoodPlace.Living | FoodPlace.Hall | FoodPlace.Stash, 2, false,
            PrimitiveType.Sphere, new Vector3(0.31f, 0.19f, 0.29f), new Color(0.94f, 0.72f, 0.38f), snack: true, extra: 2),
        new Dish("Chocolate", "Chocolate", "Шоколад", 2.5f, 7f, SmallStages,
            FoodPlace.Bedroom | FoodPlace.Study | FoodPlace.Living | FoodPlace.Stash | FoodPlace.Workshop | FoodPlace.Bathroom, 3, false,
            PrimitiveType.Cube, new Vector3(0.22f, 0.08f, 0.31f), new Color(0.48f, 0.26f, 0.17f), texture: FoodTexture.Crunchy, snack: true, extra: 2),
        new Dish("BerryJam", "Berry jam", "Ягодное варенье", 4f, 9f, SmallStages,
            FoodPlace.Cellar | FoodPlace.Pantry | FoodPlace.Stash, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.24f, 0.16f, 0.24f), new Color(0.65f, 0.27f, 0.57f), extra: 1),
        new Dish("Orange", "Orange", "Апельсин", 2f, 5f, SmallStages,
            FoodPlace.Kitchen | FoodPlace.Pantry | FoodPlace.Dining | FoodPlace.Living | FoodPlace.Greenhouse | FoodPlace.Stash, 2, false,
            PrimitiveType.Sphere, new Vector3(0.33f, 0.3f, 0.33f), new Color(1f, 0.48f, 0.075f), snack: true, extra: 2),
        new Dish("Pizza", "Pizza", "Пицца", 8f, 23f, BigStages,
            FoodPlace.Kitchen | FoodPlace.Living | FoodPlace.Study | FoodPlace.Workshop, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.56f, 0.02f, 0.56f), new Color(0.95f, 0.62f, 0.25f), snack: true, extra: 2),
        new Dish("Pancakes", "Pancakes", "Блины", 7f, 18f, BigStages, FoodPlace.Kitchen | FoodPlace.Dining | FoodPlace.Living, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.4f, 0.08f, 0.4f), new Color(0.93f, 0.72f, 0.4f), snack: true, extra: 2),
        new Dish("Cheese", "Cheese", "Сыр", 5f, 14f, 4,
            FoodPlace.Pantry | FoodPlace.Cellar | FoodPlace.Fridge | FoodPlace.Butcher | FoodPlace.Stash, 2, false,
            PrimitiveType.Cylinder, new Vector3(0.36f, 0.06f, 0.36f), new Color(0.98f, 0.82f, 0.35f), snack: true, extra: 1),
        new Dish("Sausage", "Sausage", "Колбаса", 4.5f, 14f, SmallStages,
            FoodPlace.Pantry | FoodPlace.Cellar | FoodPlace.Kitchen | FoodPlace.Butcher | FoodPlace.Stash, 2, false,
            PrimitiveType.Cylinder, new Vector3(0.35f, 0.035f, 0.35f), new Color(0.6f, 0.25f, 0.2f), snack: true, extra: 2),
        new Dish("Eggs", "Eggs", "Яйца", 3f, 8f, SmallStages, FoodPlace.Fridge | FoodPlace.Kitchen, 1, false,
            PrimitiveType.Cube, new Vector3(0.34f, 0.14f, 0.2f), new Color(0.95f, 0.92f, 0.85f), extra: 2),
        new Dish("Pumpkin", "Pumpkin", "Тыква", 10f, 27f, BigStages, FoodPlace.GardenBed, 4, true,
            PrimitiveType.Sphere, new Vector3(0.52f, 0.33f, 0.52f), new Color(0.93f, 0.5f, 0.15f), 18f, FoodTexture.Crunchy),
        new Dish("Peas", "Peas", "Горох", 3.5f, 8f, SmallStages, FoodPlace.Pantry | FoodPlace.Cellar | FoodPlace.Boiler, 2, false,
            PrimitiveType.Cube, new Vector3(0.16f, 0.25f, 0.11f), new Color(0.77f, 0.6f, 0.39f), texture: FoodTexture.Crunchy,
            spill: FoodSpill.Peas),
        new Dish("Potatoes", "Potatoes", "Картошка", 6f, 16f, SmallStages,
            FoodPlace.Cellar | FoodPlace.Pantry | FoodPlace.Hall | FoodPlace.Boiler, 3, false,
            PrimitiveType.Cylinder, new Vector3(0.44f, 0.11f, 0.39f), new Color(0.62f, 0.45f, 0.28f), texture: FoodTexture.Crunchy, extra: 1),
        new Dish("Corn", "Corn", "Кукуруза", 3f, 6f, SmallStages,
            FoodPlace.Kitchen | FoodPlace.Pantry | FoodPlace.Garden | FoodPlace.Greenhouse | FoodPlace.Yard | FoodPlace.Hall, 3, false,
            PrimitiveType.Cube, new Vector3(0.44f, 0.07f, 0.12f), new Color(0.96f, 0.78f, 0.2f), texture: FoodTexture.Crunchy, snack: true, extra: 2),
        new Dish("Carrot", "Carrot", "Морковь", 2.5f, 5f, SmallStages,
            FoodPlace.Garden | FoodPlace.Pantry | FoodPlace.Kitchen | FoodPlace.Greenhouse | FoodPlace.Cellar | FoodPlace.Hall | FoodPlace.Yard, 2, false,
            PrimitiveType.Cube, new Vector3(0.46f, 0.09f, 0.24f), new Color(0.93f, 0.47f, 0.13f), texture: FoodTexture.Crunchy, snack: true, extra: 3),
        new Dish("Soup", "Soup", "Суп", 6f, 16f, SmallStages, FoodPlace.Fridge | FoodPlace.Kitchen | FoodPlace.Dining, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.33f, 0.065f, 0.27f), new Color(0.17f, 0.5f, 0.55f), texture: FoodTexture.Drink, snack: true, extra: 2),
        new Dish("DogFood", "Dog food", "Собачий корм", 4f, 9f, SmallStages,
            FoodPlace.Yard | FoodPlace.Hall | FoodPlace.Kitchen, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.24f, 0.05f, 0.29f), new Color(0.8f, 0.2f, 0.18f), texture: FoodTexture.Crunchy, extra: 1),
        new Dish("IceCream", "Ice cream", "Мороженое", 4f, 14f, SmallStages, FoodPlace.Fridge, 1, false,
            PrimitiveType.Cylinder, new Vector3(0.15f, 0.09f, 0.15f), new Color(0.96f, 0.75f, 0.8f), extra: 1),
        new Dish("YardApple", "Fallen apple", "Яблоко", 2f, 5f, SmallStages, FoodPlace.Orchard, 6, false,
            PrimitiveType.Sphere, new Vector3(0.22f, 0.2f, 0.22f), new Color(0.87f, 0.21f, 0.16f), texture: FoodTexture.Crunchy, extra: 2,
            model: "Apple")
    };

    private readonly struct Hint
    {
        public readonly FoodPlace Place;
        public readonly string Anchor;
        public readonly Vector3 Point;
        public readonly float Lift;
        public readonly bool Grandpas;
        public readonly string Area;

        public Hint(FoodPlace place, float x, float y, float z, float lift = ProbeLift)
        {
            Place = place;
            Anchor = null;
            Point = new Vector3(x, y, z);
            Lift = lift;
            Grandpas = false;
            Area = AreaOf(place, null);
        }

        public Hint(FoodPlace place, string anchor, float x, float y, float z, bool grandpas = false, float lift = ProbeLift)
        {
            Place = place;
            Anchor = anchor;
            Point = new Vector3(x, y, z);
            Lift = lift;
            Grandpas = grandpas;
            Area = AreaOf(place, anchor);
        }

        private Hint(Hint source, Vector3 world)
        {
            Place = source.Place;
            Anchor = null;
            Point = world;
            Lift = source.Lift;
            Grandpas = source.Grandpas;
            Area = source.Area;
        }

        public Hint At(Vector3 world) => new Hint(this, world);

        private static string AreaOf(FoodPlace place, string anchor)
        {
            string[] steps = anchor == null ? new string[0] : anchor.Split('/');
            bool indoors = (place & Outdoors) == 0 && steps.Length > 3 && steps[0] == GrandpaHouseBuilder.RootName;
            return indoors ? steps[1] + "/" + steps[2] : place.ToString();
        }
    }

    private static readonly Hint[] Hints =
    {
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Table_Kitchen", -1.35f, 1.9f, 0.45f, true),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Table_Kitchen", -1.2f, 1.9f, -0.65f, true),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Table_Kitchen", 1.25f, 1.9f, 0.65f),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Furniture/Island_Kitchen", 1.1f, 1.85f, -0.45f),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Furniture/Island_Kitchen", 0f, 0.46f, 0f),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Countertop_Oak_2m#1", 0.42f, 1.88f, 1.05f),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Countertop_Oak_2m#1", -0.43f, 1.88f, 1.05f),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Countertop_Oak_1m", 0.03f, 1.88f, -1.1f),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Countertop_Oak_Corner", -1.35f, 1.88f, -1.6f),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Countertop_Oak_1m#1", 0.07f, 1.88f, -0.7f),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Counter_Base_2m#1", -0.48f, 1.035f, 0.55f, false, 0.3f),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Table_Kitchen", 1.2f, 1.9f, -0.7f, false, 0.15f),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Countertop_Oak_2m", 0.52f, 1.88f, 1f, false, 0.15f),
        new Hint(FoodPlace.Kitchen, "Grandpa's house/Ground floor/Kitchen/Stove", -0.45f, 1.93f, 1.1f, false, 0.15f),
        new Hint(FoodPlace.Pantry, "Grandpa's house/Ground floor/Pantry/Furniture/Shelving_3m#2", 1.1f, 1.1f, -0.03f),
        new Hint(FoodPlace.Pantry, "Grandpa's house/Ground floor/Pantry/Furniture/Shelving_3m#1", -0.95f, 1.1f, -0.03f),
        new Hint(FoodPlace.Pantry, "Grandpa's house/Ground floor/Pantry/Furniture/Shelving_3m#1", -0.95f, 1.9f, -0.08f),
        new Hint(FoodPlace.Pantry, "Grandpa's house/Ground floor/Pantry/Furniture/Barrel", 0f, 1.7f, -0.08f),
        new Hint(FoodPlace.Pantry, "Grandpa's house/Ground floor/Pantry/Furniture/Shelving_2m", 0.7f, 1.9f, -0.08f),
        new Hint(FoodPlace.Pantry, "Grandpa's house/Ground floor/Pantry/Furniture/Sack_Pile", -0.03f, 1f, 0.26f, false, 0.15f),
        new Hint(FoodPlace.Pantry, "Grandpa's house/Ground floor/Pantry/Room_G_Pantry", 4.9f, 0f, 2.2f, false, 0.15f),
        new Hint(FoodPlace.Dining, "Grandpa's house/Ground floor/Dining room/Furniture/Sideboard", -1.7f, 2.1f, -0.485f),
        new Hint(FoodPlace.Dining, "Grandpa's house/Ground floor/Dining room/Furniture/Table_Dining", 2.25f, 1.864f, 0.7f, true, 0.15f),
        new Hint(FoodPlace.Dining, "Grandpa's house/Ground floor/Dining room/Furniture/Table_Dining", 2.25f, 1.864f, -0.7f, false, 0.15f),
        new Hint(FoodPlace.Living, "Grandpa's house/Ground floor/Living room/Furniture/Table_Coffee", -0.8f, 1f, -0.5f),
        new Hint(FoodPlace.Living, "Grandpa's house/Ground floor/Living room/Furniture/Table_Coffee", 0.85f, 1f, 0.45f, true),
        new Hint(FoodPlace.Living, "Grandpa's house/Ground floor/Living room/Furniture/Sofa", 0.94f, 1f, -0.38f, true, 0.15f),
        new Hint(FoodPlace.Living, "Grandpa's house/Ground floor/Living room/Furniture/Piano", -1.15f, 1.68f, -0.415f, false, 0.15f),
        new Hint(FoodPlace.Living, "Grandpa's house/Ground floor/Living room/Furniture/Piano", 0f, 1.68f, -0.415f, false, 0.15f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Ground floor/Hall/Furniture/Bench", -1.2f, 1f, 0f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Ground floor/Hall/Furniture/Bench", 0.1f, 1f, 0f, false, 0.15f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Ground floor/Mudroom/Furniture/Bench", 0.05f, 1f, 0f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Ground floor/Mudroom/Room_G_Mudroom", 5.8f, 0f, 3.1f, false, 0.15f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Ground floor/Vestibule/Furniture/Bench_Short", -0.5f, 1f, 0.005f),
        new Hint(FoodPlace.Greenhouse, "Grandpa's house/Exterior/Yard/Greenhouse#1/Bench_Potting", 0f, 0.35f, 0f, false, 0.15f),
        new Hint(FoodPlace.Greenhouse, "Grandpa's house/Exterior/Yard/Greenhouse#1/Bench_Potting#1", 0f, 0.35f, 0f, false, 0.15f),
        new Hint(FoodPlace.Greenhouse, "Grandpa's house/Exterior/Yard/Greenhouse#1/Bench_Potting#1", 1.15f, 0.35f, 0f, false, 0.15f),
        new Hint(FoodPlace.Bedroom, "Grandpa's house/Upper floor/Bedroom/Furniture/Bed", 0.21f, 2.05f, -0.92f, true, 0.15f),
        new Hint(FoodPlace.Bedroom, "Grandpa's house/Upper floor/Bedroom/Furniture/Chest_Small", 0f, 1.013f, 0.01f, false, 0.15f),
        new Hint(FoodPlace.Bathroom, "Grandpa's house/Upper floor/Bathroom/Furniture/Sink_Pedestal", 0f, 1.9f, 0f, false, 0.15f),
        new Hint(FoodPlace.Workshop, "Grandpa's house/Upper floor/Workshop/Furniture/Workbench", -1.52f, 2.21f, -0.6f, true, 0.15f),
        new Hint(FoodPlace.Workshop, "Grandpa's house/Upper floor/Workshop/Furniture/Workbench#1", -1.52f, 2.21f, -0.6f, true, 0.15f),
        new Hint(FoodPlace.Workshop, "Grandpa's house/Upper floor/Workshop/Furniture/Shelving_2m", -0.5f, 1.1f, 0.01f),
        new Hint(FoodPlace.Workshop, "Grandpa's house/Upper floor/Workshop/Furniture/Shelving_2m", 0.55f, 1.1f, 0.01f),
        new Hint(FoodPlace.Workshop, "Grandpa's house/Upper floor/Workshop/Furniture/Shelving_2m#1", 0f, 1.1f, 0.01f),
        new Hint(FoodPlace.Workshop, "Grandpa's house/Upper floor/Workshop/Furniture/Shelving_2m#1", 0.65f, 1.9f, 0f, false, 0.15f),
        new Hint(FoodPlace.Study, "Grandpa's house/Upper floor/Library/Furniture/Desk", 1.5f, 1.8f, -0.53f, true),
        new Hint(FoodPlace.Study, "Grandpa's house/Upper floor/Library/Furniture/TV", 0.65f, 2.06f, 0.05f, false, 0.15f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Wardrobe/Furniture/Wardrobe", 0.85f, 0.26f, 0.035f, false, 0.15f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Wardrobe/Furniture/Wardrobe#1", 0.846f, 0.26f, 0.035f, false, 0.15f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Stash/Furniture/Chest_Large", -0.003f, 1.412f, 0.015f, false, 0.15f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Stash/Furniture/Chest_Large#1", -0.003f, 1.412f, 0.015f, false, 0.15f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Stash/Furniture/Shelving_3m", 1.15f, 1.1f, 0f, false, 0.15f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Stash/Furniture/Shelving_3m#1", 1.15f, 1.1f, 0f, false, 0.15f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Ground floor/Kitchen/Room_G_Kitchen", 9.008f, 0f, 5.57f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Ground floor/Kitchen/Counter_Sink_2m", 0.28f, 0.25f, 0.658f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Ground floor/Kitchen/Furniture/Dresser_Kitchen", -0.588f, 0.25f, 0.08f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Ground floor/Dining room/Room_G_Dining", 4.283f, 0f, 7.251f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Ground floor/Living room/Furniture/Gramophone", 0.13f, 0.37f, 0.03f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Bedroom/Room_U_Bedroom", 9.93f, 0f, 6.246f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Bedroom/Room_U_Bedroom", 6.33f, 0f, 8.046f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Bedroom/Furniture/Wardrobe", -0.444f, 0.26f, -0.058f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Library/Room_U_Library", 4.42f, 0f, 11.074f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Library/Furniture/Bookcase_C", -0.01f, 0.23f, -0.258f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Wardrobe/Furniture/Wardrobe#2", -0.444f, 0.26f, -0.058f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Stash/Furniture/Chest_Large", 0.217f, 0.14f, -0.069f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Workshop/Furniture/Workbench", -0.12f, 0.48f, -0.005f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Basement/Boiler room/Furniture/Workbench", -0.08f, 0.48f, -0.005f, false, 0.1f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Basement/Torture room/Furniture/Table_Butcher", -0.105f, 0.46f, -0.055f, false, 0.1f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Upper floor/Upper hall/Furniture/Bench", 0f, 1f, 0f, false, 0.15f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Basement/Cellar/Furniture/Shelving_2m#1", -0.65f, 1.1f, -0.04f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Basement/Cellar/Furniture/Shelving_2m#1", 0.7f, 1.1f, -0.04f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Basement/Cellar/Furniture/Shelving_3m#2", 1.15f, 1.1f, 0.01f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Basement/Cellar/Furniture/Shelving_3m#3", 0.15f, 1.1f, 0.01f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Basement/Cellar/Furniture/Barrel", 0f, 0.85f, -0.56f, false, 0.15f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Basement/Cellar/Furniture/Barrel#1", 0f, 0.85f, -0.56f, false, 0.15f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Basement/Cellar/Furniture/Bin_Potato", 0.57f, 0.72f, -0.004f, false, 0.15f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Basement/Passage/Furniture/Covered_Sofa", 1.63f, 1.5f, -0.089f, false, 0.15f),
        new Hint(FoodPlace.Butcher, "Grandpa's house/Basement/Torture room/Furniture/Table_Butcher", 0.315f, 1.85f, -0.615f, false, 0.15f),
        new Hint(FoodPlace.Butcher, "Grandpa's house/Basement/Torture room/Furniture/Table_Butcher", -1.085f, 1.85f, -0.615f, false, 0.15f),
        new Hint(FoodPlace.Butcher, "Grandpa's house/Basement/Torture room/Furniture/Block_Butcher", -0.041f, 1.06f, 0.001f, false, 0.15f),
        new Hint(FoodPlace.Butcher, "Grandpa's house/Basement/Torture room/Furniture/Barrel#1", 0f, 1.7f, 0f, false, 0.15f),
        new Hint(FoodPlace.Boiler, "Grandpa's house/Basement/Boiler room/Furniture/Workbench", -1.52f, 2.21f, -0.6f, false, 0.15f),
        new Hint(FoodPlace.Boiler, "Grandpa's house/Basement/Boiler room/Furniture/Shelving_3m", 0f, 1.1f, 0f, false, 0.15f),
        new Hint(FoodPlace.Boiler, "Grandpa's house/Basement/Boiler room/Furniture/Shelving_3m#1", 0f, 1.1f, 0f, false, 0.15f),
        new Hint(FoodPlace.GardenBed, "Grandpa's house/Exterior/Yard/Garden/Garden_Bed#3", 0.3f, 0.4f, -2.6f),
        new Hint(FoodPlace.GardenBed, "Grandpa's house/Exterior/Yard/Garden/Garden_Bed#3", 0.3f, 0.4f, -0.9f),
        new Hint(FoodPlace.GardenBed, "Grandpa's house/Exterior/Yard/Garden/Garden_Bed#3", 0.3f, 0.4f, 0.8f),
        new Hint(FoodPlace.GardenBed, "Grandpa's house/Exterior/Yard/Garden/Garden_Bed#3", 0.3f, 0.4f, 2.5f),
        new Hint(FoodPlace.Garden, "Grandpa's house/Exterior/Yard/Shed/Shed_Garden", 2.5f, 0.12f, 0.7f),
        new Hint(FoodPlace.Garden, "Grandpa's house/Exterior/Yard/Shed/Shed_Garden", -2.15f, 1.84f, 1.87f, false, 0.15f),
        new Hint(FoodPlace.Garden, "Grandpa's house/Exterior/Yard/Garden/Wheelbarrow", 0.047f, 0.98f, 0.001f, false, 0.15f),
        new Hint(FoodPlace.Yard, "Grandpa's house/Exterior/Yard/Yard_Ground", 15.5f, -1f, 34.2f, false, 0.15f),
        new Hint(FoodPlace.Yard, "Grandpa's house/Exterior/Yard/Yard_Ground", 16.3f, -1f, 36.6f, false, 0.15f),
        new Hint(FoodPlace.Yard, "Grandpa's house/Exterior/Porch_Front", 13.2f, 0f, -1.2f, false, 0.15f),
        new Hint(FoodPlace.Yard, "Grandpa's house/Exterior/Porch_Front", 18.3f, 0f, -2.45f, false, 0.15f),
        new Hint(FoodPlace.Yard, "Grandpa's house/Exterior/Bench_Garden", 0f, 1f, -0.56f, true, 0.15f),
        new Hint(FoodPlace.Yard, "Grandpa's house/Exterior/Stoop_Back", 5.4f, 0f, 33.45f, false, 0.15f),
        new Hint(FoodPlace.Yard, "Grandpa's house/Exterior/Yard/Chopping_Block", 0f, 0.86f, 0f, false, 0.15f),
        new Hint(FoodPlace.Yard, "Grandpa's house/Exterior/Yard/Well", 1.099f, 1.4f, -0.4f, false, 0.15f),
        new Hint(FoodPlace.Living, "Grandpa's house/Ground floor/Living room/Furniture/Sofa", -1.607f, 1f, -0.561f),
        new Hint(FoodPlace.Living, "Grandpa's house/Ground floor/Living room/Room_G_Living", 4.37f, 0f, 1.37f, false, 0.3f),
        new Hint(FoodPlace.Living, "Grandpa's house/Ground floor/Living room/Room_G_Living", 4.37f, 0f, 14.37f, false, 0.3f),
        new Hint(FoodPlace.Dining, "Grandpa's house/Ground floor/Dining room/Room_G_Dining", 2.8f, 0f, 17.37f, false, 0.3f),
        new Hint(FoodPlace.Dining, "Grandpa's house/Ground floor/Dining room/Room_G_Dining", 5.8f, 0f, 6.37f, false, 0.3f),
        new Hint(FoodPlace.Dining, "Grandpa's house/Ground floor/Dining room/Room_G_Dining", 8.8f, 0f, 12.37f, false, 0.3f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Ground floor/Hall/Room_G_Hall", 6.49f, 0f, 3.49f, false, 0.3f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Ground floor/Hall/Room_G_Hall", 1.49f, 0f, 2.49f, false, 0.3f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Ground floor/Vestibule/Room_G_Vestibule", 4.49f, 0f, 2.474f, false, 0.3f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Ground floor/Mudroom/Room_G_Mudroom", 1.37f, 0f, 3.8f, false, 0.3f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Upper floor/Upper hall/Room_U_Hall", 4.5f, 0f, 17.123f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Upper floor/Upper hall/Room_U_Hall", 7.096f, 0f, 2.5f),
        new Hint(FoodPlace.Bedroom, "Grandpa's house/Upper floor/Bedroom/Furniture/Dresser", -0.41f, 2f, -0.265f),
        new Hint(FoodPlace.Bedroom, "Grandpa's house/Upper floor/Bedroom/Room_U_Bedroom", 6.37f, 0f, 1.37f, false, 0.3f),
        new Hint(FoodPlace.Bedroom, "Grandpa's house/Upper floor/Bedroom/Room_U_Bedroom", 9.37f, 0f, 10.37f, false, 0.3f),
        new Hint(FoodPlace.Bathroom, "Grandpa's house/Upper floor/Bathroom/Room_U_Bathroom", 7.37f, 0f, 1.8f, false, 0.3f),
        new Hint(FoodPlace.Bathroom, "Grandpa's house/Upper floor/Bathroom/Room_U_Bathroom", 4.37f, 0f, 3.8f, false, 0.3f),
        new Hint(FoodPlace.Study, "Grandpa's house/Upper floor/Library/Room_U_Library", 11.8f, 0f, 7.8f, false, 0.3f),
        new Hint(FoodPlace.Study, "Grandpa's house/Upper floor/Library/Room_U_Library", 17.8f, 0f, 3.8f, false, 0.3f),
        new Hint(FoodPlace.Study, "Grandpa's house/Upper floor/Library/Room_U_Library", 2.24f, 0f, 3.85f),
        new Hint(FoodPlace.Stash, "Grandpa's house/Upper floor/Wardrobe/Room_U_Wardrobe", 1.8f, 0f, 1.8f, false, 0.3f),
        new Hint(FoodPlace.Workshop, "Grandpa's house/Upper floor/Workshop/Room_U_Workshop", 7.8f, 0f, 14.37f, false, 0.3f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Basement/Passage/Furniture/Covered_Sofa", -1.155f, 1f, 0f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Basement/Passage/Furniture/Covered_Table", 0.722f, 1.85f, 0f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Basement/Cellar/Furniture/Sack_Feed#1", -0.118f, 1.06f, 0.111f),
        new Hint(FoodPlace.Boiler, "Grandpa's house/Basement/Boiler room/Furniture/Workbench", 1.65f, 1.85f, -0.275f),
        new Hint(FoodPlace.Boiler, "Grandpa's house/Basement/Boiler room/Room_B_Boiler", 7.8f, 0f, 10.8f, false, 0.3f),
        new Hint(FoodPlace.Butcher, "Grandpa's house/Basement/Torture room/Room_B_Torture", 6.8f, 0f, 7.8f, false, 0.3f),
        new Hint(FoodPlace.Butcher, "Grandpa's house/Basement/Torture room/Room_B_Torture", 1.8f, 0f, 11.8f, false, 0.3f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Tower/Basement level/Furniture/WineRack", 0f, 1.95f, 0.081f),
        new Hint(FoodPlace.Cellar, "Grandpa's house/Tower/Basement level/Room_B_Tower", 6.8f, 0f, 4.8f, false, 0.3f),
        new Hint(FoodPlace.Hall, "Grandpa's house/Tower/Ground level/Tower_Landing", 2.8f, 0f, 2.324f, false, 0.3f),
        new Hint(FoodPlace.Study, "Grandpa's house/Tower/Upper level/Tower_Platform", 2.65f, 0f, 2.65f, false, 0.3f),
        new Hint(FoodPlace.Study, "Grandpa's house/Tower/Upper level/Tower_Platform", 1.65f, 0f, 4.65f, false, 0.3f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", 43f, -1f, -7.4f, false, 0.15f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", 41f, -1f, -5.4f, false, 0.15f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", 39f, -1f, -7.4f, false, 0.15f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", 41f, -1f, -9.4f, false, 0.15f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", 42.22f, -1f, -4.44f, false, 0.15f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", 38.04f, -1f, -8.62f, false, 0.15f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", -8.6f, -1f, 35.8f, false, 0.15f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", -10.6f, -1f, 37.8f, false, 0.15f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", -12.6f, -1f, 35.8f, false, 0.15f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", -10.6f, -1f, 33.8f, false, 0.15f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", -7.64f, -1f, 37.02f, false, 0.15f),
        new Hint(FoodPlace.Orchard, "Grandpa's house/Exterior/Yard/Yard_Ground", -13.56f, -1f, 34.58f, false, 0.15f)
    };

    private static readonly Vector3[] FridgeHints =
    {
        new Vector3(0.4f, 0.56f, 0.6f), new Vector3(-0.4f, 0.56f, 0.6f), new Vector3(0.55f, 0.56f, 1.02f), new Vector3(0f, 0.56f, 1.02f),
        new Vector3(-0.55f, 0.56f, 1.02f), new Vector3(0.5f, 1.98f, 0.9f), new Vector3(0f, 1.98f, 0.9f), new Vector3(-0.5f, 1.98f, 0.9f)
    };

    private struct Measured
    {
        public bool Ok;
        public string Why;
        public Vector3 Surface;
        public float Room, Headroom, Stand, Height;
        public string Area;
        public Quaternion Facing;
        public string Support, Limit;
        public bool Grandpas;
        public Transform Owner;
    }

    public static string LastReport { get; private set; } = "";

    public static string Place(Transform gameplay, GameObject registryHolder, NavMeshQueryFilter floor)
    {
        Scene house = gameplay.gameObject.scene;
        Transform building = house.GetRootGameObjects().Select(root => root.transform)
            .FirstOrDefault(root => root.name == GrandpaHouseBuilder.RootName);
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        var definitions = Dishes.ToDictionary(dish => dish.Id, dish => Definition(dish, material));

        List<KeyValuePair<FoodPlace, Measured>> spots = MeasureSpots(house, building, floor);
        Transform spotRoot = Child(gameplay, SpotsName);
        for (int i = spotRoot.childCount - 1; i >= 0; i--) Object.DestroyImmediate(spotRoot.GetChild(i).gameObject);
        var made = new List<FoodSpot>();
        var counts = new Dictionary<FoodPlace, int>();
        foreach (KeyValuePair<FoodPlace, Measured> pair in spots.Where(pair => pair.Value.Ok))
        {
            counts[pair.Key] = counts.TryGetValue(pair.Key, out int count) ? count + 1 : 1;
            var point = new GameObject(pair.Key + " " + counts[pair.Key]).transform;
            point.SetParent(spotRoot, false);
            point.SetPositionAndRotation(pair.Value.Surface, Turned(pair.Key, counts[pair.Key], pair.Value.Facing));
            var spot = point.gameObject.AddComponent<FoodSpot>();
            var spotData = new SerializedObject(spot);
            spotData.FindProperty("place").intValue = (int)pair.Key;
            spotData.FindProperty("room").floatValue = pair.Value.Room;
            spotData.FindProperty("headroom").floatValue = pair.Value.Headroom;
            spotData.FindProperty("grandpas").boolValue = pair.Value.Grandpas;
            spotData.FindProperty("area").stringValue = pair.Value.Area;
            spotData.FindProperty("height").floatValue = pair.Value.Height;
            spotData.ApplyModifiedPropertiesWithoutUndo();
            made.Add(spot);
        }

        Transform root = Child(gameplay, RootName);
        var wanted = new List<KeyValuePair<string, Dish>>();
        var tiers = new Dictionary<string, int>();
        int extras = 0;
        foreach (Dish dish in Dishes)
            for (int copy = 1; copy <= dish.Count; copy++)
            {
                string label = dish.Count == 1 ? dish.English : dish.English + " " + copy;
                wanted.Add(new KeyValuePair<string, Dish>(label, dish));
                tiers[label] = copy <= dish.Copies ? 1 : ExtraTierFirst + extras++ % ExtraTiers;
            }
        var names = new HashSet<string>(wanted.Select(pair => pair.Key));
        for (int i = root.childCount - 1; i >= 0; i--)
            if (!names.Contains(root.GetChild(i).name)) Object.DestroyImmediate(root.GetChild(i).gameObject);

        var placed = new List<GrandpaFood>();
        var taken = new HashSet<FoodSpot>();
        foreach (KeyValuePair<string, Dish> pair in wanted)
        {
            FoodDefinition definition = definitions[pair.Value.Id];
            Transform item = root.Find(pair.Key);
            if (item == null)
            {
                item = new GameObject(pair.Key).transform;
                item.SetParent(root, false);
            }
            var food = item.GetComponent<GrandpaFood>();
            if (food == null) food = item.gameObject.AddComponent<GrandpaFood>();
            Assemble(food, definition, pair.Value);
            var foodData = new SerializedObject(food);
            foodData.FindProperty("fromPigs").intValue = tiers[pair.Key];
            foodData.ApplyModifiedPropertiesWithoutUndo();
            placed.Add(food);
        }

        foreach (GrandpaFood food in placed.Where(food => food.FromPigs <= 1).OrderBy(food => made.Count(spot => Suits(spot, food.Definition))))
        {
            FoodSpot preview = made.FirstOrDefault(spot => !taken.Contains(spot) && Suits(spot, food.Definition));
            if (preview != null)
            {
                taken.Add(preview);
                food.transform.SetPositionAndRotation(preview.transform.position, preview.transform.rotation);
            }
            else food.transform.SetPositionAndRotation(root.position, Quaternion.identity);
        }
        foreach (GrandpaFood food in placed.Where(food => food.FromPigs > 1)) food.transform.SetPositionAndRotation(root.position, Quaternion.identity);

        var registry = registryHolder.GetComponent<HouseFood>();
        if (registry == null) registry = registryHolder.AddComponent<HouseFood>();
        var registryData = new SerializedObject(registry);
        SetArray(registryData.FindProperty("items"), placed.Cast<Object>().ToArray());
        SetArray(registryData.FindProperty("spots"), made.Cast<Object>().ToArray());
        registryData.ApplyModifiedPropertiesWithoutUndo();
        string traps = PlaceTraps(gameplay, registryHolder);
        AssetDatabase.SaveAssets();

        var report = new StringBuilder();
        foreach (KeyValuePair<FoodPlace, Measured> pair in spots)
        {
            Measured spot = pair.Value;
            report.AppendLine((spot.Ok ? "ok  " : "NO  ") + pair.Key + (spot.Grandpas ? " grandpa's" : "") + " in " + spot.Area + " " + spot.Surface.ToString("F2") +
                " height " + spot.Height.ToString("F2") +
                " room " + spot.Room.ToString("F2") +
                " head " + spot.Headroom.ToString("F2") + " stand " + spot.Stand.ToString("F2") + " on " + spot.Support +
                " limit " + spot.Limit + (spot.Ok ? "" : " - " + spot.Why));
        }
        LastReport = report.ToString();
        Debug.Log("Food spots:\n" + LastReport);
        int rejected = spots.Count(pair => !pair.Value.Ok);
        int extra = placed.Count(food => food.FromPigs > 1);
        return placed.Count + " food items (" + extra + " only for bigger groups), " + made.Count + " food spots (" +
            made.Count(spot => spot.Grandpas) + " Grandpa's)" + (rejected == 0 ? "" : " (" + rejected + " candidate spots rejected)") + ", " + traps;
    }

    private static string PlaceTraps(Transform gameplay, GameObject registryHolder)
    {
        Transform root = Child(gameplay, TrapsName);
        var slots = new List<HouseTrap>();
        var names = new HashSet<string>();
        foreach (Trap trap in Traps)
        {
            int copies = Dishes.Where(dish => dish.Spill == trap.Kind).Sum(dish => dish.Copies);
            GameObject prefab = copies > 0 ? TrapPrefab(trap) : null;
            if (prefab == null) continue;
            for (int copy = 1; copy <= copies; copy++)
            {
                string label = trap.Label + " " + copy;
                names.Add(label);
                Transform slot = root.Find(label);
                if (slot != null && PrefabUtility.GetCorrespondingObjectFromSource(slot.gameObject) != prefab)
                {
                    Object.DestroyImmediate(slot.gameObject);
                    slot = null;
                }
                if (slot == null)
                {
                    slot = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, root)).transform;
                    slot.name = label;
                }
                slot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                slots.Add(slot.GetComponent<HouseTrap>());
            }
        }
        for (int i = root.childCount - 1; i >= 0; i--)
            if (!names.Contains(root.GetChild(i).name)) Object.DestroyImmediate(root.GetChild(i).gameObject);

        var registry = registryHolder.GetComponent<HouseTraps>();
        if (registry == null) registry = registryHolder.AddComponent<HouseTraps>();
        var data = new SerializedObject(registry);
        SetArray(data.FindProperty("slots"), slots.Cast<Object>().ToArray());
        data.ApplyModifiedPropertiesWithoutUndo();
        return slots.Count + " trap slots";
    }

    private static GameObject TrapPrefab(Trap trap)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(GrandpaFoodModels.PrefabFolder + "/Food_Spill_" + trap.Id + ".prefab");
        if (model == null)
        {
            Debug.LogWarning("No model Food_Spill_" + trap.Id + ": run Svinki/Grandpa's Fridge/Import food models first.");
            return null;
        }
        SvinkiAssetPaths.EnsureFolder(TrapFolder);
        var root = new GameObject("HouseTrap_" + trap.Id);
        try
        {
            var spill = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            spill.name = SpillName;
            spill.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (Collider solid in spill.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(solid);
            if (!trap.Shadows)
                foreach (Renderer part in spill.GetComponentsInChildren<Renderer>(true))
                    part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spill.SetActive(false);
            AudioSource voice = Source(root.transform, AudioName, "Props", 2f, 28f, 130);
            var view = root.AddComponent<HouseTrap>();
            var data = new SerializedObject(view);
            data.FindProperty("kind").enumValueIndex = (int)trap.Kind;
            data.FindProperty("radius").floatValue = SpillRadius;
            data.FindProperty("shape").objectReferenceValue = spill.transform;
            data.FindProperty("voice").objectReferenceValue = voice;
            data.FindProperty("laid").objectReferenceValue = TrapSound(trap.Laid);
            data.FindProperty("slipped").objectReferenceValue = TrapSound(trap.Slipped);
            data.FindProperty("thud").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SoundEffect>(ThudPath);
            data.FindProperty("thudDelay").floatValue = trap.Thud;
            data.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(root, TrapFolder + "/HouseTrap_" + trap.Id + ".prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static SoundEffect TrapSound(string name)
    {
        var sound = AssetDatabase.LoadAssetAtPath<SoundEffect>(TrapSoundFolder + "/" + name + ".asset");
        if (sound == null) Debug.LogWarning("No sound " + TrapSoundFolder + "/" + name + ".asset");
        return sound;
    }

    private static bool Suits(FoodSpot spot, FoodDefinition definition) =>
        (spot.Place & definition.Places) != 0 && spot.Fits(definition.Radius, definition.Height);

    private static Quaternion Turned(FoodPlace place, int number, Quaternion facing) =>
        place == FoodPlace.GardenBed ? facing * Quaternion.Euler(0f, number * BedTurnStep, 0f) : facing;

    private static void Assemble(GrandpaFood food, FoodDefinition definition, Dish dish)
    {
        Transform item = food.transform;
        Transform view = item.Find(ViewName);
        if (view == null)
        {
            view = new GameObject(ViewName).transform;
            view.SetParent(item, false);
        }
        view.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        view.localScale = Vector3.one;
        for (int i = view.childCount - 1; i >= 0; i--) Object.DestroyImmediate(view.GetChild(i).gameObject);
        var pickup = view.GetComponent<BoxCollider>();
        if (pickup == null) pickup = view.gameObject.AddComponent<BoxCollider>();

        int count = definition.StageCount;
        var models = new GameObject[count];
        var bounds = new Bounds[count];
        bool needsStandIn = false;
        for (int stage = 0; stage < count; stage++)
        {
            GameObject model = definition.Model(stage);
            if (model == null)
            {
                needsStandIn = true;
                Vector3 size = GrandpaFood.StandInSize(definition, stage);
                float height = definition.Shape == PrimitiveType.Cylinder || definition.Shape == PrimitiveType.Capsule ? size.y * 2f : size.y;
                bounds[stage] = new Bounds(Vector3.up * height * 0.5f, new Vector3(size.x, height, size.z));
                continue;
            }
            models[stage] = Piece(model, view, "Stage " + (stage + 1), stage == 0);
            bounds[stage] = ModelBounds(model);
        }
        Material tint = needsStandIn || definition.Leftover == null ? StandInMaterial(dish, definition) : null;
        GameObject standIn = null;
        if (needsStandIn)
        {
            standIn = Primitive(definition, view, "Stand-in", tint);
            GrandpaFood.Fit(standIn.transform, definition, GrandpaFood.StandInSize(definition, 0));
            standIn.SetActive(models[0] == null);
        }
        GameObject leftover;
        if (definition.Leftover != null) leftover = Piece(definition.Leftover, view, "Leftover", false);
        else
        {
            leftover = Primitive(definition, view, "Leftover", tint);
            GrandpaFood.Fit(leftover.transform, definition, Vector3.Scale(definition.Size, CrumbShare));
            leftover.SetActive(false);
        }
        pickup.center = bounds[0].center;
        pickup.size = bounds[0].size;
        SpringCarry carry = Spring(item, pickup, definition, dish.Weight);
        Voice(view);

        var data = new SerializedObject(food);
        data.FindProperty("definition").objectReferenceValue = definition;
        data.FindProperty("view").objectReferenceValue = view;
        data.FindProperty("pickup").objectReferenceValue = pickup;
        SerializedProperty stageList = data.FindProperty("stageModels");
        stageList.arraySize = count;
        for (int i = 0; i < count; i++) stageList.GetArrayElementAtIndex(i).objectReferenceValue = models[i];
        SerializedProperty boundsList = data.FindProperty("stageBounds");
        boundsList.arraySize = count;
        for (int i = 0; i < count; i++) boundsList.GetArrayElementAtIndex(i).boundsValue = bounds[i];
        data.FindProperty("standIn").objectReferenceValue = standIn;
        data.FindProperty("leftover").objectReferenceValue = leftover;
        data.FindProperty("carry").objectReferenceValue = carry;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Svinki/Grandpa's Fridge/Food sounds")]
    public static void SoundsMenu() => Debug.Log(Sounds());

    public static string Sounds()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        foreach (Dish dish in Dishes)
        {
            var definition = AssetDatabase.LoadAssetAtPath<FoodDefinition>(DefinitionFolder + "/" + dish.Id + ".asset");
            if (definition == null) continue;
            var data = new SerializedObject(definition);
            data.FindProperty("texture").enumValueIndex = (int)dish.Texture;
            data.FindProperty("spill").enumValueIndex = (int)dish.Spill;
            if (data.ApplyModifiedPropertiesWithoutUndo()) EditorUtility.SetDirty(definition);
        }
        AssetDatabase.SaveAssets();

        string scenePath = SvinkiAssetPaths.GrandpaHouseScene;
        Scene house = SceneManager.GetSceneByPath(scenePath);
        bool opened = !house.IsValid() || !house.isLoaded;
        if (opened) house = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        else if (house.isDirty) throw new InvalidOperationException("Save or discard the house changes first.");
        try
        {
            int voiced = 0;
            foreach (GrandpaFood food in house.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GrandpaFood>(true)))
            {
                var view = new SerializedObject(food).FindProperty("view").objectReferenceValue as Transform;
                if (view == null) continue;
                Voice(view);
                voiced++;
            }
            EditorSceneManager.MarkSceneDirty(house);
            EditorSceneManager.SaveScene(house);
            return "Food sounds: " + voiced + " dishes can be heard.";
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(house, true);
        }
    }

    private static void Voice(Transform view)
    {
        for (int i = view.childCount - 1; i >= 0; i--)
            if (view.GetChild(i).GetComponent<FoodAudio>() != null) Object.DestroyImmediate(view.GetChild(i).gameObject);
        GameObject prefab = AudioPrefab();
        if (prefab == null) return;
        var voice = (GameObject)PrefabUtility.InstantiatePrefab(prefab, view);
        voice.name = AudioName;
        voice.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    private static GameObject AudioPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
        if (prefab != null)
        {
            if (prefab.TryGetComponent(out FoodAudio existing) && Mouths(existing)) PrefabUtility.SavePrefabAsset(prefab);
            return prefab;
        }
        var root = new GameObject("FoodAudio");
        try
        {
            AudioSource mouth = Source(root.transform, "Mouth", "Player", 1.5f, 18f, 150);
            AudioSource scrape = Source(root.transform, "Scrape", "Props", 2f, 25f, 140);
            scrape.loop = true;
            var audio = root.AddComponent<FoodAudio>();
            var data = new SerializedObject(audio);
            data.FindProperty("mouth").objectReferenceValue = mouth;
            data.FindProperty("scrape").objectReferenceValue = scrape;
            data.FindProperty("scrapeLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ScrapeLoopPath);
            data.ApplyModifiedPropertiesWithoutUndo();
            Mouths(audio);
            return PrefabUtility.SaveAsPrefabAsset(root, AudioPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static bool Mouths(FoodAudio audio)
    {
        var data = new SerializedObject(audio);
        data.FindProperty("crunchy.bite").objectReferenceValue = Sound("Food_Bite_Crunchy");
        data.FindProperty("crunchy.chew").objectReferenceValue = Sound("Food_Chew_Crunchy");
        data.FindProperty("soft.bite").objectReferenceValue = Sound("Food_Bite_Soft");
        data.FindProperty("soft.chew").objectReferenceValue = Sound("Food_Chew_Soft");
        data.FindProperty("drink.bite").objectReferenceValue = Sound("Food_Drink_Gulp");
        data.FindProperty("drink.chew").objectReferenceValue = Sound("Food_Drink_Gulp");
        return data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static AudioSource Source(Transform parent, string label, string group, float near, float far, int priority)
    {
        var holder = new GameObject(label);
        holder.transform.SetParent(parent, false);
        var source = holder.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = near;
        source.maxDistance = far;
        source.dopplerLevel = 0f;
        source.priority = priority;
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        source.outputAudioMixerGroup = mixer != null ? mixer.FindMatchingGroups(group).FirstOrDefault(match => match.name == group) : null;
        if (source.outputAudioMixerGroup == null) Debug.LogWarning("Mixer group " + group + " not found: " + label + " plays unmixed.");
        return source;
    }

    private static SoundEffect Sound(string name)
    {
        var sound = AssetDatabase.LoadAssetAtPath<SoundEffect>(SoundFolder + "/" + name + ".asset");
        if (sound == null) Debug.LogWarning("No sound " + SoundFolder + "/" + name + ".asset");
        return sound;
    }

    private static SpringCarry Spring(Transform item, BoxCollider pickup, FoodDefinition definition, float weight)
    {
        var carry = item.GetComponent<SpringCarry>();
        var body = item.GetComponent<Rigidbody>();
        if (body == null) body = item.gameObject.AddComponent<Rigidbody>();
        Vector3 size = pickup.size;
        body.mass = definition.Heavy
            ? Mathf.Max(1f, weight)
            : Mathf.Clamp(size.x * size.y * size.z * SmallDensity, SmallMass.x, SmallMass.y);
        body.isKinematic = true;
        body.useGravity = true;
        body.interpolation = RigidbodyInterpolation.None;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        body.linearDamping = CarryLinearDamping;
        body.angularDamping = CarryAngularDamping;
        body.maxDepenetrationVelocity = CarryDepenetration;
        if (carry == null) carry = item.gameObject.AddComponent<SpringCarry>();
        var data = new SerializedObject(carry);
        data.FindProperty("body").objectReferenceValue = body;
        SerializedProperty shapes = data.FindProperty("shapes");
        shapes.arraySize = 1;
        shapes.GetArrayElementAtIndex(0).objectReferenceValue = pickup;
        data.FindProperty("kind").enumValueIndex = (int)(definition.Heavy ? CarryKind.BigDish : CarryKind.Light);
        data.FindProperty("loudness").floatValue = definition.Heavy ? 1f : SmallLoudness;
        data.ApplyModifiedPropertiesWithoutUndo();
        return carry;
    }

    [MenuItem("Svinki/Grandpa's Fridge/Food springs")]
    public static void SpringsMenu() => Debug.Log(Springs());

    public static string Springs()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        string scenePath = SvinkiAssetPaths.GrandpaHouseScene;
        Scene house = SceneManager.GetSceneByPath(scenePath);
        bool opened = !house.IsValid() || !house.isLoaded;
        if (opened) house = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        else if (house.isDirty) throw new InvalidOperationException("Save or discard the house changes first.");
        try
        {
            int hung = 0;
            foreach (GrandpaFood food in house.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GrandpaFood>(true)))
            {
                var data = new SerializedObject(food);
                var definition = data.FindProperty("definition").objectReferenceValue as FoodDefinition;
                var pickup = data.FindProperty("pickup").objectReferenceValue as BoxCollider;
                if (definition == null || pickup == null) continue;
                var body = food.GetComponent<Rigidbody>();
                data.FindProperty("carry").objectReferenceValue = Spring(food.transform, pickup, definition, body != null ? body.mass : 0f);
                data.ApplyModifiedPropertiesWithoutUndo();
                hung++;
            }
            EditorSceneManager.MarkSceneDirty(house);
            EditorSceneManager.SaveScene(house);
            return "Food springs: " + hung + " dishes hang on the beam.";
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(house, true);
        }
    }

    private static GameObject Piece(GameObject prefab, Transform view, string label, bool shown)
    {
        var piece = (GameObject)PrefabUtility.InstantiatePrefab(prefab, view);
        piece.name = label;
        piece.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (Collider solid in piece.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(solid);
        piece.SetActive(shown);
        return piece;
    }

    private static GameObject Primitive(FoodDefinition definition, Transform view, string label, Material material)
    {
        GameObject piece = GameObject.CreatePrimitive(definition.Shape);
        piece.name = label;
        Object.DestroyImmediate(piece.GetComponent<Collider>());
        SceneManager.MoveGameObjectToScene(piece, view.gameObject.scene);
        piece.transform.SetParent(view, false);
        piece.GetComponent<Renderer>().sharedMaterial = material;
        return piece;
    }

    private static Material StandInMaterial(Dish dish, FoodDefinition definition)
    {
        SvinkiAssetPaths.EnsureFolder(StandInFolder);
        string path = StandInFolder + "/M_StandIn_" + dish.Id + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Material source = definition.Material != null ? definition.Material : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material = new Material(source) { name = "M_StandIn_" + dish.Id };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", dish.Colour);
        material.SetColor("_Color", dish.Colour);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Bounds ModelBounds(GameObject model)
    {
        Matrix4x4 toModel = model.transform.worldToLocalMatrix;
        Bounds all = new Bounds(Vector3.zero, Vector3.zero);
        bool any = false;
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds mesh = filter.sharedMesh.bounds;
            Matrix4x4 toRoot = toModel * filter.transform.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = toRoot.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents,
                    new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f)));
                if (any) all.Encapsulate(point);
                else all = new Bounds(point, Vector3.zero);
                any = true;
            }
        }
        return any ? all : new Bounds(Vector3.up * 0.1f, Vector3.one * 0.2f);
    }

    private static Transform Child(Transform parent, string name)
    {
        Transform found = parent.Find(name);
        if (found != null) return found;
        found = new GameObject(name).transform;
        found.SetParent(parent, false);
        return found;
    }

    private static void SetArray(SerializedProperty property, Object[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static FoodDefinition Definition(Dish dish, Material material)
    {
        SvinkiAssetPaths.EnsureFolder(DefinitionFolder);
        string path = DefinitionFolder + "/" + dish.Id + ".asset";
        var definition = AssetDatabase.LoadAssetAtPath<FoodDefinition>(path);
        bool fresh = definition == null;
        if (fresh)
        {
            definition = ScriptableObject.CreateInstance<FoodDefinition>();
            AssetDatabase.CreateAsset(definition, path);
        }
        var models = new List<GameObject>();
        while (true)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(GrandpaFoodModels.PrefabFolder + "/Food_" + dish.Model + "_S" + models.Count + ".prefab");
            if (model == null) break;
            models.Add(model);
        }
        var leftover = AssetDatabase.LoadAssetAtPath<GameObject>(GrandpaFoodModels.PrefabFolder + "/Food_" + dish.Model + "_Left.prefab");
        int stageCount = models.Count > 0 ? models.Count : dish.Stages;

        var data = new SerializedObject(definition);
        data.FindProperty("englishName").stringValue = dish.English;
        data.FindProperty("russianName").stringValue = dish.Russian;
        data.FindProperty("shape").enumValueIndex = (int)dish.Shape;
        data.FindProperty("size").vector3Value = dish.Size;
        data.FindProperty("colour").colorValue = dish.Colour;
        data.FindProperty("material").objectReferenceValue = material;
        data.FindProperty("heavy").boolValue = dish.Heavy;
        data.FindProperty("places").intValue = (int)dish.Places;
        data.FindProperty("texture").enumValueIndex = (int)dish.Texture;
        data.FindProperty("spill").enumValueIndex = (int)dish.Spill;
        data.FindProperty("grandpaSnack").boolValue = dish.Snack;
        data.FindProperty("leftover").objectReferenceValue = leftover;
        SerializedProperty stages = data.FindProperty("stages");
        stages.arraySize = stageCount;
        for (int i = 0; i < stageCount; i++)
        {
            SerializedProperty stage = stages.GetArrayElementAtIndex(i);
            stage.FindPropertyRelative("model").objectReferenceValue = i < models.Count ? models[i] : null;
            stage.FindPropertyRelative("seconds").floatValue = dish.Seconds / stageCount;
            stage.FindPropertyRelative("satiety").floatValue = dish.Satiety / stageCount;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(definition);
        return definition;
    }

    public static string[] ProbeRows(Vector3[] points, FoodPlace[] places, float[] lifts, bool[] grandpas)
    {
        Scene house = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
            .FirstOrDefault(scene => scene.isLoaded && scene.GetRootGameObjects().Any(root => root.name == GrandpaHouseBuilder.RootName));
        if (!house.IsValid()) return new[] { "NO house scene is not open" };
        int agent = -1;
        for (int i = 0; i < NavMesh.GetSettingsCount(); i++)
        {
            int id = NavMesh.GetSettingsByIndex(i).agentTypeID;
            if (NavMesh.GetSettingsNameFromID(id) == GrandpaTuning.AgentTypeName) agent = id;
        }
        var floor = new NavMeshQueryFilter { agentTypeID = agent, areaMask = NavMesh.AllAreas };
        var hints = new List<KeyValuePair<FoodPlace, Hint>>();
        for (int i = 0; i < points.Length; i++)
            hints.Add(new KeyValuePair<FoodPlace, Hint>(places[i],
                new Hint(places[i], null, points[i].x, points[i].y, points[i].z, grandpas[i], lifts[i])));
        List<KeyValuePair<FoodPlace, Measured>> measured = Measure(house, floor, hints);
        var rows = new string[measured.Count];
        for (int i = 0; i < measured.Count; i++)
        {
            Measured spot = measured[i].Value;
            if (!spot.Ok || spot.Owner == null)
            {
                rows[i] = "NO " + spot.Why + " on " + spot.Support + " at " + spot.Surface.ToString("F2");
                continue;
            }
            Vector3 local = spot.Owner.InverseTransformPoint(spot.Surface);
            rows[i] = "new Hint(FoodPlace." + places[i] + ", \"" + AnchorPath(spot.Owner) + "\", " + Number(local.x) + ", " + Number(local.y) + ", " +
                Number(local.z) + (grandpas[i] ? ", true" : "") + (Mathf.Approximately(lifts[i], ProbeLift) ? "" : (grandpas[i] ? "" : ", false") + ", " +
                Number(lifts[i])) + ")" + " | room " + spot.Room.ToString("F2") + " head " + spot.Headroom.ToString("F2") + " at " +
                spot.Surface.ToString("F2");
        }
        return rows;
    }

    private static string Number(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "f";

    private static List<KeyValuePair<FoodPlace, Measured>> MeasureSpots(Scene house, Transform building, NavMeshQueryFilter floor)
    {
        var hints = new List<KeyValuePair<FoodPlace, Hint>>();
        var lost = new List<Hint>();
        foreach (Hint hint in Hints)
        {
            if (hint.Anchor == null)
            {
                hints.Add(new KeyValuePair<FoodPlace, Hint>(hint.Place, hint));
                continue;
            }
            Transform anchor = Anchor(house, hint.Anchor);
            if (anchor == null) lost.Add(hint);
            else hints.Add(new KeyValuePair<FoodPlace, Hint>(hint.Place, hint.At(anchor.TransformPoint(hint.Point))));
        }
        Transform fridge = building == null ? null : building.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(part => part.name == FridgeName && PrefabUtility.IsOutermostPrefabInstanceRoot(part.gameObject));
        if (fridge != null)
            foreach (Vector3 local in FridgeHints)
            {
                Vector3 world = fridge.TransformPoint(local);
                hints.Add(new KeyValuePair<FoodPlace, Hint>(FoodPlace.Fridge, new Hint(FoodPlace.Fridge, world.x, world.y, world.z, FridgeLift)));
            }

        return Measure(house, floor, hints, lost);
    }

    private static List<KeyValuePair<FoodPlace, Measured>> Measure(Scene house, NavMeshQueryFilter floor, List<KeyValuePair<FoodPlace, Hint>> hints,
        List<Hint> lost = null)
    {
        Renderer[] renderers = house.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Renderer>(false))
            .Where(part => part.enabled && part.bounds.size.x < WideShell && part.bounds.size.z < WideShell && part.GetComponentInParent<GrandpaBrain>() == null &&
                part.GetComponentInParent<GrandpaFood>() == null)
            .ToArray();
        HouseDoor[] doors = house.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HouseDoor>(true)).ToArray();
        Physics.SyncTransforms();
        var measured = hints.Select(pair => new KeyValuePair<FoodPlace, Measured>(pair.Key, Shape(house, pair.Value, renderers))).ToList();
        foreach (Hint hint in lost ?? new List<Hint>())
            measured.Add(new KeyValuePair<FoodPlace, Measured>(hint.Place, Fail(new Measured { Support = "-", Limit = "-", Grandpas = hint.Grandpas },
                "anchor " + hint.Anchor + " is missing")));

        var turned = doors.Select(door => new KeyValuePair<Transform, Quaternion>(door.transform, door.transform.localRotation)).ToList();
        foreach (HouseDoor door in doors) door.Turn(1f);
        Physics.SyncTransforms();
        try
        {
            for (int i = 0; i < measured.Count; i++)
            {
                Measured spot = measured[i].Value;
                if (spot.Ok) Reach(house, floor, ref spot);
                measured[i] = new KeyValuePair<FoodPlace, Measured>(measured[i].Key, spot);
            }
        }
        finally
        {
            foreach (KeyValuePair<Transform, Quaternion> pair in turned) pair.Key.localRotation = pair.Value;
            Physics.SyncTransforms();
        }
        return measured;
    }

    public static Transform Anchor(Scene house, string path)
    {
        string[] steps = path.Split('/');
        Transform at = null;
        for (int i = 0; i < steps.Length; i++)
        {
            string name = steps[i];
            int wanted = 0;
            int mark = name.LastIndexOf('#');
            if (mark > 0 && int.TryParse(name.Substring(mark + 1), out int number))
            {
                wanted = number;
                name = name.Substring(0, mark);
            }
            IEnumerable<Transform> children = at == null
                ? house.GetRootGameObjects().Select(root => root.transform)
                : at.Cast<Transform>();
            at = children.Where(child => child.name == name).Skip(wanted).FirstOrDefault();
            if (at == null) return null;
        }
        return at;
    }

    public static string AnchorPath(Transform target)
    {
        var steps = new List<string>();
        for (Transform at = target; at != null; at = at.parent)
        {
            IEnumerable<Transform> siblings = at.parent == null
                ? at.gameObject.scene.GetRootGameObjects().Select(root => root.transform)
                : at.parent.Cast<Transform>();
            int before = siblings.TakeWhile(sibling => sibling != at).Count(sibling => sibling.name == at.name);
            steps.Insert(0, before == 0 ? at.name : at.name + "#" + before);
        }
        return string.Join("/", steps);
    }

    private static bool Mine(Collider collider, Scene house) =>
        collider != null && !collider.isTrigger && collider.gameObject.scene == house && collider.GetComponentInParent<GrandpaBrain>() == null &&
        collider.GetComponentInParent<GrandpaFood>() == null;

    private static bool Nearest(Scene house, Vector3 from, Vector3 direction, float distance, out RaycastHit nearest)
    {
        nearest = default;
        bool any = false;
        foreach (RaycastHit hit in Physics.RaycastAll(from, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!Mine(hit.collider, house) || any && hit.distance >= nearest.distance) continue;
            nearest = hit;
            any = true;
        }
        return any;
    }

    private static Measured Shape(Scene house, Hint hint, Renderer[] renderers)
    {
        var spot = new Measured { Surface = hint.Point, Support = "-", Limit = "-", Grandpas = hint.Grandpas, Area = hint.Area };
        if (!Nearest(house, hint.Point + Vector3.up * hint.Lift, Vector3.down, hint.Lift + ProbeDepth, out RaycastHit ground))
            return Fail(spot, "no surface under the point");
        spot.Surface = ground.point;
        GameObject owner = PrefabUtility.GetOutermostPrefabInstanceRoot(ground.collider.gameObject) ?? ground.collider.gameObject;
        spot.Support = owner.name;
        spot.Owner = owner.transform;
        if (ground.normal.y < 0.9f) return Fail(spot, "surface is not level");
        var thing = ground.collider.GetComponentInParent<HouseThing>();
        bool onPiece = thing != null && thing.GetComponentsInChildren<HouseThing>(true).Any(part => part.Piece && part.StandsIn(ground.collider));
        if (thing != null && (thing.Weight == HouseThingWeight.Light || onPiece)) return Fail(spot, "lies on a light loose thing");
        if (hint.Place != FoodPlace.Stash)
            foreach (Collider zone in Physics.OverlapSphere(spot.Surface + Vector3.up * 0.15f, 0.12f, Physics.AllLayers, QueryTriggerInteraction.Collide))
                if (zone.gameObject.scene == house && zone.GetComponentInParent<HidingSpot>() != null) return Fail(spot, "inside a hiding place");

        float headroom = MostHeadroom;
        if (Nearest(house, spot.Surface + Vector3.up * ColumnStart, Vector3.up, MostHeadroom, out RaycastHit ceiling))
            headroom = Mathf.Min(headroom, ceiling.distance + ColumnStart);
        var mine = new HashSet<Renderer>(owner.GetComponentsInChildren<Renderer>(true));
        if (hint.Place == FoodPlace.Stash)
            foreach (Collider zone in Physics.OverlapSphere(spot.Surface + Vector3.up * 0.15f, 0.12f, Physics.AllLayers, QueryTriggerInteraction.Collide))
            {
                HidingSpot hide = zone.gameObject.scene == house ? zone.GetComponentInParent<HidingSpot>() : null;
                if (hide != null && hide.transform.parent != null) mine.UnionWith(hide.transform.parent.GetComponentsInChildren<Renderer>(true));
            }
        foreach (Renderer part in renderers)
        {
            if (mine.Contains(part)) continue;
            Bounds box = part.bounds;
            if (box.min.y <= spot.Surface.y + ColumnStart || box.min.y >= spot.Surface.y + headroom) continue;
            if (spot.Surface.x < box.min.x || spot.Surface.x > box.max.x || spot.Surface.z < box.min.z || spot.Surface.z > box.max.z) continue;
            headroom = box.min.y - spot.Surface.y;
        }
        spot.Headroom = headroom;
        if (headroom < LeastHeadroom) return Fail(spot, "no headroom");

        float column = Mathf.Min(TallestColumn, headroom - ColumnStart * 2f);
        float room = MostRoom;
        for (float r = RoomStep; r <= MostRoom + 0.001f && r <= room; r += RoomStep)
        {
            bool edge = false;
            for (int k = 0; k < 8 && !edge; k++)
            {
                Vector3 side = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * r;
                edge = !Level(house, spot.Surface + side, spot.Surface.y);
            }
            if (edge)
            {
                room = r - RoomStep;
                spot.Limit = "edge";
                break;
            }
            Vector3 middle = spot.Surface + Vector3.up * (ColumnStart + column * 0.5f);
            Collider blocker = Physics.OverlapBox(middle, new Vector3(r, column * 0.5f, r), Quaternion.identity, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore).FirstOrDefault(other => Mine(other, house) && other != ground.collider);
            if (blocker != null)
            {
                room = r - RoomStep;
                spot.Limit = blocker.name;
                break;
            }
        }
        foreach (Renderer part in renderers)
        {
            if (mine.Contains(part)) continue;
            Bounds box = part.bounds;
            if (box.max.y <= spot.Surface.y + ColumnStart || box.min.y >= spot.Surface.y + ColumnStart + column) continue;
            float dx = Mathf.Max(box.min.x - spot.Surface.x, 0f, spot.Surface.x - box.max.x);
            float dz = Mathf.Max(box.min.z - spot.Surface.z, 0f, spot.Surface.z - box.max.z);
            float gap = Mathf.Sqrt(dx * dx + dz * dz);
            if (gap > NearRenderers || gap - RoomMargin >= room) continue;
            room = gap - RoomMargin;
            spot.Limit = part.name;
        }
        spot.Room = Mathf.Max(0f, room - RoomMargin);
        if (spot.Room < LeastRoom) return Fail(spot, "no room");
        spot.Ok = true;
        return spot;
    }

    private static bool Level(Scene house, Vector3 point, float height)
    {
        Vector3 from = point + Vector3.up * 0.1f;
        foreach (RaycastHit hit in Physics.SphereCastAll(from, SlatProbe, Vector3.down, 0.1f + FlatTolerance * 2f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore).OrderBy(hit => hit.distance))
        {
            if (!Mine(hit.collider, house)) continue;
            return hit.distance > 0f && hit.normal.y >= 0.85f && Mathf.Abs(hit.point.y - height) <= FlatTolerance;
        }
        return false;
    }

    private static void Reach(Scene house, NavMeshQueryFilter walkable, ref Measured spot)
    {
        Vector3 target = spot.Surface + Vector3.up * TargetLift;
        float height = Mathf.Min(TopLift, spot.Headroom * 0.8f);
        Vector3 top = spot.Surface + Vector3.up * height;
        float side = Mathf.Min(NominalRadius, spot.Room);
        var dish = new Bounds(spot.Surface + Vector3.up * height * 0.5f, new Vector3(side * 2f, height, side * 2f));
        float best = float.MaxValue;
        Vector3 bestStand = Vector3.zero;
        foreach (float ring in StandRings)
            for (int k = 0; k < StandAngles; k++)
            {
                Vector3 offset = Quaternion.Euler(0f, k * 360f / StandAngles, 0f) * Vector3.forward * ring;
                Vector3 above = spot.Surface + offset + Vector3.up * 0.3f;
                if (!Nearest(house, above, Vector3.down, FloorReach, out RaycastHit floor) || floor.normal.y < 0.7f) continue;
                if (floor.point.y > spot.Surface.y + 0.05f) continue;
                Vector3 feet = floor.point;
                if (!NavMesh.SamplePosition(feet, out NavMeshHit ground, FloorSearch, walkable) || Mathf.Abs(ground.position.y - feet.y) > FloorMatch) continue;
                bool crowded = Physics.OverlapCapsule(feet + Vector3.up * (PigRadius + 0.05f), feet + Vector3.up * (PigHeight - PigRadius),
                    PigRadius - 0.02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(other => Mine(other, house));
                if (crowded) continue;
                foreach (float lift in new[] { PigEye, CrouchedEye })
                {
                    Vector3 eye = feet + Vector3.up * lift;
                    float distance = Vector3.Distance(dish.ClosestPoint(eye), eye);
                    if (distance > PigReach || distance >= best || !Sees(house, eye, target) && !Sees(house, eye, top)) continue;
                    best = distance;
                    bestStand = feet;
                }
            }
        if (best == float.MaxValue)
        {
            spot.Ok = false;
            spot.Why = "a pig cannot reach it";
            return;
        }
        spot.Stand = best;
        spot.Height = spot.Surface.y - bestStand.y;
        Vector3 away = spot.Surface - bestStand;
        away.y = 0f;
        spot.Facing = away.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(away.normalized, Vector3.up) : Quaternion.identity;
    }

    private static bool Sees(Scene house, Vector3 eye, Vector3 point)
    {
        Vector3 line = point - eye;
        float distance = line.magnitude;
        return !Nearest(house, eye, line / distance, distance - 0.02f, out _);
    }

    private static Measured Fail(Measured spot, string why)
    {
        spot.Ok = false;
        spot.Why = why;
        return spot;
    }
}
