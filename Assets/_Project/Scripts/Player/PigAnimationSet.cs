using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Svinki/Pig Animation Set", fileName = "PigAnimationSet")]
public sealed class PigAnimationSet : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public AnimationClip clip;
        [Tooltip("Bone paths under the pig model root that this clip moves. Filled by Svinki > Pigs > Build pig action clips.")]
        public string[] bones = Array.Empty<string>();
        [Tooltip("The clip lowers or shifts the hips.")]
        public bool movesHips;
        [Tooltip("Pushes the forelegs out of the head and limits how far they twist. Off for clips that touch the face on purpose.")]
        public bool keepArmsClear = true;
        [Min(0f)] public float fadeIn = .15f;
        [Min(0f)] public float fadeOut = .2f;
        [Range(0f, 1f)] public float weight = 1f;
        [Min(.1f)] public float speed = 1f;
        [Tooltip("Adds the clip on top of the code pose instead of replacing it.")]
        public bool additive;
        [Tooltip("While the pig moves, its own steps drive the legs and hips and the clip moves only the upper body.")]
        public bool upperBodyOnMove;

        public bool IsValid => clip != null && bones != null && bones.Length > 0;
        public float Length => clip != null ? clip.length / speed : 0f;
    }

    [Serializable]
    public sealed class Life
    {
        [Tooltip("Ear jiggle from steps, jumps and landings.")]
        [Range(0f, 3f)] public float earBounce = 1f;
        [Tooltip("Ear flapping and streaming back while walking and running.")]
        [Range(0f, 3f)] public float earRunFlap = 1f;
        [Tooltip("Ear spring stiffness, radians per second.")]
        [Min(5f)] public float earSpringFrequency = 30f;
        [Tooltip("Ear spring damping. Lower keeps the ears wobbling longer.")]
        [Min(.5f)] public float earSpringDamping = 4.5f;
        [Tooltip("Head nod on impacts, step bob and looking into turns.")]
        [Range(0f, 3f)] public float headBob = 1f;
        [Tooltip("Body lean when speeding up, braking and turning.")]
        [Range(0f, 3f)] public float bodyLean = 1f;
        [Tooltip("Hooves flopping behind the arm swing.")]
        [Range(0f, 3f)] public float handFlop = 1f;
        [Tooltip("Arms up and flapping while airborne.")]
        [Range(0f, 3f)] public float airPose = 1f;
        [Tooltip("Heavy side-to-side waddle at a walk: the weight rolls over the standing hoof.")]
        [Range(0f, 3f)] public float waddle = 1f;
        [Tooltip("Leaning back while running, belly first, with the head, forelegs and ears trailing behind.")]
        [Range(0f, 3f)] public float runLeanBack = 1f;
        [Tooltip("Body thrown forward and springing back after a sudden stop.")]
        [Range(0f, 3f)] public float stopLurch = 1f;
        [Tooltip("Belly bounce on take-off, landing and sudden stops.")]
        [Range(0f, 3f)] public float bellyJiggle = 1f;
        [Tooltip("Seconds the upper body takes to settle after running, landing, carrying or a cancelled emote. Kneeling and lying down take a little longer.")]
        [Range(.1f, 1f)] public float releaseTime = .35f;
    }

    [Header("Walk, run and jump")]
    public Life life = new Life();

    [Header("Forelegs")]
    [Tooltip("Largest twist of a foreleg bone around its own length, in degrees, after a clip poses it.")]
    [Range(20f, 180f)] public float armTwistLimit = 70f;

    [Header("Hands")]
    public Entry pickup = new Entry();
    public Entry throwItem = new Entry { fadeIn = .05f };

    [Header("Idle")]
    public Entry[] idleFidgets = Array.Empty<Entry>();
    [Tooltip("Seconds of standing still before a random idle fidget plays (min, max).")]
    public Vector2 idleDelay = new Vector2(6f, 10f);
    [Tooltip("Below this ground speed the pig counts as standing still.")]
    [Min(0f)] public float stillSpeed = .05f;
    [Tooltip("Fade time when movement or an emote interrupts an idle fidget.")]
    [Min(0f)] public float cancelFade = .15f;

    [Header("Eating")]
    public Entry eatCrunchy = new Entry { fadeIn = .2f, fadeOut = .25f };
    public Entry eatSoft = new Entry { fadeIn = .2f, fadeOut = .25f };
    public Entry eatPlate = new Entry { fadeIn = .25f, fadeOut = .3f };
    public Entry eatDrink = new Entry { fadeIn = .25f, fadeOut = .3f };
    public Entry eatBigDish = new Entry { fadeIn = .25f, fadeOut = .3f };
    [Tooltip("Dishes eaten from a plate with the snout instead of bitten from the hoof.")]
    public FoodDefinition[] plateFoods = Array.Empty<FoodDefinition>();
    [Tooltip("Snout centre from the head bone, in pig model space. The head turns it towards the food.")]
    public Vector3 snout = new Vector3(0f, .174f, .552f);
    [Tooltip("Largest head turn towards the food, degrees.")]
    [Range(0f, 90f)] public float foodAim = 45f;
    [Tooltip("Share of the turn towards the food taken by the spine. The head takes the rest.")]
    [Range(0f, 1f)] public float foodAimSpine = .35f;
    [Tooltip("How fast the head settles on the food. Low keeps the bites and chewing visible.")]
    [Min(.1f)] public float foodAimSharpness = 3f;

    [Header("Eating on the move")]
    public Entry eatWalk = new Entry { fadeIn = .25f, fadeOut = .25f, upperBodyOnMove = true };
    public Entry eatJog = new Entry { fadeIn = .25f, fadeOut = .25f, upperBodyOnMove = true };
    public Entry eatSprint = new Entry { fadeIn = .25f, fadeOut = .25f, upperBodyOnMove = true };
    public Entry eatCrouch = new Entry { fadeIn = .25f, fadeOut = .25f, upperBodyOnMove = true };
    public Entry eatCrouchWalk = new Entry { fadeIn = .25f, fadeOut = .25f, upperBodyOnMove = true };
    [Tooltip("Ground speed divided by the class speed above which an eating pig walks, metres per second.")]
    [Min(0f)] public float eatWalkSpeed = .5f;
    [Tooltip("Ground speed divided by the class speed above which an eating pig jogs, metres per second.")]
    [Min(0f)] public float eatJogSpeed = 3.7f;
    [Tooltip("Ground speed divided by the class speed above which an eating pig sprints, metres per second.")]
    [Min(0f)] public float eatSprintSpeed = 4.2f;
    [Tooltip("How far past a speed above the pig must go before its eating gait changes, metres per second.")]
    [Min(0f)] public float eatGaitMargin = .2f;

    [Header("Heavy dishes")]
    public Entry carryHeavy = new Entry { fadeIn = .3f, fadeOut = .3f };
    public Entry carryDrag = new Entry { fadeIn = .3f, fadeOut = .3f };
    [Tooltip("Drag clip speed when the pigs dragging the dish have no lifting strength at all.")]
    [Min(.1f)] public float dragStrainSpeed = 1.35f;

    [Header("Caught by Grandpa")]
    [Tooltip("Played while Grandpa carries the pig.")]
    public Entry struggle = new Entry();
    [Tooltip("Played in the oven. The slot places and turns the body, the clip moves the head, legs and arms.")]
    public Entry inOven = new Entry();
    [Tooltip("Played on the spit. The slot places and turns the body, the clip moves the head, legs and arms.")]
    public Entry onSpit = new Entry();
    [Tooltip("Played on the table. The slot places and turns the body, the clip moves the head, legs and arms.")]
    public Entry onTable = new Entry();
    [Tooltip("Played on the rack. The slot places and turns the body, the clip moves the head, legs and arms.")]
    public Entry onRack = new Entry();
    [Tooltip("Played once when other pigs free the pig from the spit or the rack.")]
    public Entry breakFree = new Entry { fadeIn = 0f, fadeOut = .3f };
    [Tooltip("Played once when the pig gets out of Grandpa's hands, the oven or off the table.")]
    public Entry escape = new Entry { fadeIn = .1f, fadeOut = .3f };

    [Header("Fear")]
    public Entry fear = new Entry { additive = true, fadeIn = 0f, fadeOut = 0f };
    [Tooltip("Fear starts at this distance from Grandpa, metres.")]
    [Min(.5f)] public float grandpaFearRadius = 8f;
    [Tooltip("Fear starts at this distance from a mannequin, metres.")]
    [Min(.5f)] public float mannequinFearRadius = 5f;
    [Tooltip("Fear multiplier while Grandpa patrols, waits or gives up.")]
    [Range(0f, 1f)] public float calmGrandpa = .4f;
    [Tooltip("Fear multiplier while Grandpa has noticed something, investigates or searches.")]
    [Range(0f, 1f)] public float alertGrandpa = .75f;
    [Tooltip("Fear rise and fall per second.")]
    public Vector2 fearSpeed = new Vector2(3f, .7f);
    [Tooltip("Seconds between threat scans.")]
    [Min(.02f)] public float fearScan = .15f;

    public Entry Captive(ExecutionKind kind) => kind switch
    {
        ExecutionKind.Stove => inOven,
        ExecutionKind.Spit => onSpit,
        ExecutionKind.Table => onTable,
        _ => onRack
    };

    public Entry Freed(ExecutionPoint from) =>
        from != null && (from.Kind == ExecutionKind.Spit || from.Kind == ExecutionKind.Rack) ? breakFree : escape;
}
