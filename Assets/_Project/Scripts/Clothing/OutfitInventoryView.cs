using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public sealed class OutfitInventoryView : MonoBehaviour
{
    [SerializeField, Tooltip("Shown while the inventory is open.")] private GameObject panel;
    [SerializeField, Tooltip("Rendered clothing photo for each slot: head, torso, legs, feet.")] private RawImage[] pictures = new RawImage[4];
    [SerializeField, Tooltip("Hand-made clothing icon for each slot, used when the clothing has one.")] private Image[] customPictures = new Image[4];
    [SerializeField, Tooltip("Outline shown while a slot is empty.")] private ClothingSlotGlyph[] emptySlots = new ClothingSlotGlyph[4];
    [SerializeField] private Button[] drop = new Button[4];
    [SerializeField] private Button close, dropAll;
    [SerializeField] private TMP_Text state;
    [SerializeField, Tooltip("Lift status at the bottom of the screen near the finish.")] private GameObject finishPanel;
    [SerializeField] private TMP_Text finishHint;

    private NetworkLobby lobby;
    private readonly ClothingDefinition[] shown = new ClothingDefinition[4];
    private ClothingIconRenderer iconRenderer;
    private static int escapeFrame = -1;
    public static bool ConsumedEscape => escapeFrame == Time.frameCount;
    private PlayerAvatar Player => PlayerRegistry.Players.FirstOrDefault(p => p != null && p.IsLocal);

    public void Bind(NetworkLobby session)
    {
        lobby = session;
        close.onClick.AddListener(() => SetOpen(false));
        for (int i = 0; i < drop.Length; i++)
        {
            var slot = (ClothingSlot)i;
            drop[i].onClick.AddListener(() => Drop(slot));
        }
        dropAll.onClick.AddListener(() => { for (int i = 0; i < 4; i++) Drop((ClothingSlot)i); });
        panel.SetActive(false);
        finishPanel.SetActive(false);
    }
    private void Update()
    {
        if (lobby == null) return;
        bool playing = lobby.Results == null && !lobby.IsSpectator && Player != null && (lobby.Offline || lobby.Snapshot.phase == SessionPhase.Round);
        var keys = Keyboard.current;
        if (lobby.InventoryOpen && (!playing || lobby.MenuVisible)) SetOpen(false);
        if (playing && !lobby.MenuVisible && !lobby.CargoOpen && !HowToPlay.BlocksInput && !PhotoAlbum.BlocksInput && !PlayerChat.BlocksInput && !EmoteWheel.BlocksInput && (keys?.tabKey.wasPressedThisFrame == true || keys?.iKey.wasPressedThisFrame == true)) SetOpen(!lobby.InventoryOpen);
        if (lobby.InventoryOpen && keys?.escapeKey.wasPressedThisFrame == true) { escapeFrame = Time.frameCount; SetOpen(false); }
        panel.SetActive(lobby.InventoryOpen && playing);
        if (panel.activeSelf)
        {
            var outfit = Player.Outfit;
            for (int i = 0; i < 4; i++)
            { var clothing = outfit.Get((ClothingSlot)i); RefreshPicture(i, clothing); drop[i].interactable = clothing != null; }
            GameLanguage.Set(state, outfit.IsEmpty ? "No clothes equipped" : "Equipped: " + outfit.Count + " / 4");
            dropAll.interactable = !outfit.IsEmpty;
        }
        finishPanel.SetActive(playing && !lobby.MenuVisible && !lobby.InventoryOpen && lobby.NearFinish);
        if (finishPanel.activeSelf)
        {
            var players = lobby.Snapshot.players.Where(p => !p.spectator && !p.eliminated).ToArray();
            GameLanguage.Set(finishHint, lobby.Offline ? "Stay in the lift to finish the run" :
                "In return lift: " + players.Count(p => p.finishReady) + " / " + players.Length + "\nStay inside · Leaving cancels departure");
        }
    }
    private void RefreshPicture(int index, ClothingDefinition clothing)
    {
        if (shown[index] == clothing) return;
        shown[index] = clothing;
        pictures[index].gameObject.SetActive(false); customPictures[index].gameObject.SetActive(false);
        emptySlots[index].gameObject.SetActive(true);
        if (clothing == null) return;
        if (clothing.InventoryIcon != null)
        {
            customPictures[index].sprite = clothing.InventoryIcon;
            customPictures[index].gameObject.SetActive(true); emptySlots[index].gameObject.SetActive(false); return;
        }
        if (iconRenderer == null) iconRenderer = new ClothingIconRenderer(lobby.transform);
        bool rendered = pictures[index].texture is RenderTexture target && iconRenderer.Render(clothing, target);
        pictures[index].gameObject.SetActive(rendered); emptySlots[index].gameObject.SetActive(!rendered);
    }
    private void OnDestroy() => iconRenderer?.Dispose();
    public void SetOpen(bool value)
    {
        if (lobby == null) return;
        if (value && (lobby.Results != null || lobby.MenuVisible || Player == null || lobby.IsSpectator)) return;
        lobby.InventoryOpen = value; panel.SetActive(value);
        bool free = value || lobby.MenuVisible || lobby.Results != null || !lobby.Offline && lobby.Snapshot.phase != SessionPhase.Round;
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = free;
    }
    private void Drop(ClothingSlot slot)
    {
        var player = Player;
        if (player == null || lobby.Results != null || !lobby.InventoryOpen) return;
        var network = player.GetComponent<NetworkPlayer>();
        if (!lobby.Offline && network != null) network.RequestDropClothing(slot);
        else if (!ClothingDropper.TryDrop(player, slot) && player.Outfit.Has(slot)) lobby.Report("Could not drop the item here. Try moving away from the wall.");
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => escapeFrame = -1;
}
