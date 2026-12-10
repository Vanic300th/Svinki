using System.Collections.Generic;
using UnityEngine;

public static class ClothingVisuals
{
    private static readonly Dictionary<Material, Material> plain = new Dictionary<Material, Material>();
    private static readonly Dictionary<Material, Material> targeted = new Dictionary<Material, Material>();
    public static Material Highlight(Material source)
    {
        if (source == null) return null;
        if (targeted.TryGetValue(source, out Material result) && result != null) return result;
        result = new Material(Plain(source)) { name = source.name + " (Targeted)" };
        result.EnableKeyword("_EMISSION");
        if (result.HasProperty("_EmissionColor")) result.SetColor("_EmissionColor", new Color(.35f,.52f,.58f));
        targeted[source] = result; return result;
    }
    public static Material Plain(Material source)
    {
        if (source == null) return null;
        if (plain.TryGetValue(source, out Material result) && result != null) return result;
        result = new Material(source) { name = source.name + " (Worn)" };
        result.DisableKeyword("_EMISSION");
        if (result.HasProperty("_EmissionColor")) result.SetColor("_EmissionColor", Color.black);
        if (result.HasProperty("_Cull")) result.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
        plain[source] = result;
        return result;
    }
    public static void Prepare(GameObject model, Material fabric, int layer)
    {
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (Light light in model.GetComponentsInChildren<Light>(true)) light.enabled = false;
        foreach (ParticleSystem particles in model.GetComponentsInChildren<ParticleSystem>(true))
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is ParticleSystemRenderer) { renderer.enabled = false; continue; }
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = Plain(fabric != null ? fabric : materials[i]);
            renderer.sharedMaterials = materials;
        }
    }
    public static GameObject Fabric(ClothingDefinition clothing, Transform holder)
    {
        GameObject fabric = Object.Instantiate(clothing.Model, holder);
        fabric.name = "Fabric";
        fabric.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(clothing.DisplayRotation));
        fabric.transform.localScale = Vector3.one;
        return fabric;
    }

    public static void Fit(ClothingDefinition clothing, Transform holder, GameObject fabric, Vector3 center, bool mirror)
    {
        Bounds bounds = LocalBounds(fabric, holder);
        float width = Mathf.Max(bounds.size.x, .001f);
        float height = Mathf.Max(bounds.size.y, .001f);
        float scale = Mathf.Min(clothing.DisplaySize.x / width, clothing.DisplaySize.y / height);
        holder.localScale = new Vector3(mirror ? -scale : scale, scale, scale);
        holder.localPosition = center - Vector3.Scale(bounds.center, holder.localScale);
    }

    private static Bounds LocalBounds(GameObject model, Transform reference)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
        Bounds bounds = new Bounds();
        bool first = true;
        foreach (Renderer renderer in renderers)
        {
            Bounds world = renderer.bounds;
            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
            for (int z = 0; z < 2; z++)
            {
                Vector3 point = reference.InverseTransformPoint(new Vector3(
                    x == 0 ? world.min.x : world.max.x,
                    y == 0 ? world.min.y : world.max.y,
                    z == 0 ? world.min.z : world.max.z));
                if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                else bounds.Encapsulate(point);
            }
        }
        return bounds;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        foreach (Material material in plain.Values) if (material != null) Object.Destroy(material);
        plain.Clear();
        foreach (Material material in targeted.Values) if (material != null) Object.Destroy(material);
        targeted.Clear();
    }
}
