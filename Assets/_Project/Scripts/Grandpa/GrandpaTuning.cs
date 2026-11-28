using UnityEngine;

[CreateAssetMenu(menuName = "Svinki/Grandpa's Fridge/Grandpa Tuning")]
public sealed class GrandpaTuning : ScriptableObject
{
    public const string ResourcePath = "GrandpaFridge/GrandpaTuning";
    public const string AgentTypeName = "Grandpa";

    [Header("Level")]
    [Min(10f)] public float levelSeconds = 600f;

    [Header("Movement (pigs: walk 7, sprint 10, crouch 2.5 m/s)")]
    [Min(0.1f)] public float patrolSpeed = 1.6f;
    [Min(0.1f)] public float investigateSpeed = 3.5f;
    [Min(0.1f)] public float chaseSpeed = 8f;
    [Min(0.1f)] public float carrySpeed = 3f;
    [Min(0.1f)] public float acceleration = 24f;
    [Min(1f)] public float angularSpeed = 540f;
    [Tooltip("Seconds Grandpa stands at a patrol point before choosing the next one (minimum, maximum).")]
    public Vector2 patrolPause = new Vector2(1.5f, 4f);
    [Tooltip("Ground speed at which the Walk clip's feet match the floor (measured from the clip: 1.22 m/s). Faster movement speeds the clip up until a Run clip exists.")]
    [Min(0.1f)] public float walkClipSpeed = 1.22f;
    [Min(1f)] public float maxLocomotionRate = 3f;

    [Header("Vision")]
    [Min(1f)] public float sightDistance = 20f;
    [Range(10f, 360f)] public float sightAngle = 110f;
    [Tooltip("Sight distance multiplier for a fully crouched pig.")]
    [Range(0.1f, 1f)] public float crouchedSightMultiplier = 0.55f;
    [Tooltip("A pig closer than this is noticed even outside the view cone.")]
    [Min(0f)] public float closeAwareness = 2.5f;
    [Tooltip("Seconds after losing sight during which Grandpa still knows where the pig turned.")]
    [Min(0f)] public float trackAfterLost = 0.5f;
    [Tooltip("Seconds Grandpa shakes his fist at a pig he just noticed before the chase starts.")]
    [Min(0f)] public float noticeSeconds = 0.7f;

    [Header("Search")]
    [Min(0f)] public float searchDuration = 8f;
    [Min(0f)] public float searchRadius = 5f;
    [Min(0f)] public float lookAroundTime = 1.2f;
    [Tooltip("Seconds Grandpa may stand unable to reach a pig before he gives up on it.")]
    [Min(0.5f)] public float stuckSeconds = 2.5f;

    [Header("Stamina")]
    [Tooltip("Seconds of continuous chasing before Grandpa has to catch his breath.")]
    [Min(1f)] public float chaseStaminaSeconds = 14f;
    [Min(0f)] public float windedSeconds = 3f;

    [Header("Catch (grab with both hands)")]
    [Tooltip("Grandpa starts the grab when the pig is this close.")]
    [Min(0.5f)] public float catchRange = 1.9f;
    [Tooltip("Seconds into the Catch clip when the grab succeeds or turns into Catch_Miss.")]
    [Min(0f)] public float catchDecisionTime = 0.4f;
    [Tooltip("The pig must still be this close at the decision moment.")]
    [Min(0.5f)] public float catchReach = 2.3f;
    [Range(5f, 180f)] public float catchArc = 80f;

    [Header("Stick sweep (knocks pigs down, works on the move)")]
    [Min(0.5f)] public float sweepRange = 2.7f;
    [Min(0f)] public float sweepHitTime = 0.38f;
    [Min(0.5f)] public float sweepReach = 2.6f;
    [Range(5f, 180f)] public float sweepArc = 140f;

    [Header("Stick chop (against a pig that stands still)")]
    [Min(0.5f)] public float chopRange = 3f;
    [Min(0f)] public float chopHitTime = 0.62f;
    [Min(0.5f)] public float chopReach = 3.2f;
    [Range(5f, 180f)] public float chopArc = 40f;
    [Min(0f)] public float attackCooldown = 1.2f;

