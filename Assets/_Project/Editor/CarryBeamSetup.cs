using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class CarryBeamSetup
{
    private const string Folder = SvinkiAssetPaths.Items + "/CarryBeam";
    private const string MaterialPath = Folder + "/M_CarryBeam.mat";
    private const string PrefabPath = Folder + "/CarryBeam.prefab";
    private const string ShaderPath = SvinkiAssetPaths.Shaders + "/CarryBeam.shader";
    private const string BeamName = "Carry Beam";

    [MenuItem("Svinki/Свиньи/Настроить луч для переноски")]
    public static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        GameObject prefab = EnsurePrefab(EnsureMaterial());
        int pigs = 0;
        foreach (string path in new[] { SvinkiAssetPaths.NetworkPlayerPrefab, SvinkiAssetPaths.OfflinePlayerPrefab })
            if (Equip(path, prefab)) pigs++;
        AssetDatabase.SaveAssets();
        Debug.Log("Carry beam: prefab " + PrefabPath + ", pigs equipped now " + pigs);
    }

    private static Material EnsureMaterial()
    {
        SvinkiAssetPaths.EnsureFolder(Folder);
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null) return material;
        material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath)) { name = "M_CarryBeam" };
        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }

    private static GameObject EnsurePrefab(Material material)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab != null) return prefab;
        var root = new GameObject(BeamName);
        try
        {
            var line = root.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCornerVertices = 0;
            line.numCapVertices = 0;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.lightProbeUsage = LightProbeUsage.Off;
            line.reflectionProbeUsage = ReflectionProbeUsage.Off;
            line.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            line.sharedMaterial = material;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.12f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 1.5f));
            line.enabled = false;
            var data = new SerializedObject(root.AddComponent<CarryBeam>());
            data.FindProperty("line").objectReferenceValue = line;
            data.FindProperty("tension").gradientValue = Tension();
            data.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static Gradient Tension()
    {
        var gradient = new Gradient { mode = GradientMode.Blend };
        gradient.SetKeys(new[]
        {
            new GradientColorKey(new Color(0.35f, 1.5f, 1.15f), 0f),
            new GradientColorKey(new Color(0.55f, 1.6f, 0.95f), 0.35f),
            new GradientColorKey(new Color(2f, 1.15f, 0.2f), 0.65f),
            new GradientColorKey(new Color(2.4f, 0.16f, 0.1f), 0.92f)
        }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return gradient;
    }

    private static bool Equip(string path, GameObject prefab)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            if (root.GetComponentInChildren<CarryBeam>(true) != null) return false;
            var beam = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            beam.name = BeamName;
            beam.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
