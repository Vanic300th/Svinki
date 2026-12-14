using System.Collections.Generic;
using UnityEngine;

public sealed partial class HouseRound
{
    private const float SprintSeconds = 6f, HaulSeconds = 3f, HeldSeconds = 3f, SelfishFullness = 1f, FeederCatches = 2f;
    private const float CelebritySpots = 3f, CockroachCatches = 2f, ButterfingersMisses = 2f;
    private static readonly HashSet<PigTitle> lastAwarded = new HashSet<PigTitle>();

    private sealed class Contender
    {
        public int Index;
        public float[] Feats;
        public float Eaten;
        public PigFate Fate;
        public double Arrived = -1d;
        public PigTitle Title;
    }

    private readonly Dictionary<string, float[]> feats = new Dictionary<string, float[]>();
    private readonly Dictionary<string, double> arrivals = new Dictionary<string, double>();
    private readonly List<Contender> contenders = new List<Contender>();
    private HouseNoise heard;
    private float mostEaten, mostNoise;
    private double firstArrival;
    private int arrivedCount;

    public static void Note(PlayerAvatar pig, PigFeat feat, float amount = 1f)
    {
        if (pig == null) return;
        ForScene(pig.gameObject.scene)?.Count(pig, feat, amount);
    }

    private bool Tracked(PlayerAvatar pig)
    {
        if (pig == null || pig.gameObject.scene != gameObject.scene) return false;
        if (OfflineMode) return true;
        var network = pig.GetComponent<NetworkPlayer>();
        return network != null && !string.IsNullOrEmpty(network.ParticipantId);
    }

    private void Count(PlayerAvatar pig, PigFeat feat, float amount)
    {
        if (!Driving || !Running || amount <= 0f || !Tracked(pig)) return;
        string id = Eater(Entry(pig)).Id;
        if (!feats.TryGetValue(id, out float[] counts)) feats[id] = counts = new float[PigTitles.FeatCount];
        counts[(int)feat] += amount;
    }

    private void ForgetFeats()
    {
        feats.Clear();
        arrivals.Clear();
    }

    private void Watch(float deltaTime)
    {
        if (heard == null)
        {
            heard = HouseNoise.ForScene(gameObject.scene);
            if (heard != null) heard.Emitted += Heard;
        }
        foreach (PlayerAvatar pig in present)
        {
            if (pig == null || !pig.IsAlive) continue;
            var capture = pig.GetComponent<PigCapture>();
            if (capture != null && capture.InHands) Count(pig, PigFeat.Held, deltaTime);
            GrandpaFood food = GrandpaFood.HeldBy(pig);
            if (food != null && food.Big) Count(pig, PigFeat.Hauled, deltaTime);
        }
    }

    private void StopListening()
    {
        if (heard != null) heard.Emitted -= Heard;
        heard = null;
    }

    private void Heard(NoiseEvent noise)
    {
        if (noise.Source != null) Count(noise.Source, PigFeat.Noise, noise.Loudness);
    }

    private void NoteSelfish(PlayerAvatar pig, float fullness)
    {
        foreach (PlayerAvatar other in present)
        {
            if (other == null || other == pig || !other.IsAlive) continue;
            var capture = other.GetComponent<PigCapture>();
            if (capture == null || !capture.IsCaptive) continue;
            Count(pig, PigFeat.Selfish, fullness);
            return;
        }
    }

    private void Arrivals(HouseBurrow burrow)
    {
        foreach (PlayerAvatar pig in present)
        {
            if (!Tracked(pig)) continue;
            string id = Eater(Entry(pig)).Id;
            if (!pig.IsAlive || !burrow.Contains(pig.Position)) arrivals.Remove(id);
            else if (!arrivals.ContainsKey(id)) arrivals[id] = Clock;
        }
    }

