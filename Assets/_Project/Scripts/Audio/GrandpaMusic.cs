using UnityEngine;

[DisallowMultipleComponent]
public sealed class GrandpaMusic : MonoBehaviour
{
    private const float LookupSeconds = .5f;

    [SerializeField, Tooltip("Plays while the pigs sneak around the house. Resumes where it stopped.")] private AudioSource sneak;
    [SerializeField, Tooltip("Plays while Grandpa has spotted, chases or attacks a pig.")] private AudioSource chase;
    [SerializeField, Tooltip("Plays only for the pig that Grandpa holds, carries or has locked up.")] private AudioSource captive;
    [SerializeField, Tooltip("Plays on the results screen after the round.")] private AudioSource results;
    [SerializeField, Min(.05f), Tooltip("Seconds for one track to fade into the next.")] private float fadeSeconds = 2;
    [SerializeField, Min(0), Tooltip("How long the chase music keeps playing after Grandpa stops chasing.")] private float chaseHoldSeconds = 4;

    private AudioSource[] sources;
    private float[] volumes, levels;
    private bool[] paused;
    private HouseRound round;
    private NetworkGrandpa grandpa;
    private PigCapture mine;
    private float nextLookup, chaseUntil;

    public AudioSource Current { get; private set; }

    private void Awake()
    {
        sources = new[] { sneak, chase, captive, results };
        volumes = new float[sources.Length];
        levels = new float[sources.Length];
        paused = new bool[sources.Length];
        for (int i = 0; i < sources.Length; i++)
            if (sources[i] != null) { volumes[i] = sources[i].volume; sources[i].volume = 0; }
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextLookup) { nextLookup = Time.unscaledTime + LookupSeconds; Lookup(); }
        var current = Choose();
        Current = current;
        for (int i = 0; i < sources.Length; i++)
        {
            var source = sources[i];
            if (source == null) continue;
            bool on = source == current;
            levels[i] = MusicFade.Step(levels[i], on, fadeSeconds);
            source.volume = MusicFade.Volume(volumes[i], levels[i]);
            if (on && !source.isPlaying)
            {
                if (paused[i]) source.UnPause(); else source.Play();
                paused[i] = false;
            }
            else if (!on && source.isPlaying && levels[i] <= 0)
            {
                if (source == sneak) { source.Pause(); paused[i] = true; }
                else source.Stop();
            }
        }
    }

    private AudioSource Choose()
    {
        if (round != null && round.Ended) return round.ResultsRemaining > fadeSeconds ? results : null;
        if (mine != null && mine.IsHeld && !mine.IsExecuted) return captive;
        if (grandpa != null && Chasing(grandpa.State)) chaseUntil = Time.unscaledTime + chaseHoldSeconds;
        return Time.unscaledTime < chaseUntil ? chase : sneak;
    }

    private static bool Chasing(GrandpaState state) =>
        state == GrandpaState.Notice || state == GrandpaState.Chase || state == GrandpaState.Attack;

    private void Lookup()
    {
        if (round == null) round = HouseRound.ForScene(gameObject.scene);
        if (grandpa == null)
            foreach (var candidate in FindObjectsByType<NetworkGrandpa>())
                if (candidate.gameObject.scene == gameObject.scene) { grandpa = candidate; break; }
        if (mine != null && mine.Mine) return;
        mine = null;
        foreach (var candidate in FindObjectsByType<PigCapture>())
            if (candidate.Mine) { mine = candidate; break; }
    }
}
