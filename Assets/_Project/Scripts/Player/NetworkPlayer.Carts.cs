using FishNet.Object;
using UnityEngine;

public sealed partial class NetworkPlayer
{
    public void RequestCart(ShoppingCart cart, bool sit, bool launch = false)
    {
        if (IsOwner && cart != null) CartUseServerRpc(cart.GetComponent<NetworkObject>(), sit, launch);
    }
    [ServerRpc(RequireOwnership = true)]
    private void CartUseServerRpc(NetworkObject target, bool sit, bool launch)
    {
        if (target == null || target.gameObject.scene != gameObject.scene) return;
        var cart = target.GetComponent<ShoppingCart>(); var avatar = GetComponent<PlayerAvatar>();
        if (cart == null) return;
        if (ShoppingCart.For(avatar) == cart) { cart.Release(avatar, launch && cart.Driver == avatar); return; }
        if (launch || NetworkLobby.Instance?.CanEditOutfit(this) != true || knockdown?.IsDown == true) return;
        var collider = cart.GetComponent<BoxCollider>();
        Vector3 direction = collider.ClosestPoint(EyePosition) - EyePosition;
        if (direction.magnitude > 3.8f || direction.magnitude < .01f || Vector3.Angle(EyeRotation * Vector3.forward, direction) > 45) return;
        if (!gameObject.scene.GetPhysicsScene().Raycast(EyePosition, direction.normalized, out RaycastHit hit,
            direction.magnitude + .2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || !hit.collider.transform.IsChildOf(cart.transform)) return;
        cart.TryUse(avatar, sit);
    }
    [ServerRpc(RequireOwnership = true)]
    private void CartControlServerRpc(NetworkObject target, Vector2 movement, bool fast)
    {
        if (target == null || target.gameObject.scene != gameObject.scene || NetworkLobby.Instance?.CanEditOutfit(this) != true) return;
        target.GetComponent<ShoppingCart>()?.SubmitInput(GetComponent<PlayerAvatar>(), movement, fast);
    }

    private float nextCargoAllowed;
    public void RequestCargo(CartCargo cargo, CargoAction action, int index, ClothingPickup pickup = null)
    {
        if (IsOwner && cargo != null) CargoServerRpc(cargo.GetComponent<NetworkObject>(), action, index, cargo.Revision,
            pickup != null ? pickup.GetComponent<NetworkObject>() : null);
    }
    [ServerRpc(RequireOwnership = true)]
    private void CargoServerRpc(NetworkObject target, CargoAction action, int index, int revision, NetworkObject pickup)
    {
        if (target == null || target.gameObject.scene != gameObject.scene || Time.unscaledTime < nextCargoAllowed ||
            NetworkLobby.Instance?.CanEditOutfit(this) != true) return;
        nextCargoAllowed = Time.unscaledTime + .12f;
        target.GetComponent<CartCargo>()?.Transfer(GetComponent<PlayerAvatar>(), action, index, revision,
            pickup != null ? pickup.GetComponent<ClothingPickup>() : null);
    }
}
