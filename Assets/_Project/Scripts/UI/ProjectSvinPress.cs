using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent, RequireComponent(typeof(Selectable))]
public sealed class ProjectSvinPress : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField, Tooltip("The part that moves: the face of the button with its icon and text. The lower edge stays in place.")] private RectTransform face;
    [SerializeField, Tooltip("How far the face rises under the pointer.")] private float hoverLift = 2f;
    [SerializeField, Tooltip("How far the face sinks while pressed.")] private float pressDrop = 3f;
    [SerializeField, Range(.03f, .4f)] private float seconds = .09f;
    [SerializeField, Tooltip("Fades while the button cannot be pressed.")] private CanvasGroup dimmed;
    [SerializeField, Range(0, 1)] private float disabledOpacity = .45f;

    private Selectable control;
    private Vector2 rest;
    private bool rested, hovered, held;
    private float offset;

    private void Awake() => control = GetComponent<Selectable>();

    private void OnEnable()
    {
        if (face == null) return;
        if (!rested) { rest = face.anchoredPosition; rested = true; }
        hovered = held = false;
        offset = 0;
        face.anchoredPosition = rest;
    }

    private void OnDisable()
    {
        if (face != null && rested) face.anchoredPosition = rest;
    }

    public void OnPointerEnter(PointerEventData data) => hovered = true;
    public void OnPointerExit(PointerEventData data) { hovered = false; held = false; }
    public void OnPointerDown(PointerEventData data) => held = data.button == PointerEventData.InputButton.Left;
    public void OnPointerUp(PointerEventData data) => held = false;

    private void Update()
    {
        bool live = control.IsInteractable();
        if (dimmed != null)
        {
            float opacity = live ? 1 : disabledOpacity;
            if (!Mathf.Approximately(dimmed.alpha, opacity)) dimmed.alpha = opacity;
        }
        if (face == null) return;
        float target = !live ? 0 : held ? -pressDrop : hovered ? hoverLift : 0;
        if (Mathf.Approximately(offset, target)) return;
        float reach = Mathf.Max(hoverLift + pressDrop, .01f);
        offset = Mathf.MoveTowards(offset, target, reach * Time.unscaledDeltaTime / seconds);
        face.anchoredPosition = rest + Vector2.up * offset;
    }
}
