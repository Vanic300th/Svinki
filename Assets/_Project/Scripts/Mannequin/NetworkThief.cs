using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(-900)]
[RequireComponent(typeof(ThiefBrain), typeof(MannequinVisibility))]
public sealed class NetworkThief : NetworkBehaviour
{
    private readonly SyncVar<string> carried = new SyncVar<string>(string.Empty);

    private ThiefBrain brain;
    private MannequinVisibility visibility;
    private NavMeshAgent agent;

    private bool AsServer => NetworkObject != null && IsServerInitialized;

    private void Awake()
    {
        brain = GetComponent<ThiefBrain>();
        visibility = GetComponent<MannequinVisibility>();
        agent = GetComponent<NavMeshAgent>();
        brain.CarriedChanged += OnCarriedChanged;
        carried.OnChange += OnCarriedSynced;
    }

    private void Start()
    {
        if (agent != null)
            agent.enabled = NetworkLobby.Instance == null || NetworkLobby.Instance.Offline || FishNet.InstanceFinder.IsServerStarted;
    }

    private void OnDestroy()
    {
        if (brain != null) brain.CarriedChanged -= OnCarriedChanged;
    }

    public override void OnStartNetwork()
    {
        base.OnStartNetwork();
        if (IsServerStarted) return;
        brain.enabled = false;
        visibility.enabled = false;
        if (agent != null) agent.enabled = false;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!IsServerInitialized) brain.ShowCarried(FindClothing(carried.Value));
    }

    private void OnCarriedChanged(ClothingDefinition clothing)
    {
        if (AsServer) carried.Value = clothing != null ? clothing.name : string.Empty;
    }

    private void OnCarriedSynced(string previous, string next, bool asServer)
    {
        if (asServer || IsServerInitialized) return;
        brain.ShowCarried(FindClothing(next));
    }

    private ClothingDefinition FindClothing(string clothingId)
    {
        if (string.IsNullOrEmpty(clothingId)) return null;
        foreach (ClothingPickup pickup in ClothingPickup.All)
            if (pickup != null && pickup.Clothing != null && pickup.Clothing.name == clothingId &&
                pickup.gameObject.scene == gameObject.scene)
                return pickup.Clothing;
        return null;
    }
}
