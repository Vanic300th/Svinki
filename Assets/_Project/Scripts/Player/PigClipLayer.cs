using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(130)]
public sealed class PigClipLayer : MonoBehaviour
{
    [SerializeField] private PigAnimationSet animations;

    private sealed class Track
    {
        public PigAnimationSet.Entry entry;
        public Transform[] bones;
        public bool[] legs;
        public Quaternion[] cache;
        public Quaternion[] rest;
    }

    private sealed class Layer
    {
        public Track track;
        public float time, weight, fadeSpeed, rate = 1f;
        public bool leaving, looping;
    }

    private static GrandpaBrain[] brains = System.Array.Empty<GrandpaBrain>();
    private static MannequinBrain[] mannequins = System.Array.Empty<MannequinBrain>();
    private static float nextThreatScan;

    private readonly Dictionary<PigAnimationSet.Entry, Track> tracks = new Dictionary<PigAnimationSet.Entry, Track>();
    private readonly List<PlayerAvatar> eaters = new List<PlayerAvatar>();
    private readonly List<Renderer> foodParts = new List<Renderer>();
    private PigMotion motion;
    private Transform visual, hips, spine, head;
    private Vector3 hipsRest;
    private Quaternion headRestInverse = Quaternion.identity;
    private GrayboxPlayerController motor;
    private NetworkPlayer network;
    private PlayerAvatar avatar;
    private PlayerKnockdown knockdown;
    private PlayerBallForm ball;
    private PigCapture capture;
    private PlayerLobbyHands lobbyHands;
    private PlayerMonkeyCarry monkey;
    private PlayerMannequinCarry mannequin;
    private Layer active, loop;
    private readonly List<Layer> fadingLoops = new List<Layer>();
    private readonly List<Layer> fadingShots = new List<Layer>();
    private static readonly System.Predicate<Layer> Faded = layer => layer.weight <= 0f;
    private Object lastHeld;
    private bool handsReady, restReady;
    private float stillFor, nextFidget, footing = 1f, pace;
    private int lastFidget = -1;
    private Quaternion foodAim = Quaternion.identity;
    private float aimWeight, fear, fearTarget, fearTime, nextFearScan;

    public bool IsPlaying => active != null || fadingShots.Count > 0;
    public PigAnimationSet Animations => animations;
    public float Fear => fear;

    private void Awake()
    {
        motion = GetComponent<PigMotion>();
        motor = GetComponentInParent<GrayboxPlayerController>();
        network = GetComponentInParent<NetworkPlayer>();
        avatar = GetComponentInParent<PlayerAvatar>();
        knockdown = GetComponentInParent<PlayerKnockdown>();
        ball = GetComponentInParent<PlayerBallForm>();
        capture = GetComponentInParent<PigCapture>();
        lobbyHands = GetComponentInParent<PlayerLobbyHands>();
        monkey = GetComponentInParent<PlayerMonkeyCarry>();
        mannequin = GetComponentInParent<PlayerMannequinCarry>();
        var appearance = GetComponent<PigAppearance>();
        visual = appearance != null ? appearance.ModelRoot : transform;
        hips = visual.Find("Pig_Rig/Root/Hips");
        spine = hips != null ? hips.Find("Spine") : null;
        head = spine != null ? spine.Find("Head") : null;
        if (hips != null) hipsRest = hips.localPosition;
        ScheduleFidget();
    }

    public void Play(PigAnimationSet.Entry entry)
    {
        Track track = TrackFor(entry);
        if (track == null) return;
        if (active != null) Leave(active, entry.fadeIn);
        active = new Layer { track = track };
    }

