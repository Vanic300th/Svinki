using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class LockerScreen : MonoBehaviour
{
    [Header("Saved photos")]
    [SerializeField, Tooltip("The chosen saved photo. Clicking it enlarges it.")] private RawImage photo;
    [SerializeField, Tooltip("Enlarges the chosen saved photo.")] private Button enlarge;
    [SerializeField, Tooltip("Shown in place of the photo while there are no saved photos.")] private GameObject noPhotos;
    [SerializeField, Tooltip("Counter, arrows and the enlarge mark, shown while there are saved photos.")] private GameObject photoControls;
    [SerializeField, Tooltip("Says which saved photo is shown.")] private TMP_Text counter;
    [SerializeField] private Button previousPhoto;
    [SerializeField] private Button nextPhoto;
    [SerializeField, Tooltip("Pins the shown photo into the chosen slot.")] private Button pin;

    [Header("Locker")]
    [SerializeField, Tooltip("Slots on the door, the inner door and the back wall, left to right.")] private LockerSlotView[] slots;
    [SerializeField] private Button door;
    [SerializeField] private TMP_Text doorLabel;
    [SerializeField, Tooltip("Enlarges the photo pinned in the chosen slot.")] private Button enlargePinned;

    [Header("Outfits")]
    [SerializeField, Tooltip("Shown while there are saved outfits.")] private GameObject outfit;
    [SerializeField] private TMP_Text outfitTitle;
    [SerializeField, Tooltip("Clothes of the outfit.")] private TMP_Text outfitItems;
    [SerializeField, Tooltip("Shown while there are no saved outfits.")] private GameObject noOutfits;
    [SerializeField] private Button previousOutfit;
    [SerializeField] private Button nextOutfit;
    [SerializeField] private Button wear;

    [Header("Problems")]
    [SerializeField, Tooltip("Problem with saved photos or outfits, shown in place of the help line.")] private GameObject notice;
    [SerializeField] private TMP_Text noticeText;
    [SerializeField, Tooltip("Shown while there is no problem to report.")] private GameObject help;

    [Header("Footer")]
    [SerializeField] private Button back;

    public event Action Back;
    public event Action Enlarge;
    public event Action PreviousPhoto;
    public event Action NextPhoto;
    public event Action Pin;
    public event Action<int> SlotChosen;
    public event Action<int> SlotCleared;
    public event Action Door;
    public event Action EnlargePinned;
    public event Action PreviousOutfit;
    public event Action NextOutfit;
    public event Action Wear;

    private bool wired;
    private int shownIndex = -2, shownCount = -1, shownOutfit = -2, shownOutfits = -1, shownRound = -1, shownDoor = -1;
    private string shownItems, shownLanguage;

    public int SlotCount => slots.Length;

    private void Wire()
    {
        if (wired) return;
        wired = true;
        enlarge.onClick.AddListener(() => Enlarge?.Invoke());
        previousPhoto.onClick.AddListener(() => PreviousPhoto?.Invoke());
        nextPhoto.onClick.AddListener(() => NextPhoto?.Invoke());
        pin.onClick.AddListener(() => Pin?.Invoke());
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i;
            slots[i].Chosen += () => SlotChosen?.Invoke(slot);
            slots[i].Cleared += () => SlotCleared?.Invoke(slot);
        }
        door.onClick.AddListener(() => Door?.Invoke());
        enlargePinned.onClick.AddListener(() => EnlargePinned?.Invoke());
        previousOutfit.onClick.AddListener(() => PreviousOutfit?.Invoke());
        nextOutfit.onClick.AddListener(() => NextOutfit?.Invoke());
        wear.onClick.AddListener(() => Wear?.Invoke());
        back.onClick.AddListener(() => Back?.Invoke());
    }

    public void Open()
    {
        Wire();
        shownIndex = shownOutfit = -2;
        shownCount = shownOutfits = shownRound = shownDoor = -1;
        shownItems = shownLanguage = null;
        ShowNotice(null);
    }

    public void ShowPhoto(Texture saved, int index, int count)
    {
        if (photo.texture != saved) photo.texture = saved;
        bool any = count > 0 && saved != null;
        ScreenView.Show(photo.gameObject, any);
        ScreenView.Show(noPhotos, !any);
        ScreenView.Enable(enlarge, any);
        ScreenView.Enable(previousPhoto, index > 0);
        ScreenView.Enable(nextPhoto, index < count - 1);
        ScreenView.Enable(pin, any);
        ScreenView.Show(photoControls, any);
        if (index == shownIndex && count == shownCount) return;
        shownIndex = index; shownCount = count;
        if (count > 0) GameLanguage.Set(counter, "Photo " + (index + 1) + " of " + count);
    }

    public void ShowSlot(int index, Texture pinned, bool chosen) => slots[index].Show(pinned, chosen);

    public void ShowDoor(bool open, bool canEnlargePinned)
    {
        ScreenView.Enable(enlargePinned, canEnlargePinned);
        int state = open ? 1 : 0;
        if (state == shownDoor) return;
        shownDoor = state;
        GameLanguage.Set(doorLabel, open ? "Close the door" : "Open the door");
    }

    public void ShowOutfit(int index, int count, int round, string items)
    {
        bool any = count > 0;
        ScreenView.Show(outfit, any);
        ScreenView.Show(noOutfits, !any);
        ScreenView.Enable(previousOutfit, any && index > 0);
        ScreenView.Enable(nextOutfit, any && index < count - 1);
        ScreenView.Enable(wear, any);
        if (!any || index == shownOutfit && count == shownOutfits && round == shownRound && items == shownItems && GameLanguage.Code == shownLanguage) return;
        shownOutfit = index; shownOutfits = count; shownRound = round; shownItems = items; shownLanguage = GameLanguage.Code;
        GameLanguage.Set(outfitTitle, "Outfit " + (index + 1) + " of " + count + " · round " + round);
        ScreenView.Literal(outfitItems, items);
    }

    public void ShowNotice(string text)
    {
        bool visible = !string.IsNullOrEmpty(text);
        ScreenView.Show(notice, visible);
        ScreenView.Show(help, !visible);
        if (visible) GameLanguage.Set(noticeText, text);
    }
}
