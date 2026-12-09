using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class ProjectSvinHoverGroup : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private bool pointed, held;

    public bool Hovered => pointed || held;

    public void Hold(bool down) => held = down;

    public void OnPointerEnter(PointerEventData data) => pointed = true;
    public void OnPointerExit(PointerEventData data) => pointed = false;

    private void OnDisable()
    {
        pointed = false;
        held = false;
    }
}
