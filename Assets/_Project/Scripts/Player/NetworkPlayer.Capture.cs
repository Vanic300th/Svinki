using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public struct PigCaptureState
{
    public CaptureStage Stage;
    public NetworkObject Holder;
    public Vector3 ReleasePosition;
    public byte Place;
    public byte Slot;
    public double EndsAt;
    public byte Placements;
    public byte Game;
    public byte Round;
    public double RescueSince;
    public bool Pepper;
}

public sealed partial class NetworkPlayer
{
    private const float CaptureRequestInterval = 0.08f;

    private readonly SyncVar<PigCaptureState> captureState = new SyncVar<PigCaptureState>();
    private PigCapture capture;
    private float nextCaptureRequest;

    public bool IsHeldByGrandpa => capture != null && capture.IsHeld;

    private void SetupCapture()
    {
        capture = GetComponent<PigCapture>();
        captureState.OnChange += (previous, next, asServer) => ApplyCapture(next);
    }

    private void ApplyCapture(PigCaptureState state)
    {
        if (capture != null) capture.Apply(state);
    }

    public bool ServerSetCapture(PigCaptureState next)
    {
        if (capture == null || NetworkObject == null || !IsServerInitialized) return false;
        if (next.Stage != CaptureStage.Free && captureState.Value.Stage == CaptureStage.Free)
        {
            if (IsDead) return false;
            StopBall();
            GetComponent<PlayerMonkeyCarry>()?.Release();
            GetComponent<PlayerLobbyHands>()?.Release(false);
            GetComponent<PlayerMannequinCarry>()?.Release(false);
            ShoppingCart.For(GetComponent<PlayerAvatar>())?.Release(GetComponent<PlayerAvatar>(), false);
            DropGrandpaFoodWhenCaught();
            if (knockdown != null && knockdown.IsDown) RecoverFromKnockdown();
        }
        captureState.Value = next;
        ApplyCapture(next);
        return true;
    }

    public void ServerExecute()
    {
        if (NetworkObject == null || !IsServerInitialized || IsDead) return;
        hitsTaken.Value = 2;
        knockdown?.ApplyHit(2);
        NetworkLobby.Instance?.PlayerEliminated(this);
    }

    public void RequestRescue(int point, int slot, bool holding)
    {
        if (IsOwner && IsClientInitialized) RescueServerRpc((byte)point, (byte)slot, holding);
    }

    public void RequestEscape(byte round, bool won)
    {
        if (IsOwner && IsClientInitialized) EscapeServerRpc(round, won);
    }

    public void RequestPepper(int index)
    {
        if (IsOwner && IsClientInitialized) PepperServerRpc((byte)index);
    }

    public void RequestPepperThrow()
    {
        if (IsOwner && IsClientInitialized) PepperThrowServerRpc();
    }

    private bool CaptureRequestAllowed()
    {
        if (Time.unscaledTime < nextCaptureRequest) return false;
        nextCaptureRequest = Time.unscaledTime + CaptureRequestInterval;
        return true;
    }

    [ServerRpc(RequireOwnership = true)]
    private void RescueServerRpc(byte point, byte slot, bool holding)
    {
        if (holding && !CaptureRequestAllowed()) return;
        HouseExecutions.ForScene(gameObject.scene)?.Rescue(GetComponent<PlayerAvatar>(), point, slot, holding);
    }

    [ServerRpc(RequireOwnership = true)]
    private void EscapeServerRpc(byte round, bool won)
    {
        if (!CaptureRequestAllowed()) return;
        HouseExecutions.ForScene(gameObject.scene)?.Escape(GetComponent<PlayerAvatar>(), round, won);
    }

    [ServerRpc(RequireOwnership = true)]
    private void PepperServerRpc(byte index)
    {
        if (!CaptureRequestAllowed()) return;
        HouseExecutions.ForScene(gameObject.scene)?.TakePepper(GetComponent<PlayerAvatar>(), index);
    }

    [ServerRpc(RequireOwnership = true)]
    private void PepperThrowServerRpc()
    {
        if (!CaptureRequestAllowed()) return;
        HouseExecutions.ForScene(gameObject.scene)?.ThrowPepper(GetComponent<PlayerAvatar>());
    }
}
