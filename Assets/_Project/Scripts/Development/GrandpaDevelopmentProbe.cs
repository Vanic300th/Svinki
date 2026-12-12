#if UNITY_EDITOR || DEBUG
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

[Serializable]
public sealed class GrandpaProbeState
{
    public bool present, onNavMesh, roundRunning;
    public string state, gait, target, carried;
    public Vector3 position;
    public float yaw, speed, remaining, anger;
    public int traces, tracesNoticed;
    public GrandpaPigState[] pigs;
    public int things, thingsMoving;
    public GrandpaThingState[] thingsMoved;
    public int[] doorsOpen;
    public bool failed;
    public int[] peppersTaken;
    public string[] places;
    public string[] food;
    public string[] traps;
    public float quota, eaten;
    public string end;
    public string[] eaters;
    public int atBurrow, living;
    public bool burrowOpen, leaving;
    public string voiceHeard, music;
    public int voiceLines;
}

[Serializable]
public sealed class GrandpaThingState
{
    public string name;
    public int index;
    public Vector3 position;
    public float turned;
}

[Serializable]
public sealed class GrandpaPigState
{
    public string name;
    public bool local, held, down, controller, hidden;
    public float crouch, groundSpeed;
    public Vector3 position, visual;
    public bool alive, pepper, rescued;
    public string load;
    public string pigClass;
    public string stage, place, game;
    public int slot, placements, gameRound;
    public float remaining, rescue;
}

public static class GrandpaDevelopmentProbe
{
    private const float MovedDistance = 0.05f;
    private const float MovedDegrees = 2f;
    private const float EyeHeight = 1.65f;

    private static string Heard(GrandpaFood item)
    {
        FoodAudio audio = item.GetComponentInChildren<FoodAudio>(true);
        return audio == null ? "" : " sound " + audio.BiteCount + "/" + audio.ChewCount + (audio.Scraping ? " scraping" : "");
    }

    private static string Load(PlayerAvatar pig)
    {
        SpringGrip grip = SpringGrip.Of(pig);
        if (grip == null || grip.Load == null) return "";
        var beam = pig.GetComponentInChildren<CarryBeam>(true);
        return grip.Load.name + (grip.Lifted ? " lifted" : grip.Budges ? " dragged" : " stuck") + " by " + grip.Carriers.Count
            + " strain " + grip.Strain(pig).ToString("0.00") + (beam != null && beam.Shown ? " beam" : " no beam");
    }

    private static string PigName(PlayerAvatar pig) =>
        pig == null ? null : pig.GetComponent<NetworkPlayer>()?.ParticipantName ?? pig.name;

