using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerOutfit : MonoBehaviour
{
    [SerializeField] private HatClothing startingHat;
    [SerializeField] private ShirtClothing startingTop;
    [SerializeField] private PantsClothing startingPants;
    [SerializeField] private ShoesClothing startingShoes;

    private readonly Dictionary<ClothingSlot, ClothingDefinition> worn = new Dictionary<ClothingSlot, ClothingDefinition>();

    public event Action<ClothingDefinition> Added;
    public event Action<ClothingDefinition, string> Removed;
    public event Action Changed;

    public int Count => worn.Count;
    public bool IsEmpty => worn.Count == 0;
    public IEnumerable<ClothingDefinition> Items => worn.Values;

    public IEnumerable<ClothingDefinition> StartingItems
    {
        get
        {
            if (startingHat != null) yield return startingHat;
            if (startingTop != null) yield return startingTop;
            if (startingPants != null) yield return startingPants;
            if (startingShoes != null) yield return startingShoes;
        }
    }

    private void Awake()
    {
        foreach (ClothingDefinition clothing in StartingItems) Add(clothing);
    }

    public bool Has(ClothingSlot slot) => worn.ContainsKey(slot);

    public ClothingDefinition Get(ClothingSlot slot) => worn.TryGetValue(slot, out ClothingDefinition item) ? item : null;

    public bool CanEquip(ClothingDefinition clothing) => clothing != null && !Has(clothing.Slot);

    public void Add(ClothingDefinition clothing) => TryAdd(clothing);

    public bool TryAdd(ClothingDefinition clothing)
    {
        if (!CanEquip(clothing)) return false;
        worn[clothing.Slot] = clothing;
        Added?.Invoke(clothing);
        Changed?.Invoke();
        return true;
    }

    public bool Remove(ClothingSlot slot, string reason, out ClothingDefinition removed)
    {
        if (!worn.TryGetValue(slot, out removed)) return false;
        worn.Remove(slot);
        Removed?.Invoke(removed, reason);
        Changed?.Invoke();
        return true;
    }

    public void SetItems(IEnumerable<ClothingDefinition> items)
    {
        var wanted = new Dictionary<ClothingSlot, ClothingDefinition>();
        foreach (ClothingDefinition clothing in items)
            if (clothing != null) wanted[clothing.Slot] = clothing;

        var extra = new List<ClothingSlot>();
        foreach (KeyValuePair<ClothingSlot, ClothingDefinition> pair in worn)
            if (!wanted.TryGetValue(pair.Key, out ClothingDefinition keep) || keep != pair.Value)
                extra.Add(pair.Key);
        foreach (ClothingSlot slot in extra) Remove(slot, null, out _);
        foreach (ClothingDefinition clothing in wanted.Values) Add(clothing);
    }
}
