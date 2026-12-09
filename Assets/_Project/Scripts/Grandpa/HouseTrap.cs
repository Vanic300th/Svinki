using UnityEngine;

[DisallowMultipleComponent]
public sealed class HouseTrap : MonoBehaviour
{
    private const float SmallestSpread = 0.12f;

    [SerializeField] private FoodSpill kind = FoodSpill.Puddle;
    [Tooltip("Radius of the trap at full size, metres.")]
    [SerializeField, Min(0.1f)] private float radius = 0.6f;
    [Tooltip("The spill itself. It spreads from the middle when a pig lays it and shrinks away after Grandpa has fallen on it.")]
    [SerializeField] private Transform shape;
    [SerializeField, Min(0.01f)] private float spreadSeconds = 0.35f;
    [SerializeField, Min(0.01f)] private float clearSeconds = 0.8f;

    [Header("Sound")]
    [SerializeField] private AudioSource voice;
    [Tooltip("Milk poured out or peas scattered.")]
    [SerializeField] private SoundEffect laid;
    [Tooltip("A pig or Grandpa loses its footing here.")]
    [SerializeField] private SoundEffect slipped;
    [Tooltip("Grandpa hits the floor.")]
    [SerializeField] private SoundEffect thud;
    [Tooltip("Seconds from the slip until Grandpa hits the floor.")]
    [SerializeField, Min(0f)] private float thudDelay = 0.7f;

    private bool shown;
    private byte turn;
    private float size = 1f;
    private float spread;
    private float thudAt = float.PositiveInfinity;

    public FoodSpill Kind => kind;
    public float Radius => radius;
    public int LaidCount { get; private set; }
    public int SlipCount { get; private set; }

    private void Awake()
    {
        if (voice != null) voice.playOnAwake = false;
        Fit();
    }

    private void OnDisable()
    {
        shown = false;
        spread = 0f;
        thudAt = float.PositiveInfinity;
        Fit();
    }

    internal void Show(TrapState state, bool quiet)
    {
        if (state.Laid)
        {
            bool fresh = !shown || state.Turn != turn;
            shown = true;
            turn = state.Turn;
            size = Mathf.Max(0.05f, state.Size);
            transform.SetPositionAndRotation(state.Position, Quaternion.Euler(0f, state.Yaw, 0f));
            if (!fresh) return;
            thudAt = float.PositiveInfinity;
            spread = quiet ? 1f : 0f;
            Fit();
            if (quiet) return;
            LaidCount++;
            Play(laid);
            return;
        }
        if (!shown) return;
        shown = false;
        if (quiet)
        {
            spread = 0f;
            Fit();
            return;
        }
        if (!state.Sprung) return;
        Slip();
        thudAt = Time.time + thudDelay;
    }

    internal void Slip()
    {
        SlipCount++;
        Play(slipped);
    }

    private void Update()
    {
        if (Time.time >= thudAt)
        {
            thudAt = float.PositiveInfinity;
            Play(thud);
        }
        float target = shown ? 1f : 0f;
        if (spread == target) return;
        spread = Mathf.MoveTowards(spread, target, Time.deltaTime / (shown ? spreadSeconds : clearSeconds));
        Fit();
    }

    private void Fit()
    {
        if (shape == null) return;
        bool visible = spread > 0f;
        if (shape.gameObject.activeSelf != visible) shape.gameObject.SetActive(visible);
        if (!visible) return;
        float eased = 1f - (1f - spread) * (1f - spread);
        float flat = size * Mathf.Lerp(SmallestSpread, 1f, eased);
        shape.localScale = new Vector3(flat, size, flat);
    }

    private void Play(SoundEffect sound)
    {
        if (sound != null && voice != null) sound.Play(voice);
    }
}
