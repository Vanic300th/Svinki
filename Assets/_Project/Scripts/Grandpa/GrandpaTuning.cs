using UnityEngine;

[CreateAssetMenu(menuName = "Svinki/Grandpa's Fridge/Grandpa Tuning")]
public sealed class GrandpaTuning : ScriptableObject
{
    public const string ResourcePath = "GrandpaFridge/GrandpaTuning";
    public const string AgentTypeName = "Grandpa";

    [Header("Level")]
    [Min(10f)] public float levelSeconds = 600f;
    [Tooltip("Share of all the food laid out on a level that a lone pig must eat to meet the quota.")]
    [Range(0.05f, 1f)] public float quotaShareSolo = 0.29f;
    [Tooltip("Extra share of the food for every pig after the first.")]
    [Range(0f, 0.5f)] public float quotaSharePerPig = 0.135f;
    [Tooltip("The quota never asks for more than this share of the food.")]
    [Range(0.05f, 1f)] public float quotaShareMost = 0.45f;
    [Tooltip("The quota is rounded to a multiple of this much fullness.")]
    [Min(1f)] public float quotaStep = 5f;
    [Tooltip("How many dishes Grandpa has already started when a level begins (fewest, most). They lie half-eaten on his snack spots.")]
    public Vector2Int grandpaSnacks = new Vector2Int(5, 8);
    [Tooltip("Seconds every living pig must stay at the open burrow before the level ends.")]
    [Min(0f)] public float escapeHoldSeconds = 3f;
    [Tooltip("Seconds the level results stay on screen before everyone returns to the lobby.")]
    [Min(1f)] public float resultsSeconds = 9f;

    [Header("Points (before the team share and the pig's fate)")]
    [Tooltip("Points for each unit of fullness a pig ate.")]
    [Min(0f)] public float pointsPerFullness = 10f;
    [Tooltip("Points for every captive the pig freed.")]
    [Min(0f)] public float pointsPerRescue = 40f;
    [Tooltip("Points for every time the pig broke free on its own.")]
    [Min(0f)] public float pointsPerBreakFree = 25f;
    [Tooltip("Points for every time the pig's pepper made Grandpa sneeze.")]
    [Min(0f)] public float pointsPerPepper = 20f;
    [Tooltip("Points for every second Grandpa chased the pig.")]
    [Min(0f)] public float pointsPerChaseSecond = 2f;
    [Tooltip("Points for every second the pig hauled heavy food.")]
    [Min(0f)] public float pointsPerHaulSecond = 1.5f;
    [Tooltip("Points for a pig Grandpa never spotted.")]
    [Min(0f)] public float pointsUnspotted = 30f;
    [Tooltip("Random points added to each pig that scored anything (fewest, most).")]
    public Vector2Int pointsJitter = new Vector2Int(1, 9);

    [Header("Movement (pigs: walk 7, sprint 10, crouch 2.5 m/s)")]
    [Min(0.1f)] public float patrolSpeed = 1.8f;
    [Min(0.1f)] public float investigateSpeed = 3.9f;
    [Min(0.1f)] public float chaseSpeed = 8f;
    [Min(0.1f)] public float carrySpeed = 3.35f;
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
    [Tooltip("Share of chase speed Grandpa gains for every second he chases the same pig (pauses and catching his breath included).")]
    [Min(0f)] public float pursuitSpeedPerSecond = 0.025f;
    [Tooltip("Largest chase speed multiplier from chasing the same pig. Pigs sprint at 10 m/s, so above 1.25 he catches a sprinting pig.")]
    [Min(1f)] public float pursuitSpeedMax = 1.4f;
    [Tooltip("Seconds without chasing that pig after which Grandpa's head start resets.")]
    [Min(0f)] public float pursuitForgetSeconds = 20f;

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

