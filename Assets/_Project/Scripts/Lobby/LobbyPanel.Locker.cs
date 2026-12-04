using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LobbyPanel
{
    [Serializable] private sealed class LockerSlot
    {
        public Button button;
        public Image border;
        public RawImage photo;
        public TMP_Text caption;
        public Button clear;
    }

    [Serializable] private sealed class LockerView
    {
        public GameObject root;
        public TMP_Text title, status;
        public Button close, door;
        [Tooltip("The chosen saved photo; clicking it enlarges it.")] public RawImage preview;
        public Button previousPhoto, nextPhoto;
        [Tooltip("Door, inner door and back wall slots in their left-to-right arrangement.")] public LockerSlot[] slots;
        public Button assign, viewPinned;
        public TMP_Text memory;
        public Button previousMemory, nextMemory, wear;
        public Color chosenSlotColor = new Color(.74f, .54f, .2f);
        public Color slotColor = new Color(.15f, .24f, .25f);
    }

    [SerializeField] private LockerView locker;

    private int chosenSlot, memoryIndex;

    private void WireLocker()
    {
        locker.close.onClick.AddListener(Close);
        locker.door.onClick.AddListener(() => target?.Request(player, LobbyAction.Toggle));
        locker.preview.GetComponent<Button>().onClick.AddListener(() => LockerPhotoViewer.Open(locker.preview.texture));
        locker.previousPhoto.onClick.AddListener(() => photo = Mathf.Max(0, photo - 1));
        locker.nextPhoto.onClick.AddListener(() => photo = Mathf.Min(Mathf.Max(0, (PhotoAlbum.Instance?.SavedCount ?? 0) - 1), photo + 1));
        for (int i = 0; i < locker.slots.Length; i++)
        {
            int slot = i;
            locker.slots[i].button.onClick.AddListener(() => chosenSlot = slot);
            locker.slots[i].clear.onClick.AddListener(() => { if (target is PlayerLocker owner) NetworkLobby.Instance?.ClearSavedLockerPhoto(owner, player, slot); });
        }
        locker.assign.onClick.AddListener(() => { if (target is PlayerLocker owner) NetworkLobby.Instance?.AssignSavedLockerPhoto(owner, player, chosenSlot, photo); });
        locker.viewPinned.onClick.AddListener(() => { if (target is PlayerLocker owner) LockerPhotoViewer.Open(NetworkLobby.Instance?.LockerPhoto(owner.OwnerId, chosenSlot)); });
        locker.previousMemory.onClick.AddListener(() => memoryIndex = Mathf.Max(0, memoryIndex - 1));
        locker.nextMemory.onClick.AddListener(() => memoryIndex = Mathf.Min(OutfitMemoryStore.Entries.Count - 1, memoryIndex + 1));
        locker.wear.onClick.AddListener(() =>
        {
            if (target is PlayerLocker owner && memoryIndex >= 0 && memoryIndex < OutfitMemoryStore.Entries.Count)
                owner.Request(player, LobbyAction.WearMemory, string.Join("|", OutfitMemoryStore.Entries[memoryIndex].clothing));
        });
    }

    private void OpenLocker(PlayerLocker owner)
    {
        Activate(locker.root, locker.title, locker.status);
        chosenSlot = 0; memoryIndex = 0;
        preview = locker.preview;
    }

    private void RefreshLocker(PlayerLocker owner)
    {
        for (int i = 0; i < locker.slots.Length; i++)
        {
            var slot = locker.slots[i];
            var texture = NetworkLobby.Instance?.LockerPhoto(owner.OwnerId, i);
            slot.photo.texture = texture; slot.photo.gameObject.SetActive(texture != null);
            slot.caption.gameObject.SetActive(texture == null);
            slot.border.color = i == chosenSlot ? locker.chosenSlotColor : locker.slotColor;
        }
        locker.assign.interactable = (PhotoAlbum.Instance?.SavedCount ?? 0) > 0;
        locker.viewPinned.interactable = NetworkLobby.Instance?.LockerPhoto(owner.OwnerId, chosenSlot) != null;
        int count = OutfitMemoryStore.Entries.Count; memoryIndex = Mathf.Clamp(memoryIndex, 0, Mathf.Max(0, count - 1));
        locker.wear.interactable = count > 0;
        if (OutfitMemoryStore.Error != null) GameLanguage.Set(locker.memory, OutfitMemoryStore.Error);
        else if (count == 0) GameLanguage.Set(locker.memory, "No saved outfits yet");
        else
        {
            var memory = OutfitMemoryStore.Entries[memoryIndex];
            GameLanguage.Set(locker.memory, "OUTFIT MEMORY " + (memoryIndex + 1) + " / " + count + " · ROUND " + memory.round + "\n" + string.Join(", ", memory.names));
        }
    }
}