    [Header("Carrying a pig")]
    [Tooltip("Seconds into Release_Floor when the pig leaves Grandpa's hands.")]
    [Min(0f)] public float releaseFloorTime = 1.3f;
    [Tooltip("Seconds Grandpa leaves a freed pig alone.")]
    [Min(0f)] public float afterReleaseIgnoreSeconds = 8f;
    [Tooltip("Grandpa puts the pig down where he stands if the walk takes longer than this.")]
    [Min(1f)] public float carryTimeout = 40f;
    [Tooltip("Looping pose of a pig held in Grandpa's hands.")]
    public AnimationClip pigStruggleClip;

    [Header("Capture (stage 4)")]
    [Tooltip("Execution timer per placement: first, second; the third placement kills at once.")]
    public float[] executionSeconds = { 60f, 30f };
    [Min(0f)] public float rescueHoldSeconds = 3f;
    [Min(0f)] public float rescueImmunitySeconds = 5f;

    [Header("Anger (0-100)")]
    [Min(0f)] public float angerPerBreak = 8f;
    [Min(0f)] public float angerPerAnomaly = 4f;
    [Min(0f)] public float angerPerSighting = 3f;
    [Min(0f)] public float angerPerEscape = 5f;
    [Min(0f)] public float angerDecayPerSecond = 0.5f;
    [Tooltip("Chase speed multiplier at full anger.")]
    [Min(1f)] public float angrySpeedMultiplier = 1.15f;
    [Tooltip("Hearing multiplier at full anger.")]
    [Min(1f)] public float angryHearingMultiplier = 1.3f;

    [Header("Noise pigs make (metres at which Grandpa just hears it in the open)")]
    [Min(0f)] public float crouchStepLoudness = 0f;
    [Min(0f)] public float walkStepLoudness = 6f;
    [Min(0f)] public float runStepLoudness = 14f;
    [Min(0f)] public float landingLoudness = 9f;
    [Min(0f)] public float fallLoudness = 10f;
    [Tooltip("A pig moving at least this fast is running.")]
    [Min(0f)] public float runSpeedThreshold = 8.5f;
    [Tooltip("Metres of walking between two footstep sounds.")]
    [Min(0.2f)] public float stepLength = 2.4f;
    [Tooltip("Seconds in the air before a landing is loud enough to count.")]
    [Min(0f)] public float landingAirTime = 0.3f;

    [Header("Hearing")]
    [Min(0f)] public float hearingMultiplier = 1f;
    [Range(0f, 1f)] public float dozingHearingMultiplier = 0.5f;
    [Tooltip("Metres of extra distance each wall or floor between the sound and Grandpa counts for.")]
    [Min(0f)] public float wallMuffle = 4f;
    [Min(0)] public int maxMufflingWalls = 3;
    [Tooltip("Loudness divided by muffled distance: 1 is barely heard. From this value he walks over to check.")]
    [Min(1f)] public float clearNoiseLevel = 1.6f;
    [Tooltip("From this value he runs to the sound.")]
    [Min(1f)] public float loudNoiseLevel = 3f;
    [Tooltip("How much one faint sound fills his attention; at 1 he goes to check.")]
    [Range(0f, 1f)] public float faintNoiseAttention = 0.25f;
    [Min(0f)] public float attentionDecayPerSecond = 0.15f;
    [Tooltip("Seconds he stands turned towards a faint sound.")]
    [Min(0f)] public float listenSeconds = 1.6f;
    [Tooltip("Seconds he may walk towards a sound before he starts searching where he is.")]
    [Min(1f)] public float checkNoiseTimeout = 12f;

    [Header("Traces of mischief")]
    [Min(0f)] public float traceSightDistance = 10f;
    [Tooltip("Seconds he stands over a trace before looking for the culprit.")]
    [Min(0f)] public float inspectSeconds = 1.2f;

