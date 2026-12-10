using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class PigClothingFit
{
    private const string Root = SvinkiAssetPaths.ClothingGenerated;
    private const string Meshes = Root + "/WearMeshes";
    private const string Models = Root + "/Wearables";
    private const float CellSize = .12f;

    public static string RebuildAll()
    {
        var definitions = ClothingLibraryImporter.ApprovedDefinitions().Where(c => c.PigRigged).ToArray();
        if (definitions.Length == 0) throw new InvalidOperationException("Create the approved clothing catalog first.");
        foreach (ClothingDefinition clothing in definitions)
        {
            Prepare(clothing, true);
            EditorUtility.SetDirty(clothing);
        }
        AssetDatabase.SaveAssets();
        return "Prepared fitted meshes for " + definitions.Length + " pig garments.";
    }

    public static void Prepare(ClothingDefinition clothing, bool force = false)
    {
        if (ClothingLibraryImporter.RebuildSuspended)
            throw new InvalidOperationException("Clothing import is suspended during asset migration.");
        if (clothing == null || clothing.Model == null) throw new ArgumentException("Clothing requires a source model.", nameof(clothing));
        string id = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(clothing.Model)).Substring(0, 8);
        string path = Models + "/" + clothing.Model.name + " " + id + ".prefab";
        var savedModel = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (savedModel != null && !force)
        {
            Assign(clothing, savedModel);
            return;
        }
        foreach (string folder in new[] { Meshes, Models })
            SvinkiAssetPaths.EnsureFolder(folder);
        var importer = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clothing.Model));
        if (!importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
        var pig = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Pigs/PigAvatar.prefab");
        Transform pigModel = pig.GetComponent<PigAppearance>().ModelRoot;
        var body = pig.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Body");
        bool rounded = body.sharedMesh.GetBlendShapeIndex("Run_Belly_Compress") >= 0;
        var targetBones = rounded
            ? pigModel.GetComponentsInChildren<Transform>(true).First(b => b.name == "Root")
                .GetComponentsInChildren<Transform>(true).ToDictionary(b => b.name, b => b, StringComparer.Ordinal)
            : null;
        Matrix4x4 bodyToPig = pigModel.worldToLocalMatrix * body.transform.localToWorldMatrix;
        Vector3[] bodyPoints = body.sharedMesh.vertices.Select(bodyToPig.MultiplyPoint3x4).ToArray();
        Vector3[] bodyNormals = body.sharedMesh.normals.Select(n => bodyToPig.MultiplyVector(n).normalized).ToArray();
        BoneWeight[] bodyWeights = body.sharedMesh.boneWeights;
        int[] triangles = body.sharedMesh.triangles;
        var contour = rounded && clothing.Slot == ClothingSlot.Legs
            ? new TorsoContour(bodyPoints, triangles, bodyWeights, body.bones)
            : null;
        var cells = new Dictionary<Vector3Int, List<int>>();
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Vector3Int min = Cell(Vector3.Min(bodyPoints[triangles[t]], Vector3.Min(bodyPoints[triangles[t + 1]], bodyPoints[triangles[t + 2]])));
            Vector3Int max = Cell(Vector3.Max(bodyPoints[triangles[t]], Vector3.Max(bodyPoints[triangles[t + 1]], bodyPoints[triangles[t + 2]])));
            for (int x = min.x; x <= max.x; x++)
                for (int y = min.y; y <= max.y; y++)
                    for (int z = min.z; z <= max.z; z++)
                    {
                        var cell = new Vector3Int(x, y, z);
                        if (!cells.TryGetValue(cell, out var list)) cells[cell] = list = new List<int>();
                        list.Add(t);
                    }
        }
        var model = UnityEngine.Object.Instantiate(clothing.Model);
        try
        {
            model.name = clothing.Model.name + " fitted";
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.transform.localScale = Vector3.one;
            int part = 0;
            foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = UnityEngine.Object.Instantiate(skin.sharedMesh);
                mesh.name = clothing.Model.name + " fitted skin";
                bool soft = clothing.Slot == ClothingSlot.Torso || clothing.Slot == ClothingSlot.Legs;
                Matrix4x4 toRoot = model.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                if (rounded) FitRoundRestPose(clothing.Slot, mesh, skin.bones, pigModel, targetBones, toRoot);
                if (rounded && clothing.Slot == ClothingSlot.Legs)
                    BuildTailoredTrousers(mesh, toRoot, contour, skin.bones, skin.sharedMaterials, clothing.Model.name);
                else if (rounded && clothing.Slot == ClothingSlot.Torso)
                    BuildTorsoShell(mesh, toRoot, skin.sharedMaterials, clothing.Model.name, skin.bones,
                        bodyPoints, bodyNormals, bodyWeights, body.bones, triangles, body.sharedMesh, bodyToPig);
                else if (soft)
                {
                    if (clothing.Slot == ClothingSlot.Torso) Subdivide(mesh);
                    var vertices = mesh.vertices;
                    var weights = mesh.boneWeights;
                    var indices = skin.bones.Select((b, i) => (b.name, i)).ToDictionary(p => p.name, p => p.i);
                    int[] boneMap = body.bones.Select(b => indices.TryGetValue(b.name, out int index) ? index : -1).ToArray();
                    float gap = clothing.Slot == ClothingSlot.Torso ? .07f : .035f;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        Vector3 point = toRoot.MultiplyPoint3x4(vertices[i]);
                        int nearest = Nearest(point, bodyPoints, triangles, cells, out Vector3 closest, out Vector3 bary);
                        if (nearest < 0) continue;
                        Vector3 normal = (bodyNormals[triangles[nearest]] * bary.x
                            + bodyNormals[triangles[nearest + 1]] * bary.y
                            + bodyNormals[triangles[nearest + 2]] * bary.z).normalized;
                        float distance = Vector3.Dot(point - closest, normal);
                        if (distance < gap)
                            vertices[i] += toRoot.inverse.MultiplyVector(normal * Mathf.Min(.115f, gap - distance));
                        BoneWeight w = Blend(bodyWeights[triangles[nearest]], bodyWeights[triangles[nearest + 1]], bodyWeights[triangles[nearest + 2]], bary);
                        w.boneIndex0 = boneMap[w.boneIndex0];
                        w.boneIndex1 = boneMap[w.boneIndex1];
                        w.boneIndex2 = boneMap[w.boneIndex2];
                        w.boneIndex3 = boneMap[w.boneIndex3];
                        weights[i] = w;
                    }
                    if (clothing.Slot == ClothingSlot.Legs)
                    {
                        int hips = indices["Hips"];
                        for (int i = 0; i < weights.Length; i++)
                        {
                            BoneWeight w = weights[i];
                            int Keep(int index) => skin.bones[index].name.Contains("Arm")
                                || skin.bones[index].name.Contains("Forearm")
                                || skin.bones[index].name.Contains("Hand")
                                ? hips
                                : index;
                            w.boneIndex0 = Keep(w.boneIndex0);
                            w.boneIndex1 = Keep(w.boneIndex1);
                            w.boneIndex2 = Keep(w.boneIndex2);
                            w.boneIndex3 = Keep(w.boneIndex3);
                            weights[i] = w;
                        }
                    }
                    mesh.vertices = vertices;
                    mesh.boneWeights = weights;
                    mesh.RecalculateNormals();
                    mesh.RecalculateTangents();
                }
                for (int i = 0; i < mesh.subMeshCount && i < skin.sharedMaterials.Length; i++)
                    if (skin.sharedMaterials[i] != null && (skin.sharedMaterials[i].name.Contains("obvodka")
                        || clothing.Slot == ClothingSlot.Legs && skin.sharedMaterials[i].name.EndsWith("_Light", StringComparison.Ordinal)))
                        mesh.SetTriangles(Array.Empty<int>(), i);
                mesh.RecalculateBounds();
                string meshPath = Meshes + "/" + clothing.Model.name + " " + id + " " + part++ + ".asset";
                mesh.name = System.IO.Path.GetFileNameWithoutExtension(meshPath);
                var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (savedMesh == null)
                {
                    AssetDatabase.CreateAsset(mesh, meshPath);
                    savedMesh = mesh;
                }
                else
                {
                    CopyMesh(mesh, savedMesh);
                    UnityEngine.Object.DestroyImmediate(mesh);
                    EditorUtility.SetDirty(savedMesh);
                }
                skin.sharedMesh = savedMesh;
                skin.updateWhenOffscreen = true;
            }
            savedModel = PrefabUtility.SaveAsPrefabAsset(model, path);
            Assign(clothing, savedModel);
        }
        finally { UnityEngine.Object.DestroyImmediate(model); }
    }

    private static BoneWeight RemapGarmentWeight(BoneWeight weight, int[] boneMap)
    {
        weight.boneIndex0 = Map(weight.boneIndex0, weight.weight0);
        weight.boneIndex1 = Map(weight.boneIndex1, weight.weight1);
        weight.boneIndex2 = Map(weight.boneIndex2, weight.weight2);
        weight.boneIndex3 = Map(weight.boneIndex3, weight.weight3);
        return weight;

        int Map(int index, float amount)
        {
            if (amount <= 0f) return 0;
            int mapped = boneMap[index];
            if (mapped < 0) throw new InvalidOperationException("A garment vertex uses a missing pig rig bone.");
            return mapped;
        }
    }

    private static void BuildTailoredTrousers(Mesh mesh, Matrix4x4 toRoot, TorsoContour contour,
        Transform[] bones, Material[] materials, string styleName)
    {
        const int steps = 48, bridgeSteps = 8;
        var points = new List<Vector3>(640);
        var uv = new List<Vector2>(640);
        var weights = new List<BoneWeight>(640);
        var faces = new List<int>(3600);
        Matrix4x4 toSkin = toRoot.inverse;
        int hips = Array.FindIndex(bones, b => b.name == "Hips");
        int fabric = Enumerable.Range(0, mesh.subMeshCount)
            .Where(i => i < materials.Length && materials[i] != null
                && !materials[i].name.Contains("obvodka") && !materials[i].name.EndsWith("_Light", StringComparison.Ordinal))
            .OrderByDescending(i => mesh.GetIndexCount(i)).DefaultIfEmpty(0).First();
        if (hips < 0) throw new InvalidOperationException("The tailored trousers require the pig's hips.");

        int style = styleName.Aggregate(0, (value, c) => (value * 17 + c) % 29);
        float fullness = Mathf.Lerp(.0f, .026f, style / 28f);
        float waist = .699f + (style % 5 - 2) * .010f;
        float cuff = .092f + (style % 4) * .008f;
        float seat = .281f;
        var rings = new[] { waist, waist - .012f, waist - .033f, waist - .060f, .550f, .458f, .365f, seat };
        Vector3 WaistPoint(float y, float theta, int row)
        {
            float taper = row == 0 ? -.013f : row <= 2 ? .009f : 0f;
            float cloth = .045f + fullness + taper;
            return contour.FabricPoint(y, theta, cloth);
        }

        int Add(Vector3 p, int side, float legWeight = 0f)
        {
            int id = points.Count;
            points.Add(toSkin.MultiplyPoint3x4(p));
            uv.Add(new Vector2(.51f + p.x * .64f + .15f * Mathf.Min(0f, p.z), .14f + p.y * 1.10f));
            var w = new BoneWeight { boneIndex0 = hips, weight0 = 1f };
            if (side != 0 && legWeight > 0f)
            {
                string suffix = side > 0 ? "_L" : "_R";
                int thigh = Array.FindIndex(bones, b => b.name == "Thigh" + suffix);
                int shin = Array.FindIndex(bones, b => b.name == "Shin" + suffix);
                if (thigh >= 0 && shin >= 0)
                {
                    float shinBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.21f, .09f, p.y));
                    w.weight0 = 1f - legWeight;
                    w.boneIndex1 = thigh;
                    w.weight1 = legWeight * (1f - shinBlend);
                    w.boneIndex2 = shin;
                    w.weight2 = legWeight * shinBlend;
                }
            }
            weights.Add(w);
            return id;
        }

        void Bridge(int[] a, int[] b)
        {
            for (int i = 0; i < a.Length; i++)
            {
                int j = (i + 1) % a.Length;
                faces.Add(a[i]);
                faces.Add(b[i]);
                faces.Add(b[j]);
                faces.Add(a[i]);
                faces.Add(b[j]);
                faces.Add(a[j]);
            }
        }

        var restPoints = new List<Vector3>(640);
        int RestPoint(Vector3 p, int side = 0, float w = 0f)
        {
            restPoints.Add(p);
            return Add(p, side, w);
        }
        int[] previous = null;
        for (int row = 0; row < rings.Length; row++)
        {
            int[] current = Enumerable.Range(0, steps)
                .Select(i => RestPoint(WaistPoint(rings[row], i * 2f * Mathf.PI / steps, row))).ToArray();
            if (previous != null) Bridge(current, previous);
            previous = current;
        }

        int front = steps / 4, back = steps * 3 / 4;
        var seam = new List<int>();
        for (int j = 1; j < bridgeSteps; j++)
        {
            float t = (float)j / bridgeSteps;
            Vector3 p = Vector3.Lerp(restPoints[previous[front]], restPoints[previous[back]], t);
            p.x = 0f;
            p.y = .082f + (seat - .082f) * Mathf.Pow(Mathf.Abs(2f * t - 1f), 1.25f);
            seam.Add(RestPoint(p));
        }

        foreach (int side in new[] { -1, 1 })
        {
            int start = side > 0 ? back : front;
            int[] arc = Enumerable.Range(0, steps / 2 + 1).Select(i => previous[(start + i) % steps])
                .Concat(side > 0 ? seam : seam.AsEnumerable().Reverse()).ToArray();
            int[] upper = arc;
            for (int row = 0; row < 5; row++)
            {
                int[] next = new int[arc.Length];
                for (int i = 0; i < arc.Length; i++)
                {
                    Vector3 p = restPoints[arc[i]];
                    float centerX = side * .300f;
                    float a = Mathf.Atan2(p.z - .060f, p.x - centerX);
                    float y = row == 0 ? Mathf.Min(.211f, p.y - .012f)
                        : row == 1 ? Mathf.Min(.169f, p.y - .019f)
                        : row == 2 ? cuff + .024f
                        : row == 3 ? cuff + .010f
                        : cuff;
                    y = Mathf.Max(.064f, y);
                    float rx = row == 0 ? .179f + fullness : row == 1 ? .148f + fullness : .122f + fullness;
                    float rz = row == 0 ? .215f + fullness : row == 1 ? .185f + fullness : .153f + fullness;
                    if (row == 3)
                    {
                        rx += .008f;
                        rz += .007f;
                    }
                    var q = new Vector3(centerX + rx * Mathf.Cos(a), y, .064f + rz * Mathf.Sin(a));
                    if (row == 0)
                    {
                        q.x = Mathf.Lerp(p.x, q.x, .68f);
                        q.z = Mathf.Lerp(p.z, q.z, .68f);
                    }
                    next[i] = RestPoint(q, side, Mathf.Lerp(.30f, .93f, row / 4f));
                }
                Bridge(next, upper);
                upper = next;
            }
        }

        int subMeshes = mesh.subMeshCount;
        var binds = mesh.bindposes;
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetUVs(0, uv);
        mesh.boneWeights = weights.ToArray();
        mesh.bindposes = binds;
        mesh.subMeshCount = subMeshes;
        mesh.SetTriangles(faces, fabric);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
    }

    private static float ArmShare(BoneWeight w, Transform[] bones)
    {
        float IsArm(int index)
        {
            string name = bones[index].name;
            return name.Contains("Arm") || name.Contains("Forearm") || name.Contains("Hand") ? 1f : 0f;
        }
        return w.weight0 * IsArm(w.boneIndex0) + w.weight1 * IsArm(w.boneIndex1)
            + w.weight2 * IsArm(w.boneIndex2) + w.weight3 * IsArm(w.boneIndex3);
    }

    private sealed class TorsoContour
    {
        private const int Rows = 57, Directions = 72;
        private const float Bottom = .115f, Top = 1.24f, CenterZ = .045f;
        private readonly float[,] radius = new float[Rows, Directions];
        private readonly bool[] arm;

        public TorsoContour(Vector3[] points, int[] triangles, BoneWeight[] weights, Transform[] bones)
        {
            arm = bones.Select(b => b.name.Contains("Arm") || b.name.Contains("Forearm") || b.name.Contains("Hand")).ToArray();
            var directions = Enumerable.Range(0, Directions).Select(i =>
            {
                float a = i * 2f * Mathf.PI / Directions;
                return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }).ToArray();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                if (ArmShare(weights[a]) + ArmShare(weights[b]) + ArmShare(weights[c]) > 1.57f) continue;
                Vector3 p = points[a], q = points[b], r = points[c];
                int lo = Mathf.Max(0, Mathf.CeilToInt(Row(Mathf.Min(p.y, q.y, r.y))));
                int hi = Mathf.Min(Rows - 1, Mathf.FloorToInt(Row(Mathf.Max(p.y, q.y, r.y))));
                for (int row = lo; row <= hi; row++)
                {
                    float y = Mathf.Lerp(Bottom, Top, (float)row / (Rows - 1));
                    Vector2 start = default, end = default;
                    int hits = 0;
                    void Slice(Vector3 from, Vector3 to)
                    {
                        if ((from.y <= y) == (to.y <= y)) return;
                        Vector3 point = Vector3.LerpUnclamped(from, to, (y - from.y) / (to.y - from.y));
                        var section = new Vector2(point.x, point.z - CenterZ);
                        if (hits++ == 0) start = section;
                        else end = section;
                    }
                    Slice(p, q);
                    Slice(q, r);
                    Slice(r, p);
                    if (hits != 2) continue;
                    Vector2 edge = end - start;
                    for (int angle = 0; angle < Directions; angle++)
                    {
                        Vector2 d = directions[angle];
                        float cross = Cross(d, edge);
                        if (Mathf.Abs(cross) < .000001f) continue;
                        float part = Cross(start, d) / cross;
                        if (part < 0f || part > 1f) continue;
                        radius[row, angle] = Mathf.Max(radius[row, angle], Cross(start, edge) / cross);
                    }
                }
            }
        }

        public float Arm(int bone) => arm[bone] ? 1f : 0f;

        private float ArmShare(BoneWeight w) => w.weight0 * Arm(w.boneIndex0) + w.weight1 * Arm(w.boneIndex1)
            + w.weight2 * Arm(w.boneIndex2) + w.weight3 * Arm(w.boneIndex3);

        private static float Row(float y) => (y - Bottom) * (Rows - 1) / (Top - Bottom);
        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        public Vector3 FabricPoint(float y, float angle, float gap)
        {
            int row = Mathf.Clamp(Mathf.RoundToInt(Row(y)), 0, Rows - 1);
            int column = Mathf.RoundToInt(angle * Directions / (2f * Mathf.PI)) % Directions;
            float depth = radius[row, column] + gap;
            return new Vector3(Mathf.Cos(angle) * depth, y, CenterZ + Mathf.Sin(angle) * depth);
        }


    }

    private static void FitRoundRestPose(ClothingSlot slot, Mesh mesh, Transform[] sourceBones,
        Transform pigModel, Dictionary<string, Transform> targetBones, Matrix4x4 toRoot)
    {
        var sourceBind = mesh.bindposes;
        var sourceToRound = new Matrix4x4[sourceBind.Length];
        var targetBind = new Matrix4x4[sourceBind.Length];
        var trunk = new bool[sourceBind.Length];
        Matrix4x4 toSkin = toRoot.inverse;
        for (int i = 0; i < sourceBind.Length; i++)
        {
            string name = sourceBones[i].name;
            Matrix4x4 target = pigModel.worldToLocalMatrix * targetBones[name].localToWorldMatrix;
            sourceToRound[i] = target * sourceBind[i];
            targetBind[i] = target.inverse * toRoot;
            trunk[i] = name == "Spine" || name == "Hips" || name == "Root";
        }

        var points = mesh.vertices;
        var weights = mesh.boneWeights;
        for (int i = 0; i < points.Length; i++)
        {
            BoneWeight w = weights[i];
            Vector3 point = points[i];
            Vector3 fit = sourceToRound[w.boneIndex0].MultiplyPoint3x4(point) * w.weight0
                + sourceToRound[w.boneIndex1].MultiplyPoint3x4(point) * w.weight1
                + sourceToRound[w.boneIndex2].MultiplyPoint3x4(point) * w.weight2
                + sourceToRound[w.boneIndex3].MultiplyPoint3x4(point) * w.weight3;
            float central = (trunk[w.boneIndex0] ? w.weight0 : 0f) + (trunk[w.boneIndex1] ? w.weight1 : 0f)
                + (trunk[w.boneIndex2] ? w.weight2 : 0f) + (trunk[w.boneIndex3] ? w.weight3 : 0f);
            if (slot == ClothingSlot.Torso || slot == ClothingSlot.Legs)
            {
                var authored = toRoot.MultiplyPoint3x4(point);
                fit.y = Mathf.Lerp(fit.y, authored.y, slot == ClothingSlot.Legs ? .9f : central);
                if (slot == ClothingSlot.Torso)
                    fit.y -= .091f * central * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, .98f, authored.y)));
                fit.x *= 1f + .38f * central;
                fit.z *= 1f + (slot == ClothingSlot.Torso ? .60f : .40f) * central;
            }
            else if (slot == ClothingSlot.Head)
            {
                fit.x *= 1.29f;
                fit.z *= 1.31f;
            }
            else if (slot == ClothingSlot.Feet)
            {
                float anchor = fit.x >= 0f ? .300f : -.300f;
                fit.x = anchor + (fit.x - anchor) * 1.09f;
                fit.z = .064f + (fit.z - .064f) * 1.11f;
            }
            points[i] = toSkin.MultiplyPoint3x4(fit);
        }
        mesh.vertices = points;
        mesh.bindposes = targetBind;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
    }

    private static void Assign(ClothingDefinition clothing, GameObject model)
    {
        if (clothing.WornModel == model) return;
        var data = new SerializedObject(clothing);
        data.FindProperty("pigWornModel").objectReferenceValue = model;
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(clothing);
    }

    private static Vector3Int Cell(Vector3 p) => new Vector3Int(
        Mathf.FloorToInt(p.x / CellSize),
        Mathf.FloorToInt(p.y / CellSize),
        Mathf.FloorToInt(p.z / CellSize));

    private static void CopyMesh(Mesh source, Mesh target)
    {
        target.Clear(false);
        target.indexFormat = source.indexFormat;
        target.name = source.name;
        target.vertices = source.vertices;
        target.normals = source.normals;
        target.uv = source.uv;
        target.tangents = source.tangents;
        target.boneWeights = source.boneWeights;
        target.bindposes = source.bindposes;
        target.subMeshCount = source.subMeshCount;
        for (int i = 0; i < source.subMeshCount; i++) target.SetTriangles(source.GetTriangles(i), i);
        if (source.blendShapeCount > 0)
        {
            var positions = new Vector3[source.vertexCount];
            var normals = new Vector3[source.vertexCount];
            var tangents = new Vector3[source.vertexCount];
            for (int shape = 0; shape < source.blendShapeCount; shape++)
                for (int frame = 0; frame < source.GetBlendShapeFrameCount(shape); frame++)
                {
                    source.GetBlendShapeFrameVertices(shape, frame, positions, normals, tangents);
                    target.AddBlendShapeFrame(source.GetBlendShapeName(shape), source.GetBlendShapeFrameWeight(shape, frame),
                        positions, normals, tangents);
                }
        }
        target.bounds = source.bounds;
        target.UploadMeshData(false);
    }

    private static void Subdivide(Mesh mesh)
    {
        var points = mesh.vertices.ToList();
        var normals = mesh.normals.ToList();
        var uv = mesh.uv.ToList();
        var weights = mesh.boneWeights.ToList();
        var bindposes = mesh.bindposes;
        var edges = new Dictionary<ulong, int>();
        int Mid(int a, int b)
        {
            ulong key = ((ulong)(uint)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
            if (edges.TryGetValue(key, out int index)) return index;
            index = points.Count;
            edges.Add(key, index);
            points.Add((points[a] + points[b]) * .5f);
            normals.Add((normals[a] + normals[b]).normalized);
            uv.Add((uv[a] + uv[b]) * .5f);
            weights.Add(Blend(weights[a], weights[b], weights[a], new Vector3(.5f, .5f, 0)));
            return index;
        }
        var submeshes = new List<int[]>();
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            int[] source = mesh.GetTriangles(sub);
            var faces = new List<int>(source.Length * 4);
            for (int i = 0; i < source.Length; i += 3)
            {
                int a = source[i], b = source[i + 1], c = source[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                faces.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
            }
            submeshes.Add(faces.ToArray());
        }
        mesh.Clear();
        mesh.indexFormat = points.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.boneWeights = weights.ToArray();
        mesh.bindposes = bindposes;
        mesh.subMeshCount = submeshes.Count;
        for (int sub = 0; sub < submeshes.Count; sub++) mesh.SetTriangles(submeshes[sub], sub);
    }

    private static int Nearest(Vector3 point, Vector3[] points, int[] triangles, Dictionary<Vector3Int, List<int>> cells, out Vector3 closest, out Vector3 bary)
    {
        Vector3Int center = Cell(point);
        int nearest = -1;
        float distance = float.PositiveInfinity;
        closest = bary = Vector3.zero;
        var seen = new HashSet<int>();
        for (int x = -2; x <= 2; x++)
            for (int y = -2; y <= 2; y++)
                for (int z = -2; z <= 2; z++)
                    if (cells.TryGetValue(center + new Vector3Int(x, y, z), out var candidates))
                        foreach (int index in candidates)
                        {
                            if (!seen.Add(index)) continue;
                            Vector3 b = ClosestBarycentric(point, points[triangles[index]], points[triangles[index + 1]], points[triangles[index + 2]]);
                            Vector3 p = points[triangles[index]] * b.x + points[triangles[index + 1]] * b.y + points[triangles[index + 2]] * b.z;
                            float d = (p - point).sqrMagnitude;
                            if (d < distance)
                            {
                                distance = d;
                                nearest = index;
                                closest = p;
                                bary = b;
                            }
                        }
        return nearest;
    }

    private static BoneWeight Blend(BoneWeight a, BoneWeight b, BoneWeight c, Vector3 bary)
    {
        var values = new float[16];
        Add(values, a, bary.x);
        Add(values, b, bary.y);
        Add(values, c, bary.z);
        var top = Enumerable.Range(0, 16).OrderByDescending(i => values[i]).Take(4).ToArray();
        float sum = top.Sum(i => values[i]);
        return new BoneWeight
        {
            boneIndex0 = top[0],
            boneIndex1 = top[1],
            boneIndex2 = top[2],
            boneIndex3 = top[3],
            weight0 = values[top[0]] / sum,
            weight1 = values[top[1]] / sum,
            weight2 = values[top[2]] / sum,
            weight3 = values[top[3]] / sum
        };
    }

    private static void Add(float[] values, BoneWeight w, float factor)
    {
        values[w.boneIndex0] += w.weight0 * factor;
        values[w.boneIndex1] += w.weight1 * factor;
        values[w.boneIndex2] += w.weight2 * factor;
        values[w.boneIndex3] += w.weight3 * factor;
    }

    private static Vector3 ClosestBarycentric(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return new Vector3(1, 0, 0);
        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return new Vector3(0, 1, 0);
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0)
        {
            float v = d1 / (d1 - d3);
            return new Vector3(1 - v, v, 0);
        }
        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return new Vector3(0, 0, 1);
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0)
        {
            float w = d2 / (d2 - d6);
            return new Vector3(1 - w, 0, w);
        }
        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0)
        {
            float w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
            return new Vector3(0, 1 - w, w);
        }
        float denom = 1 / (va + vb + vc);
        float v2 = vb * denom, w2 = vc * denom;
        return new Vector3(1 - v2 - w2, v2, w2);
    }
}
