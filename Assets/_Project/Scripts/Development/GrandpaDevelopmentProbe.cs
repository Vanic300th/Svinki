#if UNITY_EDITOR || DEBUG
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

[Serializable] public sealed class GrandpaProbeState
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
}
[Serializable] public sealed class GrandpaThingState
{
    public string name;
    public int index;
    public Vector3 position;
    public float turned;
}
[Serializable] public sealed class GrandpaPigState
{
    public string name;
    public bool local, held, down, controller, hidden;
    public float crouch, groundSpeed;
    public Vector3 position, visual;
}

public static class GrandpaDevelopmentProbe
{
    private const float MovedDistance = 0.05f;
    private const float MovedDegrees = 2f;

    private static string PigName(PlayerAvatar pig) =>
        pig == null ? null : pig.GetComponent<NetworkPlayer>()?.ParticipantName ?? pig.name;

    public static GrandpaProbeState Read()
    {
        var result = new GrandpaProbeState { pigs = Array.Empty<GrandpaPigState>(), thingsMoved = Array.Empty<GrandpaThingState>(), doorsOpen = Array.Empty<int>() };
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
        var things = HouseThings.ForScene(grandpa.gameObject.scene);
        if (things != null)
        {
            result.things = things.Count;
            result.thingsMoving = things.MovingCount;
            result.thingsMoved = Enumerable.Range(0, things.Count).Select(things.Thing)
                .Where(t => t != null && (Vector3.Distance(t.transform.position, t.HomePosition) > MovedDistance ||
                    Quaternion.Angle(t.transform.rotation, t.HomeRotation) > MovedDegrees))
                .Select(t => new GrandpaThingState { name = t.name, index = t.Index, position = t.transform.position,
                    turned = Quaternion.Angle(t.transform.rotation, t.HomeRotation) }).ToArray();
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
                name = PigName(p), local = p.IsLocal, held = capture != null && capture.IsHeld,
                down = p.GetComponent<PlayerKnockdown>()?.IsDown == true, hidden = HidingSpot.Hiding(p) != null,
                crouch = p.CrouchAmount, groundSpeed = HouseNoise.GroundSpeed(p),
                controller = p.GetComponent<CharacterController>()?.enabled == true,
                position = p.Position, visual = appearance != null ? appearance.ModelRoot.position : p.Position
            };
        }).ToArray();
        return result;
    }

    public static void Command(string action, string target, int index)
    {
        var grandpa = UnityEngine.Object.FindAnyObjectByType<GrandpaBrain>();
        if (grandpa == null) return;
        switch (action)
        {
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
                HouseTraces.ForScene(grandpa.gameObject.scene)?.Leave(JsonUtility.FromJson<Vector3>(target), index == 1 ? TraceKind.Breakage : TraceKind.Anomaly);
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
