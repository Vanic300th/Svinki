using UnityEditor;
using UnityEngine;

public static class GrandpaClassSetup
{
    public const string Folder = "Assets/Resources/GrandpaPigClasses";

    private readonly struct PigClass
    {
        public readonly string Asset, Id, English, Russian, EnglishText, RussianText;
        public readonly int Rank, MaxPerTeam;
        public readonly float Speed, Footsteps, Visibility, Eating, HeavyCarry, Size;

        public PigClass(string asset, string id, string english, string russian, string englishText, string russianText,
            int rank, float speed, float footsteps, float visibility, float eating, float heavyCarry, int maxPerTeam, float size)
        {
            Asset = asset; Id = id; English = english; Russian = russian; EnglishText = englishText; RussianText = russianText;
            Rank = rank; Speed = speed; Footsteps = footsteps; Visibility = visibility; Eating = eating;
            HeavyCarry = heavyCarry; MaxPerTeam = maxPerTeam; Size = size;
        }
    }

    private static readonly PigClass[] Classes =
    {
        new PigClass("MiniPig", PigClassPreset.MiniId, "Mini pig", "Мини-пиг",
            "Fast and quiet, tires quickly.\nEats slower, can't lift heavy food. One at most.",
            "Быстрый и тихий, быстро устаёт.\nЕст дольше, тяжёлое не поднимает. Только один.",
            0, 1.05f, 0.6f, 0.7f, 0.75f, 0f, 1, 0.40f),
        new PigClass("StandardPig", PigClassPreset.DefaultId, "Pig", "Свинья",
            "Balanced.\nCarries heavy food slowly.",
            "Середина во всём.\nТяжёлое несёт медленно.",
            1, 1f, 1f, 1f, 1f, 0.6f, 0, 0.65f),
        new PigClass("Boar", PigClassPreset.BoarId, "Boar", "Кабанчик",
            "Eats fast, carries heavy food.\nSlow and loud. Two at most.",
            "Быстро ест, легко несёт тяжёлое.\nМедленный и шумный. Не больше двух.",
            2, 0.9f, 1.4f, 1.3f, 1.35f, 1f, 2, 0.80f)
    };

    [MenuItem("Svinki/Grandpa's Fridge/Build pig classes")]
    public static void BuildMenu() => Debug.Log(Build());

    public static string Build()
    {
        SvinkiAssetPaths.EnsureFolder(Folder);
        foreach (PigClass pigClass in Classes)
        {
            string path = Folder + "/" + pigClass.Asset + ".asset";
            var preset = AssetDatabase.LoadAssetAtPath<PigClassPreset>(path);
            if (preset == null)
            {
                preset = ScriptableObject.CreateInstance<PigClassPreset>();
                AssetDatabase.CreateAsset(preset, path);
            }
            var data = new SerializedObject(preset);
            data.FindProperty("id").stringValue = pigClass.Id;
            data.FindProperty("englishName").stringValue = pigClass.English;
            data.FindProperty("russianName").stringValue = pigClass.Russian;
            data.FindProperty("englishDescription").stringValue = pigClass.EnglishText;
            data.FindProperty("russianDescription").stringValue = pigClass.RussianText;
            data.FindProperty("rank").intValue = pigClass.Rank;
            data.FindProperty("movementMultiplier").floatValue = pigClass.Speed;
            data.FindProperty("footstepLoudness").floatValue = pigClass.Footsteps;
            data.FindProperty("visibility").floatValue = pigClass.Visibility;
            data.FindProperty("eatingSpeed").floatValue = pigClass.Eating;
            data.FindProperty("heavyCarrySpeed").floatValue = pigClass.HeavyCarry;
            data.FindProperty("maxPerTeam").intValue = pigClass.MaxPerTeam;
            data.FindProperty("size").floatValue = pigClass.Size;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(preset);
        }
        AssetDatabase.SaveAssets();
        return Classes.Length + " pig classes are up to date in " + Folder;
    }
}
