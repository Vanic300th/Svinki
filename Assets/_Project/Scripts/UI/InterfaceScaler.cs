using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class InterfaceScaler : MonoBehaviour
{
    private const float ScanSeconds = .2f;
    private readonly Dictionary<CanvasScaler, Vector2> designed = new Dictionary<CanvasScaler, Vector2>();
    private readonly List<CanvasScaler> gone = new List<CanvasScaler>();
    private float nextScan, applied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var host = new GameObject("Interface Scaler");
        DontDestroyOnLoad(host);
        host.AddComponent<InterfaceScaler>();
    }

    private void Update()
    {
        float scale = HudDisplaySettings.InterfaceScale;
        if (Time.unscaledTime < nextScan && scale == applied) return;
        nextScan = Time.unscaledTime + ScanSeconds;
        applied = scale;
        foreach (CanvasScaler scaler in FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize || scaler.GetComponentInParent<SessionMenu>(true) != null) continue;
            if (!designed.TryGetValue(scaler, out Vector2 size)) designed[scaler] = size = scaler.referenceResolution;
            Vector2 wanted = size / scale;
            if (scaler.referenceResolution != wanted) scaler.referenceResolution = wanted;
        }
        gone.Clear();
        foreach (CanvasScaler scaler in designed.Keys)
            if (scaler == null) gone.Add(scaler);
        foreach (CanvasScaler scaler in gone) designed.Remove(scaler);
    }
}
