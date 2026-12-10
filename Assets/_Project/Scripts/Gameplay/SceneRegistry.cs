using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SceneRegistry<T> where T : Component
{
    private static readonly List<T> instances = new List<T>();

    public static void Add(T instance)
    {
        if (!instances.Contains(instance)) instances.Add(instance);
    }

    public static void Remove(T instance) => instances.Remove(instance);

    public static void Clear() => instances.Clear();

    public static T ForScene(Scene scene)
    {
        foreach (T instance in instances)
            if (instance != null && instance.gameObject.scene == scene) return instance;
        return null;
    }
}
