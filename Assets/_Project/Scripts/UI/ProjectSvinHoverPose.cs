using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public sealed class ProjectSvinHoverPose : MonoBehaviour
{
    [SerializeField, Tooltip("The pose changes while the pointer is over this group or while the game holds it down.")] private ProjectSvinHoverGroup group;
    [Header("Timing")]
    [SerializeField, Min(0)] private float duration = .2f;
    [SerializeField, Tooltip("Seconds to wait before each change starts.")] private float delay;
    [SerializeField] private ProjectSvinEasing easing = ProjectSvinEasing.Named(ProjectSvinEase.Ease);
    [Header("Pose under the pointer")]
    [SerializeField, Tooltip("Offset of the position, in canvas units.")] private Vector2 offset;
    [SerializeField, Tooltip("Scale away from the pointer. Used only when it differs from the hover scale.")] private Vector2 restScale = Vector2.one;
    [SerializeField] private Vector2 hoverScale = Vector2.one;
    [SerializeField, Tooltip("Opacity of the CanvasGroup on this object away from the pointer. Used only when it differs from the hover opacity.")] private float restOpacity = 1;
    [SerializeField] private float hoverOpacity = 1;
    [SerializeField, Tooltip("Brightness (0–1) of the picture and of what lies behind it, so half-transparent frames look as in the design. Zero keeps opacity as it is.")] private Vector2 tone;
    [SerializeField, Tooltip("Themed texts and icons that take the hover colour.")] private Graphic[] tinted = new Graphic[0];
    [SerializeField] private ProjectSvinRole hoverRole = ProjectSvinRole.Text;

    private RectTransform rect;
    private CanvasGroup canvasGroup;
    private Vector2 restPosition;
    private bool rested, target, running;
    private float from, to, value, began, wait, span, shortening = 1, reversingStart;

    private void Awake() => Rest();

    private void Rest()
    {
        if (rested) return;
        rect = (RectTransform)transform;
        canvasGroup = GetComponent<CanvasGroup>();
        restPosition = rect.anchoredPosition;
        rested = true;
    }

    private void OnEnable()
    {
        Rest();
        target = Wanted;
        value = to = target ? 1 : 0;
        running = false;
        shortening = 1;
        Pose();
    }

    private void OnDisable()
    {
        if (!rested) return;
        value = 0;
        Pose();
    }

    private bool Wanted => group != null && group.Hovered;

    private void LateUpdate()
    {
        bool wanted = Wanted;
        if (wanted != target) Retarget(wanted);
        if (!running) return;
        float now = Time.unscaledTime;
        float local = now - began - wait;
        if (local < 0) value = from;
        else if (span <= 0 || local >= span) { value = to; running = false; }
        else value = Mathf.LerpUnclamped(from, to, easing.Evaluate(local / span));
        Pose();
    }

    private void Retarget(bool wanted)
    {
        float now = Time.unscaledTime;
        float end = wanted ? 1 : 0;
        if (running && Mathf.Approximately(end, reversingStart))
        {
            float local = now - began - wait;
            float output = local <= 0 || span <= 0 ? 0 : easing.Evaluate(Mathf.Clamp01(local / span));
            float factor = Mathf.Clamp01(Mathf.Abs(output * shortening + 1 - shortening));
            reversingStart = to;
            shortening = factor;
            span = duration * factor;
            wait = delay < 0 ? delay * factor : delay;
        }
        else
        {
            reversingStart = value;
            shortening = 1;
            span = duration;
            wait = delay;
        }
        target = wanted;
        from = value;
        to = end;
        began = now;
        running = true;
    }

    private void Pose()
    {
        if (offset != Vector2.zero) rect.anchoredPosition = restPosition + offset * value;
        if (restScale != hoverScale)
        {
            Vector2 size = Vector2.LerpUnclamped(restScale, hoverScale, value);
            rect.localScale = new Vector3(size.x, size.y, 1);
        }
        if (canvasGroup != null && !Mathf.Approximately(restOpacity, hoverOpacity))
            canvasGroup.alpha = ProjectSvinMotion.Compensate(Mathf.Clamp01(Mathf.LerpUnclamped(restOpacity, hoverOpacity, value)), tone);
        if (tinted.Length > 0) Tint();
    }

    private void Tint()
    {
        foreach (var graphic in tinted)
        {
            if (graphic == null || !graphic.TryGetComponent(out ProjectSvinElement element)) continue;
            var theme = element.ActiveTheme;
            if (theme == null) continue;
            Color rest = ProjectSvinElement.RoleColor(theme, element.role);
            Color hover = ProjectSvinElement.RoleColor(theme, hoverRole);
            rest.a *= element.opacity; hover.a *= element.opacity;
            graphic.color = Color.LerpUnclamped(rest, hover, Mathf.Clamp01(value));
        }
    }

}
