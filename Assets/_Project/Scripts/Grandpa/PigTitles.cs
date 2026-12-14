public enum PigTitle : byte
{
    None = 0, Cargo = 1, Legend = 2, Glutton = 3, Genius = 4, Allergy = 5, Sprinter = 6, Boss = 7, Dodger = 8,
    Scumbag = 9, Pervert = 10, Feeder = 11, Fatso = 12, Slob = 13, Straggler = 14, Disgrace = 15, Klutz = 16,
    Princess = 17, Rat = 18, Tourist = 19, Celebrity = 20, Mouse = 21, Cockroach = 22, Butterfingers = 23
}

public enum PigFeat : byte { Rescued = 0, Spotted = 1, Chased = 2, BrokeFree = 3, Peppered = 4, Hauled = 5, Caught = 6, Held = 7, Noise = 8, Broke = 9, Mess = 10, Selfish = 11, Saved = 12, Missed = 13 }

public static class PigTitles
{
    public const int FeatCount = 14;

    public static readonly PigTitle[][] Tiers =
    {
        new[] { PigTitle.Genius, PigTitle.Allergy, PigTitle.Cockroach, PigTitle.Princess, PigTitle.Legend, PigTitle.Butterfingers },
        new[] { PigTitle.Sprinter, PigTitle.Boss, PigTitle.Pervert, PigTitle.Feeder, PigTitle.Scumbag, PigTitle.Tourist, PigTitle.Celebrity, PigTitle.Rat },
        new[] { PigTitle.Straggler, PigTitle.Fatso, PigTitle.Slob, PigTitle.Dodger },
        new[] { PigTitle.Glutton, PigTitle.Klutz, PigTitle.Mouse, PigTitle.Disgrace }
    };

    public static bool Shared(PigTitle title) => title == PigTitle.Cargo || title == PigTitle.Dodger;

    public static string Name(PigTitle title)
    {
        switch (title)
        {
            case PigTitle.Glutton: return "Glutton";
            case PigTitle.Legend: return "Legend";
            case PigTitle.Dodger: return "Dodger";
            case PigTitle.Sprinter: return "Usain Bolt";
            case PigTitle.Genius: return "Escape Genius";
            case PigTitle.Allergy: return "Allergy Pill";
            case PigTitle.Boss: return "Boss Man";
            case PigTitle.Straggler: return "Slowpoke";
            case PigTitle.Feeder: return "Feeder";
            case PigTitle.Pervert: return "Pervert";
            case PigTitle.Klutz: return "Klutz";
            case PigTitle.Fatso: return "Fatso";
            case PigTitle.Slob: return "Fucking Pig";
            case PigTitle.Cargo: return "Bacon";
            case PigTitle.Scumbag: return "Scumbag";
            case PigTitle.Disgrace: return "Disgrace";
            case PigTitle.Princess: return "Princess";
            case PigTitle.Rat: return "Rat";
            case PigTitle.Tourist: return "Tourist";
            case PigTitle.Celebrity: return "Celebrity";
            case PigTitle.Mouse: return "Little mouse";
            case PigTitle.Cockroach: return "Cockroach";
            case PigTitle.Butterfingers: return "Butterfingers";
            default: return "";
        }
    }

    public static string Reason(PigTitle title)
    {
        switch (title)
        {
            case PigTitle.Glutton: return "Ate the most";
            case PigTitle.Legend: return "Rescued the most pigs";
            case PigTitle.Dodger: return "Grandpa never spotted this one";
            case PigTitle.Sprinter: return "Chased the longest, never caught";
            case PigTitle.Genius: return "Broke free alone";
            case PigTitle.Allergy: return "Made Grandpa sneeze";
            case PigTitle.Boss: return "Hauled the heavy food";
            case PigTitle.Straggler: return "Last to reach the burrow";
            case PigTitle.Feeder: return "Got caught the most";
            case PigTitle.Pervert: return "Longest in Grandpa's hands";
            case PigTitle.Klutz: return "Made the most noise";
            case PigTitle.Fatso: return "Broke the most stuff";
            case PigTitle.Slob: return "Left the biggest mess";
            case PigTitle.Cargo: return "Did not make it";
            case PigTitle.Scumbag: return "Ate while a friend was trapped";
            case PigTitle.Disgrace: return "Ate the least, saved nobody";
            case PigTitle.Princess: return "Friends rescued this one the most";
            case PigTitle.Rat: return "First to run into the burrow";
            case PigTitle.Tourist: return "Ate nothing, just looked around";
            case PigTitle.Celebrity: return "Grandpa spotted this one the most";
            case PigTitle.Mouse: return "Quieter than everyone";
            case PigTitle.Cockroach: return "Caught again and again, still alive";
            case PigTitle.Butterfingers: return "Missed the most in the escape game";
            default: return "";
        }
    }
}
