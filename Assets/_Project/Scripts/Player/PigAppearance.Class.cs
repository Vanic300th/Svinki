using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class PigAppearance
{
    private sealed class ClassFitting
    {
        public SkinnedMeshRenderer Skin;
        public Mesh Original, Mini;
    }

    private const string MiniShape = "Class_MiniTorso";
    private readonly List<ClassFitting> classFittings = new();
    private Transform classHead;
    private SkinnedMeshRenderer classBody;
    private Vector3 standingScale;
    private bool classRigReady;
    private Quaternion headToModelAxes;
    private GameObject tusks;
    private Mesh tuskMesh;
    private Material tuskMaterial;
    public bool IsMinipig { get; private set; }

    private void ReadClassRig()
    {
        standingScale = transform.localScale;
        classRigReady = true;
        classBody = ModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(skin => skin.name == "Body");
        if (classBody == null) return;
        classHead = classBody.bones.FirstOrDefault(bone => bone != null && bone.name == "Head");
        if (classHead != null) headToModelAxes = Quaternion.Inverse(classHead.rotation) * ModelRoot.rotation;
        RegisterClassFitting(classBody);
    }

    internal void SetClass(PigClassPreset preset)
    {
        if (!classRigReady) ReadClassRig();
        transform.localScale = standingScale * (preset != null ? preset.Size : 1f);
        bool skinny = preset?.Id == PigClassPreset.MiniId;
        if (IsMinipig != skinny)
        {
            IsMinipig = skinny;
            PruneFittings();
            foreach (var fitting in classFittings) ApplyClassFitting(fitting);
        }

        ShowTusks(preset?.Id == PigClassPreset.BoarId);
    }

    internal void ShowTusks(bool visible)
    {
        if (!classRigReady) ReadClassRig();
        if (visible && tusks == null && classHead != null) BuildTusks();
        if (tusks != null) tusks.SetActive(visible);
    }

    internal void RegisterClassFitting(SkinnedMeshRenderer skin)
    {
        if (skin == null || skin.sharedMesh == null || classFittings.Exists(fitting => fitting.Skin == skin)) return;
        PruneFittings();
        var fitting = new ClassFitting { Skin = skin, Original = skin.sharedMesh };
        classFittings.Add(fitting);
        ApplyClassFitting(fitting);
    }

    private void PruneFittings()
    {
        for (int i = classFittings.Count - 1; i >= 0; i--)
            if (classFittings[i].Skin == null)
            {
                Release(classFittings[i].Mini);
                classFittings.RemoveAt(i);
            }
    }

    private void ApplyClassFitting(ClassFitting fitting)
    {
        var skin = fitting.Skin;
        if (IsMinipig && fitting.Mini == null && fitting.Original.isReadable)
            fitting.Mini = BuildMiniShape(skin, fitting.Original);
        Mesh wanted = IsMinipig && fitting.Mini != null ? fitting.Mini : fitting.Original;
        if (skin.sharedMesh == wanted) return;
        int originalShapes = fitting.Original.blendShapeCount;
        var weights = new float[originalShapes];
        for (int i = 0; i < originalShapes; i++) weights[i] = skin.GetBlendShapeWeight(i);
        skin.sharedMesh = wanted;
        for (int i = 0; i < originalShapes; i++) skin.SetBlendShapeWeight(i, weights[i]);
        int mini = wanted.GetBlendShapeIndex(MiniShape);
        if (mini >= 0) skin.SetBlendShapeWeight(mini, 100f);
    }

    private Mesh BuildMiniShape(SkinnedMeshRenderer skin, Mesh source)
    {
        Matrix4x4 toModel = ModelRoot.worldToLocalMatrix * skin.transform.localToWorldMatrix;
        Matrix4x4 toMesh = toModel.inverse;
        var vertex = source.vertices;
        var normals = source.normals;
        var weights = source.boneWeights;
        var bones = skin.bones;
        var arm = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            arm[i] = bones[i] != null && (bones[i].name.Contains("Arm") || bones[i].name.StartsWith("Forearm") || bones[i].name.StartsWith("Hand"));
        float ArmWeight(int bone, float weight) => bone >= 0 && bone < arm.Length && arm[bone] ? weight : 0f;
        var offsets = new Vector3[vertex.Length];
        var normalOffsets = new Vector3[vertex.Length];
        for (int i = 0; i < vertex.Length; i++)
        {
            Vector3 point = toModel.MultiplyPoint3x4(vertex[i]);
            float amount = BellyProfile(point.y);
            if (amount <= 0f) continue;
            BoneWeight binding = weights.Length == vertex.Length ? weights[i] : default;
            float limb = ArmWeight(binding.boneIndex0, binding.weight0) + ArmWeight(binding.boneIndex1, binding.weight1)
                + ArmWeight(binding.boneIndex2, binding.weight2) + ArmWeight(binding.boneIndex3, binding.weight3);
            float torso = 1f - Mathf.Clamp01(limb);
            float xScale = 1f - .19f * amount * torso, zScale = 1f - .28f * amount * torso;
            float depth = point.z - .015f;
            offsets[i] = toMesh.MultiplyVector(new Vector3(point.x * (xScale - 1f), 0f, depth * (zScale - 1f)));
            if (i >= normals.Length) continue;
            float slope = (BellyProfile(point.y + .001f) - BellyProfile(point.y - .001f)) * (500f * torso);
            Vector3 normal = toMesh.transpose.MultiplyVector(normals[i]).normalized;
            normal.x /= xScale;
            normal.z /= zScale;
            normal.y += slope * (.19f * point.x * normal.x + .28f * depth * normal.z);
            normalOffsets[i] = toModel.transpose.MultiplyVector(normal).normalized - normals[i];
        }
        var result = Instantiate(source);
        result.name = source.name + " (minipig fit)";
        result.AddBlendShapeFrame(MiniShape, 100f, offsets, normalOffsets, null);
        return result;
    }

    private static float BellyProfile(float y) =>
        Mathf.SmoothStep(0f, 1f, (y - .08f) / .37f) * Mathf.SmoothStep(1f, 0f, (y - .51f) / .76f);

    private void BuildTusks()
    {
        tusks = new GameObject("Boar tusks", typeof(MeshFilter), typeof(MeshRenderer));
        tusks.layer = classBody.gameObject.layer;
        tusks.transform.SetParent(classHead, false);
        tusks.transform.localRotation = headToModelAxes;
        tuskMesh = CurvedTusks();
        tusks.GetComponent<MeshFilter>().sharedMesh = tuskMesh;
        tuskMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            name = "Warm tusk ivory",
            color = new Color(.86f, .78f, .64f)
        };
        tuskMaterial.SetFloat("_Smoothness", .34f);
        tusks.GetComponent<MeshRenderer>().sharedMaterial = tuskMaterial;
    }

    private static Mesh CurvedTusks()
    {
        const int rows = 15, columns = 16;
        var points = new List<Vector3>(2 * (rows + 1) * columns);
        var triangles = new List<int>(12 * rows * columns);
        for (int side = -1; side <= 1; side += 2)
        {
            int start = points.Count;
            Vector3 root = new Vector3(.187f * side, .091f, .390f);
            Vector3 cheek = new Vector3(.361f * side, .082f, .529f);
            Vector3 curve = new Vector3(.376f * side, .227f, .563f);
            Vector3 tip = new Vector3(.343f * side, .325f, .543f);
            for (int row = 0; row <= rows; row++)
            {
                float t = (float)row / rows, u = 1f - t;
                Vector3 center = u * u * u * root + 3f * u * u * t * cheek + 3f * u * t * t * curve + t * t * t * tip;
                Vector3 axis = u * u * (cheek - root) + 2f * u * t * (curve - cheek) + t * t * (tip - curve);
                Vector3 across = Vector3.Cross(axis, Vector3.forward).normalized;
                Vector3 outwards = Vector3.Cross(axis.normalized, across);
                float radius = Mathf.Max(.0008f, .057f * Mathf.Pow(u, .63f));
                for (int col = 0; col < columns; col++)
                {
                    float angle = 2f * Mathf.PI * col / columns;
                    points.Add(center + radius * (across * Mathf.Cos(angle) + outwards * (.86f * Mathf.Sin(angle))));
                    if (row == rows) continue;
                    int a = start + row * columns + col;
                    int b = start + row * columns + (col + 1) % columns;
                    triangles.Add(a); triangles.Add(b); triangles.Add(b + columns);
                    triangles.Add(a); triangles.Add(b + columns); triangles.Add(a + columns);
                }
            }
        }
        var mesh = new Mesh { name = "Curved boar tusks" };
        mesh.SetVertices(points);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    private void OnDestroy()
    {
        foreach (var fitting in classFittings) Release(fitting.Mini);
        Release(tuskMesh);
        Release(tuskMaterial);
    }

    private static void Release(Object item)
    {
        if (item == null) return;
        if (Application.isPlaying) Destroy(item);
        else DestroyImmediate(item);
    }
}
