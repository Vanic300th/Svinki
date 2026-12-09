using System;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class LockerSlotView : MonoBehaviour
{
    [SerializeField, Tooltip("Chooses this slot.")] private Button choose;
    [SerializeField, Tooltip("Lit look of the chosen slot.")] private ProjectSvinChoice look;
    [SerializeField, Tooltip("Photo pinned in this slot.")] private RawImage photo;
    [SerializeField, Tooltip("Shown while nothing is pinned here.")] private GameObject empty;
    [SerializeField, Tooltip("Takes the photo off this slot.")] private Button clear;

    public event Action Chosen;
    public event Action Cleared;

    private bool wired;

    private void Wire()
    {
        if (wired) return;
        wired = true;
        choose.onClick.AddListener(() => Chosen?.Invoke());
        clear.onClick.AddListener(() => Cleared?.Invoke());
    }

    private void Awake() => Wire();

    public void Show(Texture pinned, bool chosen)
    {
        Wire();
        if (photo.texture != pinned) photo.texture = pinned;
        ScreenView.Show(photo.gameObject, pinned != null);
        ScreenView.Show(empty, pinned == null);
        ScreenView.Show(clear.gameObject, pinned != null);
        if (look.Selected != chosen) look.Select(chosen);
    }
}
