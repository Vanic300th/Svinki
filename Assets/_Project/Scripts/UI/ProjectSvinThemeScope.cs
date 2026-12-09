using UnityEngine;

[DisallowMultipleComponent]
public sealed class ProjectSvinThemeScope : MonoBehaviour
{
    [Tooltip("Every themed element below takes its colours and fonts from this theme. Leave empty to keep the theme set on each element.")]
    public ProjectSvinTheme theme;
    [Tooltip("While an open scene sets its own look, such as Grandpa's house, everything below wears that look instead.")]
    public bool followSceneTheme;

    public ProjectSvinTheme Theme => followSceneTheme && ProjectSvinSceneTheme.Current != null ? ProjectSvinSceneTheme.Current : theme;

    private void OnValidate()
    {
        foreach (var element in GetComponentsInChildren<ProjectSvinElement>(true)) element.Rescope();
    }
}
