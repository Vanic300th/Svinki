using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ProjectSvinThemeVariant : MonoBehaviour
{
    [Serializable]
    public struct TextLook
    {
        [Tooltip("Label restyled while this theme is worn here.")] public TMP_Text label;
        [Tooltip("Colour of the label, taken from the theme.")] public ProjectSvinRole role;
        [Tooltip("Typeface of the label, taken from the theme.")] public ProjectSvinFontRole font;
        [Tooltip("Largest size of the text. Zero keeps the size as it is.")] public float size;
        public FontStyles style;
        public TextAlignmentOptions alignment;
        [Tooltip("Extra space between letters.")] public float spacing;
        [Tooltip("Space kept clear inside the label's box: left, top, right, bottom.")] public Vector4 margin;
        [Tooltip("Height of the label's line in its layout group. Zero leaves the height to the text.")] public float lineHeight;
    }

    [Serializable]
    public struct Look
    {
        [Tooltip("Theme that wears these parts.")] public ProjectSvinTheme theme;
        [Tooltip("Shown only while this theme is worn here.")] public GameObject[] parts;
        [Tooltip("Turn of this object while this theme is worn here, in degrees.")] public float tilt;
        [Tooltip("Size of this object while this theme is worn here. Zero means its usual size.")] public float scale;
        [Tooltip("Shift of this object from its usual place while this theme is worn here.")] public Vector2 shift;
        [Tooltip("Space inside this object's layout group while this theme is worn here: left, right, top, bottom. Used only when some look sets it.")] public Vector4 padding;
        [Tooltip("Space between the parts of this object's layout group while this theme is worn here. Used only when some look sets it.")] public float gap;
        [Tooltip("Height of this object in its parent's layout group while this theme is worn here. Used only when some look sets it.")] public float height;
        [Tooltip("Labels that change their typeface, size and colour with this theme.")] public TextLook[] texts;
    }

    [SerializeField, Tooltip("Parts that belong to one look. Parts of the other looks are hidden. The first look is worn when no look matches the theme.")]
    private Look[] looks = new Look[0];

    private ProjectSvinThemeScope scope;
    private ProjectSvinTheme shown;
    private bool resolved;
    private Vector3 home;
    private bool homed;

    private void OnEnable()
    {
        scope = GetComponentInParent<ProjectSvinThemeScope>(true);
        resolved = false;
        Refresh();
    }

    private void OnTransformParentChanged()
    {
        scope = GetComponentInParent<ProjectSvinThemeScope>(true);
        resolved = false;
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        var current = scope != null ? scope.Theme : null;
        if (resolved && current == shown) return;
        resolved = true;
        shown = current;
        if (looks.Length == 0) return;
        int worn = Array.FindIndex(looks, look => look.theme == current);
        if (worn < 0) worn = 0;
        for (int i = 0; i < looks.Length; i++)
            foreach (var part in looks[i].parts ?? new GameObject[0])
                if (part != null && part.activeSelf != (i == worn)) part.SetActive(i == worn);
        var chosen = looks[worn];
        if (Array.Exists(looks, look => look.shift != Vector2.zero))
        {
            if (!homed)
            {
                home = transform.localPosition;
                homed = true;
            }
            transform.localPosition = home + (Vector3)chosen.shift;
        }
        if (Array.Exists(looks, look => look.tilt != 0)) transform.localEulerAngles = new Vector3(0, 0, chosen.tilt);
        if (Array.Exists(looks, look => look.scale > 0))
        {
            float size = chosen.scale > 0 ? chosen.scale : 1;
            transform.localScale = new Vector3(size, size, 1);
        }
        if (Array.Exists(looks, look => look.padding != Vector4.zero) && TryGetComponent(out LayoutGroup group))
            group.padding = new RectOffset((int)chosen.padding.x, (int)chosen.padding.y, (int)chosen.padding.z, (int)chosen.padding.w);
        if (Array.Exists(looks, look => look.gap != 0) && TryGetComponent(out HorizontalOrVerticalLayoutGroup row))
            row.spacing = chosen.gap;
        if (Array.Exists(looks, look => look.height > 0) && chosen.height > 0 && TryGetComponent(out LayoutElement box))
            box.minHeight = box.preferredHeight = chosen.height;
        if (chosen.texts != null) foreach (var text in chosen.texts) Wear(text);
    }

    private static void Wear(TextLook text)
    {
        if (text.label == null) return;
        if (text.label.TryGetComponent(out ProjectSvinElement element))
        {
            element.role = text.role;
            element.fontRole = text.font;
            element.Apply();
        }
        text.label.fontStyle = text.style;
        text.label.alignment = text.alignment;
        text.label.characterSpacing = text.spacing;
        text.label.margin = text.margin;
        if (text.lineHeight > 0 && text.label.TryGetComponent(out LayoutElement line)) line.minHeight = line.preferredHeight = text.lineHeight;
        if (text.size <= 0) return;
        text.label.fontSizeMax = text.size;
        text.label.fontSize = text.size;
    }
}
