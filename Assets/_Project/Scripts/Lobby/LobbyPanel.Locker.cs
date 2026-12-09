using System.Linq;
using UnityEngine;

public sealed partial class LobbyPanel
{
    [SerializeField, Tooltip("Window of the player's locker.")] private LockerScreen lockerScreen;

    private int photo, chosenSlot, memoryIndex;
    private OutfitMemoryStore.Entry shownMemory;
    private string memoryItems, memoryLanguage;

    private void WireLocker()
    {
        lockerScreen.Back += Close;
        lockerScreen.Door += () => target?.Request(player, LobbyAction.Toggle);
        lockerScreen.Enlarge += () => LockerPhotoViewer.Open(SavedPhoto());
        lockerScreen.PreviousPhoto += () => photo = Mathf.Max(0, photo - 1);
        lockerScreen.NextPhoto += () => photo = Mathf.Min(Mathf.Max(0, SavedCount - 1), photo + 1);
        lockerScreen.SlotChosen += slot => chosenSlot = slot;
        lockerScreen.SlotCleared += slot => { if (target is PlayerLocker owner) NetworkLobby.Instance?.ClearSavedLockerPhoto(owner, player, slot); };
        lockerScreen.Pin += () => { if (target is PlayerLocker owner) NetworkLobby.Instance?.AssignSavedLockerPhoto(owner, player, chosenSlot, photo); };
        lockerScreen.EnlargePinned += () => { if (target is PlayerLocker owner) LockerPhotoViewer.Open(NetworkLobby.Instance?.LockerPhoto(owner.OwnerId, chosenSlot)); };
        lockerScreen.PreviousOutfit += () => memoryIndex = Mathf.Max(0, memoryIndex - 1);
        lockerScreen.NextOutfit += () => memoryIndex = Mathf.Min(OutfitMemoryStore.Entries.Count - 1, memoryIndex + 1);
        lockerScreen.Wear += () =>
        {
            if (target is PlayerLocker owner && memoryIndex >= 0 && memoryIndex < OutfitMemoryStore.Entries.Count)
                owner.Request(player, LobbyAction.WearMemory, string.Join("|", OutfitMemoryStore.Entries[memoryIndex].clothing));
        };
    }

    private static int SavedCount => PhotoAlbum.Instance?.SavedCount ?? 0;

    private Texture SavedPhoto() => SavedCount > 0 ? PhotoAlbum.Instance.SavedPhoto(photo) : null;

    private void OpenLocker(PlayerLocker owner)
    {
        Activate(lockerScreen.gameObject);
        lockerScreen.Open();
        photo = 0; chosenSlot = 0; memoryIndex = 0;
        shownMemory = null; memoryItems = memoryLanguage = null;
    }

    private void RefreshLocker(PlayerLocker owner)
    {
        int count = SavedCount;
        photo = Mathf.Clamp(photo, 0, Mathf.Max(0, count - 1));
        lockerScreen.ShowPhoto(SavedPhoto(), photo, count);
        var lobby = NetworkLobby.Instance;
        for (int i = 0; i < lockerScreen.SlotCount; i++) lockerScreen.ShowSlot(i, lobby?.LockerPhoto(owner.OwnerId, i), i == chosenSlot);
        lockerScreen.ShowDoor(owner.IsOpen, lobby?.LockerPhoto(owner.OwnerId, chosenSlot) != null);
        var memories = OutfitMemoryStore.Entries;
        memoryIndex = Mathf.Clamp(memoryIndex, 0, Mathf.Max(0, memories.Count - 1));
        if (memories.Count == 0) lockerScreen.ShowOutfit(0, 0, 0, null);
        else
        {
            var memory = memories[memoryIndex];
            lockerScreen.ShowOutfit(memoryIndex, memories.Count, memory.round, OutfitItems(memory));
        }
        lockerScreen.ShowNotice(PhotoAlbum.Instance?.PersistenceError ?? OutfitMemoryStore.Error);
    }

    private string OutfitItems(OutfitMemoryStore.Entry memory)
    {
        if (memory == shownMemory && memoryLanguage == GameLanguage.Code) return memoryItems;
        shownMemory = memory; memoryLanguage = GameLanguage.Code;
        memoryItems = string.Join(", ", (memory.names ?? new string[0]).Select(GameLanguage.Text));
        return memoryItems;
    }
}
