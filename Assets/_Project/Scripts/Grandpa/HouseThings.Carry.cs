using System.Collections.Generic;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

public sealed partial class HouseThings
{
    private const float FlingFromSpeed = 0.5f;
    private const float FlingShare = 1.25f;

    private readonly Dictionary<int, SpringGrip> grips = new Dictionary<int, SpringGrip>();
    private readonly Dictionary<int, CarryFollower> followers = new Dictionary<int, CarryFollower>();
    private readonly List<int> carried = new List<int>();
    private readonly List<PlayerAvatar> dropping = new List<PlayerAvatar>();
    private bool[] hauled;
    private bool hunted;
    private float nextCarrySend;

    public static HouseThing HeldBy(PlayerAvatar pig)
    {
        SpringGrip grip = SpringGrip.Of(pig);
        return grip != null && grip.Load != null && grip.Load.TryGetComponent(out HouseThing thing) ? thing : null;
    }

    public bool Holds(PlayerAvatar pig, int index) => grips.TryGetValue(index, out SpringGrip grip) && grip.Carries(pig);

    public SpringGrip GripOn(HouseThing thing) => thing != null && grips.TryGetValue(thing.Index, out SpringGrip grip) ? grip : null;

    public bool CanGrab(PlayerAvatar pig, HouseThing thing, Vector3 point)
    {
        if (pig == null || thing == null || !thing.Movable || !CarryRules.FreeHands(pig) ||
            (pig.EyePosition - point).sqrMagnitude > tuning.carryGrabReach * tuning.carryGrabReach) return false;
        SpringGrip grip = GripOn(thing);
        return (grip == null || !grip.Full) && Support(pig.GetComponent<CharacterController>()) != thing.Index;
    }

    public float StrengthWith(PlayerAvatar pig, HouseThing thing) =>
        SpringGrip.StrengthOf(pig, CarryKind.Weighed, thing.Body.mass) + (GripOn(thing)?.Strength ?? 0f);

    public bool Grab(PlayerAvatar pig, int index, Vector3 point)
    {
        HouseThing thing = Thing(index);
        if (thing == null || thing.Body == null) return false;
        if (!grips.TryGetValue(index, out SpringGrip grip))
            grips[index] = grip = new SpringGrip(thing.transform, thing.Body, thing.Shapes, CarryKind.Weighed,
                thing.Weight == HouseThingWeight.Heavy && !thing.Unsteady);
        if (!grip.Join(pig, thing.Body.mass, point)) return false;
        if (!Driving) return true;
        Blame(index, pig);
        hauled[index] = true;
        if (grip.Budges) HouseFood.ForScene(gameObject.scene)?.LoosenOn(thing);
        if (grandpa != null && walkers.TryGetValue(grandpa.transform, out Walker walker)) PassThrough(walker, thing);
        OpenWay(index);
        return true;
    }

    public void LetGo(PlayerAvatar pig)
    {
        foreach (SpringGrip grip in grips.Values)
            if (grip.Leave(pig)) return;
    }

    private void Carry(float deltaTime)
    {
        if (grips.Count == 0) return;
        carried.Clear();
        carried.AddRange(grips.Keys);
        foreach (int index in carried)
        {
            SpringGrip grip = grips[index];
            if (Driving) Release(index, grip);
            grip.Prune();
            if (grip.Released)
            {
                grips.Remove(index);
                followers.Remove(index);
                continue;
            }
            if (!Driving || grip.Carriers.Count == 0) continue;
            Blame(index, grip.Leader);
            grip.Pull(deltaTime);
        }
    }

    private void Release(int index, SpringGrip grip)
    {
        dropping.Clear();
        bool gone = things[index].Body.isKinematic;
        foreach (PlayerAvatar pig in grip.Carriers)
            if (gone || grip.Lost(pig) || !CarryRules.CanCarry(pig)) dropping.Add(pig);
        foreach (PlayerAvatar pig in dropping) grip.Leave(pig);
    }

    private void ClearHauled(bool hunting)
    {
        if (hunting == hunted) return;
        hunted = hunting;
        for (int i = 0; i < hauled.Length; i++)
            if (hauled[i]) OpenWay(i);
    }

    private void OpenWay(int index)
    {
        if (things[index].Obstacle != null) things[index].Obstacle.enabled = !hunted;
    }

    private static void Fling(Rigidbody body, Vector3 from, Vector3 flat, float speed)
    {
        if (speed < FlingFromSpeed) return;
        Vector3 ahead = flat / speed;
        Vector3 aside = Vector3.ProjectOnPlane(body.worldCenterOfMass - from, ahead);
        aside.y = 0f;
        Vector3 gain = (ahead + Vector3.ClampMagnitude(aside, 1f) * KickAside) * (speed * FlingShare) - body.linearVelocity;
        gain.y = 0f;
        body.WakeUp();
        if (Vector3.Dot(gain, ahead) > 0f) body.AddForce(gain, ForceMode.VelocityChange);
    }

    private void Blame(int index, PlayerAvatar pig)
    {
        toucher[index] = pig;
        touchedAt[index] = Time.time;
        byGrandpa[index] = false;
    }

    internal void Touching(HouseThing thing, Collision collision)
    {
        if (Driving && grips.TryGetValue(thing.Index, out SpringGrip grip)) grip.Contact(collision);
    }

    private bool Carried(int index) => grips.TryGetValue(index, out SpringGrip grip) && grip.Carriers.Count > 0;

    private void SendCarried()
    {
        if (grips.Count == 0 || Time.time < nextCarrySend) return;
        nextCarrySend = Time.time + tuning.carrySendInterval;
        batch.Clear();
        foreach (KeyValuePair<int, SpringGrip> pair in grips)
            if (pair.Value.Carriers.Count > 0) batch.Add(pair.Key);
        if (batch.Count == 0) return;
        var velocities = new Vector3[batch.Count];
        for (int i = 0; i < batch.Count; i++)
        {
            velocities[i] = things[batch[i]].Body.linearVelocity;
            announced[batch[i]] = true;
        }
        Pack(out ushort[] ids, out Vector3[] positions, out Quaternion[] rotations);
        CarriedObserversRpc(++sequence, ids, positions, rotations, velocities);
    }

    [ObserversRpc(ExcludeServer = true)]
    private void CarriedObserversRpc(uint sent, ushort[] ids, Vector3[] positions, Quaternion[] rotations, Vector3[] velocities,
        Channel channel = Channel.Unreliable)
    {
        if (IsServerInitialized || ids == null) return;
        float roundTrip = TimeManager != null ? TimeManager.RoundTripTime * 0.001f : 0f;
        for (int i = 0; i < ids.Length; i++)
        {
            Aim(sent, ids[i], positions[i], rotations[i], false);
            if (!Carried(ids[i]) || heard[ids[i]] != sent) continue;
            if (!followers.TryGetValue(ids[i], out CarryFollower follower))
                followers[ids[i]] = follower = new CarryFollower(things[ids[i]].transform, things[ids[i]].Body, things[ids[i]].Shapes, grips[ids[i]]);
            follower.Hear(positions[i], rotations[i], velocities[i], false, roundTrip);
        }
    }

    private bool FollowCarried(int index, float deltaTime)
    {
        if (!Carried(index) || !followers.TryGetValue(index, out CarryFollower follower) || !follower.Following) return false;
        follower.Step(deltaTime);
        return true;
    }
}
