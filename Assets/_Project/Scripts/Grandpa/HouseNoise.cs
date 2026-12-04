using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum NoiseKind : byte { Footstep = 0, Landing = 1, Fall = 2, Other = 3 }

public struct NoiseEvent
{
    public Vector3 Position;
    public float Loudness;
    public NoiseKind Kind;
    public PlayerAvatar Source;
}

[DisallowMultipleComponent]
public sealed class HouseNoise : MonoBehaviour
{
    private sealed class Walker
    {
        public PlayerKnockdown Knockdown;
        public PigCapture Capture;
        public float Walked, AirTime;
        public bool Grounded = true, Down;
    }

    private const float SourceHeight = 0.6f;
    private const float WallSpacing = 0.6f;

    private static readonly List<HouseNoise> instances = new List<HouseNoise>();

    [Tooltip("What muffles sound on its way to Grandpa. Triggers are always ignored.")]
    [SerializeField] private LayerMask muffling = Physics.DefaultRaycastLayers;

    private readonly Dictionary<PlayerAvatar, Walker> walkers = new Dictionary<PlayerAvatar, Walker>();
    private readonly List<PlayerAvatar> pigs = new List<PlayerAvatar>();
    private readonly List<PlayerAvatar> gone = new List<PlayerAvatar>();
    private readonly RaycastHit[] hits = new RaycastHit[24];
    private readonly float[] wallDistances = new float[24];
    private GrandpaTuning tuning;
    private HouseRound round;

    public event Action<NoiseEvent> Emitted;

    private static bool Authority
    {
        get
        {
            NetworkLobby lobby = NetworkLobby.Instance;
            return lobby == null || lobby.Offline || lobby.IsHost;
        }
    }

    public static HouseNoise ForScene(Scene scene)
    {
        foreach (HouseNoise noise in instances)
            if (noise != null && noise.gameObject.scene == scene) return noise;
        return null;
    }

    public static float GroundSpeed(PlayerAvatar pig)
    {
        var player = pig.GetComponent<NetworkPlayer>();
        if (player != null && !pig.IsLocal) return player.MotionSpeed;
        Vector3 velocity = pig.Velocity; velocity.y = 0f;
        return velocity.magnitude;
    }

    public static bool OnGround(PlayerAvatar pig)
    {
        var player = pig.GetComponent<NetworkPlayer>();
        if (player != null && !pig.IsLocal) return player.Grounded;
        var controller = pig.GetComponent<GrayboxPlayerController>();
        return controller == null || controller.Grounded;
    }

    private void Awake() => tuning = GrandpaTuning.Current;
    private void OnEnable() { if (!instances.Contains(this)) instances.Add(this); }
    private void OnDisable() => instances.Remove(this);

    public void Emit(Vector3 position, float loudness, NoiseKind kind, PlayerAvatar source = null)
    {
        if (!Authority || loudness <= 0f) return;
        Emitted?.Invoke(new NoiseEvent { Position = position, Loudness = loudness, Kind = kind, Source = source });
    }

    public float Level(NoiseEvent noise, Vector3 ear)
    {
        Vector3 from = noise.Position + Vector3.up * SourceHeight;
        Vector3 direction = ear - from;
        float distance = direction.magnitude;
        if (distance < 0.5f) return noise.Loudness / 0.5f;
        int count = gameObject.scene.GetPhysicsScene().Raycast(from, direction / distance, hits, distance, muffling, QueryTriggerInteraction.Ignore);
        int solid = 0;
        for (int i = 0; i < count; i++)
        {
            Collider collider = hits[i].collider;
            if (collider.GetComponentInParent<PlayerAvatar>() != null || collider.GetComponentInParent<GrandpaBrain>() != null ||
                collider.GetComponent<PlayerBallCollision>() != null) continue;
            wallDistances[solid++] = hits[i].distance;
        }
        Array.Sort(wallDistances, 0, solid);
        int walls = 0;
        float last = float.NegativeInfinity;
        for (int i = 0; i < solid; i++)
        {
            if (wallDistances[i] - last < WallSpacing) continue;
            last = wallDistances[i];
            walls++;
        }
        walls = Mathf.Min(walls, tuning.maxMufflingWalls);
        return noise.Loudness / (distance + walls * tuning.wallMuffle);
    }

    private void Update()
    {
        if (!Authority) return;
        if (round == null) round = HouseRound.ForScene(gameObject.scene);
        if (round != null && !round.Running) return;
        PlayerRegistry.GetPlayers(gameObject.scene, pigs);
        foreach (PlayerAvatar pig in pigs) Step(pig, Time.deltaTime);
        if (walkers.Count > pigs.Count) Forget();
    }

    private void Step(PlayerAvatar pig, float deltaTime)
    {
        if (!walkers.TryGetValue(pig, out Walker walker))
        {
            walker = new Walker { Knockdown = pig.GetComponent<PlayerKnockdown>(), Capture = pig.GetComponent<PigCapture>() };
            walkers[pig] = walker;
        }
        if (walker.Capture != null && walker.Capture.IsHeld)
        {
            walker.Walked = 0f; walker.AirTime = 0f; walker.Grounded = true; walker.Down = false;
            return;
        }
        bool down = walker.Knockdown != null && walker.Knockdown.IsDown;
        if (down && !walker.Down) Emit(pig.Position, tuning.fallLoudness, NoiseKind.Fall, pig);
        walker.Down = down;

        bool grounded = OnGround(pig);
        if (!grounded) walker.AirTime += deltaTime;
        else
        {
            if (!walker.Grounded && walker.AirTime >= tuning.landingAirTime && !down)
                Emit(pig.Position, tuning.landingLoudness * PigClassPreset.For(pig).FootstepLoudness, NoiseKind.Landing, pig);
            walker.AirTime = 0f;
        }
        walker.Grounded = grounded;
        if (!grounded || down) return;

        float speed = GroundSpeed(pig);
        if (speed < 0.5f)
        {
            walker.Walked = Mathf.Min(walker.Walked, tuning.stepLength * 0.5f);
            return;
        }
        walker.Walked += speed * deltaTime;
        if (walker.Walked < tuning.stepLength) return;
        walker.Walked = 0f;
        float loudness = pig.CrouchAmount > 0.5f ? tuning.crouchStepLoudness
            : speed >= tuning.runSpeedThreshold ? tuning.runStepLoudness : tuning.walkStepLoudness;
        Emit(pig.Position, loudness * PigClassPreset.For(pig).FootstepLoudness, NoiseKind.Footstep, pig);
    }

    private void Forget()
    {
        gone.Clear();
        foreach (PlayerAvatar pig in walkers.Keys)
            if (pig == null || !pigs.Contains(pig)) gone.Add(pig);
        foreach (PlayerAvatar pig in gone) walkers.Remove(pig);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instances.Clear();
}
