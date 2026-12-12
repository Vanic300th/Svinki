using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class GrandpaHouseKit
{
    public const string Folder = SvinkiAssetPaths.Environment + "/GrandpasHouse/HouseKit";
    public const string TextureFolder = Folder + "/Textures";
    public const string MaterialFolder = Folder + "/Materials";
    public const string MeshFolder = Folder + "/Meshes";
    public const string PrefabFolder = Folder + "/Prefabs";
    public const string StoveModelPath = MeshFolder + "/Furniture/Stove.fbx";
    public const string StovePrefabPath = PrefabFolder + "/Furniture/Stove.prefab";
    public const string StoveGlowName = "Stove_Glow";
    public const string OvenLightName = "Oven light";

    private const string LitShader = "Universal Render Pipeline/Lit";

    private readonly struct Plain
    {
        public readonly string Name;
        public readonly Color Colour;
        public readonly float Smoothness;
        public readonly float Metallic;
        public readonly Color Emission;

        public Plain(string name, Color colour, float smoothness, float metallic, Color emission)
        {
            Name = name;
            Colour = colour;
            Smoothness = smoothness;
            Metallic = metallic;
            Emission = emission;
        }
    }

    private static readonly Plain[] PlainMaterials =
    {
        new Plain("M_Glass_Window", new Color(0.62f, 0.82f, 0.86f, 0.3f), 0.94f, 0f, Color.black),
        new Plain("M_Glass_Jar", new Color(0.82f, 0.93f, 0.9f, 0.28f), 0.95f, 0f, Color.black),
        new Plain("M_Glass_Clear", new Color(0.86f, 0.93f, 0.94f, 0.12f), 0.96f, 0f, Color.black),
        new Plain("M_Light_Warm", new Color(1f, 0.9f, 0.68f, 1f), 0.6f, 0f, new Color(1f, 0.78f, 0.42f) * 6f),
        new Plain("M_Window_Glow", new Color(1f, 0.84f, 0.5f, 1f), 0.3f, 0f, new Color(1f, 0.74f, 0.36f) * 2.2f),
        new Plain("M_Rubber_Dark", new Color(0.07f, 0.07f, 0.08f, 1f), 0.3f, 0f, Color.black),
        new Plain("M_Window_Dark", new Color(0.05f, 0.045f, 0.06f, 1f), 0.35f, 0f, Color.black),
        new Plain("M_Glass_Oven", new Color(0.2f, 0.16f, 0.12f, 0.24f), 0.95f, 0f, Color.black),
        new Plain("M_Light_Oven", new Color(1f, 0.72f, 0.4f, 1f), 0.5f, 0f, new Color(1f, 0.6f, 0.25f) * 7f),
        new Plain("M_Glow_Heater", new Color(0.16f, 0.03f, 0.01f, 1f), 0.4f, 0f, new Color(1f, 0.15f, 0.02f) * 1.7f),
        new Plain("M_Hole_Black", new Color(0.012f, 0.01f, 0.01f, 1f), 0f, 0f, Color.black),
        new Plain("M_Hole_Glow", new Color(1f, 0.62f, 0.3f, 1f), 0.2f, 0f, new Color(1f, 0.52f, 0.18f) * 3f)
    };

    [MenuItem("Svinki/Grandpa's Fridge/Import house kit")]
    public static void Import()
    {
        AssetDatabase.Refresh();
        int textures = ConfigureTextures();
        int materials = BuildMaterials();
        int models = ConfigureModels();
        int prefabs = BuildPrefabs();
        AssetDatabase.SaveAssets();
        Debug.Log($"House kit: {textures} textures, {materials} materials, {models} models, {prefabs} prefabs.");
    }

    private readonly struct Shell
    {
        public readonly string Category;
        public readonly string Name;
        public readonly Bounds[] Boxes;

        public Shell(string category, string name, Bounds[] boxes = null)
        {
            Category = category;
            Name = name;
            Boxes = boxes;
        }
    }

    private static readonly Shell[] FurnitureShells =
    {
        new Shell("Furniture", "Fridge", new[]
        {
            Box(-1.1f, -1.4f, 0f, -0.81f, 0f, 3.92f),
            Box(0.81f, -1.4f, 0f, 1.1f, 0f, 3.92f),
            Box(-0.81f, -0.15f, 0f, 0.81f, 0f, 3.92f),
            Box(-0.81f, -1.4f, 0f, 0.81f, -0.15f, 0.56f),
            Box(-0.81f, -1.4f, 2.86f, 0.81f, -0.15f, 3.04f),
            Box(-0.81f, -1.4f, 3.44f, 0.81f, -0.15f, 3.92f),
            Box(-0.81f, -1.1f, 1.95f, 0.81f, -0.15f, 1.98f),
            Box(-0.81f, -1.1f, 2.42f, 0.81f, -0.15f, 2.45f)
        }),
        new Shell("Furniture", "Stove", new[]
        {
            Box(-0.96f, -1.65f, 0f, 0.96f, 0f, 1.6f),
            Box(-0.96f, -1.46f, 1.6f, 0.96f, 0f, 1.93f),
            Box(-0.9f, -0.19f, 1.93f, 0.9f, 0f, 2.62f)
        }),
        new Shell("Furniture", "Counter_Filler"),
        new Shell("Furniture", "Countertop_Oak_2m", new[]
        {
            Box(-1f, -1.3f, 1.75f, 1f, 0f, 1.88f),
            Box(-1f, -0.07f, 1.88f, 1f, 0f, 2.02f)
        }),
        new Shell("Furniture", "Cabinet_Wall_2m", new[]
        {
            Box(-1f, -0.72f, 2.93f, -0.938f, 0f, 4.4f),
            Box(0.938f, -0.72f, 2.93f, 1f, 0f, 4.4f),
            Box(-0.938f, -0.72f, 2.93f, 0.938f, 0f, 3.062f),
            Box(-0.938f, -0.052f, 3.062f, 0.938f, 0f, 4.35f),
            Box(-0.938f, -0.66f, 3.68f, 0.938f, -0.052f, 3.712f),
            Box(-0.938f, -0.72f, 4.35f, 0.938f, 0f, 4.4f),
            Box(-1.04f, -0.78f, 4.4f, 1.04f, 0f, 4.5f)
        }),
        new Shell("Furniture", "Counter_Base_2m", new[]
        {
            Box(-1f, -1.2f, 0f, -0.95f, 0f, 1.75f),
            Box(0.95f, -1.2f, 0f, 1f, 0f, 1.75f),
            Box(-0.95f, -1.2f, 0f, 0.95f, 0f, 0.25f),
            Box(-0.95f, -1.2f, 1.7f, 0.95f, 0f, 1.75f),
            Box(-0.95f, -0.05f, 0.25f, 0.95f, 0f, 1.7f),
            Box(0.22f, -1f, 1f, 0.94f, -0.05f, 1.035f)
        }),
        new Shell("Furniture", "Counter_Sink_2m", new[]
        {
            Box(-1f, -1.2f, 0f, -0.95f, 0f, 1.56f),
            Box(0.95f, -1.2f, 0f, 1f, 0f, 1.75f),
            Box(-0.95f, -1.2f, 0f, 0.95f, 0f, 0.25f),
            Box(-0.95f, -0.05f, 0.25f, 0.95f, 0f, 1.57f),
            Box(-1f, -1.36f, 1.56f, 1f, 0f, 1.94f)
        })
    };

    private static Bounds Box(float x0, float y0, float z0, float x1, float y1, float z1)
    {
        return new Bounds(new Vector3(-(x0 + x1) * 0.5f, (z0 + z1) * 0.5f, -(y0 + y1) * 0.5f),
            new Vector3(x1 - x0, z1 - z0, y1 - y0));
    }

    private static int BuildPrefabs()
    {
        int count = EnsureStovePrefab() ? 1 : 0;
        foreach (Shell shell in FurnitureShells)
            if (EnsureFurniturePrefab(shell)) count++;
        return count;
    }

    private static bool EnsureFurniturePrefab(Shell shell)
    {
        string modelPath = $"{MeshFolder}/{shell.Category}/{shell.Name}.fbx";
        string prefabPath = $"{PrefabFolder}/{shell.Category}/{shell.Name}.prefab";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null) return false;
        EnsureFolder(Path.GetDirectoryName(prefabPath).Replace('\\', '/'));
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
        {
            Scene workspace = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, workspace);
                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(workspace);
            }
        }
        GameObject furniture = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            if (shell.Boxes == null)
            {
                if (furniture.GetComponentsInChildren<Collider>(true).Length > 0) return true;
                Bounds whole = LocalBounds(furniture.transform, furniture.transform, null);
                var solid = furniture.AddComponent<BoxCollider>();
                solid.center = whole.center;
                solid.size = whole.size;
            }
            else
            {
                BoxCollider[] present = furniture.GetComponents<BoxCollider>();
                bool same = present.Length == shell.Boxes.Length;
                for (int i = 0; same && i < present.Length; i++)
                    same = (present[i].center - shell.Boxes[i].center).sqrMagnitude < 1e-8f && (present[i].size - shell.Boxes[i].size).sqrMagnitude < 1e-8f;
                if (same) return true;
                foreach (BoxCollider old in present) Object.DestroyImmediate(old);
                foreach (Bounds part in shell.Boxes)
                {
                    var box = furniture.AddComponent<BoxCollider>();
                    box.center = part.center;
                    box.size = part.size;
                }
            }
            PrefabUtility.SaveAsPrefabAsset(furniture, prefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(furniture);
        }
    }

    private static Bounds LocalBounds(Transform space, Transform root, List<Transform> skipped)
    {
        bool any = false;
        var bounds = new Bounds();
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || !filter.gameObject.activeInHierarchy && filter.transform != root) continue;
            if (skipped != null && skipped.Exists(part => filter.transform.IsChildOf(part))) continue;
            Matrix4x4 toSpace = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            Bounds mesh = filter.sharedMesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = mesh.center + Vector3.Scale(mesh.extents,
                    new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                point = toSpace.MultiplyPoint3x4(point);
                if (any) bounds.Encapsulate(point);
                else bounds = new Bounds(point, Vector3.zero);
                any = true;
            }
        }
        return bounds;
    }

    private static bool EnsureStovePrefab()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(StoveModelPath);
        if (model == null || model.transform.Find(StoveGlowName) == null) return false;
        EnsureFolder(Path.GetDirectoryName(StovePrefabPath).Replace('\\', '/'));
        if (AssetDatabase.LoadAssetAtPath<GameObject>(StovePrefabPath) == null)
        {
            Scene workspace = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, workspace);
                PrefabUtility.SaveAsPrefabAsset(instance, StovePrefabPath);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(workspace);
            }
        }
        GameObject stove = PrefabUtility.LoadPrefabContents(StovePrefabPath);
        try
        {
            Transform glow = stove.transform.Find(StoveGlowName);
            if (glow == null) return false;
            if (glow.Find(OvenLightName) != null) return true;
            var holder = new GameObject(OvenLightName);
            holder.transform.SetParent(glow, false);
            var light = holder.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.62f, 0.3f);
            light.intensity = 2f;
            light.range = 3f;
            light.shadows = LightShadows.Soft;
            light.shadowBias = 0.02f;
            light.shadowNormalBias = 0.3f;
            light.shadowNearPlane = 0.05f;
            foreach (MeshRenderer glowRenderer in glow.GetComponentsInChildren<MeshRenderer>())
                glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            glow.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(stove, StovePrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(stove);
        }
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    private static int ConfigureTextures() => ConfigureTextures(TextureFolder);

    internal static int ConfigureTextures(string folder)
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) continue;
            string name = Path.GetFileNameWithoutExtension(path);
            bool normal = name.EndsWith("_N");
            bool linear = normal || name.EndsWith("_M");
            TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool changed = false;
            if (importer.textureType != type) { importer.textureType = type; changed = true; }
            if (!normal && importer.sRGBTexture == linear) { importer.sRGBTexture = !linear; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; changed = true; }
            if (importer.anisoLevel != 8) { importer.anisoLevel = 8; changed = true; }
            if (importer.maxTextureSize != 2048) { importer.maxTextureSize = 2048; changed = true; }
            if (importer.alphaIsTransparency) { importer.alphaIsTransparency = false; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }
        return guids.Length;
    }

    private static int BuildMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Folder, "Materials");
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder }))
        {
            string file = Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid));
            if (!file.StartsWith("T_") || !file.EndsWith("_BC")) continue;
            Textured(file.Substring(2, file.Length - 5));
            count++;
        }
        foreach (Plain plain in PlainMaterials)
        {
            EnsurePlain(plain);
            count++;
        }
        return count;
    }

    private static Texture2D Map(string folder, string id, string suffix)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/T_{id}_{suffix}.png");
    }

    private static Material Textured(string id) => Textured(TextureFolder, MaterialFolder, id);

    internal static Material Textured(string textureFolder, string materialFolder, string id)
    {
        string path = $"{materialFolder}/M_{id}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(LitShader)) { name = "M_" + id };
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_BumpScale", 1f);
            material.SetFloat("_OcclusionStrength", 1f);
            if (id.StartsWith("Fabric_")) material.SetFloat("_Cull", (float)CullMode.Off);
            AssetDatabase.CreateAsset(material, path);
        }
        Texture2D normal = Map(textureFolder, id, "N");
        Texture2D mask = Map(textureFolder, id, "M");
        Texture2D emission = Map(textureFolder, id, "E");
        material.SetTexture("_BaseMap", Map(textureFolder, id, "BC"));
        material.SetTexture("_BumpMap", normal);
        material.SetTexture("_MetallicGlossMap", mask);
        material.SetTexture("_OcclusionMap", mask);
        Keyword(material, "_NORMALMAP", normal != null);
        Keyword(material, "_METALLICSPECGLOSSMAP", mask != null);
        Keyword(material, "_OCCLUSIONMAP", mask != null);
        if (emission != null)
        {
            material.SetTexture("_EmissionMap", emission);
            if (material.GetColor("_EmissionColor").maxColorComponent <= 0f) material.SetColor("_EmissionColor", Color.white);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        Keyword(material, "_EMISSION", emission != null);
        EditorUtility.SetDirty(material);
        return material;
    }

    internal static Material PlainMaterial(string name)
    {
        foreach (Plain plain in PlainMaterials)
            if (plain.Name == name) EnsurePlain(plain);
        return AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");
    }

    private static void EnsurePlain(Plain plain)
    {
        string path = $"{MaterialFolder}/{plain.Name}.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        var material = new Material(Shader.Find(LitShader)) { name = plain.Name };
        material.SetColor("_BaseColor", plain.Colour);
        material.SetFloat("_Smoothness", plain.Smoothness);
        material.SetFloat("_Metallic", plain.Metallic);
        if (plain.Colour.a < 1f)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("ShadowCaster", false);
        }
        if (plain.Emission.maxColorComponent > 0f)
        {
            material.SetColor("_EmissionColor", plain.Emission);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        AssetDatabase.CreateAsset(material, path);
    }

    private static void Keyword(Material material, string keyword, bool on)
    {
        if (on) material.EnableKeyword(keyword);
        else material.DisableKeyword(keyword);
    }

    private static int ConfigureModels()
    {
        Dictionary<string, Material> kit = Materials(MaterialFolder);
        var missing = new SortedSet<string>();
        int count = ConfigureModels(MeshFolder, kit, missing);
        if (missing.Count > 0) Debug.LogWarning("House kit: no material for " + string.Join(", ", missing));
        return count;
    }

    internal static Dictionary<string, Material> Materials(string folder)
    {
        return AssetDatabase.FindAssets("t:Material", new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .ToDictionary(Path.GetFileNameWithoutExtension, AssetDatabase.LoadAssetAtPath<Material>);
    }

    internal static int ConfigureModels(string folder, Dictionary<string, Material> kit, ISet<string> missing)
    {
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { folder });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) continue;
            bool changed = false;
            if (importer.importCameras) { importer.importCameras = false; changed = true; }
            if (importer.importLights) { importer.importLights = false; changed = true; }
            if (importer.importAnimation) { importer.importAnimation = false; changed = true; }
            if (importer.importBlendShapes) { importer.importBlendShapes = false; changed = true; }
            if (importer.animationType != ModelImporterAnimationType.None)
            {
                importer.animationType = ModelImporterAnimationType.None;
                changed = true;
            }
            if (importer.importNormals != ModelImporterNormals.Import) { importer.importNormals = ModelImporterNormals.Import; changed = true; }
            if (importer.importTangents != ModelImporterTangents.CalculateMikk)
            {
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                changed = true;
            }
            bool cloth = AssetDatabase.LoadAllAssetsAtPath(path).OfType<GameObject>().Any(part => part.name.Contains(GrandpaHouseKitColliders.ClothMark));
            if (importer.isReadable != cloth) { importer.isReadable = cloth; changed = true; }
            Dictionary<AssetImporter.SourceAssetIdentifier, Object> map = importer.GetExternalObjectMap();
            foreach (Material embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
            {
                var slot = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
                if (!kit.TryGetValue(embedded.name, out Material target))
                {
                    missing.Add(embedded.name);
                    continue;
                }
                if (map.TryGetValue(slot, out Object current) && current == target) continue;
                importer.AddRemap(slot, target);
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }
        return guids.Length;
    }
}