    public static GrandpaProbeState Read()
    {
        var result = new GrandpaProbeState
        {
            pigs = Array.Empty<GrandpaPigState>(),
            thingsMoved = Array.Empty<GrandpaThingState>(),
            doorsOpen = Array.Empty<int>(),
            peppersTaken = Array.Empty<int>(),
            places = Array.Empty<string>(),
            food = Array.Empty<string>(),
            traps = Array.Empty<string>()
        };
        var grandpa = UnityEngine.Object.FindAnyObjectByType<GrandpaAnimator>();
        if (grandpa == null) return result;
        var brain = grandpa.GetComponent<GrandpaBrain>();
        var network = grandpa.GetComponent<NetworkGrandpa>();
        var agent = grandpa.GetComponent<NavMeshAgent>();
        var round = HouseRound.ForScene(grandpa.gameObject.scene);
        bool authority = brain != null && brain.enabled && (network == null || !network.isActiveAndEnabled || network.ServerActive);
        result.present = true;
        result.state = (network != null ? network.State : brain.State).ToString();
        result.anger = network != null ? network.Anger : brain.Anger;
        var voice = grandpa.GetComponent<GrandpaVoice>();
        result.voiceHeard = voice != null ? voice.Heard.ToString() : "";
        result.voiceLines = voice != null ? voice.Lines : 0;
        var music = UnityEngine.Object.FindAnyObjectByType<GrandpaMusic>();
        result.music = music != null && music.Current != null ? music.Current.name : "";
        var registry = HouseTraces.ForScene(grandpa.gameObject.scene);
        result.traces = registry != null ? registry.All.Count : 0;
        result.tracesNoticed = registry != null ? registry.All.Count(t => t.Noticed) : 0;
        result.gait = grandpa.Gait.ToString();
        result.position = grandpa.transform.position;
        result.yaw = grandpa.transform.eulerAngles.y;
        result.speed = grandpa.Speed;
        result.onNavMesh = agent != null && agent.enabled && agent.isOnNavMesh;
        result.target = authority ? PigName(brain.Target) : null;
        result.carried = authority && brain.Carried != null ? PigName(brain.Carried.GetComponent<PlayerAvatar>()) : null;
        result.roundRunning = round != null && round.Running;
        result.failed = round != null && round.Failed;
        if (round != null)
        {
            result.quota = round.Quota;
            result.eaten = round.Eaten;
            result.end = round.End.ToString();
            result.eaters = Enumerable.Range(0, round.EaterCount).Select(round.Eater).Select(e => e.Name + ":" + e.Eaten.ToString("0.##")).ToArray();
            result.atBurrow = round.AtBurrow;
            result.living = round.Living;
            result.leaving = round.Leaving;
        }
        result.burrowOpen = HouseBurrow.ForScene(grandpa.gameObject.scene)?.Open == true;
        var pantry = HouseFood.ForScene(grandpa.gameObject.scene);
        if (pantry != null)
            result.food = Enumerable.Range(0, pantry.Count).Select(pantry.Item).Where(item => item != null).Select(item =>
                item.Id + ":" + item.name + " " + item.Stage + "/" + item.StageCount + (item.Moved ? " moved" : "")
                + (item.Present ? "" : " absent") + (pantry.SpotOf(item.Id) != null ? " spot " + pantry.SpotOf(item.Id).name : "")
                + (item.Holder != null ? " held by " + PigName(item.Holder) : "") + Heard(item) + " at " + item.transform.position.ToString("F2")).ToArray();
        var spills = HouseTraps.ForScene(grandpa.gameObject.scene);
        if (spills != null)
            result.traps = Enumerable.Range(0, spills.Count).Select(i => i + ":" + spills.Kind(i)
                + (spills.Laid(i) ? " laid r " + spills.Radius(i).ToString("0.00") + " at " + spills.Position(i).ToString("F3") : " free")
                + (spills.Known(i) ? " known" : "")
                + (spills.Slot(i) != null ? " heard " + spills.Slot(i).LaidCount + "/" + spills.Slot(i).SlipCount : "")).ToArray();
        var executions = HouseExecutions.ForScene(grandpa.gameObject.scene);
        if (executions != null)
        {
            result.peppersTaken = Enumerable.Range(0, executions.PepperCount).Where(executions.PepperTaken).ToArray();
            result.places = Enumerable.Range(0, executions.Count).Select(executions.Point).Where(point => point != null).Select(point =>
                point.Kind + ":" + string.Join(",", Enumerable.Range(0, point.SlotCount).Select(slot =>
                    point.Occupant(slot) != null ? PigName(point.Occupant(slot).GetComponent<PlayerAvatar>()) : "-"))).ToArray();
        }
        var things = HouseThings.ForScene(grandpa.gameObject.scene);
        if (things != null)
        {
            result.things = things.Count;
            result.thingsMoving = things.MovingCount;
            result.thingsMoved = Enumerable.Range(0, things.Count).Select(things.Thing)
                .Where(t => t != null && (Vector3.Distance(t.transform.position, t.HomePosition) > MovedDistance
                    || Quaternion.Angle(t.transform.rotation, t.HomeRotation) > MovedDegrees))
                .Select(t => new GrandpaThingState
                {
                    name = t.name,
                    index = t.Index,
                    position = t.transform.position,
                    turned = Quaternion.Angle(t.transform.rotation, t.HomeRotation)
                }).ToArray();
        }
        var doors = HouseDoors.ForScene(grandpa.gameObject.scene);
        if (doors != null) result.doorsOpen = Enumerable.Range(0, doors.Count).Where(set => doors.IsOpen(set)).ToArray();
        result.remaining = round != null ? round.Remaining : 0;
        result.pigs = PlayerRegistry.Players.Where(p => p != null && p.gameObject.scene == grandpa.gameObject.scene).Select(p =>
        {
            var capture = p.GetComponent<PigCapture>();
            var appearance = p.GetComponentInChildren<PigAppearance>(true);
            return new GrandpaPigState
            {
                name = PigName(p),
                local = p.IsLocal,
                held = capture != null && capture.IsHeld,
                down = p.GetComponent<PlayerKnockdown>()?.IsDown == true,
                hidden = HidingSpot.Hiding(p) != null,
                crouch = p.CrouchAmount,
                groundSpeed = HouseNoise.GroundSpeed(p),
                controller = p.GetComponent<CharacterController>()?.enabled == true,
                position = p.Position,
                visual = appearance != null ? appearance.ModelRoot.position : p.Position,
                pigClass = PigClassPreset.For(p)?.Id,
                load = Load(p),
                alive = p.IsAlive,
                pepper = capture != null && capture.HasPepper,
                rescued = capture != null && capture.BeingRescued,
                stage = capture != null ? capture.Stage.ToString() : null,
                place = capture != null && capture.Place != null ? capture.Place.Kind.ToString() : null,
                game = capture != null ? capture.Game.ToString() : null,
                slot = capture != null ? capture.Slot : 0,
                placements = capture != null ? capture.Placements : 0,
                gameRound = capture != null ? capture.GameRound : 0,
                remaining = capture != null ? capture.Remaining : 0f,
                rescue = capture != null ? capture.RescueShare : 0f
            };
        }).ToArray();
        return result;
    }

