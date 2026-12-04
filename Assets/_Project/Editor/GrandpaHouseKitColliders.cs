using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed class GrandpaHouseKitColliders : AssetPostprocessor
{
    public const string BoxPrefix = "COL_Box";
    public const string HullPrefix = "COL_Mesh";
    public const string HidePrefix = "HIDE_Box";
    public const string LeafSuffix = "_Leaf";
    public const string ClothMark = "_Cloth_";

    private const float NestedTurnTolerance = 0.5f;
    private const float SlantedLeafThickness = 0.3f;

    private static readonly Quaternion[] NestedTurns = { Quaternion.Euler(270f, 180f, 0f), Quaternion.Euler(90f, 0f, 0f) };
    private static readonly string[] BoxedLeaves = { "Fridge_Door_Main_Leaf", "Fridge_Door_Top_Leaf" };

    public override uint GetVersion() => 4;

    private void OnPostprocessModel(GameObject root)
    {
        if (!assetPath.StartsWith(GrandpaHouseKit.MeshFolder + "/")) return;
        Transform[] parts = root.GetComponentsInChildren<Transform>(true);
        foreach (Transform nested in parts.Where(part => part != root.transform && part.parent != root.transform))
        {
            if (!NestedTurns.Any(turn => Quaternion.Angle(nested.localRotation, turn) <= NestedTurnTolerance))
            {
                if (Quaternion.Angle(nested.localRotation, Quaternion.identity) > NestedTurnTolerance)
                    Debug.LogWarning("House kit: nested part " + nested.name + " in " + assetPath + " has an unexpected rotation.");
                continue;
            }
            nested.localPosition = nested.localRotation * nested.localPosition;
            nested.localRotation = Quaternion.identity;
        }
        foreach (Transform marker in parts.Where(part => part.name.StartsWith(BoxPrefix) || part.name.StartsWith(HullPrefix)))
        {
            Mesh mesh = Strip(marker);
            if (mesh == null) continue;
            if (marker.name.StartsWith(HullPrefix))
            {
                var hull = marker.gameObject.AddComponent<MeshCollider>();
                hull.sharedMesh = mesh;
                hull.convex = true;
                continue;
            }
            var box = marker.gameObject.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.size;
        }
        foreach (Transform marker in parts.Where(part => part.name.StartsWith(HidePrefix)))
        {
            Mesh mesh = Strip(marker);
            if (mesh == null) continue;
            marker.localPosition += marker.localRotation * Vector3.Scale(marker.localScale, mesh.bounds.center);
            marker.localScale = Vector3.Scale(marker.localScale, mesh.bounds.size);
        }
        foreach (Transform leaf in parts.Where(part => part.name.EndsWith(LeafSuffix)))
        {
            var filter = leaf.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;
            Bounds bounds = filter.sharedMesh.bounds;
            if (Mathf.Min(bounds.size.x, bounds.size.z) > SlantedLeafThickness && !BoxedLeaves.Contains(leaf.name))
            {
                var hull = leaf.gameObject.AddComponent<MeshCollider>();
                hull.sharedMesh = filter.sharedMesh;
                hull.convex = true;
                continue;
            }
            var box = leaf.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }
    }

    private static Mesh Strip(Transform marker)
    {
        var filter = marker.GetComponent<MeshFilter>();
        Mesh mesh = filter != null ? filter.sharedMesh : null;
        var renderer = marker.GetComponent<MeshRenderer>();
        if (renderer != null) Object.DestroyImmediate(renderer);
        if (filter != null) Object.DestroyImmediate(filter);
        return mesh;
    }
}