    private PlayerAvatar PigOf(string id)
    {
        foreach (PlayerAvatar pig in PlayerRegistry.Players)
        {
            if (pig == null || pig.gameObject.scene != gameObject.scene) continue;
            var network = pig.GetComponent<NetworkPlayer>();
            bool named = network != null && !string.IsNullOrEmpty(network.ParticipantId);
            if (named ? network.ParticipantId == id : id == SoloEater) return pig;
        }
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetAwards() => lastAwarded.Clear();

    private void Award(HouseRoundEnd end)
    {
        contenders.Clear();
        mostEaten = mostNoise = 0f;
        firstArrival = double.MaxValue;
        arrivedCount = 0;
        for (int i = 0; i < EaterCount; i++)
        {
            HouseEater eater = Eater(i);
            PigFate fate = Fate(PigOf(eater.Id));
            if (fate == PigFate.Left) continue;
            var pig = new Contender
            {
                Index = i,
                Eaten = eater.Eaten,
                Fate = fate,
                Feats = feats.TryGetValue(eater.Id, out float[] counts) ? counts : new float[PigTitles.FeatCount]
            };
            if (end == HouseRoundEnd.Escaped && fate != PigFate.Dead && arrivals.TryGetValue(eater.Id, out double at))
            {
                pig.Arrived = at;
                arrivedCount++;
                firstArrival = System.Math.Min(firstArrival, at);
            }
            if (fate == PigFate.Dead) pig.Title = PigTitle.Cargo;
            mostEaten = Mathf.Max(mostEaten, pig.Eaten);
            mostNoise = Mathf.Max(mostNoise, pig.Feats[(int)PigFeat.Noise]);
            contenders.Add(pig);
        }
        foreach (PigTitle title in Order()) Give(title);
        lastAwarded.Clear();
        foreach (Contender pig in contenders) lastAwarded.Add(pig.Title);
        GrandpaTuning tuning = GrandpaTuning.Current;
        float share = ScoreShare;
        int team = 0;
        foreach (Contender pig in contenders)
        {
            float earned = pig.Eaten * tuning.pointsPerFullness + Bonus(pig, tuning);
            int points = Mathf.RoundToInt(earned * share * FateShare(pig.Fate));
            if (points > 0) points += Random.Range(tuning.pointsJitter.x, Mathf.Max(tuning.pointsJitter.x, tuning.pointsJitter.y) + 1);
            team += points;
            HouseEater eater = Eater(pig.Index);
            eater.Title = (byte)pig.Title;
            eater.Points = points;
            Store(pig.Index, eater);
        }
        HouseRoundState next = State;
        next.Points = team;
        Set(next);
    }

    private static float Bonus(Contender pig, GrandpaTuning tuning)
    {
        if (pig.Fate == PigFate.Dead) return 0f;
        float[] done = pig.Feats;
        float bonus = done[(int)PigFeat.Rescued] * tuning.pointsPerRescue
            + done[(int)PigFeat.BrokeFree] * tuning.pointsPerBreakFree
            + done[(int)PigFeat.Peppered] * tuning.pointsPerPepper
            + done[(int)PigFeat.Chased] * tuning.pointsPerChaseSecond
            + done[(int)PigFeat.Hauled] * tuning.pointsPerHaulSecond;
        if (done[(int)PigFeat.Spotted] <= 0f) bonus += tuning.pointsUnspotted;
        return bonus;
    }

    private void Give(PigTitle title)
    {
        bool shared = PigTitles.Shared(title);
        if (!shared)
            foreach (Contender pig in contenders)
                if (pig.Title == title) return;
        Contender best = null;
        float bestScore = 0f;
        foreach (Contender pig in contenders)
        {
            if (pig.Title != PigTitle.None) continue;
            float score = Merit(title, pig);
            if (score <= 0f) continue;
            if (shared) pig.Title = title;
            else if (score > bestScore)
            {
                bestScore = score;
                best = pig;
            }
        }
        if (best != null) best.Title = title;
    }

    private static List<PigTitle> Order()
    {
        var fresh = new List<PigTitle>();
        var repeated = new List<PigTitle>();
        foreach (PigTitle[] tier in PigTitles.Tiers)
        {
            var shuffled = new List<PigTitle>(tier);
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }
            foreach (PigTitle title in shuffled) (lastAwarded.Contains(title) ? repeated : fresh).Add(title);
        }
        fresh.AddRange(repeated);
        return fresh;
    }

    private float Merit(PigTitle title, Contender pig)
    {
        float[] done = pig.Feats;
        bool crowd = contenders.Count > 1;
        switch (title)
        {
            case PigTitle.Legend: return done[(int)PigFeat.Rescued];
            case PigTitle.Glutton: return pig.Eaten;
            case PigTitle.Genius: return done[(int)PigFeat.BrokeFree];
            case PigTitle.Allergy: return done[(int)PigFeat.Peppered];
            case PigTitle.Sprinter:
                return done[(int)PigFeat.Caught] <= 0f && done[(int)PigFeat.Chased] >= SprintSeconds ? done[(int)PigFeat.Chased] : 0f;
            case PigTitle.Boss: return done[(int)PigFeat.Hauled] >= HaulSeconds ? done[(int)PigFeat.Hauled] : 0f;
            case PigTitle.Dodger: return done[(int)PigFeat.Spotted] <= 0f ? 1f + pig.Eaten : 0f;
            case PigTitle.Scumbag: return done[(int)PigFeat.Selfish] >= SelfishFullness ? done[(int)PigFeat.Selfish] : 0f;
            case PigTitle.Pervert: return done[(int)PigFeat.Held] >= HeldSeconds ? done[(int)PigFeat.Held] : 0f;
            case PigTitle.Feeder: return done[(int)PigFeat.Caught] >= FeederCatches ? done[(int)PigFeat.Caught] : 0f;
            case PigTitle.Fatso: return done[(int)PigFeat.Broke];
            case PigTitle.Slob: return done[(int)PigFeat.Mess];
            case PigTitle.Straggler: return arrivedCount > 1 && pig.Arrived >= 0d ? 1f + (float)pig.Arrived : 0f;
            case PigTitle.Disgrace: return crowd && done[(int)PigFeat.Rescued] <= 0f ? mostEaten - pig.Eaten + 0.01f : 0f;
            case PigTitle.Klutz: return done[(int)PigFeat.Noise];
            case PigTitle.Princess: return done[(int)PigFeat.Saved];
            case PigTitle.Rat: return arrivedCount > 1 && pig.Arrived >= 0d && pig.Arrived <= firstArrival ? 1f : 0f;
            case PigTitle.Tourist: return pig.Eaten <= 0f && pig.Fate != PigFate.Dead ? 1f : 0f;
            case PigTitle.Celebrity: return done[(int)PigFeat.Spotted] >= CelebritySpots ? done[(int)PigFeat.Spotted] : 0f;
            case PigTitle.Mouse: return crowd && pig.Eaten > 0f ? mostNoise - done[(int)PigFeat.Noise] + 0.01f : 0f;
            case PigTitle.Cockroach: return done[(int)PigFeat.Caught] >= CockroachCatches && pig.Fate != PigFate.Dead ? done[(int)PigFeat.Caught] : 0f;
            case PigTitle.Butterfingers: return done[(int)PigFeat.Missed] >= ButterfingersMisses ? done[(int)PigFeat.Missed] : 0f;
            default: return 0f;
        }
    }
}
