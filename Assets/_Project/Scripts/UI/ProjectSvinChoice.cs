using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ProjectSvinChoice : MonoBehaviour
{
    [SerializeField, Tooltip("Shown only while this choice is selected.")] private GameObject[] selectedParts;
    [SerializeField, Tooltip("Shown only while this choice is not selected.")] private GameObject[] idleParts;
    [SerializeField, Tooltip("Tick to see the selected look in the editor. The game sets it while playing.")] private bool selected;

    public bool Selected => selected;

    public void Select(bool value)
    {
        selected = value;
        Show();
    }

    public static void Mark(Selectable control, bool selected)
    {
        if (control.TryGetComponent(out ProjectSvinChoice choice)) choice.Select(selected);
        else if (control.targetGraphic != null) control.targetGraphic.color = ProjectSvinTheme.Current.Selection(selected);
    }

    private void Awake() => Show();

    private void Show()
    {
        foreach (GameObject part in selectedParts) if (part != null && part.activeSelf != selected) part.SetActive(selected);
        foreach (GameObject part in idleParts) if (part != null && part.activeSelf == selected) part.SetActive(!selected);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () => { if (this != null && selectedParts != null && idleParts != null) Show(); };
    }
#endif
}
