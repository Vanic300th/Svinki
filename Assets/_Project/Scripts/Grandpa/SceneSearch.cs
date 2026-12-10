using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SceneSearch<T> where T : Component
{
    private readonly float interval;
    private T found;
    private float nextSearch;

    public SceneSearch(float interval = 1f) => this.interval = interval;

    public T Find(Scene scene)
    {
        if (found != null || Time.unscaledTime < nextSearch) return found;
        nextSearch = Time.unscaledTime + interval;
        foreach (T candidate in Object.FindObjectsByType<T>())
        {
            if (candidate.gameObject.scene != scene) continue;
            found = candidate;
            break;
        }
        return found;
    }
}