    private void LateUpdate()
    {
        if (animations == null || motor == null || hips == null || motion == null || !motion.HasPigRig) return;
        float dt = Time.deltaTime;
        PrepareRest();
        bool blocked = avatar == null || !avatar.IsAlive || knockdown != null && knockdown.IsDown ||
            capture != null && capture.IsHeld || ball != null && ball.IsBall;
        MeasureFear(dt, !blocked && (network == null || network.HouseRole != GrandpaRole.Hunter));
        if (blocked)
        {
            active = loop = null;
            fadingLoops.Clear();
            fadingShots.Clear();
            lastHeld = CurrentHeld();
            stillFor = aimWeight = 0f;
            foodAim = Quaternion.identity;
            return;
        }

        WatchHands();
        WatchStillness(dt);
        footing = Mathf.MoveTowards(footing, Speed() < .3f && Grounded() ? 1f : 0f, dt * 6f);
        pace = Mathf.MoveTowards(pace, Speed() / Mathf.Max(.1f, motor.PigClassSpeedMultiplier), dt * 12f);
        GrandpaFood food = GrandpaFood.HeldBy(avatar);
        bool eating = Eating(food);
        SwitchLoop(LoopFor(food, eating, out float rate), rate);
        Fade(fadingLoops, dt);
        Advance(loop, dt);
        Fade(fadingShots, dt);
        Advance(active, dt);
        if (active != null && active.time >= active.track.entry.Length) Leave(active, active.track.entry.fadeOut);
        foreach (var layer in fadingLoops) Apply(layer);
        Apply(loop);
        foreach (var layer in fadingShots) Apply(layer);
        Apply(active);
        AimAtFood(food, eating, dt);
        ApplyFear(dt);
        motion.KeepClipArmsClear(GuardWeight(true), GuardWeight(false));
    }

    private static float Blend(Layer layer) => Mathf.SmoothStep(0f, 1f, layer.weight) * layer.track.entry.weight;

    private float GuardWeight(bool head) =>
        Mathf.Max(Mathf.Max(GuardWeight(fadingLoops, head), GuardWeight(loop, head)),
            Mathf.Max(GuardWeight(fadingShots, head), GuardWeight(active, head)));

    private static float GuardWeight(Layer layer, bool head) =>
        layer != null && (!head || layer.track.entry.keepArmsClear) ? Mathf.Clamp01(Blend(layer)) : 0f;

    private static float GuardWeight(List<Layer> layers, bool head)
    {
        float weight = 0f;
        foreach (var layer in layers) weight = Mathf.Max(weight, GuardWeight(layer, head));
        return weight;
    }

    private static void Fade(List<Layer> layers, float dt)
    {
        foreach (var layer in layers) Advance(layer, dt);
        layers.RemoveAll(Faded);
    }

    private void PrepareRest()
    {
        if (restReady || head == null) return;
        restReady = true;
        Quaternion model = Quaternion.identity;
        for (Transform bone = head; bone != null && bone != visual; bone = bone.parent) model = motion.RestRotation(bone) * model;
        headRestInverse = Quaternion.Inverse(model);
    }

    private bool Eating(GrandpaFood food) => food != null && !food.IsEaten && food.Eaters(eaters) > 0 && eaters.Contains(avatar);

    private PigAnimationSet.Entry LoopFor(GrandpaFood food, bool eating, out float rate)
    {
        rate = 1f;
        if (food == null || food.IsEaten) return null;
        FoodDefinition dish = food.Definition;
        if (eating)
        {
            if (food.OnSpring || dish != null && dish.Heavy) return animations.eatBigDish;
            PigAnimationSet.Entry gait = EatingGait();
            if (gait != null) return gait;
            if (dish != null && dish.Texture == FoodTexture.Drink) return animations.eatDrink;
            if (dish != null && System.Array.IndexOf(animations.plateFoods, dish) >= 0) return animations.eatPlate;
            return dish != null && dish.Texture == FoodTexture.Crunchy ? animations.eatCrunchy : animations.eatSoft;
        }

        if (!food.OnSpring) return null;
        if (!food.Dragged) return animations.carryHeavy;
        float weakness = 1f - Mathf.Clamp01(food.Carry.Strength / SpringCarry.LiftStrength);
        rate = Mathf.Lerp(1f, animations.dragStrainSpeed, weakness);
        return animations.carryDrag;
    }

