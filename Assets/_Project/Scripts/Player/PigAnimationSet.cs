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
        [Min(0f)] public float fadeIn = .15f;
        [Min(0f)] public float fadeOut = .2f;
        [Range(0f, 1f)] public float weight = 1f;
        [Min(.1f)] public float speed = 1f;
        [Tooltip("Adds the clip on top of the code pose instead of replacing it.")]
        public bool additive;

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
    }

    [Header("Walk, run and jump")]
    public Life life = new Life();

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

    [Header("Heavy dishes")]
    public Entry carryHeavy = new Entry { fadeIn = .3f, fadeOut = .3f };
    public Entry carryDrag = new Entry { fadeIn = .3f, fadeOut = .3f };
    [Tooltip("Drag clip speed when the pigs dragging the dish have no lifting strength at all.")]
    [Min(.1f)] public float dragStrainSpeed = 1.35f;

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
}