    [Header("Execution places")]
    [Tooltip("Execution timer per placement: first, second; the third placement kills at once. When it runs out the pig dies.")]
    public float[] executionSeconds = { 25f, 20f };
    [Tooltip("The shortest the two timers get on later levels.")]
    public float[] executionMinimumSeconds = { 25f, 20f };
    [Tooltip("When every living pig sits in a place and none is in Grandpa's hands, all captives play the escape game on one shared timer: this many seconds per captive. Each pig that gets out takes the same amount off.")]
    [Min(1f)] public float lastChanceSeconds = 10f;
    [Tooltip("Share of the timers kept on each next level.")]
    [Range(0.5f, 1f)] public float executionLevelShare = 0.9f;
    [Tooltip("Seconds into Release_Fire when the pig leaves Grandpa's hands (stove, spit).")]
    [Min(0f)] public float releaseFireTime = 1.1f;
    [Tooltip("Seconds into Release_Table when the pig leaves Grandpa's hands (table, rack).")]
    [Min(0f)] public float releaseTableTime = 1.3f;
    [Tooltip("Seconds Grandpa admires a pig he has just put in its place before he walks away.")]
    [Min(0f)] public float executionWatchSeconds = 2.5f;
    [Tooltip("Seconds the pig takes to settle into its place.")]
    [Min(0.05f)] public float executionSettleSeconds = 0.35f;
    [Tooltip("Share of the struggle clip's speed a captive moves with while the first timer runs.")]
    [Range(0f, 2f)] public float captiveStruggleRate = 0.45f;

    [Header("Rescue")]
    [Min(0f)] public float rescueHoldSeconds = 3f;
    [Tooltip("Seconds Grandpa leaves a rescued or escaped pig alone.")]
    [Min(0f)] public float rescueImmunitySeconds = 5f;
    [Tooltip("How far from its eyes a pig can reach a captive, metres.")]
    [Min(0.5f)] public float rescueReach = 4.5f;
    [Tooltip("Loudness of freeing a captive (metres at which Grandpa just hears it in the open).")]
    [Min(0f)] public float rescueLoudness = 8f;
    [Tooltip("Seconds between two sounds of the same rescue.")]
    [Min(0.2f)] public float rescueNoiseInterval = 1f;

    [Header("Breaking free")]
    [Tooltip("Hits in a row that free the pig in the arrow game.")]
    [Min(1)] public int arrowHitsNeeded = 4;
    [Tooltip("Width of the target zone as a share of the bar while Grandpa is calm.")]
    [Range(0.02f, 0.6f)] public float arrowZoneShare = 0.15f;
    [Tooltip("Width of the target zone at full anger.")]
    [Range(0.02f, 0.6f)] public float angryArrowZoneShare = 0.09f;
    [Tooltip("Seconds the marker takes to cross the bar.")]
    [Min(0.2f)] public float arrowSweepSeconds = 1f;
    [Tooltip("Share of the bar one key press fills in the mashing game.")]
    [Range(0.005f, 0.5f)] public float mashFillPerPress = 0.03f;
    [Tooltip("Share of the bar that drains every second in the mashing game.")]
    [Range(0f, 1f)] public float mashDrainPerSecond = 0.12f;
    [Tooltip("Swings in a row that free the pig in the rocking game.")]
    [Min(1)] public int rockBeatsNeeded = 8;
    [Tooltip("Seconds from one side of the swing to the other.")]
    [Min(0.2f)] public float rockBeatSeconds = 0.5f;
    [Tooltip("Share of a swing around its end during which the key press counts.")]
    [Range(0.05f, 1f)] public float rockWindowShare = 0.35f;
    [Tooltip("Extra hits in a row the arrow game needs for each capture after the first.")]
    [Min(0)] public int arrowHitsPerCatch = 1;
    [Tooltip("Extra swings in a row the rocking game needs for each capture after the first.")]
    [Min(0)] public int rockBeatsPerCatch = 3;
    [Tooltip("Share by which one press fills less in the mashing game for each capture after the first.")]
    [Range(0f, 0.8f)] public float mashSlowdownPerCatch = 0.25f;
    [Tooltip("Seconds taken off the execution timer for a miss while breaking free from a place.")]
    [Min(0f)] public float escapeMissPenaltySeconds = 4f;
    [Tooltip("The host rejects a win reported sooner than this after the game began.")]
    [Min(0f)] public float escapeMinimumSeconds = 2.5f;
    [Tooltip("Seconds Grandpa fumbles after a pig wriggles out of his hands.")]
    [Min(0f)] public float fumbleSeconds = 1.2f;

