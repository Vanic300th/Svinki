using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[DisallowMultipleComponent, DefaultExecutionOrder(220)]
public sealed class FoodAudio : MonoBehaviour
{
    [Serializable]
    private struct Mouthful
    {
        [Tooltip("When a pig starts eating, and when a portion is eaten up.")]
        public SoundEffect bite;
        [Tooltip("Over and over while a pig keeps eating.")]
        public SoundEffect chew;
    }

    private const float TeleportSpeed = 12f;
    private const float QuietAfterStart = 1.5f;
    private const float HeldMemory = 1f;
    private const float Crouched = 0.5f;
    private const float LoopStartShare = 0.95f;

    [Header("Sources")]
    [Tooltip("Bites and chewing.")]
    [SerializeField] private AudioSource mouth;
    [Tooltip("A heavy dish dragged along the floor. Plays the scrape loop below.")]
    [SerializeField] private AudioSource scrape;

    [Header("Eating")]
    [SerializeField] private Mouthful crunchy;
    [SerializeField] private Mouthful soft;
    [Tooltip("Milk and other drinks. Where empty, the soft food sounds play.")]
    [SerializeField] private Mouthful drink;
    [Tooltip("Seconds between the chews of one pig, random between X and Y.")]
    [SerializeField] private Vector2 chewInterval = new Vector2(0.36f, 0.5f);
    [Tooltip("Shortest pause between two bites of this dish, seconds.")]
    [SerializeField, Min(0f)] private float biteGap = 0.25f;
    [Tooltip("Volume of a pig that eats crouching.")]
    [SerializeField, Range(0f, 1f)] private float crouchVolume = 0.6f;
    [Tooltip("Volume of the bite that ends a portion while more are left. The last portion plays in full.")]
    [SerializeField, Range(0f, 1f)] private float portionVolume = 0.85f;

    [Header("Dragging")]
    [SerializeField] private AudioClip scrapeLoop;
    [Tooltip("From this speed, metres per second, a dragged dish is heard.")]
    [SerializeField, Min(0f)] private float minSpeed = 0.15f;
    [Tooltip("At this speed, metres per second, the scraping is at its loudest.")]
    [SerializeField, Min(0.1f)] private float fullSpeed = 2.2f;
    [Tooltip("Volume: X at the slowest drag, Y at full speed.")]
    [SerializeField] private Vector2 volume = new Vector2(0.12f, 0.5f);
    [Tooltip("Pitch: X at the slowest drag, Y at full speed.")]
    [SerializeField] private Vector2 pitch = new Vector2(0.8f, 1.1f);
    [Tooltip("How fast the sound follows the speed of the dish. Larger is sharper.")]
    [SerializeField, Min(0.1f)] private float response = 8f;

    private readonly List<PlayerAvatar> eaters = new List<PlayerAvatar>();
    private readonly Dictionary<PlayerAvatar, float> nextChew = new Dictionary<PlayerAvatar, float>();
    private readonly List<PlayerAvatar> finished = new List<PlayerAvatar>();
    private GrandpaFood food;
    private int lastStage;
    private float quietUntil;
    private float heldAt;
    private float lastBite;
    private float eaterVolume;
    private float speed;
    private Vector3 lastPosition;

    public int BiteCount { get; private set; }
    public int ChewCount { get; private set; }
    public float AudibleSpeed => speed;
    public bool Scraping => scrape != null && scrape.isPlaying;

    private void Awake()
    {
        food = GetComponentInParent<GrandpaFood>();
        if (mouth != null) mouth.playOnAwake = false;
        if (scrape == null) return;
        scrape.playOnAwake = false;
        scrape.loop = true;
    }

    private void OnEnable()
    {
        lastStage = -1;
        quietUntil = Time.time + QuietAfterStart;
        heldAt = float.NegativeInfinity;
        lastBite = float.NegativeInfinity;
        eaterVolume = 1f;
        speed = 0f;
        nextChew.Clear();
        lastPosition = food != null ? food.transform.position : transform.position;
        if (scrape != null) scrape.Stop();
    }

    private void OnDisable()
    {
        if (scrape != null) scrape.Stop();
    }

