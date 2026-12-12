using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public struct HeldThingState
{
    public int IndexPlusOne;
    public Vector3 Point;
}

public sealed partial class NetworkPlayer
{
    private readonly SyncVar<HeldThingState> heldThing = new SyncVar<HeldThingState>();

    internal void RequestThingGrab(HouseThing thing, Vector3 point)
    {
        if (IsOwner && IsClientInitialized) GrabThingServerRpc(thing.Index, thing.transform.InverseTransformPoint(point));
    }

    internal void RequestThingRelease()
    {
        if (IsOwner && IsClientInitialized) ReleaseThingServerRpc();
    }

    [ServerRpc(RequireOwnership = true)]
    private void GrabThingServerRpc(int index, Vector3 point)
    {
        var avatar = GetComponent<PlayerAvatar>();
        HouseThings things = HouseThings.ForScene(gameObject.scene);
        HouseThing thing = things != null ? things.Thing(index) : null;
        if (thing == null || NetworkLobby.Instance?.CanEatGrandpaFood(this) != true) return;
        Vector3 grabbed = thing.Bounds.ClosestPoint(thing.transform.TransformPoint(point));
        if (!things.CanGrab(avatar, thing, grabbed) || !things.Grab(avatar, index, grabbed)) return;
        heldThing.Value = new HeldThingState { IndexPlusOne = index + 1, Point = thing.transform.InverseTransformPoint(grabbed) };
    }

    [ServerRpc(RequireOwnership = true)]
    private void ReleaseThingServerRpc() => ReleaseThing();

    private void OnHeldThingChanged(HeldThingState previous, HeldThingState current, bool asServer)
    {
        if (asServer || IsServerInitialized) return;
        ApplyHeldThing(current);
    }

    private void ApplyHeldThing(HeldThingState state)
    {
        HouseThings things = HouseThings.ForScene(gameObject.scene);
        if (things == null) return;
        var avatar = GetComponent<PlayerAvatar>();
        things.LetGo(avatar);
        HouseThing thing = things.Thing(state.IndexPlusOne - 1);
        if (thing != null) things.Grab(avatar, thing.Index, thing.transform.TransformPoint(state.Point));
    }

    private void TickHeldThing()
    {
        if (heldThing.Value.IndexPlusOne == 0) return;
        HouseThings things = HouseThings.ForScene(gameObject.scene);
        if (things == null || NetworkLobby.Instance?.CanEatGrandpaFood(this) != true ||
            !things.Holds(GetComponent<PlayerAvatar>(), heldThing.Value.IndexPlusOne - 1)) ReleaseThing();
    }

    private void ReleaseThing()
    {
        if (heldThing.Value.IndexPlusOne == 0) return;
        HouseThings.ForScene(gameObject.scene)?.LetGo(GetComponent<PlayerAvatar>());
        heldThing.Value = default;
    }
}