    [Header("Dozing")]
    [Tooltip("Seconds of sleep at the start of a level (minimum, maximum).")]
    public Vector2 dozeAtStartSeconds = new Vector2(30f, 45f);
    [Tooltip("Seconds of a later nap (minimum, maximum).")]
    public Vector2 dozeSeconds = new Vector2(15f, 25f);
    [Tooltip("Patrol points visited between naps (minimum, maximum).")]
    public Vector2Int patrolPointsBetweenDozes = new Vector2Int(6, 9);
    [Tooltip("A pig this close wakes him even silently.")]
    [Min(0f)] public float dozeTouchDistance = 1.5f;

    [Header("Hiding places")]
    [Tooltip("A hidden pig is seen only from this close.")]
    [Min(0f)] public float hidingRevealDistance = 2f;
    [Tooltip("A pig he was looking at this many seconds before it hid has been seen hiding.")]
    [Min(0f)] public float hideSeenGrace = 0.8f;
    [Min(0)] public int hideChecksPerSearch = 2;
    [Tooltip("Hiding places farther than this from where he lost the pig are not checked.")]
    [Min(0f)] public float hideCheckRadius = 9f;
    [Min(0f)] public float hideCheckSeconds = 1.4f;
    [Tooltip("From the place he looks in, he can drag out a pig this close (arms and stick).")]
    [Min(0f)] public float hidePullReach = 4.6f;
    [Tooltip("A hiding place he has looked into is not checked again for this long.")]
    [Min(0f)] public float hideRecheckSeconds = 25f;

    [Header("Bushes")]
    [Tooltip("Share of normal speed a pig keeps while pushing through a bush.")]
    [Range(0.2f, 1f)] public float bushPigSpeed = 0.55f;
    [Tooltip("How far a bush leans when someone pushes through it, in degrees.")]
    [Min(0f)] public float bushSwayDegrees = 7f;
    [Tooltip("Seconds a bush keeps rustling after it was last touched.")]
    [Min(0.1f)] public float bushSettleSeconds = 0.9f;

    [Header("Movable things")]
    [Tooltip("Share of the runner's speed the smallest things take when they are run into.")]
    [Range(0f, 2f)] public float thingKickShare = 0.8f;
    [Tooltip("Share of the runner's speed the heaviest light things, such as chairs, take.")]
    [Range(0f, 2f)] public float thingChairKickShare = 0.3f;
    [Tooltip("A light thing never leaves the feet faster than this, metres per second.")]
    [Min(0f)] public float thingMaxKickSpeed = 6f;
    [Tooltip("Speed a light thing is pushed away with when someone stands in it, metres per second.")]
    [Min(0f)] public float thingNudgeSpeed = 0.9f;
    [Tooltip("Speed a heavy thing gets at the point where a runner hits it, metres per second.")]
    [Min(0f)] public float thingShoveSpeed = 0.9f;
    [Tooltip("Hits slower than this are silent, metres per second.")]
    [Min(0f)] public float thingQuietSpeed = 1.2f;
    [Tooltip("Loudness of a hit per metre per second for a weightless thing.")]
    [Min(0f)] public float thingLoudnessBase = 1.4f;
    [Tooltip("Extra loudness per metre per second for every tenfold of mass.")]
    [Min(0f)] public float thingLoudnessPerMassDecade = 2.4f;
    [Min(0f)] public float thingMaxLoudness = 24f;
    [Tooltip("Seconds between two sounds of the same thing.")]
    [Min(0f)] public float thingNoiseCooldown = 0.35f;
    [Tooltip("A thing left this far from its place is a trace of mischief, metres.")]
    [Min(0f)] public float thingOutOfPlaceDistance = 0.8f;
    [Tooltip("A thing left tipped over by this many degrees is a trace of mischief.")]
    [Range(0f, 180f)] public float thingTippedDegrees = 40f;
    [Tooltip("Things left out of place closer than this to a trace he has not seen yet count as the same mess, metres.")]
    [Min(0f)] public float thingTraceSpacing = 3f;

