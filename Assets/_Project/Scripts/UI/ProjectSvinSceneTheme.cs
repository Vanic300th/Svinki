using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ProjectSvinSceneTheme : MonoBehaviour
{
    [SerializeField, Tooltip("Look worn by the shared session screens that follow the scene theme while this object is in an open scene.")]
    private ProjectSvinTheme theme;

    private static readonly List<ProjectSvinSceneTheme> open = new List<ProjectSvinSceneTheme>();

    public static ProjectSvinTheme Current => open.Count > 0 ? open[open.Count - 1].theme : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => open.Clear();

    private void OnEnable()
    {
        if (!open.Contains(this)) open.Add(this);
    }

    private void OnDisable() => open.Remove(this);
}
