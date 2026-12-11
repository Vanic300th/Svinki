using UnityEngine;

[DisallowMultipleComponent]
public sealed class GrandpaVoice : MonoBehaviour
{
    private const float ActionDelay = .15f;
    private const float StateLineWindow = .6f;
    private const float RoundLookupSeconds = .5f;

    [SerializeField, Tooltip("3D source on Grandpa's head that speaks every line during the round.")] private AudioSource voice;
    [SerializeField, Tooltip("2D source for the line at the end of the round, heard by every player.")] private AudioSource roundEnd;
    [SerializeField] private NetworkGrandpa grandpa;
    [SerializeField] private GrandpaAnimator body;

    [Header("Calm")]
    [SerializeField, Tooltip("Muttering while walking around the house.")] private SoundEffect patrol;
    [SerializeField] private Vector2 patrolEvery = new Vector2(6f, 12f);
    [SerializeField, Tooltip("Snoring while dozing or waiting for the round.")] private SoundEffect snore;
    [SerializeField] private Vector2 snoreEvery = new Vector2(3.5f, 5f);
    [SerializeField, Tooltip("Waking up from a doze.")] private SoundEffect wake;
    [SerializeField, Tooltip("Stops to listen to a sound.")] private SoundEffect listen;
    [SerializeField, Tooltip("Goes to a noise or inspects a trace.")] private SoundEffect checkNoise;
    [SerializeField, Tooltip("Looks into a hiding spot.")] private SoundEffect peek;
    [SerializeField, Tooltip("Searches for a lost pig.")] private SoundEffect search;
    [SerializeField] private Vector2 searchEvery = new Vector2(5f, 9f);
    [SerializeField, Tooltip("Lost the trail.")] private SoundEffect giveUp;

    [Header("Chase")]
    [SerializeField, Tooltip("Spotted a pig.")] private SoundEffect notice;
    [SerializeField, Tooltip("Shouts while chasing.")] private SoundEffect chase;
    [SerializeField] private Vector2 chaseEvery = new Vector2(3f, 5f);
    [SerializeField, Range(0f, 1f), Tooltip("Chance that an angry Grandpa shouts his anger line instead of the chase line.")] private float rageChance = .35f;
    [SerializeField] private SoundEffect fistShake;
    [SerializeField] private SoundEffect stomp;
    [SerializeField] private SoundEffect hairPull;
    [SerializeField, Tooltip("Out of breath: one inhale or exhale per breathing animation.")] private SoundEffect breathIn;
    [SerializeField] private SoundEffect breathOut;

    [Header("Attack and capture")]
    [SerializeField, Tooltip("Effort of a swing or a grab.")] private SoundEffect swing;
    [SerializeField, Tooltip("The grab missed.")] private SoundEffect missed;
    [SerializeField, Tooltip("Grabbed a pig.")] private SoundEffect grab;
    [SerializeField, Tooltip("Humming while carrying a pig.")] private SoundEffect carry;
    [SerializeField] private Vector2 carryEvery = new Vector2(5f, 8f);
    [SerializeField, Tooltip("The pig slipped out of his hands.")] private SoundEffect slipFree;
    [SerializeField, Tooltip("Drops or throws the pig.")] private SoundEffect throwPig;
    [SerializeField, Tooltip("Puts the pig in the oven, on the spit, on the table or under the grate.")] private SoundEffect place;
    [SerializeField, Tooltip("Gloats over a locked up pig.")] private SoundEffect gloat;
    [SerializeField, Tooltip("Happy chuckle while watching his catch.")] private SoundEffect cheer;
    [SerializeField] private Vector2 cheerEvery = new Vector2(3f, 6f);

    [Header("Trouble")]
    [SerializeField, Tooltip("Pepper in the face.")] private SoundEffect sneeze;
    [SerializeField] private SoundEffect slip;
    [SerializeField] private SoundEffect trip;
    [SerializeField, Tooltip("Gets up after a fall.")] private SoundEffect getUp;
    [SerializeField, Tooltip("Scolds a trap he found. Without clips his anger line plays instead.")] private SoundEffect scold;

    [Header("End of the round")]
    [SerializeField] private SoundEffect escaped;
    [SerializeField] private SoundEffect timeUp;
    [SerializeField] private SoundEffect allCaught;

    private GrandpaState state;
    private bool observed, roundSeen, roundOver;
    private float stateSince, nextLine = float.MaxValue, speakingUntil, pendingAt = -1f, nextRoundLookup;
    private GrandpaAction pending;
    private HouseRound round;

    public GrandpaState Heard => state;
    public int Lines { get; private set; }

    private void OnEnable() { if (body != null) body.Executed += Executed; }
    private void OnDisable() { if (body != null) body.Executed -= Executed; }

    private void Update()
    {
        if (grandpa == null) return;
        GrandpaState next = grandpa.State;
        if (!observed || next != state) Enter(next);
        if (pendingAt >= 0f && Time.time >= pendingAt) { pendingAt = -1f; Act(pending); }
        if (Time.time >= nextLine) Repeat();
        WatchRound();
    }

    private void Enter(GrandpaState next)
    {
        GrandpaState previous = state;
        bool first = !observed;
        observed = true;
        state = next;
        stateSince = Time.time;
        nextLine = Repeating(next, out _, out Vector2 every) ? Time.time + FirstDelay(next, every) : float.MaxValue;
        if (first) return;
        if (Dozing(previous) && !Dozing(next) && next != GrandpaState.Notice) { Say(wake, true); return; }
        if (Fallen(previous) && !Fallen(next) && Say(getUp, true)) return;
        Say(StateLine(next), true);
    }

