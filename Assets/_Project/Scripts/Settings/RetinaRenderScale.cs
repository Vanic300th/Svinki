#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Keep screen-space overlay UI at display resolution, and limit only the 3D render target.
internal sealed class RetinaRenderScale : MonoBehaviour
{
    private const int PixelBudget = 1600 * 1000;
    private UniversalRenderPipelineAsset pipeline;
    private float originalScale;
    private int width, height;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (Application.isBatchMode || FindAnyObjectByType<RetinaRenderScale>() != null) return;
        var owner = new GameObject(nameof(RetinaRenderScale));
        DontDestroyOnLoad(owner);
        owner.AddComponent<RetinaRenderScale>();
    }

    private void Update()
    {
        var current = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline != current)
        {
            Restore();
            pipeline = current;
            if (pipeline != null) originalScale = pipeline.renderScale;
        }

        int w = Screen.width, h = Screen.height;
        if (pipeline == null || w <= 0 || h <= 0 || (w == width && h == height)) return;
        width = w;
        height = h;
        float limit = Mathf.Sqrt(PixelBudget / ((float)w * h));
        pipeline.renderScale = Mathf.Min(originalScale, limit);
    }

    private void OnDisable() => Restore();

    private void Restore()
    {
        if (pipeline != null) pipeline.renderScale = originalScale;
        pipeline = null;
        width = height = 0;
    }
}
#endif