    [Header("Food")]
    [Tooltip("Cores, bones and empty tins that stay on a level at once; the oldest crumble away.")]
    [Min(0)] public int leftoverLimit = 30;
    [Tooltip("Food spots no higher than this above the floor count as low.")]
    [Min(0f)] public float lowSpotHeight = 1.2f;
    [Tooltip("How much likelier a dish is laid on a low open spot than on a high one or one tucked away in a stash or the fridge.")]
    [Min(1f)] public float lowSpotWeight = 2f;

    [Header("Carrying on the beam: big dishes")]
    [Tooltip("Pigs that can carry one big dish or one thing together.")]
    [Range(1, 6)] public int carryMaxCarriers = 3;
    [Tooltip("Gap between a pig's eyes and the near side of the dish it carries, metres.")]
    [Min(0f)] public float carryReach = 0.45f;
    [Tooltip("How far below the eyes a carried dish hangs, metres.")]
    [Min(0f)] public float carryDrop = 0.55f;
    [Tooltip("How far a carried dish rises or sinks when the pig looks up or down, metres.")]
    [Min(0f)] public float carryPitchLift = 0.35f;
    [Tooltip("Pull towards the hands for every metre the dish is off, metres per second squared.")]
    [Min(0f)] public float carrySpring = 70f;
    [Tooltip("How quickly a carried dish stops swinging.")]
    [Min(0f)] public float carryDamping = 11f;
    [Tooltip("Strongest pull on a lifted dish, metres per second squared.")]
    [Min(0f)] public float carryMaxAcceleration = 30f;
    [Tooltip("Strongest pull on a dish dragged along the floor, metres per second squared.")]
    [Min(0f)] public float carryDragAcceleration = 12f;
    [Tooltip("Share of its weight a dragged dish loses for every unit of the carriers' strength.")]
    [Range(0f, 1f)] public float carryDragLift = 0.8f;
    [Tooltip("Highest edge a dragged dish is pulled over, like a doorstep or the rim of a garden bed, metres.")]
    [Min(0f)] public float carryDragStep = 0.15f;
    [Tooltip("Turning pull for every radian the dish is off.")]
    [Min(0f)] public float carryTurnSpring = 40f;
    [Tooltip("How quickly a carried dish stops turning.")]
    [Min(0f)] public float carryTurnDamping = 9f;
    [Tooltip("A pig this far from where it holds the dish starts losing it, metres.")]
    [Min(0.2f)] public float carrySlipDistance = 1.3f;
    [Tooltip("Seconds a pig keeps hold while too far before the dish slips away.")]
    [Min(0f)] public float carrySlipSeconds = 0.4f;
    [Tooltip("Loudness of a dish dragged along the floor (metres at which Grandpa just hears it in the open).")]
    [Min(0f)] public float carryScrapeLoudness = 8f;
    [Tooltip("Seconds between two scraping sounds of a dragged dish.")]
    [Min(0.05f)] public float carryScrapeInterval = 0.5f;
    [Tooltip("A dragged dish slower than this makes no sound, metres per second.")]
    [Min(0f)] public float carryScrapeQuietSpeed = 0.3f;
    [Tooltip("Seconds between two messages about a moving dish.")]
    [Min(0.02f)] public float carrySendInterval = 0.05f;
    [Tooltip("How quickly guests catch up with a moving dish.")]
    [Min(1f)] public float carryFollowSharpness = 18f;
    [Tooltip("Seconds of delay a carrying guest's own view makes up for, on top of the ping.")]
    [Min(0f)] public float carryLagCompensation = 0.1f;

