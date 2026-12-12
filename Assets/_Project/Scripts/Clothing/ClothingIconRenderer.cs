using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class ClothingIconRenderer : MonoBehaviour
{
    private const int Layer = 31;
    [SerializeField] private Camera lens;

    public bool Render(ClothingDefinition clothing, RenderTexture target)
    {
        if (clothing == null || clothing.Model == null) return false;
        GameObject model = null;
        var meshes = new List<Mesh>();
        try
        {
            model = Instantiate(clothing.WornModel, transform);
            model.transform.SetLocalPositionAndRotation(Vector3.zero, clothing.PigRigged ? Quaternion.identity : Quaternion.Euler(clothing.DisplayRotation));
            foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            ClothingVisuals.Prepare(model, clothing.FabricMaterial, Layer);
            foreach (var skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!skinned.enabled || skinned.sharedMesh == null) continue;
                var mesh = new Mesh { name = "Inventory baked garment" }; skinned.BakeMesh(mesh); meshes.Add(mesh);
                var piece = new GameObject("Baked icon mesh", typeof(MeshFilter), typeof(MeshRenderer));
                piece.layer = Layer; piece.transform.SetParent(skinned.transform, false);
                piece.GetComponent<MeshFilter>().sharedMesh = mesh;
                piece.GetComponent<MeshRenderer>().sharedMaterials = skinned.sharedMaterials;
                skinned.enabled = false;
            }
            bool found = false; Bounds bounds = default;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled) continue;
                if (!found) { bounds = renderer.bounds; found = true; } else bounds.Encapsulate(renderer.bounds);
            }
            if (!found) return false;
            float extent = Mathf.Max(bounds.size.magnitude, .01f);
            model.transform.localScale /= extent;
            Vector3 center = transform.position + (bounds.center - transform.position) / extent;
            Vector3 size = bounds.size / extent;
            lens.aspect = (float)target.width / target.height;
            lens.orthographicSize = Mathf.Max(size.y, size.x / lens.aspect) * .62f + size.z * .04f;
            lens.transform.position = center + new Vector3(.15f, .08f, 3);
            lens.transform.LookAt(center); lens.targetTexture = target;
            if (GraphicsSettings.currentRenderPipeline == null) { lens.Render(); return true; }
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            if (!RenderPipeline.SupportsRenderRequest(lens, request)) return false;
            RenderPipeline.SubmitRenderRequest(lens, request); return true;
        }
        finally
        {
            lens.targetTexture = null;
            if (model != null) { model.SetActive(false); Destroy(model); }
            foreach (var mesh in meshes) Destroy(mesh);
        }
    }
}
