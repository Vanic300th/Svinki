using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class PigSkinCoordinates : AssetPostprocessor
{
    private static readonly Vector3 HeadCentre = new Vector3(0f, 1.45f, .05f);
    private const float HairTilt = 10f, HairGrowth = 1.02f;

    private void OnPostprocessModel(GameObject root)
    {
        if (assetPath != SvinkiAssetPaths.Characters + "/Pigs/Pig_Modular.fbx") return;
        foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = renderer.sharedMesh;
            Matrix4x4 toModel = root.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            if (IsScalpHair(renderer.transform)) TiltOntoFace(mesh, toModel);
            var coordinates = new List<Vector3>(mesh.vertexCount);
            foreach (Vector3 vertex in mesh.vertices) coordinates.Add(toModel.MultiplyPoint3x4(vertex));
            mesh.SetUVs(3, coordinates);
        }
    }

    private static bool IsScalpHair(Transform part)
    {
        for (Transform step = part; step != null; step = step.parent)
            if (step.name.StartsWith("Hair__", StringComparison.Ordinal)) return true;
        return false;
    }

    private static void TiltOntoFace(Mesh mesh, Matrix4x4 toModel)
    {
        Matrix4x4 tilt = Matrix4x4.Translate(HeadCentre) * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(HairTilt, 0f, 0f), Vector3.one * HairGrowth)
            * Matrix4x4.Translate(-HeadCentre);
        Matrix4x4 move = toModel.inverse * tilt * toModel;
        Vector3[] vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++) vertices[i] = move.MultiplyPoint3x4(vertices[i]);
        mesh.vertices = vertices;
        Vector3[] normals = mesh.normals;
        if (normals.Length == vertices.Length)
        {
            for (int i = 0; i < normals.Length; i++) normals[i] = move.MultiplyVector(normals[i]).normalized;
            mesh.normals = normals;
        }
        Vector4[] tangents = mesh.tangents;
        if (tangents.Length == vertices.Length)
        {
            for (int i = 0; i < tangents.Length; i++)
            {
                Vector3 turned = move.MultiplyVector(tangents[i]).normalized;
                tangents[i] = new Vector4(turned.x, turned.y, turned.z, tangents[i].w);
            }
            mesh.tangents = tangents;
        }
        mesh.RecalculateBounds();
    }
}
