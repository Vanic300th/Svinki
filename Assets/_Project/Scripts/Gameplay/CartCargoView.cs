using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-110)]
public sealed class CartCargoView : MonoBehaviour
{
    public static CartCargoView Instance { get; private set; }
    private static int escapeFrame = -1;
    public static bool ConsumedEscape => escapeFrame == Time.frameCount;

    [SerializeField, Tooltip("Shown while a cart's storage is open.")] private GameObject panel;
    [SerializeField] private TMP_Text heading, message;
    [SerializeField] private Button close, loadNearest;
    [SerializeField, Tooltip("Store the worn item of each slot: head, torso, legs, feet.")] private Button[] store = new Button[4];
    [SerializeField, Tooltip("One line for each cart place, top to bottom.")] private TMP_Text[] names = new TMP_Text[8];
    [SerializeField] private Button[] equip = new Button[8];
    [SerializeField] private Button[] unload = new Button[8];

    private NetworkLobby lobby;
    private CartCargo cargo;
    private PlayerAvatar Player => PlayerRegistry.Players.FirstOrDefault(p => p != null && p.IsLocal);

    public void Bind(NetworkLobby session)
    {
        Instance = this; lobby = session;
        close.onClick.AddListener(Close);
        loadNearest.onClick.AddListener(LoadNearest);
        for (int i = 0; i < store.Length; i++) { int slot = i; store[i].onClick.AddListener(() => Transfer(CargoAction.StoreWorn, slot)); }
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            equip[i].onClick.AddListener(() => Transfer(CargoAction.Equip, index));
            unload[i].onClick.AddListener(() => Transfer(CargoAction.Unload, index));
        }
        panel.SetActive(false);
    }
    public void Open(CartCargo target)
    {
        if (target == null || lobby == null || lobby.InventoryOpen || lobby.MenuVisible || !target.CanAccess(Player)) return;
        cargo = target; lobby.CargoOpen = true; panel.SetActive(true);
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }
    public void Close()
    {
        if (lobby != null) lobby.CargoOpen = false;
        if (panel != null) panel.SetActive(false); cargo = null;
        bool free = lobby == null || lobby.MenuVisible || lobby.Results != null;
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = free;
    }
    private void Update()
    {
        if (panel == null || !panel.activeSelf) return;
        if (cargo == null || !lobby.CargoOpen || lobby.Results != null) { Close(); return; }
        if (!cargo.CanAccess(Player) || lobby.MenuVisible || lobby.IsSpectator || Keyboard.current?.gKey.wasPressedThisFrame == true || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
        { if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) escapeFrame = Time.frameCount; Close(); return; }
        GameLanguage.Set(heading, "CART STORAGE  " + cargo.Items.Count + " / " + CartCargo.Capacity);
        for (int i = 0; i < names.Length; i++)
        {
            var clothing = i < cargo.Items.Count ? cargo.Items[i] : null;
            GameLanguage.Set(names[i], (i + 1) + ". " + (clothing != null ? clothing.DisplayName : "Empty"));
            equip[i].interactable = clothing != null && Player.Outfit.CanEquip(clothing);
            unload[i].interactable = clothing != null;
        }
        for (int i = 0; i < store.Length; i++) store[i].interactable = cargo.Items.Count < CartCargo.Capacity && Player.Outfit.Has((ClothingSlot)i);
    }
    private void LoadNearest()
    {
        if (cargo == null || Player == null) return;
        var pickup = ClothingPickup.All.Where(p => p != null && p.IsOnFloor && p.gameObject.scene == cargo.gameObject.scene &&
            Vector3.Distance(p.transform.position, cargo.transform.position) < 4 && Vector3.Distance(p.transform.position, Player.Position) < 4)
            .OrderBy(p => (p.transform.position - Player.Position).sqrMagnitude).FirstOrDefault();
        if (pickup == null) { GameLanguage.Set(message, "No floor clothes nearby. Move the cart closer."); return; }
        Transfer(CargoAction.LoadPickup, 0, pickup);
    }
    private void Transfer(CargoAction action, int index, ClothingPickup pickup = null)
    {
        if (cargo == null || Player == null) return;
        var network = Player.GetComponent<NetworkPlayer>();
        if (network != null) { network.RequestCargo(cargo, action, index, pickup); GameLanguage.Set(message, "Request sent"); }
        else GameLanguage.Set(message, cargo.Transfer(Player, action, index, cargo.Revision, pickup) ? "Done" : "Could not transfer. Check space, clothing slot and distance.");
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }
}
