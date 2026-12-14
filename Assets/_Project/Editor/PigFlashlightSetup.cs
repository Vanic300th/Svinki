using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class PigFlashlightSetup
{
    private const string Folder = SvinkiAssetPaths.Items + "/Flashlight";
    private const string TextureFolder = Folder + "/Textures";
    private const string MaterialFolder = Folder + "/Materials";
    private const string ModelPath = Folder + "/Meshes/Flashlight.fbx";
    private const string PrefabPath = Folder + "/Flashlight.prefab";
    private const string CookiePath = TextureFolder + "/T_Flashlight_Cookie.png";
    private const string TuningFolder = "Assets/Resources/Player";
    private const string TuningPath = TuningFolder + "/FlashlightTuning.asset";
    private const string LitShader = "Universal Render Pipeline/Lit";
    private const string SocketName = "Flashlight Socket";
    private const string BeamName = "Flashlight_Beam";
    private const string GlassName = "Flashlight_Glass";
    private const string BulbName = "Flashlight_Bulb";
    private const string HandBone = PigFlashlight.HoldingHand;
    private const float ModelScale = 1.35f;
    private const int CookieSize = 256;
    private static readonly Vector3 SocketPosition = new Vector3(0f, 0.012f, 0f);
    private static readonly Vector3 SocketEuler = new Vector3(-90f, 0f, 0f);

    [MenuItem("Svinki/Свиньи/Настроить фонарик")]
    public static void Setup()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
        {
            Debug.LogError("Flashlight: no model at " + ModelPath);
            return;
        }
        ConfigureTextures();
        Texture2D cookie = EnsureCookie();
        FlashlightTuning tuning = EnsureTuning(cookie);
        ConfigureModel(EnsureMaterials());
        Flashlight prefab = EnsurePrefab(tuning);
        if (prefab == null) return;
        if (tuning.model != prefab)
        {
            tuning.model = prefab;
            EditorUtility.SetDirty(tuning);
        }
        int pigs = 0;
        foreach (string path in new[] { SvinkiAssetPaths.NetworkPlayerPrefab, SvinkiAssetPaths.OfflinePlayerPrefab })
            if (EquipPig(path, prefab)) pigs++;
        AssetDatabase.SaveAssets();
        Debug.Log($"Flashlight: prefab {PrefabPath}, tuning {TuningPath}, pigs equipped {pigs}");
    }

    private static void ConfigureTextures()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path == CookiePath || AssetImporter.GetAtPath(path) is not TextureImporter importer) continue;
            string name = Path.GetFileNameWithoutExtension(path);
            bool normal = name.EndsWith("_N");
            bool linear = normal || name.EndsWith("_M");
            TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool changed = false;
            if (importer.textureType != type) { importer.textureType = type; changed = true; }
            if (!normal && importer.sRGBTexture == linear) { importer.sRGBTexture = !linear; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (importer.anisoLevel != 4) { importer.anisoLevel = 4; changed = true; }
            if (importer.maxTextureSize != 1024) { importer.maxTextureSize = 1024; changed = true; }
            if (importer.alphaIsTransparency) { importer.alphaIsTransparency = false; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }
    }

    private static Texture2D EnsureCookie()
    {
        if (!File.Exists(CookiePath))
        {
            var pixels = new Color32[CookieSize * CookieSize];
            for (int y = 0; y < CookieSize; y++)
                for (int x = 0; x < CookieSize; x++)
                {
                    float u = (x + 0.5f) / CookieSize * 2f - 1f;
                    float v = (y + 0.5f) / CookieSize * 2f - 1f;
                    byte value = (byte)Mathf.RoundToInt(Mathf.Clamp01(CookieValue(u, v)) * 255f);
                    pixels[y * CookieSize + x] = new Color32(value, value, value, 255);
                }
            var texture = new Texture2D(CookieSize, CookieSize, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(CookiePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(CookiePath);
        }
        var importer = (TextureImporter)AssetImporter.GetAtPath(CookiePath);
        bool changed = false;
        if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
        if (importer.sRGBTexture) { importer.sRGBTexture = false; changed = true; }
        if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
        if (importer.alphaSource != TextureImporterAlphaSource.None) { importer.alphaSource = TextureImporterAlphaSource.None; changed = true; }
        if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
        if (importer.maxTextureSize != CookieSize) { importer.maxTextureSize = CookieSize; changed = true; }
        if (importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            changed = true;
        }
        if (changed) importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(CookiePath);
    }

    private static float CookieValue(float u, float v)
    {
        float radius = Mathf.Sqrt(u * u + v * v);
        float angle = Mathf.Atan2(v, u);
        float edge = 1f - Ease(0.6f, 0.97f, radius);
        float core = 0.8f + 0.2f * (1f - Ease(0f, 0.45f, radius));
        float ring = 0.08f * Mathf.Exp(-Mathf.Pow((radius - 0.5f) / 0.04f, 2f));
        float shade = 0.07f * Mathf.Exp(-Mathf.Pow((radius - 0.14f) / 0.05f, 2f));
        float streak = 1f + 0.035f * Mathf.Sin(angle * 7f + 0.8f * Mathf.Sin(angle * 3f)) * Ease(0.25f, 0.85f, radius);
        return (core * streak + ring - shade) * edge;
    }

    private static float Ease(float from, float to, float value)
    {
        float t = Mathf.Clamp01((value - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    private static FlashlightTuning EnsureTuning(Texture2D cookie)
    {
        SvinkiAssetPaths.EnsureFolder(TuningFolder);
        var tuning = AssetDatabase.LoadAssetAtPath<FlashlightTuning>(TuningPath);
        if (tuning == null)
        {
            tuning = ScriptableObject.CreateInstance<FlashlightTuning>();
            AssetDatabase.CreateAsset(tuning, TuningPath);
        }
        if (tuning.cookie == null && cookie != null)
        {
            tuning.cookie = cookie;
            EditorUtility.SetDirty(tuning);
        }
        return tuning;
    }

    private static Dictionary<string, Material> EnsureMaterials()
    {
        SvinkiAssetPaths.EnsureFolder(MaterialFolder);
        return new Dictionary<string, Material>
        {
            ["M_Flashlight"] = Body(),
            ["M_Flashlight_Glass"] = Glass(),
            ["M_Flashlight_Bulb"] = Bulb()
        };
    }

    private static Texture2D Map(string suffix) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/T_Flashlight_{suffix}.png");

    private static Material Body()
    {
        string path = MaterialFolder + "/M_Flashlight.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(LitShader)) { name = "M_Flashlight" };
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_BumpScale", 1f);
            material.SetFloat("_OcclusionStrength", 1f);
            AssetDatabase.CreateAsset(material, path);
        }
        Texture2D normal = Map("N");
        Texture2D mask = Map("M");
        material.SetTexture("_BaseMap", Map("BC"));
        material.SetTexture("_BumpMap", normal);
        material.SetTexture("_MetallicGlossMap", mask);
        material.SetTexture("_OcclusionMap", mask);
        Keyword(material, "_NORMALMAP", normal != null);
        Keyword(material, "_METALLICSPECGLOSSMAP", mask != null);
        Keyword(material, "_OCCLUSIONMAP", mask != null);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material Glass()
    {
        string path = MaterialFolder + "/M_Flashlight_Glass.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find(LitShader)) { name = "M_Flashlight_Glass" };
        material.SetColor("_BaseColor", new Color(0.9f, 0.95f, 0.97f, 0.18f));
        material.SetFloat("_Smoothness", 0.95f);
        material.SetFloat("_Metallic", 0f);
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
        Glowing(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Material Bulb()
    {
        string path = MaterialFolder + "/M_Flashlight_Bulb.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find(LitShader)) { name = "M_Flashlight_Bulb" };
        material.SetColor("_BaseColor", new Color(1f, 0.92f, 0.75f));
        material.SetFloat("_Smoothness", 0.6f);
        material.SetFloat("_Metallic", 0f);
        Glowing(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void Glowing(Material material)
    {
        material.SetColor("_EmissionColor", Color.black);
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
    }

    private static void Keyword(Material material, string keyword, bool on)
    {
        if (on) material.EnableKeyword(keyword);
        else material.DisableKeyword(keyword);
    }

    private static void ConfigureModel(Dictionary<string, Material> materials)
    {
        if (AssetImporter.GetAtPath(ModelPath) is not ModelImporter importer) return;
        bool changed = false;
        if (importer.importCameras) { importer.importCameras = false; changed = true; }
        if (importer.importLights) { importer.importLights = false; changed = true; }
        if (importer.importAnimation) { importer.importAnimation = false; changed = true; }
        if (importer.importBlendShapes) { importer.importBlendShapes = false; changed = true; }
        if (importer.animationType != ModelImporterAnimationType.None) { importer.animationType = ModelImporterAnimationType.None; changed = true; }
        if (importer.importNormals != ModelImporterNormals.Import) { importer.importNormals = ModelImporterNormals.Import; changed = true; }
        if (importer.importTangents != ModelImporterTangents.CalculateMikk) { importer.importTangents = ModelImporterTangents.CalculateMikk; changed = true; }
        Dictionary<AssetImporter.SourceAssetIdentifier, Object> map = importer.GetExternalObjectMap();
        foreach (Material embedded in AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Material>())
        {
            if (!materials.TryGetValue(embedded.name, out Material target))
            {
                Debug.LogWarning("Flashlight: no material for " + embedded.name);
                continue;
            }
            var slot = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
            if (map.TryGetValue(slot, out Object current) && current == target) continue;
            importer.AddRemap(slot, target);
            changed = true;
        }
        if (changed) importer.SaveAndReimport();
    }

    private static Flashlight EnsurePrefab(FlashlightTuning tuning)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            Scene workspace = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, workspace);
                PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(workspace);
            }
        }
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform beamHolder = root.transform.Find(BeamName);
            if (beamHolder == null)
            {
                Debug.LogError("Flashlight: the model has no " + BeamName);
                return null;
            }
            root.transform.localScale = Vector3.one * ModelScale;
            Light light = beamHolder.GetComponent<Light>();
            if (light == null) light = beamHolder.gameObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = tuning.color;
            light.intensity = tuning.intensity;
            light.range = tuning.range;
            light.spotAngle = tuning.spotAngle;
            light.innerSpotAngle = Mathf.Min(tuning.innerSpotAngle, tuning.spotAngle);
            light.cookie = tuning.cookie;
            light.shadows = tuning.shadows;
            light.enabled = false;
            Renderer glass = Part(root.transform, GlassName);
            Renderer bulb = Part(root.transform, BulbName);
            foreach (Renderer part in new[] { glass, bulb })
                if (part != null) part.shadowCastingMode = ShadowCastingMode.Off;
            Flashlight torch = root.GetComponent<Flashlight>();
            if (torch == null) torch = root.AddComponent<Flashlight>();
            var serialized = new SerializedObject(torch);
            serialized.FindProperty("beam").objectReferenceValue = light;
            serialized.FindProperty("bulb").objectReferenceValue = bulb;
            serialized.FindProperty("lens").objectReferenceValue = glass;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<Flashlight>();
    }

    private static Renderer Part(Transform root, string name)
    {
        Transform part = root.Find(name);
        return part != null ? part.GetComponent<Renderer>() : null;
    }

    private static bool EquipPig(string path, Flashlight prefab)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Transform hand = FindHand(root);
            if (hand == null)
            {
                Debug.LogError("Flashlight: no " + HandBone + " in " + path);
                return false;
            }
            Transform socket = hand.Find(SocketName);
            if (socket == null)
            {
                socket = new GameObject(SocketName).transform;
                socket.SetParent(hand, false);
            }
            socket.SetLocalPositionAndRotation(SocketPosition, Quaternion.Euler(SocketEuler));
            socket.localScale = Vector3.one;
            Flashlight torch = socket.GetComponentInChildren<Flashlight>(true);
            if (torch == null)
                torch = ((GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, socket)).GetComponent<Flashlight>();
            torch.name = "Flashlight";
            torch.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            torch.gameObject.SetActive(false);
            PigFlashlight holder = root.GetComponent<PigFlashlight>();
            if (holder == null) holder = root.AddComponent<PigFlashlight>();
            var serialized = new SerializedObject(holder);
            serialized.FindProperty("torch").objectReferenceValue = torch;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Transform FindHand(GameObject root)
    {
        var appearance = root.GetComponentInChildren<PigAppearance>(true);
        if (appearance == null) return null;
        foreach (SkinnedMeshRenderer skin in appearance.ModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.name != "Body") continue;
            foreach (Transform bone in skin.bones)
                if (bone != null && bone.name == HandBone) return bone;
        }
        return null;
    }
}
