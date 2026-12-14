using System.Linq;
using FishNet.Object.Synchronizing;
using TMPro;
using UnityEngine;

public sealed class PlayerLocker : LobbyInteractable
{
    [SerializeField, Range(0, 5)] private int slot;
    [SerializeField] private Transform door;
    [SerializeField] private TMP_Text nameplate;
    private readonly SyncVar<string> owner = new SyncVar<string>("");
    private readonly SyncVar<string> ownerName = new SyncVar<string>("UNASSIGNED");
    private readonly SyncVar<bool> open = new SyncVar<bool>();
    private string offlineOwner = "", offlineName = "UNASSIGNED";
    private bool offlineOpen;
    private float nextPhotoChange;
    private LockerPhotoSlot[] photos;
    private Renderer portrait;
    private Material portraitMaterial;
    public int Slot => slot;
    public string OwnerId => NetworkLobby.Instance?.Offline == true ? offlineOwner : owner.Value;
    public bool IsMine(PlayerAvatar player) => player != null && OwnerId == Identity(player);
    private void Awake() => photos = GetComponentsInChildren<LockerPhotoSlot>(true);
    private void Start()
    {
        var front = photos.FirstOrDefault(p => p.Slot == 0);
        if (front == null) return;
        var source = front.GetComponent<Renderer>();
        if (source == null) source = front.GetComponentInChildren<Renderer>(true);
        var shape = source != null ? source.GetComponent<MeshFilter>() : null;
        if (shape == null) return;
        var copy = new GameObject("Owner portrait");
        copy.transform.SetParent(front.transform.parent, false);
        copy.transform.localRotation = front.transform.localRotation;
        copy.transform.localPosition = front.transform.localPosition + Vector3.up * .44f;
        copy.transform.localScale = new Vector3(.3f, .3f, 1f);
        copy.AddComponent<MeshFilter>().sharedMesh = shape.sharedMesh;
        portrait = copy.AddComponent<MeshRenderer>();
        portrait.sharedMaterial = portraitMaterial = new Material(source.sharedMaterial);
        portrait.enabled = false;
    }
    public override void OnStartClient() { base.OnStartClient(); if (Slot == 0) NetworkLobby.Instance?.RequestLockerPhotos(); }
    public void Assign(string id, string nickname)
    {
        if (!Authority) return;
        if (NetworkLobby.Instance?.Offline == true) { offlineOwner = id; offlineName = nickname; }
        else { if (owner.Value != id) { owner.Value = id; open.Value = false; } if (ownerName.Value != nickname) ownerName.Value = nickname; }
    }
    private string OwnerName => string.IsNullOrEmpty(OwnerId) ? (GameLanguage.Code == "ru" ? "СВОБОДЕН" : "UNASSIGNED") : NetworkLobby.Instance?.Offline == true ? offlineName : ownerName.Value;
    public override string Prompt(PlayerAvatar player) => GameLanguage.Code == "ru"
        ? IsMine(player) ? "E — твой шкафчик · дверца / фото" : "Шкафчик: " + OwnerName
        : IsMine(player) ? "E — your locker · door / photo slots" : "Locker: " + OwnerName;
    public bool IsOpen => NetworkLobby.Instance?.Offline == true ? offlineOpen : open.Value;
    public override void Interact(PlayerAvatar player)
    {
        if (!IsMine(player)) return;
        if (!IsOpen) Request(player, LobbyAction.Toggle);
        LobbyPanel.Open(this, player);
    }
    public override void Apply(PlayerAvatar player, LobbyAction action, string text, int index, Vector2[] points)
    {
        if (!IsMine(player)) return;
        if (action == LobbyAction.WearMemory)
        {
            var ids = (text ?? "").Split('|');
            var online = player.GetComponent<NetworkPlayer>();
            if (online != null) online.WearLobbyMemory(ids);
            else if (ids.Length <= 4)
            {
                var rules = OutfitRatingCatalog.Load(); var items = new System.Collections.Generic.List<ClothingDefinition>();
                foreach (var id in ids) { var clothing = rules?.FindClothing(id); if (clothing != null) items.Add(clothing); }
                player.Outfit.SetItems(items);
            }
            return;
        }
        if (action == LobbyAction.Toggle) { if (NetworkLobby.Instance?.Offline == true) offlineOpen = !offlineOpen; else open.Value = !open.Value; }
        else if (Time.unscaledTime < nextPhotoChange) return;
        else if (action == LobbyAction.AssignPhoto && int.TryParse(text, out int photo) && index >= 0 && index < photos.Length)
            { nextPhotoChange = Time.unscaledTime + 1; NetworkLobby.Instance?.PinLockerPhoto(OwnerId, index, photo); }
        else if (action == LobbyAction.ClearPhoto && index >= 0 && index < photos.Length) { nextPhotoChange = Time.unscaledTime + 1; NetworkLobby.Instance?.PinLockerPhoto(OwnerId, index, -1); }
    }
    public override void LobbyTick(float delta)
    {
        if (nameplate != null && nameplate.text != OwnerName) nameplate.text = OwnerName;
        ShowPortrait();
        bool shown = NetworkLobby.Instance?.Offline == true ? offlineOpen : open.Value;
        if (door != null) door.localRotation = Quaternion.Slerp(door.localRotation, Quaternion.Euler(0, shown ? -105 : 0, 0), delta * 8);
        foreach (var photo in photos) photo.Show(NetworkLobby.Instance?.LockerPhoto(OwnerId, photo.Slot));
    }

    private void ShowPortrait()
    {
        if (portrait == null) return;
        var lobby = NetworkLobby.Instance;
        string id = OwnerId;
        Texture head = null;
        if (lobby != null && !string.IsNullOrEmpty(id))
        {
            if (lobby.Offline) head = PigPortraits.Head(lobby.SelectedAppearance);
            else
            {
                var member = lobby.Snapshot.players.FirstOrDefault(p => p.id == id);
                if (member != null) head = PigPortraits.Head(member.appearance);
            }
        }
        if (portraitMaterial.mainTexture != head) portraitMaterial.mainTexture = head;
        if (portrait.enabled != (head != null)) portrait.enabled = head != null;
    }
    private void OnDestroy() { if (portraitMaterial != null) Destroy(portraitMaterial); }
}