    [Header("Carrying on the beam: small food, furniture, finds")]
    [Tooltip("A pig drags along the floor things up to this many times heavier than it lifts.")]
    [Min(1f)] public float carryDragShare = 6f;
    [Tooltip("From this many times more strength than a thing needs, it hangs light: no slowdown and the quickest spring.")]
    [Min(1.1f)] public float carryEasyStrength = 3f;
    [Tooltip("Share of the pig's speed left with the heaviest thing it still lifts.")]
    [Range(0.1f, 1f)] public float carryLoadedSpeed = 0.75f;
    [Tooltip("Share of the pig's speed left with the heaviest thing it still drags.")]
    [Range(0.1f, 1f)] public float carryDraggingSpeed = 0.3f;
    [Tooltip("Share of its weight the beam takes off furniture it can only just drag. Less makes the furniture lag and slip away.")]
    [Range(0f, 1f)] public float carryFurnitureLift = 0.55f;
    [Tooltip("Spring, damping and strongest pull for a light thing. Heavier ones move towards the numbers of the big dishes.")]
    [Min(0f)] public float carryEasySpring = 130f;
    [Min(0f)] public float carryEasyDamping = 15f;
    [Min(0f)] public float carryEasyAcceleration = 75f;
    [Tooltip("Gap between a pig's eyes and the near side of small food, metres. Things are never held closer.")]
    [Min(0.1f)] public float carryNearest = 1.05f;
    [Tooltip("Shortest beam for the biggest furniture, so that it does not block the view, metres. Smaller things come closer.")]
    [Min(0.1f)] public float carryFurnitureNearest = 1.35f;
    [Tooltip("Longest beam: a thing grabbed from further away is pulled up to this distance, metres.")]
    [Min(0.5f)] public float carryFarthest = 2f;
    [Tooltip("How far above and below the horizon the beam follows the look, degrees.")]
    [Range(0f, 89f)] public float carryLookUp = 50f;
    [Range(0f, 89f)] public float carryLookDown = 55f;
    [Tooltip("How far below the middle of the view the load hangs, metres.")]
    [Min(0f)] public float carryLookDrop = 0.14f;
    [Tooltip("Where small food hangs while the pig eats it: gap to its near side and drop below the eyes, metres.")]
    [Min(0f)] public float carryMouthReach = 0.28f;
    [Min(0f)] public float carryMouthDrop = 0.2f;
    [Tooltip("A load this far from where the beam points starts slipping away, metres.")]
    [Min(0.2f)] public float carryLookSlipDistance = 1.7f;
    [Tooltip("How much a lifted thing leans while it lags behind: degrees per metre and the most.")]
    [Min(0f)] public float carrySwayPerMetre = 45f;
    [Range(0f, 60f)] public float carrySwayMost = 20f;
    [Tooltip("From how far a pig can catch a thing with the beam, metres.")]
    [Min(0.5f)] public float carryGrabReach = 2.8f;

    [Header("Eating noise and leftovers as traces")]
    [Tooltip("How loud one mouthful is for Grandpa before the pig's class and pose change it. Walking is 6. Bigger classes chew as loud as they step.")]
    [Min(0f)] public float chewLoudness = 5f;
    [Tooltip("Seconds between two mouthfuls Grandpa can hear.")]
    [Min(0.1f)] public float chewInterval = 0.8f;
    [Tooltip("Share of the loudness left when the pig eats crouched.")]
    [Range(0f, 1f)] public float chewCrouchShare = 0.5f;
    [Tooltip("Share of the loudness left when the pig eats inside a hiding place.")]
    [Range(0f, 1f)] public float chewHiddenShare = 0.35f;
    [Tooltip("Extra loudness for every other pig chewing the same dish at the same time, as a share of one mouthful.")]
    [Min(0f)] public float chewCrowdBoost = 0.3f;