    [Header("Breaking things")]
    [Tooltip("A pig running into a breakable thing at this share of the run speed knocks a piece off.")]
    [Range(0.5f, 1.5f)] public float thingRamBreakShare = 0.95f;
    [Tooltip("A breakable thing hitting something this fast loses a piece, metres per second.")]
    [Min(0f)] public float thingBreakSpeed = 6.5f;
    [Tooltip("Speed a broken piece flies away with, metres per second.")]
    [Min(0f)] public float thingBreakFling = 1.6f;
    [Tooltip("Loudness of something breaking (metres at which Grandpa just hears it in the open).")]
    [Min(0f)] public float thingBreakLoudness = 16f;
    [Tooltip("Seconds before the same thing can lose another piece.")]
    [Min(0f)] public float thingBreakCooldown = 1.5f;
    [Tooltip("China, glass and mirrors shatter at this speed, metres per second. A fall from a table is about 6.")]
    [Min(0f)] public float thingFragileBreakSpeed = 2.8f;

    [Header("Cupboard doors")]
    [Tooltip("Seconds a cupboard door takes to swing open or shut.")]
    [Min(0.05f)] public float doorSeconds = 0.3f;
    [Tooltip("How far from its eyes a pig can reach a door, metres.")]
    [Min(0.5f)] public float doorReach = 4.5f;
    [Tooltip("Loudness of a door a pig opens or shuts (metres at which Grandpa just hears it in the open).")]
    [Min(0f)] public float doorLoudness = 3f;

    [Header("Cloth")]
    [Tooltip("How far beyond its body a walker stirs curtains, tablecloths and laundry, metres.")]
    [Min(0f)] public float clothReach = 0.45f;
    [Tooltip("Speed the cloth is pushed away from a body that touches it, metres per second.")]
    [Min(0f)] public float clothPush = 3f;
    [Tooltip("Share of the walker's own speed the cloth is dragged along with.")]
    [Range(0f, 1.5f)] public float clothDrag = 0.7f;
    [Tooltip("1 swings like real cloth of the same length; more swings faster.")]
    [Min(0.1f)] public float clothStiffness = 1f;
    [Tooltip("How quickly cloth comes to rest: 0 never stops, 1 stops without swinging back.")]
    [Range(0f, 1f)] public float clothDamping = 0.16f;
    [Tooltip("How strongly a push runs along the cloth to its neighbouring folds.")]
    [Min(0f)] public float clothSpread = 6f;
    [Tooltip("The farthest the hem can be pushed from where it hangs, metres.")]
    [Min(0f)] public float clothMaxOffset = 0.55f;

    [Header("Swinging things")]
    [Tooltip("Swing speed a full-speed bump gives a hanging thing, degrees per second.")]
    [Min(0f)] public float swingPushDegrees = 70f;
    [Tooltip("Share of that a picture or plate on a nail gets.")]
    [Range(0f, 1f)] public float swingNailShare = 0.35f;
    [Range(0f, 60f)] public float swingHookMaxDegrees = 28f;
    [Range(0f, 30f)] public float swingNailMaxDegrees = 9f;
    [Tooltip("1 swings like a real pendulum of the same length; more swings faster.")]
    [Min(0.1f)] public float swingStiffness = 1f;
    [Tooltip("How quickly a swing dies down: 0 never stops, 1 stops without swinging back.")]
    [Range(0f, 1f)] public float swingDampingRatio = 0.08f;
    [Tooltip("How far the pendulum of the big clock swings to each side, degrees.")]
    [Range(0f, 30f)] public float pendulumDegrees = 6f;
    [Tooltip("Seconds for one full swing of the clock pendulum.")]
    [Min(0.2f)] public float pendulumSeconds = 2f;

    private static GrandpaTuning cached;
    public static GrandpaTuning Current
    {
        get
        {
            if (cached == null) cached = Resources.Load<GrandpaTuning>(ResourcePath);
            if (cached == null) cached = CreateInstance<GrandpaTuning>();
            return cached;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache() => cached = null;
}