    private PigAnimationSet.Entry EatingGait()
    {
        if (!Grounded()) return null;
        float margin = animations.eatGaitMargin;
        PigAnimationSet.Entry current = loop != null && !loop.leaving ? loop.track.entry : null;
        PigAnimationSet.Entry want;
        if (motor.CrouchAmount > .5f)
        {
            bool walking = current == animations.eatCrouchWalk;
            want = pace > animations.eatWalkSpeed + (walking ? -margin : margin) ? animations.eatCrouchWalk : animations.eatCrouch;
        }
        else
        {
            int gait = current == animations.eatSprint ? 3 : current == animations.eatJog ? 2 : current == animations.eatWalk ? 1 : 0;
            bool Above(float speed, int band) => pace > speed + (gait >= band ? -margin : margin);
            want = Above(animations.eatSprintSpeed, 3) ? animations.eatSprint
                : Above(animations.eatJogSpeed, 2) ? animations.eatJog
                : Above(animations.eatWalkSpeed, 1) ? animations.eatWalk : null;
        }

        return want != null && want.IsValid ? want : null;
    }

    private void SwitchLoop(PigAnimationSet.Entry want, float rate)
    {
        if (loop != null && !loop.leaving && loop.track.entry == want)
        {
            loop.rate = rate;
            return;
        }

        Track track = TrackFor(want);
        if (loop != null) Leave(loop, loop.track.entry.fadeOut);

        if (track != null) loop = new Layer { track = track, looping = true, rate = rate };
    }

    private void WatchHands()
    {
        Object held = CurrentHeld();
        if (!handsReady)
        {
            lastHeld = held;
            handsReady = true;
            return;
        }

        if (held == lastHeld) return;
        Object before = lastHeld;
        lastHeld = held;
        if (held != null && before == null) Play(animations.pickup);
        else if (held == null && before != null && !Consumed(before)) Play(animations.throwItem);
    }

    private Object CurrentHeld()
    {
        if (avatar == null) return null;
        Object held = GrandpaFood.HeldBy(avatar);
        if (held == null && lobbyHands != null) held = lobbyHands.Held;
        if (held == null && monkey != null) held = monkey.Held;
        if (held == null && mannequin != null) held = mannequin.Held;
        if (held == null) held = PlayerBodyCarry.ForHolder(avatar);
        if (held == null) held = PlayerBallForm.ForHolder(avatar);
        return held;
    }

    private static bool Consumed(Object item) =>
        item == null || item is GrandpaFood food && (food.IsEaten || !food.isActiveAndEnabled);

    private void WatchStillness(float dt)
    {
        bool still = IsStill();
        if (active != null && IsFidget(active.track.entry) && !still) Leave(active, animations.cancelFade);
        if (!still || active != null)
        {
            if (!still) stillFor = 0f;
            return;
        }

        stillFor += dt;
        if (stillFor < nextFidget || animations.idleFidgets.Length == 0) return;
        stillFor = 0f;
        ScheduleFidget();
        int pick = Random.Range(0, animations.idleFidgets.Length);
        if (pick == lastFidget && animations.idleFidgets.Length > 1) pick = (pick + 1) % animations.idleFidgets.Length;
        lastFidget = pick;
        Play(animations.idleFidgets[pick]);
    }

    private bool Local => network == null || network.IsOwner;
    private float Speed() => Local ? motor.MotionSpeed : network.MotionSpeed;
    private bool Grounded() => Local ? motor.Grounded : network.Grounded;

    private bool IsStill() =>
        Speed() < animations.stillSpeed && Grounded() && motor.CrouchAmount < .1f && fear < .3f &&
        motion.ActiveEmote == PigEmote.None && motion.ReclineAmount <= 0f && CarryRules.FreeHands(avatar);

    private bool IsFidget(PigAnimationSet.Entry entry) => System.Array.IndexOf(animations.idleFidgets, entry) >= 0;

    private void ScheduleFidget()
    {
        Vector2 delay = animations != null ? animations.idleDelay : new Vector2(6f, 10f);
        nextFidget = Random.Range(Mathf.Min(delay.x, delay.y), Mathf.Max(delay.x, delay.y));
    }

    private void Leave(Layer layer, float fade)
    {
        layer.leaving = true;
        layer.fadeSpeed = fade > 0f ? 1f / fade : float.PositiveInfinity;
        if (layer == active)
        {
            fadingShots.Add(layer);
            active = null;
        }
        else if (layer == loop)
        {
            fadingLoops.Add(layer);
            loop = null;
        }
    }