    private void LateUpdate()
    {
        if (food == null) return;
        float now = Time.time;
        if (food.CarrierCount > 0) heldAt = now;
        food.Eaters(eaters);
        Chew(now);
        Portions(now);
        Drag();
    }

    private void Chew(float now)
    {
        finished.Clear();
        foreach (PlayerAvatar pig in nextChew.Keys)
            if (pig == null || !eaters.Contains(pig)) finished.Add(pig);
        foreach (PlayerAvatar pig in finished) nextChew.Remove(pig);
        foreach (PlayerAvatar pig in eaters)
        {
            float loudness = Loudness(pig);
            if (!nextChew.TryGetValue(pig, out float next))
            {
                nextChew[pig] = now + Interval();
                Bite(now, loudness);
                continue;
            }
            if (now < next) continue;
            nextChew[pig] = now + Interval();
            if (Play(Sounds().chew, loudness)) ChewCount++;
        }
    }

    private void Portions(float now)
    {
        int stage = food.Stage;
        int previous = lastStage;
        lastStage = stage;
        if (previous < 0 || stage <= previous || stage > food.StageCount || now < quietUntil || now - heldAt > HeldMemory) return;
        Bite(now, eaterVolume * (stage >= food.StageCount ? 1f : portionVolume));
    }

    private void Bite(float now, float loudness)
    {
        if (now - lastBite < biteGap) return;
        lastBite = now;
        if (Play(Sounds().bite, loudness)) BiteCount++;
        float rest = now + Mathf.Min(chewInterval.x, chewInterval.y);
        foreach (PlayerAvatar pig in eaters)
            if (nextChew.TryGetValue(pig, out float next) && next < rest) nextChew[pig] = rest;
    }

    private float Loudness(PlayerAvatar pig)
    {
        eaterVolume = pig.CrouchAmount >= Crouched ? crouchVolume : 1f;
        return eaterVolume;
    }

    private Mouthful Sounds()
    {
        FoodTexture texture = food.Definition != null ? food.Definition.Texture : FoodTexture.Soft;
        Mouthful chosen = texture == FoodTexture.Crunchy ? crunchy : texture == FoodTexture.Drink ? drink : soft;
        if (chosen.bite == null) chosen.bite = soft.bite;
        if (chosen.chew == null) chosen.chew = soft.chew;
        return chosen;
    }

    private bool Play(SoundEffect sound, float loudness) => sound != null && mouth != null && sound.Play(mouth, loudness);

    private float Interval() =>
        Random.Range(Mathf.Min(chewInterval.x, chewInterval.y), Mathf.Max(chewInterval.x, chewInterval.y));

    private void Drag()
    {
        if (scrape == null || scrapeLoop == null || food.Carry == null) return;
        float delta = Time.deltaTime;
        Vector3 position = food.transform.position;
        Vector3 moved = position - lastPosition;
        lastPosition = position;
        float target = delta > 0f ? new Vector2(moved.x, moved.z).magnitude / delta : 0f;
        if (!food.Dragged || !float.IsFinite(target) || target > TeleportSpeed) target = 0f;
        speed = Mathf.Lerp(speed, target, 1f - Mathf.Exp(-delta * response));
        if (speed < minSpeed * 0.5f)
        {
            if (scrape.isPlaying) scrape.Stop();
            return;
        }
        float share = Mathf.InverseLerp(minSpeed, fullSpeed, speed);
        scrape.volume = Mathf.Lerp(volume.x, volume.y, share) * Mathf.InverseLerp(minSpeed * 0.5f, minSpeed, speed);
        scrape.pitch = Mathf.Lerp(pitch.x, pitch.y, share);
        if (scrape.isPlaying) return;
        scrape.clip = scrapeLoop;
        scrape.time = Random.Range(0f, scrapeLoop.length * LoopStartShare);
        scrape.Play();
    }

    private void OnValidate()
    {
        volume = new Vector2(Mathf.Clamp01(volume.x), Mathf.Clamp01(volume.y));
        pitch = new Vector2(Mathf.Clamp(pitch.x, 0.1f, 3f), Mathf.Clamp(pitch.y, 0.1f, 3f));
        chewInterval = new Vector2(Mathf.Max(0.05f, chewInterval.x), Mathf.Max(0.05f, chewInterval.y));
    }
}
