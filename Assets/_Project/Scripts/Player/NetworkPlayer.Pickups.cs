using FishNet.Object;
using UnityEngine;

public sealed partial class NetworkPlayer
{
    public void RequestPickup(NetworkPickup pickup, Vector3 hitPoint)
    {
        if (!IsOwner || pickup == null) return;
        RequestPickupServerRpc(pickup.NetworkObject, hitPoint);
    }

    public void RequestMonkeyGrab(NetworkMonkeyToy toy)
    { if(IsOwner && toy != null) GrabMonkeyServerRpc(toy.NetworkObject); }
    [ServerRpc(RequireOwnership = true)]
    private void GrabMonkeyServerRpc(NetworkObject target)
    { if(target != null && target.gameObject.scene == gameObject.scene) target.GetComponent<MonkeyToy>()?.TryGrab(GetComponent<PlayerAvatar>()); }
    public void RequestMonkeyAction(bool strike)
    { if(IsOwner) MonkeyActionServerRpc(strike); }
    [ServerRpc(RequireOwnership = true)]
    private void MonkeyActionServerRpc(bool strike)
    { var toy=GetComponent<PlayerMonkeyCarry>()?.Held; if(toy == null)return; if(strike)toy.Swing();else toy.Release(); }

    public void RequestMannequinGrab(NetworkThrowableMannequin mannequin, Vector3 hitPoint)
    {
        if (IsOwner && mannequin != null && (knockdown == null || !knockdown.IsDown)) GrabMannequinServerRpc(mannequin.NetworkObject, hitPoint);
    }

    [ServerRpc(RequireOwnership = true)]
    private void GrabMannequinServerRpc(NetworkObject target, Vector3 hitPoint)
    {
        if (knockdown != null && knockdown.IsDown || ball?.IsBall == true) return;
        if (target == null || target.gameObject.scene != gameObject.scene ||
            !float.IsFinite(hitPoint.x) || !float.IsFinite(hitPoint.y) || !float.IsFinite(hitPoint.z)) return;
        var mannequin = target.GetComponent<ThrowableMannequin>();
        var collider = target.GetComponent<CapsuleCollider>();
        if (mannequin == null || collider == null || !collider.enabled ||
            Vector3.Distance(collider.ClosestPoint(hitPoint), hitPoint) > .15f) return;
        Vector3 direction = hitPoint - EyePosition;
        if (direction.magnitude > 3.8f || direction.magnitude < .01f ||
            Vector3.Angle(EyeRotation * Vector3.forward, direction) > 28) return;
        if (!gameObject.scene.GetPhysicsScene().Raycast(EyePosition, direction.normalized, out RaycastHit hit,
            direction.magnitude + .1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide) ||
            !hit.collider.transform.IsChildOf(target.transform)) return;
        mannequin.TryGrab(GetComponent<PlayerAvatar>());
    }

    public void RequestMannequinRelease(bool thrown)
    {
        if (IsOwner) ReleaseMannequinServerRpc(thrown);
    }

    [ServerRpc(RequireOwnership = true)]
    private void ReleaseMannequinServerRpc(bool thrown) => GetComponent<PlayerMannequinCarry>()?.Held?.Release(thrown);

    [ServerRpc(RequireOwnership = true)]
    private void RequestPickupServerRpc(NetworkObject target, Vector3 hitPoint)
    {
        if (knockdown != null && knockdown.IsDown) return;
        if (target == null || target.gameObject.scene != gameObject.scene ||
            !float.IsFinite(hitPoint.x) || !float.IsFinite(hitPoint.y) || !float.IsFinite(hitPoint.z)) return;
        NetworkPickup pickup = target.GetComponent<NetworkPickup>();
        if (pickup == null || Vector3.Distance(transform.position, pickup.transform.position) > 3.8f) return;
        Collider itemCollider = pickup.GetComponentInChildren<Collider>();
        if (itemCollider == null || !itemCollider.enabled || Vector3.Distance(itemCollider.ClosestPoint(hitPoint), hitPoint) > .15f) return;
        Vector3 point = hitPoint;
        Vector3 eye = EyePosition;
        Vector3 toItem = point - eye;
        float distance = toItem.magnitude;
        if (distance > 3.8f || distance < 0.01f) return;
        Vector3 looking = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
        if (Vector3.Angle(looking, toItem) > 28f) return;
        if (gameObject.scene.GetPhysicsScene().Raycast(eye, toItem / distance, out RaycastHit hit,
                distance + 0.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide) &&
            !hit.collider.transform.IsChildOf(pickup.transform)) return;
        pickup.TryCollect(this);
    }
}