    private static void Advance(Layer layer, float dt)
    {
        if (layer == null) return;
        layer.time += dt * layer.rate;
        if (layer.leaving)
        {
            layer.weight = Mathf.Max(0f, layer.weight - dt * layer.fadeSpeed);
            return;
        }

        float fadeIn = layer.track.entry.fadeIn;
        layer.weight = fadeIn > 0f ? Mathf.Min(1f, layer.weight + dt / fadeIn) : 1f;
    }

    private float SampleTime(Layer layer)
    {
        var entry = layer.track.entry;
        float time = layer.time * entry.speed;
        return layer.looping ? Mathf.Repeat(time, entry.clip.length) : Mathf.Min(time, entry.clip.length);
    }

    private void Apply(Layer layer)
    {
        if (layer == null || layer.weight <= 0f) return;
        var track = layer.track;
        var entry = track.entry;
        float weight = Blend(layer);
        Vector3 hipsBefore = hips.localPosition;
        for (int i = 0; i < track.bones.Length; i++) track.cache[i] = track.bones[i].localRotation;
        entry.clip.SampleAnimation(visual.gameObject, SampleTime(layer));
        float legWeight = weight * footing;
        for (int i = 0; i < track.bones.Length; i++)
            track.bones[i].localRotation = Quaternion.Slerp(track.cache[i], track.bones[i].localRotation,
                track.legs[i] || entry.upperBodyOnMove && track.bones[i] == hips ? legWeight : weight);
        hips.localPosition = entry.movesHips ? hipsBefore + (hips.localPosition - hipsRest) * legWeight : hipsBefore;
    }

    private void AimAtFood(GrandpaFood food, bool eating, float dt)
    {
        bool aiming = eating && food != null && head != null && spine != null;
        aimWeight = Mathf.MoveTowards(aimWeight, aiming ? 1f : 0f, dt * 3f);
        if (aimWeight <= 0f)
        {
            foodAim = Quaternion.identity;
            return;
        }

        if (aiming)
        {
            Quaternion headModel = Quaternion.Inverse(visual.rotation) * head.rotation;
            Vector3 headPosition = visual.InverseTransformPoint(head.position);
            Vector3 snout = headModel * headRestInverse * animations.snout;
            Vector3 toFood = visual.InverseTransformPoint(FoodPoint(food)) - headPosition;
            Quaternion want = snout.sqrMagnitude > 1e-6f && toFood.sqrMagnitude > 1e-6f
                ? Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(snout, toFood), animations.foodAim)
                : Quaternion.identity;
            foodAim = Quaternion.Slerp(foodAim, want, 1f - Mathf.Exp(-animations.foodAimSharpness * dt));
        }

