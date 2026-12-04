using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(-900)]
[RequireComponent(typeof(GrandpaBrain), typeof(GrandpaAnimator))]
public sealed class NetworkGrandpa : NetworkBehaviour
{
    private readonly SyncVar<byte> gait = new SyncVar<byte>();
    private readonly SyncVar<byte> state = new SyncVar<byte>();
    private readonly SyncVar<byte> anger = new SyncVar<byte>();

    private GrandpaBrain brain;
    private GrandpaAnimator anim;
    private NavMeshAgent agent;

    public bool ServerActive => NetworkObject != null && IsServerInitialized;
    private bool Deciding => !isActiveAndEnabled || ServerActive;
    public GrandpaState State => Deciding ? brain.State : (GrandpaState)state.Value;
    public float Anger => Deciding ? brain.Anger : anger.Value;

    private void Awake()
    {
        brain = GetComponent<GrandpaBrain>();
        anim = GetComponent<GrandpaAnimator>();
        agent = GetComponent<NavMeshAgent>();
        anim.Played += OnPlayed;
        anim.GaitChanged += OnGaitChanged;
        gait.OnChange += (previous, next, asServer) => { if (!asServer && !IsServerInitialized) anim.ApplyGait((GrandpaGait)next); };
    }

    private void OnDestroy()
    {
        if (anim == null) return;
        anim.Played -= OnPlayed;
        anim.GaitChanged -= OnGaitChanged;
    }

    public override void OnStartNetwork()
    {
        base.OnStartNetwork();
        if (IsServerStarted) return;
        brain.enabled = false;
        if (agent != null) agent.enabled = false;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!IsServerInitialized) anim.ApplyGait((GrandpaGait)gait.Value);
    }

    private void OnPlayed(GrandpaAction action, float offsetSeconds)
    {
        if (ServerActive) PlayObserversRpc((byte)action, offsetSeconds);
    }

    private void OnGaitChanged(GrandpaGait next)
    {
        if (ServerActive) gait.Value = (byte)next;
    }

    [ObserversRpc(ExcludeServer = true)]
    private void PlayObserversRpc(byte action, float offsetSeconds) => anim.Execute((GrandpaAction)action, offsetSeconds);

    private void Update()
    {
        if (!ServerActive) return;
        if (state.Value != (byte)brain.State) state.Value = (byte)brain.State;
        byte level = (byte)Mathf.RoundToInt(brain.Anger);
        if (anger.Value != level) anger.Value = level;
    }
}
