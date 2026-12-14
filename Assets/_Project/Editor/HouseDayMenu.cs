using UnityEditor;

public static class HouseDayMenu
{
    private const string Root = "Svinki/Особенность дня/";
    private const string RandomPath = Root + "Случайная";
    private const string InsomniaPath = Root + "Бессонница";
    private const string MoodPath = Root + "Плохое настроение";
    private const string InvasionPath = Root + "Нашествие";
    private const string DinnerPath = Root + "Званый ужин";
    private const string CleaningPath = Root + "Генеральная уборка";
    private const string BackachePath = Root + "Радикулит";
    private const string WetPath = Root + "Помыл полы";
    private const string TrapsPath = Root + "Мышеловки";
    private const string OrdinaryPath = Root + "Обычный день";
    private const string DoublePath = Root + "Всегда два события";

    [MenuItem(RandomPath, false, 0)] private static void PickRandom() => Force(HouseDay.None);
    [MenuItem(InsomniaPath, false, 11)] private static void PickInsomnia() => Force(HouseDay.Insomnia);
    [MenuItem(MoodPath, false, 12)] private static void PickMood() => Force(HouseDay.BadMood);
    [MenuItem(InvasionPath, false, 13)] private static void PickInvasion() => Force(HouseDay.Invasion);
    [MenuItem(DinnerPath, false, 14)] private static void PickDinner() => Force(HouseDay.Dinner);
    [MenuItem(CleaningPath, false, 15)] private static void PickCleaning() => Force(HouseDay.Cleaning);
    [MenuItem(BackachePath, false, 16)] private static void PickBackache() => Force(HouseDay.Backache);
    [MenuItem(WetPath, false, 17)] private static void PickWet() => Force(HouseDay.WetFloors);
    [MenuItem(TrapsPath, false, 18)] private static void PickTraps() => Force(HouseDay.Mousetraps);
    [MenuItem(OrdinaryPath, false, 19)] private static void PickOrdinary() => Force(HouseDay.Ordinary);
    [MenuItem(DoublePath, false, 40)] private static void ToggleDouble() => EditorPrefs.SetBool(HouseDays.DoubleKey, !EditorPrefs.GetBool(HouseDays.DoubleKey, false));

    [MenuItem(RandomPath, true)] private static bool CheckRandom() => Mark(RandomPath, HouseDay.None);
    [MenuItem(InsomniaPath, true)] private static bool CheckInsomnia() => Mark(InsomniaPath, HouseDay.Insomnia);
    [MenuItem(MoodPath, true)] private static bool CheckMood() => Mark(MoodPath, HouseDay.BadMood);
    [MenuItem(InvasionPath, true)] private static bool CheckInvasion() => Mark(InvasionPath, HouseDay.Invasion);
    [MenuItem(DinnerPath, true)] private static bool CheckDinner() => Mark(DinnerPath, HouseDay.Dinner);
    [MenuItem(CleaningPath, true)] private static bool CheckCleaning() => Mark(CleaningPath, HouseDay.Cleaning);
    [MenuItem(BackachePath, true)] private static bool CheckBackache() => Mark(BackachePath, HouseDay.Backache);
    [MenuItem(WetPath, true)] private static bool CheckWet() => Mark(WetPath, HouseDay.WetFloors);
    [MenuItem(TrapsPath, true)] private static bool CheckTraps() => Mark(TrapsPath, HouseDay.Mousetraps);

    [MenuItem(OrdinaryPath, true)] private static bool CheckOrdinary() => Mark(OrdinaryPath, HouseDay.Ordinary);

    [MenuItem(DoublePath, true)]
    private static bool CheckDouble()
    {
        Menu.SetChecked(DoublePath, EditorPrefs.GetBool(HouseDays.DoubleKey, false));
        return true;
    }

    private static void Force(HouseDay day) => EditorPrefs.SetInt(HouseDays.ForcedKey, (int)day);

    private static bool Mark(string path, HouseDay day)
    {
        Menu.SetChecked(path, EditorPrefs.GetInt(HouseDays.ForcedKey, 0) == (int)day);
        return true;
    }
}
