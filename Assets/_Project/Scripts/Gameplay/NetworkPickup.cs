using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

[RequireComponent(typeof(PickupItem))]
public sealed class NetworkPickup : NetworkBehaviour
{
    private readonly SyncVar<Vector3> position = new SyncVar<Vector3>();
    private readonly SyncVar<Quaternion> rotation = new SyncVar<Quaternion>(Quaternion.identity);
    private readonly SyncVar<bool> available = new SyncVar<bool>(true);

    private PickupItem item;

    private void Awake()
    {
        item = GetComponent<PickupItem>();
        position.OnChange += OnPositionChanged;
        rotation.OnChange += OnRotationChanged;
        available.OnChange += OnAvailableChanged;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        position.Value = transform.position;
        rotation.Value = transform.rotation;
        available.Value = item.IsAvailable;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (IsServerStarted) return;
        transform.SetPositionAndRotation(position.Value, rotation.Value);
        item.SetAvailable(available.Value);
    }

    public void TryCollect(NetworkPlayer player)
    {
        if (!IsServerStarted || player == null || !item.IsAvailable) return;
        if(GetComponent<PhotoCameraPickup>()!=null)
        {
            var camera=player.GetComponent<PlayerPhotoCamera>();
            if(camera==null || camera.Owned || player.IsDead || NetworkLobby.Instance?.CanEditOutfit(player)!=true)return;
            player.AwardCamera();item.SetAvailable(false);return;
        }
        ClothingPickup clothing = GetComponent<ClothingPickup>();
        if (clothing != null && !player.AwardClothing(clothing.Clothing)) return;
        item.SetAvailable(false);
    }

    private void Update()
    {
        if (NetworkObject == null || !IsServerStarted) return;
        if (position.Value != transform.position) position.Value = transform.position;
        if (rotation.Value != transform.rotation) rotation.Value = transform.rotation;
        if (available.Value != item.IsAvailable) available.Value = item.IsAvailable;
    }

    private void OnPositionChanged(Vector3 previous, Vector3 next, bool asServer)
    {
        if (asServer || IsServerStarted) return;
        transform.position = next;
    }

    private void OnRotationChanged(Quaternion previous, Quaternion next, bool asServer)
    {
        if (!asServer && !IsServerStarted) transform.rotation = next;
    }

    private void OnAvailableChanged(bool previous, bool next, bool asServer)
    {
        if (asServer || IsServerStarted) return;
        item.SetAvailable(next);
    }
}
