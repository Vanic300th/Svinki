using FishNet.Connection;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

public sealed partial class NetworkPlayer
{
    private float nextRagdollSend;
    public bool TryKnockDown(Vector3 direction, float seconds = PlayerKnockdown.Duration)
    {
        if (NetworkObject == null || !IsServerInitialized || knockdown == null || !knockdown.CanFall) return false;
        StopBall();
        GetComponent<PlayerMannequinCarry>()?.Release(false);
        ShoppingCart.For(GetComponent<PlayerAvatar>())?.Release(GetComponent<PlayerAvatar>(), false);
        knockdown.SetDown(true, direction, seconds);
        knockdownPose.Value = new KnockdownPose { Down = true, Direction = direction, FallId = knockdown.FallId };
        return true;
    }

    public bool TryMannequinHit(Vector3 direction)
    {
        if (!IsServerInitialized || knockdown == null || !knockdown.CanFall ||
            NetworkLobby.Instance?.CanEditOutfit(this) != true) return false;
        if (ball.Exit(true)) ballPose.Value = ball.Capture();
        hitsTaken.Value = Mathf.Min(2, hitsTaken.Value + 1);
        if (Owner.IsValid) MannequinScareTargetRpc(Owner, direction);
        knockdown.ApplyHit(hitsTaken.Value);
        if (IsDead) knockdown.DropOutfit(NetworkObject.NetworkManager);
        GetComponent<PlayerMannequinCarry>()?.Release(false);
        ShoppingCart.For(GetComponent<PlayerAvatar>())?.Release(GetComponent<PlayerAvatar>(), false);
        knockdown.SetDown(true, direction);
        knockdownPose.Value = new KnockdownPose { Down = true, Direction = direction, FallId = knockdown.FallId };
        if (IsDead) NetworkLobby.Instance.PlayerEliminated(this);
        return true;
    }

    [TargetRpc]
    private void MannequinScareTargetRpc(NetworkConnection connection, Vector3 direction) => PlayerFearEffects.Instance?.Hit(direction);

    public void RestoreEliminated()
    {
        if (!IsServerInitialized || knockdown == null) return;
        hitsTaken.Value = 2; knockdown.ApplyHit(2); outfit.SetItems(System.Array.Empty<ClothingDefinition>());
        knockdown.SetDown(true, Vector3.forward);
        knockdownPose.Value = new KnockdownPose { Down = true, Direction = Vector3.forward, FallId = knockdown.FallId };
    }

    public void RecoverFromKnockdown()
    {
        if (NetworkObject == null || !IsServerInitialized || IsDead) return;
        knockdown?.SetDown(false, Vector3.zero);
        knockdownPose.Value = new KnockdownPose { FallId = knockdown != null ? knockdown.FallId : 0 };
    }

    private void OnKnockdownChanged(KnockdownPose previous, KnockdownPose next, bool asServer)
    {
        if (!asServer && !IsServerInitialized) knockdown?.ApplyNetworkPose(next);
    }

    private void LateUpdate()
    {
        if (NetworkObject == null || !IsServerInitialized || knockdown == null || !knockdown.IsDown || Time.unscaledTime < nextRagdollSend) return;
        nextRagdollSend = Time.unscaledTime + .05f;
        RagdollObserversRpc(knockdown.CaptureRagdoll());
    }

    [ObserversRpc]
    private void RagdollObserversRpc(RagdollFrame frame, Channel channel = Channel.Unreliable)
    {
        if (!IsServerInitialized) knockdown?.ReceiveRagdoll(frame);
    }
}
