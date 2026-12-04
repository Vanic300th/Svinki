using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class HouseBushes : MonoBehaviour
{
    private const float FullRustleSpeed = 5f;
    private const float GrandpaSearchInterval = 1f;
    private const float ReachBelow = 0.5f;

    [SerializeField] private Transform[] bushes = new Transform[0];
    [Tooltip("How far from its centre each bush slows and rustles, in metres. Same order as the bushes.")]
    [SerializeField] private float[] reaches = new float[0];
    [Tooltip("How tall each bush is, in metres. Same order as the bushes.")]
    [SerializeField] private float[] heights = new float[0];

    private readonly List<PlayerAvatar> walkers = new List<PlayerAvatar>();
    private Quaternion[] restRotations;
    private Vector3[] restScales;
    private float[] rustle;
    private bool[] moved;
    private GrandpaTuning tuning;
    private Transform grandpa;
    private Vector3 grandpaBefore;
    private float nextGrandpaSearch;
    private GrayboxPlayerController slowed;

    public int Count => bushes.Length;

    public float Rustle(int index) => rustle != null && index >= 0 && index < rustle.Length ? rustle[index] : 0f;

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        restRotations = new Quaternion[bushes.Length];
        restScales = new Vector3[bushes.Length];
        rustle = new float[bushes.Length];
        moved = new bool[bushes.Length];
        for (int i = 0; i < bushes.Length; i++)
        {
            if (bushes[i] == null) continue;
            restRotations[i] = bushes[i].localRotation;
            restScales[i] = bushes[i].localScale;
        }
    }

    private void OnDisable()
    {
        Slow(null);
        if (rustle == null) return;
        for (int i = 0; i < bushes.Length; i++)
        {
            rustle[i] = 0f;
            if (moved[i]) Settle(i);
        }
    }

    private void Update()
    {
        PlayerRegistry.GetPlayers(gameObject.scene, walkers);
        GrayboxPlayerController inBush = null;
        foreach (PlayerAvatar walker in walkers)
        {
            bool inside = Touch(walker.Position, HouseNoise.GroundSpeed(walker));
            if (inside && walker.IsLocal && SlowedByBushes(walker)) inBush = walker.GetComponent<GrayboxPlayerController>();
        }
        TouchByGrandpa();
        Slow(inBush);
        Sway();
    }

    private static bool SlowedByBushes(PlayerAvatar walker)
    {
        var player = walker.GetComponent<NetworkPlayer>();
        return player == null || player.HouseRole != GrandpaRole.Hunter;
    }

    private bool Touch(Vector3 position, float speed)
    {
        bool inside = false;
        float push = Mathf.Clamp01(speed / FullRustleSpeed);
        for (int i = 0; i < bushes.Length; i++)
        {
            Transform bush = bushes[i];
            if (bush == null) continue;
            Vector3 offset = position - bush.position;
            if (offset.y < -ReachBelow || offset.y > heights[i]) continue;
            offset.y = 0f;
            if (offset.sqrMagnitude > reaches[i] * reaches[i]) continue;
            inside = true;
            if (push > rustle[i]) rustle[i] = push;
        }
        return inside;
    }

    private void TouchByGrandpa()
    {
        if (grandpa == null)
        {
            if (Time.unscaledTime < nextGrandpaSearch) return;
            nextGrandpaSearch = Time.unscaledTime + GrandpaSearchInterval;
            foreach (GrandpaAnimator candidate in FindObjectsByType<GrandpaAnimator>())
            {
                if (candidate.gameObject.scene != gameObject.scene) continue;
                grandpa = candidate.transform;
                grandpaBefore = grandpa.position;
                break;
            }
            if (grandpa == null) return;
        }
        Vector3 step = grandpa.position - grandpaBefore;
        grandpaBefore = grandpa.position;
        step.y = 0f;
        if (Time.deltaTime > 0f) Touch(grandpa.position, step.magnitude / Time.deltaTime);
    }

    private void Slow(GrayboxPlayerController controller)
    {
        if (slowed != null && slowed != controller) slowed.SurroundingsSpeedMultiplier = 1f;
        slowed = controller;
        if (slowed != null) slowed.SurroundingsSpeedMultiplier = tuning.bushPigSpeed;
    }

    private void Sway()
    {
        float fade = Time.deltaTime / Mathf.Max(0.1f, tuning.bushSettleSeconds);
        float time = Time.time;
        for (int i = 0; i < bushes.Length; i++)
        {
            if (bushes[i] == null) continue;
            if (rustle[i] <= 0f)
            {
                if (moved[i]) Settle(i);
                continue;
            }
            float strength = rustle[i];
            float lean = tuning.bushSwayDegrees * strength;
            float seed = i * 1.7f;
            bushes[i].localRotation = restRotations[i] *
                Quaternion.Euler(Mathf.Sin(time * 11f + seed) * lean, 0f, Mathf.Cos(time * 9.3f + seed * 1.3f) * lean);
            float squeeze = 0.035f * strength * Mathf.Sin(time * 13f + seed);
            bushes[i].localScale = Vector3.Scale(restScales[i], new Vector3(1f + squeeze, 1f - squeeze, 1f + squeeze));
            moved[i] = true;
            rustle[i] = Mathf.Max(0f, strength - fade);
        }
    }

    private void Settle(int index)
    {
        moved[index] = false;
        if (bushes[index] == null) return;
        bushes[index].localRotation = restRotations[index];
        bushes[index].localScale = restScales[index];
    }
}