        Quaternion aim = Quaternion.Slerp(Quaternion.identity, foodAim, Mathf.SmoothStep(0f, 1f, aimWeight));
        Turn(spine, Quaternion.Slerp(Quaternion.identity, aim, animations.foodAimSpine));
        Turn(head, Quaternion.Slerp(Quaternion.identity, aim, 1f - animations.foodAimSpine));
    }

    private Vector3 FoodPoint(GrandpaFood food)
    {
        food.GetComponentsInChildren(false, foodParts);
        bool found = false;
        var bounds = new Bounds();
        foreach (var part in foodParts)
        {
            if (!part.enabled) continue;
            if (found) bounds.Encapsulate(part.bounds);
            else bounds = part.bounds;
            found = true;
        }

        return found ? bounds.center : food.transform.position;
    }

    private void Turn(Transform bone, Quaternion modelDelta)
    {
        Quaternion world = visual.rotation * modelDelta * Quaternion.Inverse(visual.rotation);
        bone.rotation = world * bone.rotation;
    }

    private void MeasureFear(float dt, bool allowed)
    {
        if (Time.time >= nextFearScan)
        {
            nextFearScan = Time.time + animations.fearScan;
            fearTarget = allowed ? Danger() : 0f;
        }

        if (!allowed) fearTarget = 0f;
        float speed = fearTarget > fear ? animations.fearSpeed.x : animations.fearSpeed.y;
        fear = Mathf.MoveTowards(fear, fearTarget, Mathf.Max(0f, speed) * dt);
    }

    private float Danger()
    {
        RefreshThreats();
        Vector3 position = transform.position;
        var scene = gameObject.scene;
        float danger = 0f;
        foreach (var brain in brains)
        {
            if (brain == null || !brain.gameObject.activeInHierarchy || brain.gameObject.scene != scene) continue;
            float near = 1f - Mathf.Clamp01(Vector3.Distance(position, brain.transform.position) / animations.grandpaFearRadius);
            if (near <= 0f) continue;
            var synced = brain.GetComponent<NetworkGrandpa>();
            danger = Mathf.Max(danger, near * Mood(synced != null ? synced.State : brain.State));
        }

        foreach (var doll in mannequins)
        {
            if (doll == null || !doll.isActiveAndEnabled || doll.gameObject.scene != scene) continue;
            var stun = doll.GetComponent<MannequinStun>();
            if (stun != null && stun.IsStunned) continue;
            danger = Mathf.Max(danger, 1f - Mathf.Clamp01(Vector3.Distance(position, doll.transform.position) / animations.mannequinFearRadius));
        }

        return danger;
    }

    private float Mood(GrandpaState state)
    {
        switch (state)
        {
            case GrandpaState.Chase:
            case GrandpaState.Attack:
            case GrandpaState.Carry:
                return 1f;
            case GrandpaState.Notice:
            case GrandpaState.Investigate:
            case GrandpaState.Search:
            case GrandpaState.Listen:
            case GrandpaState.CheckNoise:
            case GrandpaState.Inspect:
            case GrandpaState.CheckHide:
            case GrandpaState.Gloat:
            case GrandpaState.Scold:
                return animations.alertGrandpa;
            default:
                return animations.calmGrandpa;
        }
    }

    private static void RefreshThreats()
    {
        if (Time.unscaledTime < nextThreatScan) return;
        nextThreatScan = Time.unscaledTime + 1f;
        brains = FindObjectsByType<GrandpaBrain>(FindObjectsInactive.Exclude);
        mannequins = FindObjectsByType<MannequinBrain>(FindObjectsInactive.Exclude);
    }

    private void ApplyFear(float dt)
    {
        var entry = animations.fear;
        if (fear <= .001f || entry == null || !entry.IsValid) return;
        Track track = TrackFor(entry);
        if (track == null) return;
        fearTime += dt * Mathf.Lerp(.8f, 1.3f, fear);
        float weight = Mathf.SmoothStep(0f, 1f, fear) * entry.weight;
        Vector3 hipsBefore = hips.localPosition;
        for (int i = 0; i < track.bones.Length; i++) track.cache[i] = track.bones[i].localRotation;
        entry.clip.SampleAnimation(visual.gameObject, Mathf.Repeat(fearTime * entry.speed, entry.clip.length));
        for (int i = 0; i < track.bones.Length; i++)
        {
            Quaternion delta = Quaternion.Inverse(track.rest[i]) * track.bones[i].localRotation;
            track.bones[i].localRotation = track.cache[i] * Quaternion.Slerp(Quaternion.identity, delta, track.legs[i] ? weight * footing : weight);
        }

        hips.localPosition = hipsBefore;
    }

    private Track TrackFor(PigAnimationSet.Entry entry)
    {
        if (entry == null || !entry.IsValid || visual == null) return null;
        if (tracks.TryGetValue(entry, out var track)) return track;
        var bones = new List<Transform>();
        var legs = new List<bool>();
        var rest = new List<Quaternion>();
        foreach (string path in entry.bones)
        {
            Transform bone = visual.Find(path);
            if (bone == null) continue;
            bones.Add(bone);
            legs.Add(path.Contains("/Thigh_"));
            rest.Add(motion.RestRotation(bone));
        }

        track = bones.Count == 0 ? null : new Track
        {
            entry = entry, bones = bones.ToArray(), legs = legs.ToArray(), cache = new Quaternion[bones.Count], rest = rest.ToArray()
        };
        tracks[entry] = track;
        return track;
    }
}
