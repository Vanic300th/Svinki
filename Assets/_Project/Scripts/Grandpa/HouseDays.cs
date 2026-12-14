using System.Collections.Generic;
using UnityEngine;

public enum HouseDay : byte { None = 0, Insomnia = 1, BadMood = 2, Invasion = 3, Dinner = 4, Cleaning = 5, Backache = 6, WetFloors = 7, Mousetraps = 8, Ordinary = 9 }

public static class HouseDays
{
    public const string ForcedKey = "svinki.dev.houseDay";
    public const string DoubleKey = "svinki.dev.houseDayDouble";
    public const int DoubleFromPassed = 3;
    public const int WetRooms = 2;
    public const int WetPatchesPerRoom = 3;
    public const float WetRadius = 1.4f;
    public const float WetSpread = 3f;
    public const float WetPigCooldown = 2.5f;
    public const float WetGrandpaCooldown = 12f;
    public const int Mousetraps = 10;
    public const float MousetrapSpread = 4f;
    public const float MousetrapReach = 0.45f;
    public const float MousetrapPush = 1.2f;
    public const float MousetrapPushCooldown = 0.4f;
    public const float MousetrapPigSeconds = 2.5f;
    public const float MousetrapLoudness = 12f;
    public const float MousetrapRearmSeconds = 25f;
    public const int InvasionExtraPigs = 2;
    public const float InvasionQuotaShare = 0.08f;
    public const float CleaningShare = 0.35f;
    public const float CleaningLargest = 4f;
    public const float CleaningSmallest = 0.3f;
    public const float CleaningSpawnClearance = 2.5f;
    public const float MoodStartAnger = 35f;
    public const float MoodAngerFloor = 20f;
    public const float MoodAngerGain = 1.6f;

    public static readonly HouseDay[] All =
    {
        HouseDay.Insomnia, HouseDay.BadMood, HouseDay.Invasion, HouseDay.Dinner, HouseDay.Cleaning,
        HouseDay.Backache, HouseDay.WetFloors, HouseDay.Mousetraps, HouseDay.Ordinary
    };

    private static HouseDay last;

    public static int Passed { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        last = HouseDay.None;
        Passed = 0;
    }

    public static void Survived() => Passed = Mathf.Min(Passed + 1, 99);

    public static bool Double(int passed)
    {
#if UNITY_EDITOR
        if (UnityEditor.EditorPrefs.GetBool(DoubleKey, false)) return true;
#endif
        return passed >= DoubleFromPassed;
    }

    public static void Pick(int passed, out HouseDay first, out HouseDay second)
    {
        var open = new List<HouseDay>(All);
        HouseDay forced = HouseDay.None;
#if UNITY_EDITOR
        int chosen = UnityEditor.EditorPrefs.GetInt(ForcedKey, 0);
        if (chosen > 0 && chosen <= (int)HouseDay.Ordinary) forced = (HouseDay)chosen;
#endif
        if (forced != HouseDay.None) first = forced;
        else
        {
            var fresh = new List<HouseDay>(open);
            if (fresh.Count > 1) fresh.Remove(last);
            first = fresh[Random.Range(0, fresh.Count)];
        }
        last = first;
        second = HouseDay.None;
        if (first == HouseDay.Ordinary || !Double(passed)) return;
        open.Remove(first);
        open.Remove(HouseDay.Ordinary);
        if (first == HouseDay.Backache) open.Remove(HouseDay.BadMood);
        if (first == HouseDay.BadMood) open.Remove(HouseDay.Backache);
        if (open.Count > 0) second = open[Random.Range(0, open.Count)];
    }

    public static bool Retunes(HouseDay day) => day == HouseDay.Insomnia || day == HouseDay.BadMood || day == HouseDay.Backache;

    public static GrandpaTuning Tune(GrandpaTuning source, HouseDay first, HouseDay second)
    {
        if (source == null || !Retunes(first) && !Retunes(second)) return source;
        GrandpaTuning tuned = Object.Instantiate(source);
        tuned.name = source.name + " (" + first + (second != HouseDay.None ? " + " + second : "") + ")";
        Retune(tuned, first);
        Retune(tuned, second);
        return tuned;
    }

    private static void Retune(GrandpaTuning tuned, HouseDay day)
    {
        switch (day)
        {
            case HouseDay.Insomnia:
                tuned.dozeAtStartSeconds *= 3f;
                tuned.dozeSeconds *= 0.35f;
                tuned.patrolPointsBetweenDozes = new Vector2Int(Mathf.CeilToInt(tuned.patrolPointsBetweenDozes.x * 2.5f),
                    Mathf.CeilToInt(tuned.patrolPointsBetweenDozes.y * 2.5f));
                tuned.dozingHearingMultiplier = Mathf.Lerp(tuned.dozingHearingMultiplier, 1f, 0.6f);
                tuned.dozeTouchDistance *= 1.6f;
                break;
            case HouseDay.BadMood:
                tuned.chaseStaminaSeconds *= 1.5f;
                tuned.windedSeconds *= 0.6f;
                tuned.searchDuration *= 1.5f;
                tuned.pursuitForgetSeconds *= 1.5f;
                tuned.angerDecayPerSecond *= 0.35f;
                tuned.hideChecksPerSearch += 1;
                tuned.dozeSeconds *= 0.7f;
                break;
            case HouseDay.Backache:
                tuned.patrolSpeed *= 0.8f;
                tuned.investigateSpeed *= 0.8f;
                tuned.chaseSpeed *= 0.82f;
                tuned.carrySpeed *= 0.85f;
                tuned.chaseStaminaSeconds *= 0.85f;
                tuned.sweepRange *= 1.35f;
                tuned.sweepReach *= 1.35f;
                tuned.chopRange *= 1.3f;
                tuned.chopReach *= 1.3f;
                tuned.catchReach *= 1.1f;
                break;
        }
    }

