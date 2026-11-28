using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public struct PigCaptureState
{
    public NetworkObject Holder;
    public Vector3 ReleasePosition;
}

public sealed partial class NetworkPlayer
{
    private readonly SyncVar<PigCaptureState> captureState = new SyncVar<PigCaptureState>();
    private PigCapture capture;

    public bool IsHeldByGrandpa => capture != null && capture.IsHeld;

    private void SetupCapture()
    {
        capture = GetComponent<PigCapture>();
        captureState.OnChange += (previous, next, asServer) => ApplyCapture(next);
    }

    private void ApplyCapture(PigCaptureState state)
    {
        if (capture == null) return;
        capture.Apply(state.Holder != null ? state.Holder.GetComponent<GrandpaAnimator>() : null, state.ReleasePosition);
    }

    public bool ServerSetCapture(NetworkObject holder, Vector3 releasePosition)
    {
        if (capture == null || NetworkObject == null || !IsServerInitialized) return false;
        if (holder != null)
        {
            if (IsDead || capture.IsHeld) return false;
            StopBall();
            GetComponent<PlayerMonkeyCarry>()?.Release();
            GetComponent<PlayerLobbyHands>()?.Release(false);
            GetComponent<PlayerMannequinCarry>()?.Release(false);
            ShoppingCart.For(GetComponent<PlayerAvatar>())?.Release(GetComponent<PlayerAvatar>(), false);
            if (knockdown != null && knockdown.IsDown) RecoverFromKnockdown();
        }
        captureState.Value = new PigCaptureState { Holder = holder, ReleasePosition = releasePosition };
        ApplyCapture(captureState.Value);
        return true;
    }
}
