using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public sealed partial class NetworkPlayer
{
    public void RestoreOutfit(string[] ids)
    {
        var items = new List<ClothingDefinition>();
        foreach (string id in ids) { var item = FindInCatalog(id); if (item != null) items.Add(item); }
        GetComponent<PlayerOutfit>().SetItems(items);
    }
    public bool AwardClothing(ClothingDefinition clothing)
    {
        return IsServerStarted && !IsDead && NetworkLobby.Instance?.CanEditOutfit(this) == true && outfit != null && outfit.TryAdd(clothing);
    }
    public void RequestDropClothing(ClothingSlot slot)
    {
        if (IsOwner) DropClothingServerRpc(slot);
    }
    [ServerRpc(RequireOwnership = true)]
    private void DropClothingServerRpc(ClothingSlot slot)
    {
        if ((int)slot < 0 || (int)slot > 3 || NetworkLobby.Instance?.CanEditOutfit(this) != true) return;
        ClothingDropper.TryDrop(GetComponent<PlayerAvatar>(), slot, NetworkObject.NetworkManager);
    }

    private void ServerSyncOutfit()
    {
        if (!IsServerStarted) return;
        var ids = new List<string>();
        foreach (ClothingDefinition clothing in outfit.Items)
            if (clothing != null) ids.Add(clothing.name);

        bool same = ids.Count == wornClothing.Count;
        if (same)
            foreach (string id in ids)
                if (!wornClothing.Contains(id)) { same = false; break; }
        if (same) return;
        NetworkLobby.Instance?.OutfitChanged(this);

        wornClothing.Clear();
        foreach (string id in ids) wornClothing.Add(id);
    }

    private void ServerOutfitRemoved(ClothingDefinition clothing, string reason)
    {
        if (!IsServerStarted || clothing == null || string.IsNullOrEmpty(reason) || !Owner.IsValid) return;
        OutfitMessageTargetRpc(Owner, reason + ": " + clothing.DisplayName);
    }

    [TargetRpc]
    private void OutfitMessageTargetRpc(NetworkConnection connection, string text)
    {
        if (wardrobe == null) wardrobe = FindWardrobe();
        if (wardrobe != null) wardrobe.ShowMessage(text);
    }

    private void OnWornClothingChanged(SyncListOperation op, int index, string previous, string next, bool asServer)
    {
        if (asServer || IsServerStarted) return;
        ApplyWornClothing();
    }

    private void ApplyWornClothing()
    {
        if (IsServerStarted || outfit == null) return;
        var items = new List<ClothingDefinition>();
        foreach (string id in wornClothing)
        {
            ClothingDefinition clothing = FindInCatalog(id);
            if (clothing != null) items.Add(clothing);
            else Debug.LogWarning("Одежда отсутствует в каталоге игрока: " + id, this);
        }
        outfit.SetItems(items);
    }

    private ClothingDefinition FindInCatalog(string clothingId)
    {
        if (clothingCatalog != null)
            foreach (ClothingDefinition definition in clothingCatalog)
                if (definition != null && definition.name == clothingId) return definition;
        if (outfit != null)
            foreach (ClothingDefinition definition in outfit.StartingItems)
                if (definition.name == clothingId) return definition;
        return null;
    }

    private MannequinWardrobe FindWardrobe()
    {
        foreach (MannequinWardrobe candidate in FindObjectsByType<MannequinWardrobe>())
            if (candidate.gameObject.scene == gameObject.scene) return candidate;
        return FindAnyObjectByType<MannequinWardrobe>();
    }
}