    private void Repeat()
    {
        if (!Repeating(state, out SoundEffect line, out Vector2 every)) { nextLine = float.MaxValue; return; }
        nextLine = Time.time + Random.Range(every.x, every.y);
        if (state == GrandpaState.Chase && grandpa.Anger >= 34f && Random.value < rageChance)
            line = grandpa.Anger < 67f ? stomp : hairPull;
        Say(line, false);
    }

    private void Executed(GrandpaAction action)
    {
        if (action == GrandpaAction.None) return;
        pending = action;
        pendingAt = Time.time + ActionDelay;
    }

    private void Act(GrandpaAction action)
    {
        SoundEffect line = ActionLine(action);
        if (line == null || !line.HasClips) return;
        SoundEffect own = StateLine(state);
        if (own != null && own.HasClips && Time.time - stateSince <= StateLineWindow + ActionDelay) return;
        Say(line, true);
    }

    private void WatchRound()
    {
        if (round == null)
        {
            if (Time.unscaledTime < nextRoundLookup) return;
            nextRoundLookup = Time.unscaledTime + RoundLookupSeconds;
            round = HouseRound.ForScene(gameObject.scene);
            if (round == null) return;
        }
        bool ended = round.Ended;
        if (ended && roundSeen && !roundOver)
        {
            SoundEffect line = round.State.End == HouseRoundEnd.Escaped ? escaped
                : round.State.End == HouseRoundEnd.TimeUp ? timeUp : allCaught;
            if (voice != null) voice.Stop();
            if (line != null) line.Play(roundEnd != null ? roundEnd : voice);
            nextLine = float.MaxValue;
        }
        roundSeen = true;
        roundOver = ended;
    }

    private bool Say(SoundEffect line, bool urgent)
    {
        if (line == null || !line.HasClips || voice == null || roundOver) return false;
        if (!urgent && Time.time < speakingUntil) return false;
        if (urgent) voice.Stop();
        if (!line.Play(voice, out float seconds)) return false;
        speakingUntil = Time.time + seconds;
        Lines++;
        return true;
    }

    private SoundEffect StateLine(GrandpaState current)
    {
        switch (current)
        {
            case GrandpaState.Listen: return listen;
            case GrandpaState.CheckNoise:
            case GrandpaState.Inspect: return checkNoise;
            case GrandpaState.CheckHide: return peek;
            case GrandpaState.Investigate:
            case GrandpaState.Search: return search;
            case GrandpaState.GiveUp: return giveUp;
            case GrandpaState.Notice: return notice;
            case GrandpaState.Carry: return grab;
            case GrandpaState.Gloat: return gloat;
            case GrandpaState.Fumble: return slipFree;
            case GrandpaState.Sneeze: return sneeze;
            case GrandpaState.Scold: return scold;
            default: return null;
        }
    }

    private SoundEffect ActionLine(GrandpaAction action)
    {
        switch (action)
        {
            case GrandpaAction.Catch:
            case GrandpaAction.MeleeSweep:
            case GrandpaAction.MeleeChop: return swing;
            case GrandpaAction.CatchMiss: return missed;
            case GrandpaAction.ReleaseFloor:
            case GrandpaAction.ReleaseThrow: return throwPig;
            case GrandpaAction.ReleaseFire:
            case GrandpaAction.ReleaseTable: return place;
            case GrandpaAction.FistShake: return fistShake;
            case GrandpaAction.Stomp: return stomp;
            case GrandpaAction.HairPull: return hairPull;
            case GrandpaAction.Happy: return cheer;
            case GrandpaAction.BreathIn: return breathIn;
            case GrandpaAction.BreathOut: return breathOut;
            case GrandpaAction.SlipFall: return slip;
            case GrandpaAction.TripFall: return trip;
            default: return null;
        }
    }

    private bool Repeating(GrandpaState current, out SoundEffect line, out Vector2 every)
    {
        switch (current)
        {
            case GrandpaState.Patrol: line = patrol; every = patrolEvery; return true;
            case GrandpaState.Waiting:
            case GrandpaState.Doze: line = snore; every = snoreEvery; return true;
            case GrandpaState.Investigate:
            case GrandpaState.Search: line = search; every = searchEvery; return true;
            case GrandpaState.Chase: line = chase; every = chaseEvery; return true;
            case GrandpaState.Carry: line = carry; every = carryEvery; return true;
            case GrandpaState.Gloat: line = cheer; every = cheerEvery; return true;
            default: line = null; every = Vector2.zero; return false;
        }
    }

    private static float FirstDelay(GrandpaState current, Vector2 every) =>
        current == GrandpaState.Waiting || current == GrandpaState.Doze ? Random.Range(.5f, 1.5f)
        : current == GrandpaState.Chase ? Random.Range(1.5f, 2.5f)
        : current == GrandpaState.Patrol ? Random.Range(2f, every.x)
        : Random.Range(every.x, every.y);

    private static bool Dozing(GrandpaState current) => current == GrandpaState.Waiting || current == GrandpaState.Doze;
    private static bool Fallen(GrandpaState current) => current == GrandpaState.Slipped || current == GrandpaState.Tripped;
}
