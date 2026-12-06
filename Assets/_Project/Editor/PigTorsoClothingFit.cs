using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static partial class PigClothingFit
{
    private readonly struct FabricVertex
    {
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        public readonly BoneWeight Weight;
        public readonly Vector3 Openings;
        public readonly Vector3 Compress;
        public readonly Vector3 Rebound;

        public FabricVertex(Vector3 point, Vector3 normal, BoneWeight weight, Vector3 openings,
            Vector3 compress, Vector3 rebound)
        {
            Point = point;
            Normal = normal;
            Weight = weight;
            Openings = openings;
            Compress = compress;
            Rebound = rebound;
        }

        public FabricVertex Interpolate(FabricVertex other, float t) =>
            new FabricVertex(Vector3.Lerp(Point, other.Point, t), Vector3.Lerp(Normal, other.Normal, t),
                Blend(Weight, other.Weight, default, new Vector3(1f - t, t, 0f)),
                Vector3.Lerp(Openings, other.Openings, t), Vector3.Lerp(Compress, other.Compress, t),
                Vector3.Lerp(Rebound, other.Rebound, t));
    }

    // Fit a continuous cloth panel using the skin's actual shoulder and sleeve junctions.
    // The neckline, cuffs and hem are the only openings cut into the panel.
    private static void BuildTorsoShell(Mesh mesh, Matrix4x4 toRoot, Material[] materials, string style,
        Transform[] bones, Vector3[] body, Vector3[] normals, BoneWeight[] bodyWeights,
        Transform[] bodyBones, int[] triangles, Mesh bodyMesh, Matrix4x4 bodyToPig)
    {
        bool shortSleeves = style.StartsWith("shirt", StringComparison.OrdinalIgnoreCase);
        bool foldedCollar = style.Equals("shirt1_worn", StringComparison.OrdinalIgnoreCase);
        bool hood = style.StartsWith("hoodie", StringComparison.OrdinalIgnoreCase);
        int fabric = Enumerable.Range(0, mesh.subMeshCount)
            .OrderByDescending(i => mesh.GetIndexCount(i))
            .FirstOrDefault(i => i < materials.Length && materials[i] != null &&
                !materials[i].name.Contains("obvodka") && !materials[i].name.EndsWith("_band", StringComparison.Ordinal) &&
                !materials[i].name.EndsWith("_Hood", StringComparison.Ordinal) &&
                !materials[i].name.EndsWith("_komirok", StringComparison.Ordinal));
        int trim = Enumerable.Range(0, mesh.subMeshCount)
            .Where(i => i != fabric && i < materials.Length && materials[i] != null &&
                (materials[i].name.EndsWith("_band", StringComparison.Ordinal) ||
                 materials[i].name.EndsWith("_Hood", StringComparison.Ordinal) ||
                 materials[i].name.EndsWith("_komirok", StringComparison.Ordinal)))
            .DefaultIfEmpty(fabric).First();
        int[] remap = bodyBones.Select(b => Array.FindIndex(bones, g => g.name == b.name)).ToArray();
        if (remap.Any(i => i < 0))
            throw new InvalidOperationException("The garment is missing a pig rig bone.");
        var points = new List<Vector3>(4200);
        var weights = new List<BoneWeight>(4200);
        var uv = new List<Vector2>(4200);
        var compression = new List<Vector3>(4200);
        var rebound = new List<Vector3>(4200);
        var indices = Enumerable.Range(0, mesh.subMeshCount).Select(_ => new List<int>()).ToArray();
        Matrix4x4 toSkin = toRoot.inverse;
        bool inverted = toRoot.determinant < 0f;
        var shared = new Dictionary<(Vector3Int, Vector2Int), int>();
        var inputs = new FabricVertex[body.Length];
        const string Compress = "Run_Belly_Compress";
        const string Rebound = "Run_Belly_Rebound";
        var compressDelta = new Vector3[body.Length];
        var reboundDelta = new Vector3[body.Length];
        bodyMesh.GetBlendShapeFrameVertices(bodyMesh.GetBlendShapeIndex(Compress), 0, compressDelta, null, null);
        bodyMesh.GetBlendShapeFrameVertices(bodyMesh.GetBlendShapeIndex(Rebound), 0, reboundDelta, null, null);
        for (int i = 0; i < body.Length; i++)
        {
            Vector3 p = body[i];
            float side = Mathf.Abs(p.x);
            float arm = ArmShare(bodyWeights[i], bodyBones);
            float front = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.10f, .43f, p.z));
            float nearShoulder = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.24f, .53f, side));
            float neck = Mathf.Lerp(1.186f - front * .045f, 1.241f, nearShoulder);
            float hem = (shortSleeves ? .461f : .413f) + .051f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.39f, .67f, side));
            float sleeveAxis = side + .19f * (p.z - .10f) - .16f * (p.y - 1.03f);
            float cuff = (shortSleeves ? .642f : .764f) - sleeveAxis + .28f * (1f - Mathf.Clamp01(arm * 1.28f));
            inputs[i] = new FabricVertex(p, normals[i], bodyWeights[i], new Vector3(p.y - hem, neck - p.y, cuff),
                compressDelta[i], reboundDelta[i]);
        }

        var panel = new List<FabricVertex>(12);
        var cut = new List<FabricVertex>(12);
        var band = new List<FabricVertex>(12);
        float[] bands = { .024f, foldedCollar ? .046f : hood ? .050f : .029f, shortSleeves ? .024f : .044f };

        for (int i = 0; i < triangles.Length; i += 3)
        {
            panel.Clear();
            panel.Add(inputs[triangles[i]]);
            panel.Add(inputs[triangles[i + 1]]);
            panel.Add(inputs[triangles[i + 2]]);
            for (int edge = 0; edge < 3 && panel.Count >= 3; edge++)
            {
                ClipFabric(panel, cut, edge, 0f, true);
                (panel, cut) = (cut, panel);
            }
            if (panel.Count < 3) continue;

            if (trim != fabric)
            {
                for (int edge = 0; edge < 3 && panel.Count >= 3; edge++)
                {
                    ClipFabric(panel, band, edge, bands[edge], false);
                    AddPanel(band, trim);
                    ClipFabric(panel, cut, edge, bands[edge], true);
                    (panel, cut) = (cut, panel);
                }
            }
            AddPanel(panel, fabric);
        }

        if (indices[fabric].Count == 0)
            throw new InvalidOperationException("The pig's torso did not produce a wearable cloth panel.");
        var bindposes = mesh.bindposes;
        mesh.Clear(false);
        mesh.SetVertices(points);
        mesh.SetUVs(0, uv);
        mesh.boneWeights = weights.ToArray();
        mesh.bindposes = bindposes;
        mesh.subMeshCount = indices.Length;
        for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i, false);
        mesh.RecalculateNormals();
        SmoothFabricUvSeam(mesh);
        mesh.RecalculateTangents();
        mesh.AddBlendShapeFrame(Compress, 100f, compression.ToArray(), null, null);
        mesh.AddBlendShapeFrame(Rebound, 100f, rebound.ToArray(), null, null);

        void AddPanel(List<FabricVertex> piece, int material)
        {
            if (piece.Count < 3) return;
            var scale = materials[material].mainTextureScale;
            if (Mathf.Abs(scale.x) < .001f) scale.x = 1f;
            if (Mathf.Abs(scale.y) < .001f) scale.y = 1f;
            float lo = 1f, hi = 0f;
            for (int i = 0; i < piece.Count; i++)
            {
                float u = FabricU(piece[i].Point);
                lo = Mathf.Min(lo, u);
                hi = Mathf.Max(hi, u);
            }
            bool crossesUvSeam = hi - lo > .5f;
            int first = AddVertex(piece[0], scale, crossesUvSeam);
            int previous = AddVertex(piece[1], scale, crossesUvSeam);
            var output = indices[material];
            for (int i = 2; i < piece.Count; i++)
            {
                int next = AddVertex(piece[i], scale, crossesUvSeam);
                if (first != previous && previous != next && next != first)
                {
                    output.Add(first);
                    output.Add(inverted ? next : previous);
                    output.Add(inverted ? previous : next);
                }
                previous = next;
            }
        }

        int AddVertex(FabricVertex vertex, Vector2 scale, bool crossesUvSeam)
        {
            Vector3 p = vertex.Point;
            float side = Mathf.Abs(p.x);
            float shoulder = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, .72f, side)) *
                             Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.74f, .92f, p.y));
            float hem = Mathf.Exp(-Mathf.Pow((vertex.Openings.x - .015f) / .019f, 2f));
            float neck = Mathf.Exp(-Mathf.Pow((vertex.Openings.y - .014f) / .029f, 2f));
            float cuff = Mathf.Exp(-Mathf.Pow((vertex.Openings.z - .015f) / .029f, 2f));
            float angle = Mathf.Atan2(p.x, p.z - .045f);
            float drape = (.008f * Mathf.Cos(7f * angle + p.y * 8f) + .005f * Mathf.Sin(13f * angle - p.y * 9f)) *
                          Mathf.Exp(-Mathf.Pow((vertex.Openings.x - .12f) / .19f, 2f));
            float collar = neck * (hood ? .032f : foldedCollar ? .029f : .017f);
            float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.05f, -.34f, p.z));
            float hoodFold = hood ? .056f * back * Mathf.Exp(-Mathf.Pow((p.y - 1.055f) / .102f, 2f)) : 0f;
            float shirtFold = foldedCollar ? .027f * neck * (1f - back) *
                Mathf.Exp(-Mathf.Pow((side - .173f) / .087f, 2f)) : 0f;
            float offset = Mathf.Lerp(shortSleeves ? .061f : .071f, shortSleeves ? .031f : .041f, shoulder)
                           + drape + .008f * hem + .009f * cuff + collar + hoodFold + shirtFold;
            Vector3 position = toSkin.MultiplyPoint3x4(p + vertex.Normal.normalized * offset);
            float u = FabricU(p);
            if (crossesUvSeam && u < .5f) u += 1f;
            u += Mathf.Sign(p.x) * .23f * shoulder * Mathf.Max(0f, side - .51f);
            float v = .13f + p.y * (shortSleeves ? 1.09f : 1.04f) + .48f * Mathf.Max(0f, side - .58f);
            var coordinate = new Vector2((u * 2f - .51f) / scale.x, v / scale.y);
            var key = (Vector3Int.RoundToInt(position * 100000f),
                new Vector2Int(Mathf.RoundToInt(coordinate.x * 10000f), Mathf.RoundToInt(coordinate.y * 10000f)));
            if (shared.TryGetValue(key, out int index)) return index;
            index = points.Count;
            shared.Add(key, index);
            points.Add(position);
            uv.Add(coordinate);
            compression.Add(toSkin.MultiplyVector(bodyToPig.MultiplyVector(vertex.Compress)));
            rebound.Add(toSkin.MultiplyVector(bodyToPig.MultiplyVector(vertex.Rebound)));
            var w = vertex.Weight;
            w.boneIndex0 = remap[w.boneIndex0];
            w.boneIndex1 = remap[w.boneIndex1];
            w.boneIndex2 = remap[w.boneIndex2];
            w.boneIndex3 = remap[w.boneIndex3];
            weights.Add(w);
            return index;
        }
    }

    private static float FabricU(Vector3 p) => .5f + Mathf.Atan2(p.x, p.z - .045f) / (2f * Mathf.PI);

    private static void ClipFabric(List<FabricVertex> from, List<FabricVertex> to, int edge, float level, bool inside)
    {
        to.Clear();
        if (from.Count == 0) return;
        var previous = from[from.Count - 1];
        float last = previous.Openings[edge] - level;
        foreach (var vertex in from)
        {
            float distance = vertex.Openings[edge] - level;
            if ((distance < 0f) != (last < 0f))
                to.Add(previous.Interpolate(vertex, last / (last - distance)));
            if ((distance >= 0f) == inside) to.Add(vertex);
            previous = vertex;
            last = distance;
        }
    }

    private static void SmoothFabricUvSeam(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        var groups = new Dictionary<Vector3Int, Vector3>();
        var keys = new Vector3Int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            var key = keys[i] = Vector3Int.RoundToInt(vertices[i] * 80000f);
            groups.TryGetValue(key, out Vector3 sum);
            groups[key] = sum + normals[i];
        }
        for (int i = 0; i < normals.Length; i++)
            normals[i] = groups[keys[i]].normalized;
        mesh.normals = normals;
    }
}