    private static PlayerAvatar Pig(UnityEngine.SceneManagement.Scene scene, string name) =>
        PlayerRegistry.Players.FirstOrDefault(p => p != null && p.gameObject.scene == scene
            && (string.IsNullOrEmpty(name) ? p.IsLocal : PigName(p) == name));

    private static void AimAt(PlayerAvatar pig, Transform dish)
    {
        Bounds look = new Bounds(dish.transform.position, Vector3.zero);
        foreach (Renderer part in dish.GetComponentsInChildren<Renderer>()) look.Encapsulate(part.bounds);
        var physics = pig.gameObject.scene.GetPhysicsScene();
        for (int step = 0; step < 128; step++)
        {
            Vector3 around = look.center + Quaternion.Euler(0f, step * 22.5f, 0f) * Vector3.forward * (0.8f + step / 32 * 0.25f);
            float from = step % 32 < 16 ? look.min.y - 0.05f : look.center.y + 0.3f;
            if (!physics.Raycast(new Vector3(around.x, from, around.z), Vector3.down, out RaycastHit floor, 3f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            Vector3 feet = floor.point + Vector3.up * 0.05f;
            if (look.center.y - feet.y > 2.6f || Physics.CheckCapsule(feet + Vector3.up * 0.5f, feet + Vector3.up * 1.4f, 0.4f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            var body = pig.GetComponent<CharacterController>();
            if (body != null) body.enabled = false;
            pig.transform.position = feet;
            if (body != null) body.enabled = true;
            Physics.SyncTransforms();
            var motor = pig.GetComponent<GrayboxPlayerController>();
            Vector3 eye = feet + Vector3.up * (motor != null ? motor.StandingEyeHeight : EyeHeight);
            Vector3 ahead = look.center - eye;
            ahead.y = 0f;
            if (motor != null) eye += ahead.normalized * Mathf.Min(ahead.magnitude * 0.5f, GrayboxFirstPersonCamera.EyeForwardOffset * motor.PigScale);
            Quaternion aim = Quaternion.LookRotation(look.center - eye);
            Look(pig, aim.eulerAngles.y, Mathf.DeltaAngle(0f, aim.eulerAngles.x));
            return;
        }
    }

    private static void Look(PlayerAvatar pig, float yaw, float pitch)
    {
        var camera = pig != null && pig.EyeCamera != null ? pig.EyeCamera.GetComponent<GrayboxFirstPersonCamera>() : null;
        if (camera == null) return;
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        typeof(GrayboxFirstPersonCamera).GetField("yaw", hidden).SetValue(camera, yaw);
        typeof(GrayboxFirstPersonCamera).GetField("pitch", hidden).SetValue(camera, pitch);
    }

    private static void GrabThing(PlayerAvatar pig, HouseThings things, int index)
    {
        HouseThing thing = things != null ? things.Thing(index) : null;
        if (pig == null || thing == null) return;
        Vector3 point = thing.Bounds.center;
        Vector3 eye = pig.EyePosition;
        float nearest = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(eye, thing.Bounds.center - eye, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= nearest || hit.collider.GetComponentInParent<HouseThing>() != thing) continue;
            nearest = hit.distance;
            point = hit.point;
        }
        var player = pig.GetComponent<NetworkPlayer>();
        if (player != null && player.IsClientInitialized) player.RequestThingGrab(thing, point);
        else if (things.CanGrab(pig, thing, point)) things.Grab(pig, index, point);
    }

    public static void Command(string action, string target, int index)
    {
        var grandpa = UnityEngine.Object.FindAnyObjectByType<GrandpaBrain>();
        if (grandpa == null) return;
        var house = grandpa.gameObject.scene;
        var registry = HouseExecutions.ForScene(house);
        var me = Pig(house, null);
        var mine = me != null ? me.GetComponent<PigCapture>() : null;
        var myPlayer = me != null ? me.GetComponent<NetworkPlayer>() : null;
        switch (action)
        {
            case "grandpa-class":
                NetworkLobby.Instance?.ChoosePigClass(target);
                NetworkLobby.Instance?.ConfirmGrandpaClass();
                break;
            case "grandpa-food-aim":
                var dish = HouseFood.ForScene(house)?.Item(index);
                if (dish != null && me != null) AimAt(me, dish.transform);
                break;
            case "grandpa-food-pick":
                var wantedDish = HouseFood.ForScene(house)?.Item(index);
                if (wantedDish != null) myPlayer?.RequestGrandpaFoodPickup(wantedDish);
                break;
            case "grandpa-food-eat":
                var bite = me != null ? GrandpaFood.HeldBy(me) : null;
                if (bite != null) myPlayer?.RequestGrandpaEating(bite, index != 0);
                break;
            case "grandpa-food-drop":
                var dropped = me != null ? GrandpaFood.HeldBy(me) : null;
                if (dropped != null) myPlayer?.RequestGrandpaFoodDrop(dropped);
                break;
            case "grandpa-food-spill":
                var poured = me != null ? GrandpaFood.HeldBy(me) : null;
                if (poured == null) break;
                if (myPlayer != null && myPlayer.IsClientInitialized) myPlayer.RequestGrandpaFoodSpill(poured);
                else poured.TrySpill(me);
                break;
            case "grandpa-thing-aim":
                var wantedThing = HouseThings.ForScene(house)?.Thing(index);
                if (wantedThing != null && me != null) AimAt(me, wantedThing.transform);
                break;
            case "grandpa-thing-grab":
                GrabThing(me, HouseThings.ForScene(house), index);
                break;
            case "grandpa-thing-drop":
                if (myPlayer != null && myPlayer.IsClientInitialized) myPlayer.RequestThingRelease();
                else HouseThings.ForScene(house)?.LetGo(me);
                break;
            case "grandpa-look":
                Vector3 angles = JsonUtility.FromJson<Vector3>(target);
                Look(me, angles.y, angles.x);
                break;
            case "grandpa-trap-lay":
                if (me != null) HouseTraps.ForScene(house)?.Lay((FoodSpill)index, me, 1f, out _);
                break;
            case "grandpa-trap-spring":
                HouseTraps.ForScene(house)?.Spring(index);
                break;
            case "grandpa-goto":
                if (me == null) break;
                var body = me.GetComponent<CharacterController>();
                if (body != null) body.enabled = false;
                me.transform.position = JsonUtility.FromJson<Vector3>(target);
                if (body != null) body.enabled = mine == null || !mine.IsHeld;
                break;
            case "grandpa-catch":
                grandpa.ForceCarry(Pig(house, target));
                break;
            case "grandpa-timer":
                var timed = Pig(house, target)?.GetComponent<PigCapture>();
                if (timed != null) timed.Penalize(timed.Remaining - index);
                break;
            case "grandpa-pepper-give":
                Pig(house, target)?.GetComponent<PigCapture>()?.SetPepper(true);
                break;
            case "grandpa-pepper-take":
                if (myPlayer != null) myPlayer.RequestPepper(index);
                else registry?.TakePepper(me, index);
                break;
            case "grandpa-pepper-throw":
                if (myPlayer != null) myPlayer.RequestPepperThrow();
                else registry?.ThrowPepper(me);
                break;
            case "grandpa-escape":
                if (mine == null) break;
                if (myPlayer != null) myPlayer.RequestEscape(mine.GameRound, index != 0);
                else registry?.Escape(me, mine.GameRound, index != 0);
                break;
            case "grandpa-rescue":
                if (myPlayer != null) myPlayer.RequestRescue(index / 10, index % 10, target != "0");
                else registry?.Rescue(me, index / 10, index % 10, target != "0");
                break;
            case "grandpa-warp":
                var agent = grandpa.GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled) agent.Warp(JsonUtility.FromJson<Vector3>(target));
                break;
            case "grandpa-face":
                grandpa.transform.rotation = Quaternion.Euler(0, index, 0);
                break;
            case "grandpa-noise":
                HouseNoise.ForScene(grandpa.gameObject.scene)?.Emit(JsonUtility.FromJson<Vector3>(target), index, NoiseKind.Other);
                break;
            case "grandpa-trace":
                HouseTraces.ForScene(grandpa.gameObject.scene)?.Leave(
                    JsonUtility.FromJson<Vector3>(target),
                    index == 1 ? TraceKind.Breakage : TraceKind.Anomaly);
                break;
            case "grandpa-round-quota":
                HouseRound.ForScene(house)?.ForceQuota(index);
                break;
            case "grandpa-round-pigs":
                HouseRound.ForScene(house)?.ForcePigs(index);
                break;
            case "grandpa-round-time":
                HouseRound.ForScene(house)?.ForceRemaining(index);
                break;
            case "grandpa-round-credit":
                HouseRound.ForScene(house)?.Credit(Pig(house, target), index);
                break;
            case "grandpa-door":
                var scene = grandpa.gameObject.scene;
                var local = PlayerRegistry.Players.FirstOrDefault(p => p != null && p.IsLocal && p.gameObject.scene == scene);
                var leaf = UnityEngine.Object.FindObjectsByType<HouseDoor>().FirstOrDefault(d => d.Set == index && d.gameObject.scene == scene);
                HouseDoors.ForScene(scene)?.Use(leaf, local);
                break;
        }
    }
}
#endif