    [Header("Pepper")]
    [Tooltip("Seconds Grandpa sneezes after a pig throws pepper at him.")]
    [Min(0f)] public float pepperStunSeconds = 3.5f;
    [Tooltip("How far from its eyes a pig can reach a pepper tin, metres.")]
    [Min(0.5f)] public float pepperReach = 3.5f;

    [Header("Traps (poured milk, scattered peas)")]
    [Tooltip("How far in front of itself a pig empties the dish, metres to the middle of the trap.")]
    [Min(0.3f)] public float trapThrowDistance = 1.2f;
    [Tooltip("Size of the trap the last portion of a dish leaves, as a share of a full one.")]
    [Range(0.2f, 1f)] public float trapSmallestShare = 0.55f;
    [Tooltip("How loud pouring milk is for Grandpa. Walking is 6.")]
    [Min(0f)] public float pourLoudness = 5f;
    [Tooltip("How loud scattering peas is for Grandpa.")]
    [Min(0f)] public float scatterLoudness = 11f;
    [Tooltip("Grandpa falls only while he moves at least this fast, metres per second.")]
    [Min(0f)] public float trapFallSpeed = 1.2f;
    [Tooltip("How far outside the edge of a trap a foot still lands in it, metres. X for Grandpa, Y for a pig.")]
    public Vector2 trapFootReach = new Vector2(0.35f, 0.1f);
    [Tooltip("Share of the fall clip after which Grandpa is back on his feet and hunts again.")]
    [Range(0.5f, 1f)] public float trapRiseShare = 0.93f;
    [Min(0f)] public float angerPerFall = 10f;
    [Tooltip("From how far a calm Grandpa notices a trap on the floor, metres.")]
    [Min(0f)] public float trapSightDistance = 7f;
    [Min(0f)] public float angerPerTrap = 3f;
    [Tooltip("Seconds he stands scolding a trap he has noticed.")]
    [Min(0f)] public float trapScoldSeconds = 1.6f;
    [Tooltip("How far ahead along his way a calm Grandpa looks for a trap to walk around, metres.")]
    [Min(0.5f)] public float trapLookAhead = 4f;
    [Tooltip("Gap a calm Grandpa keeps to a trap he walks around, metres.")]
    [Min(0f)] public float trapSidestepGap = 0.3f;
    [Tooltip("Seconds a pig lies after it runs through a trap. Walking and crouching pigs pass.")]
    [Min(0.2f)] public float pigSlipSeconds = 1.5f;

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
    [Min(0f)] public float hearingMultiplier = 1.15f;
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
    [Tooltip("A pig running into a breakable thing at this speed times its class furniture impact knocks a piece off, metres per second.")]
    [Min(0f)] public float thingRamBreakSpeed = 10f;
    [Tooltip("Light things at least this heavy, such as chairs, crates and stools, are solid for a pig that walks into them or lands on top, kilograms.")]
    [Min(0f)] public float thingSturdyMass = 15f;
    [Tooltip("A pig at least this fast runs through chairs, crates and other sturdy light things and knocks them aside instead of bumping into them, metres per second.")]
    [Min(0f)] public float thingBargeSpeed = 8.4f;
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

    [Header("House doors")]
    [Tooltip("Spring that swings a heavy house door. Higher is faster.")]
    [Min(1f)] public float heavyDoorStiffness = 20f;
    [Tooltip("Brake on the swing. Lower lets the door swing past and settle back; about 6.7 overshoots by 3 degrees.")]
    [Min(0.1f)] public float heavyDoorDamping = 6.7f;
    [Tooltip("Share of its speed a slammed door keeps when it rebounds off the frame.")]
    [Range(0f, 0.9f)] public float heavyDoorBounce = 0.25f;
    [Tooltip("Seconds before a heavy door can be used again.")]
    [Min(0.05f)] public float heavyDoorSeconds = 0.6f;
    [Tooltip("Loudness of a heavy door a pig opens or shuts (metres at which Grandpa just hears it in the open).")]
    [Min(0f)] public float heavyDoorLoudness = 6f;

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