    public static string Title(HouseDay day, bool russian)
    {
        switch (day)
        {
            case HouseDay.Insomnia: return russian ? "Бессонница" : "Insomnia";
            case HouseDay.BadMood: return russian ? "Плохое настроение" : "Bad mood";
            case HouseDay.Invasion: return russian ? "Нашествие" : "Invasion";
            case HouseDay.Dinner: return russian ? "Званый ужин" : "Dinner party";
            case HouseDay.Cleaning: return russian ? "Генеральная уборка" : "Spring cleaning";
            case HouseDay.Backache: return russian ? "Радикулит" : "Backache";
            case HouseDay.WetFloors: return russian ? "Помыл полы" : "Mopped floors";
            case HouseDay.Mousetraps: return russian ? "Мышеловки" : "Mousetraps";
            case HouseDay.Ordinary: return russian ? "Обычный день" : "Ordinary day";
            default: return "";
        }
    }

    public static string Hint(HouseDay day, string room, bool russian)
    {
        switch (day)
        {
            case HouseDay.Insomnia:
                return russian ? "Дед почти не спит: дремлет редко, недолго и очень чутко." : "Grandpa barely sleeps: his naps are rare, short and light.";
            case HouseDay.BadMood:
                return russian ? "Дед злится с полоборота, дольше гонится и не так быстро выдыхается."
                    : "Grandpa flares up at anything, chases longer and tires slower.";
            case HouseDay.Invasion:
                return russian ? "Еды в доме больше, но и съесть нужно больше." : "There is more food in the house, and more to eat.";
            case HouseDay.Dinner:
                string place = RoomName(room, russian);
                if (string.IsNullOrEmpty(place)) return russian ? "Почти вся еда собрана в одной комнате." : "Almost all the food is in one room.";
                return russian ? "Почти вся еда собрана в одном месте: " + place + "." : "Almost all the food is in one place: the " + place + ".";
            case HouseDay.Cleaning:
                return russian ? "Дед прибрался: часть укрытий заставлена коробками, там не спрятаться."
                    : "Grandpa tidied up: boxes fill some hiding places, you can't hide there.";
            case HouseDay.Backache:
                return russian ? "Деда скрутило: ходит медленнее, зато палкой достаёт дальше." : "Grandpa's back is bad: he is slower, but his stick reaches further.";
            case HouseDay.WetFloors:
                return russian ? "Полы мокрые: на бегу свинок заносит, и дед в погоне тоже может растянуться."
                    : "The floors are wet: running pigs slip, and Grandpa can fall flat in a chase.";
            case HouseDay.Mousetraps:
                return russian ? "По дому расставлены мышеловки. Наступишь — застрянешь и нашумишь. Пригнись и толкни мышеловку деду под ноги."
                    : "Mousetraps all over the house. Step on one and you are stuck and loud. Crouch to push one under Grandpa's feet.";
            case HouseDay.Ordinary:
                return russian ? "Сегодня у деда всё как всегда. Никаких сюрпризов." : "Just another day at Grandpa's. No surprises.";
            default: return "";
        }
    }

    public static Color Tone(HouseDay day)
    {
        switch (day)
        {
            case HouseDay.Insomnia: return new Color(0.47f, 0.42f, 0.95f);
            case HouseDay.BadMood: return new Color(0.93f, 0.3f, 0.33f);
            case HouseDay.Invasion: return new Color(0.93f, 0.62f, 0.74f);
            case HouseDay.Dinner: return new Color(1f, 0.78f, 0.3f);
            case HouseDay.Cleaning: return new Color(0.3f, 0.78f, 0.66f);
            case HouseDay.Backache: return new Color(0.72f, 0.58f, 0.45f);
            case HouseDay.WetFloors: return new Color(0.35f, 0.7f, 0.98f);
            case HouseDay.Mousetraps: return new Color(0.98f, 0.55f, 0.2f);
            case HouseDay.Ordinary: return new Color(0.55f, 0.78f, 0.45f);
            default: return Color.white;
        }
    }

    public static string RoomName(string area, bool russian)
    {
        if (string.IsNullOrEmpty(area)) return "";
        int slash = area.LastIndexOf('/');
        string room = slash >= 0 ? area.Substring(slash + 1) : area;
        if (!russian) return room.ToLowerInvariant();
        switch (room)
        {
            case "Kitchen": return "кухня";
            case "Dining room": return "столовая";
            case "Living room": return "гостиная";
            case "Pantry": return "кладовка";
            case "Cellar": return "погреб";
            case "Orchard": return "сад";
            case "Yard": return "двор";
            case "Workshop": return "мастерская";
            case "Bedroom": return "спальня";
            case "Library": return "библиотека";
            default: return room.ToLowerInvariant();
        }
    }
}
