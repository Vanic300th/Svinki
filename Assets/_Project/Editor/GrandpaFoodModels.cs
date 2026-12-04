using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class GrandpaFoodModels
{
    public const string Folder = SvinkiAssetPaths.Content + "/Food";
    public const string TextureFolder = Folder + "/Textures";
    public const string MaterialFolder = Folder + "/Materials";
    public const string MeshFolder = Folder + "/Meshes";
    public const string PrefabFolder = Folder + "/Prefabs";

    private const string FarMark = "_LOD1";
    private const string NearName = "LOD0";
    private const string FarName = "LOD1";
    private const float FarFrom = 0.14f;
    private const float HiddenFrom = 0.012f;

    private static readonly Dictionary<string, float> ModelScales = new Dictionary<string, float>
    {
        ["Food_Chicken"] = 0.85f
    };

    [MenuItem("Svinki/Grandpa's Fridge/Import food models")]
    public static void ImportMenu() => Debug.Log(Import());

    public static string Import()
    {
        foreach (string folder in new[] { TextureFolder, MaterialFolder, MeshFolder, PrefabFolder }) SvinkiAssetPaths.EnsureFolder(folder);
        AssetDatabase.Refresh();
        int textures = GrandpaHouseKit.ConfigureTextures(TextureFolder);
        int materials = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder }))
        {
            string file = Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid));
            if (!file.StartsWith("T_") || !file.EndsWith("_BC")) continue;
            GrandpaHouseKit.Textured(TextureFolder, MaterialFolder, file.Substring(2, file.Length - 5));
            materials++;
        }
        AssetDatabase.SaveAssets();

        Dictionary<string, Material> known = GrandpaHouseKit.Materials(GrandpaHouseKit.MaterialFolder);
        foreach (KeyValuePair<string, Material> own in GrandpaHouseKit.Materials(MaterialFolder)) known[own.Key] = own.Value;
        var missing = new SortedSet<string>();
        Scale();
        int models = GrandpaHouseKit.ConfigureModels(MeshFolder, known, missing);
        int prefabs = BuildPrefabs();
        AssetDatabase.SaveAssets();
        string gaps = missing.Count == 0 ? "" : " NO MATERIAL FOR: " + string.Join(", ", missing);
        return $"Food models: {textures} textures, {materials} materials, {models} models, {prefabs} prefabs.{gaps}";
    }

    private static void Scale()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { MeshFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) continue;
            float wanted = ModelScales.TryGetValue(Path.GetFileNameWithoutExtension(path), out float scale) ? scale : 1f;
            if (Mathf.Approximately(importer.globalScale, wanted)) continue;
            importer.globalScale = wanted;
            importer.SaveAndReimport();
        }
    }

    private static int BuildPrefabs()
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { MeshFolder }))
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (model == null) continue;
            Dictionary<string, MeshFilter> parts = model.GetComponentsInChildren<MeshFilter>(true).ToDictionary(part => part.name);
            foreach (KeyValuePair<string, MeshFilter> part in parts)
            {
                if (part.Key.EndsWith(FarMark)) continue;
                parts.TryGetValue(part.Key + FarMark, out MeshFilter far);
                SavePrefab(part.Value, far);
                count++;
            }
        }
        return count;
    }

    private static void SavePrefab(MeshFilter near, MeshFilter far)
    {
        var root = new GameObject(near.name);
        try
        {
            var group = root.AddComponent<LODGroup>();
            Renderer first = Copy(root.transform, near, NearName);
            if (far != null)
            {
                Renderer second = Copy(root.transform, far, FarName);
                group.SetLODs(new[] { new LOD(FarFrom, new[] { first }), new LOD(HiddenFrom, new[] { second }) });
            }
            else group.SetLODs(new[] { new LOD(HiddenFrom, new[] { first }) });
            group.RecalculateBounds();
            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{near.name}.prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static Renderer Copy(Transform parent, MeshFilter source, string label)
    {
        var part = new GameObject(label);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = source.transform.localPosition;
        part.transform.localRotation = source.transform.localRotation;
        part.transform.localScale = source.transform.localScale;
        part.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        var renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
        return renderer;
    }
}
