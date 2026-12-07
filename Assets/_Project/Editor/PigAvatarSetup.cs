using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Idempotent installation through Unity's asset/prefab APIs, never raw YAML edits.</summary>
public static class PigAvatarSetup
{
    private const string Model = SvinkiAssetPaths.Characters + "/Pigs/Pig_Modular.fbx";
    private const string Prefab = "Assets/Resources/Pigs/PigAvatar.prefab";
    private const string Headless = SvinkiAssetPaths.Characters + "/Pigs/Pig_FirstPersonBody.asset";
    private const float FirstPersonBodyTop = 1.45f;
    private const string PaintTextures = SvinkiAssetPaths.Characters + "/Pigs/Textures/";

    [MenuItem("Svinki/Свиньи/Обновить тело от первого лица")]
    public static void RebuildFirstPersonBody()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        if (model == null) throw new InvalidOperationException("Pig model is missing.");
        if (HasPaintedBody(FindBody(model)))
        {
            RefreshPlayerAnimation();
            return;
        }
        UnityEngine.SceneManagement.Scene workspace = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        try
        {
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, workspace);
            if (!HasPaintedBody(FindBody(visual))) MakeHeadlessMesh(visual.transform);
            AssetDatabase.SaveAssets();
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(workspace); }
    }

    [MenuItem("Svinki/Свиньи/Подключить модульного игрока")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        string layer = LayerMask.LayerToName(31);
        if (!string.IsNullOrEmpty(layer) && layer != "PigPreview")
            throw new InvalidOperationException("Preview layer 31 is occupied: " + layer);
        var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        tags.FindProperty("layers").GetArrayElementAtIndex(31).stringValue = "PigPreview";
        tags.ApplyModifiedPropertiesWithoutUndo();
        var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.optimizeGameObjects = false; importer.isReadable = true; importer.importAnimation = false;
        importer.SaveAndReimport();
        Directory.CreateDirectory("Assets/Resources/Pigs");
        AssetDatabase.Refresh();
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        if (model == null) throw new InvalidOperationException("Pig model is missing.");
        var root = new GameObject("PigAvatar");
        try
        {
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            visual.name = "Pig Model";
            InstallSkinMaterials(visual.transform);
            foreach (var animator in visual.GetComponentsInChildren<Animator>(true))
            { animator.runtimeAnimatorController = null; animator.enabled = false; }
            foreach (SkinnedMeshRenderer renderer in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                renderer.updateWhenOffscreen = true;
                if (renderer.sharedMesh == null) continue;
                for (int shape = 0; shape < renderer.sharedMesh.blendShapeCount; shape++)
                    renderer.SetBlendShapeWeight(shape, 0f);
            }
            var appearance = root.AddComponent<PigAppearance>(); appearance.Bind(visual.transform);
            appearance.Apply(PigFace.Preset(0).Encode());
            root.AddComponent<PigMotion>();
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            MakeHeadlessMesh(visual.transform);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        foreach (string path in new[] { SvinkiAssetPaths.NetworkPlayerPrefab, SvinkiAssetPaths.OfflinePlayerPrefab })
            InstallPlayer(path);
        AssetDatabase.SaveAssets();
        Debug.Log("Pig avatars installed: independent faces, preview prefab and first-person body.");
    }

    private static void InstallSkinMaterials(Transform visual)
    {
        Shader shader = Shader.Find("Svinki/Pig Skin");
        if (shader == null) throw new InvalidOperationException("Pig Skin shader is missing.");
        const string folder = SvinkiAssetPaths.Characters + "/Pigs/Materials";
        Directory.CreateDirectory(folder); AssetDatabase.Refresh();
        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material original = materials[i];
                if (original == null) continue;
                bool brow = original.name.StartsWith("Pig_Brow_Sculpted", StringComparison.Ordinal);
                bool hairBand = original.name.StartsWith("Pig_AccessoryBand", StringComparison.Ordinal);
                if (brow || hairBand)
                {
                    string detailPath = folder + (brow ? "/Pig_Brow_Sculpted.mat" : "/Pig_AccessoryBand.mat");
                    var detail = AssetDatabase.LoadAssetAtPath<Material>(detailPath);
                    if (detail == null)
                    {
                        detail = new Material(shader);
                        AssetDatabase.CreateAsset(detail, detailPath);
                    }
                    detail.SetColor("_BaseColor", brow ? new Color(.36f,.18f,.14f) : new Color(.68f,.29f,.30f));
                    detail.SetFloat("_Smoothness", brow ? .29f : .45f);
                    EditorUtility.SetDirty(detail);
                    materials[i] = detail;
                    continue;
                }
                if (original.name.Contains("_Painted", StringComparison.Ordinal))
                {
                    materials[i] = InstallPaintedMaterial(original.name, folder, shader);
                    continue;
                }
                bool hair = original.name.StartsWith("Pig_HairLeopard", StringComparison.Ordinal);
                bool strands = original.name.StartsWith("Pig_HairSculpted", StringComparison.Ordinal)
                    || original.name.StartsWith("Pig_HairLeopardSculpted", StringComparison.Ordinal);
                if (strands)
                {
                    string hairPath = folder + (hair ? "/Pig_HairLeopardSculpted.mat" : "/Pig_HairSculpted.mat");
                    var groom = AssetDatabase.LoadAssetAtPath<Material>(hairPath);
                    if (groom == null)
                    {
                        groom = new Material(shader);
                        AssetDatabase.CreateAsset(groom, hairPath);
                    }
                    groom.SetColor("_BaseColor", PigAppearance.HairColors[0]);
                    groom.SetFloat("_HairInk", hair ? 1f : 0f);
                    groom.SetFloat("_HairDetail", 1f);
                    groom.SetFloat("_Smoothness", hair ? .28f : .37f);
                    EditorUtility.SetDirty(groom);
                    materials[i] = groom;
                    continue;
                }
                if (!hair && !original.name.StartsWith("Pig_Skin", StringComparison.Ordinal)) continue;
                string materialName = hair ? "Pig_HairLeopardBase" : "Pig_Skin";
                string path = folder + "/" + materialName + ".mat";
                Material skin = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (skin == null) { skin = new Material(shader) { name = materialName }; AssetDatabase.CreateAsset(skin, path); }
                skin.shader = shader; skin.SetColor("_BaseColor", PigAppearance.SkinColors[0]);
                skin.SetFloat("_HairInk", hair ? 1 : 0);
                skin.SetFloat("_Smoothness", .25f); EditorUtility.SetDirty(skin);
                materials[i] = skin;
            }
            renderer.sharedMaterials = materials;
        }
    }

    private static Material InstallPaintedMaterial(string name, string folder, Shader shader)
    {
        string path = folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        var color = AssetDatabase.LoadAssetAtPath<Texture2D>(PaintTextures + "Pig_Painted_BaseColor.png");
        var roughness = AssetDatabase.LoadAssetAtPath<Texture2D>(PaintTextures + "Pig_Painted_Roughness.png");
        if (color == null || roughness == null) throw new InvalidOperationException("The painted pig atlas is missing.");

        material.shader = shader;
        Color tint = Color.white;
        if (name.StartsWith("Pig_Skin", StringComparison.Ordinal))
        {
            var motifs = AssetDatabase.LoadAssetAtPath<Texture2D>(PaintTextures + "Pig_CoatMotifs.png");
            if (motifs == null) throw new InvalidOperationException("The painted coat masks are missing.");
            material.SetTexture("_CoatMotifs", motifs);
            material.SetFloat("_UseCoatMotifs", 1f);
            tint = PigAppearance.SkinColors[0];
        }
        if (name.StartsWith("Pig_FacialHair", StringComparison.Ordinal)) tint = PigAppearance.HairColors[0];
        if (name.StartsWith("Pig_InnerEar", StringComparison.Ordinal))
        {
            ColorUtility.TryParseHtmlString("#D99A9E", out var innerEar);
            tint = Color.Lerp(PigAppearance.SkinColors[0], innerEar, .28f);
        }
        if (name.StartsWith("Pig_Snout", StringComparison.Ordinal))
        {
            ColorUtility.TryParseHtmlString("#DCA4A8", out var snout);
            tint = Color.Lerp(PigAppearance.SkinColors[0], snout, .20f);
        }
        bool skinFinish = name.StartsWith("Pig_Skin", StringComparison.Ordinal);
        bool earFinish = name.StartsWith("Pig_InnerEar", StringComparison.Ordinal);
        material.SetFloat("_SkinMatte", skinFinish ? .92f : earFinish ? .62f : 0f);
        material.SetFloat("_SnoutSatin", name.StartsWith("Pig_Snout", StringComparison.Ordinal) ? 1f : 0f);
        material.SetFloat("_HornDetail", name.StartsWith("Pig_Hoof", StringComparison.Ordinal) ? 1f : 0f);
        material.SetColor("_BaseColor", tint);
        material.SetColor("_PaintedReferenceColor", tint);
        material.SetFloat("_UsePaintedAtlas", 1f);
        material.SetTexture("_PaintedColor", color);
        material.SetTexture("_PaintedRoughness", roughness);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static SkinnedMeshRenderer FindBody(GameObject visual) =>
        visual.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Body");

    private static bool HasPaintedBody(SkinnedMeshRenderer body) =>
        body.sharedMesh.GetBlendShapeIndex("Run_Belly_Compress") >= 0;

    private static void MakeHeadlessMesh(Transform visual)
    {
        var source = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Body");
        Mesh mesh = UnityEngine.Object.Instantiate(source.sharedMesh); mesh.name = "Pig First Person Body";
        Vector3[] vertices = mesh.vertices;
        var triangles = mesh.triangles;
        Matrix4x4 toVisual = visual.worldToLocalMatrix * source.transform.localToWorldMatrix;
        bool[] below = vertices.Select(v => toVisual.MultiplyPoint3x4(v).y < FirstPersonBodyTop).ToArray();
        int keptCount = 0;
        for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
        {
            triangles = mesh.GetTriangles(submesh);
            var kept = Enumerable.Range(0, triangles.Length / 3).Select(t => t * 3)
                .Where(i => below[triangles[i]] && below[triangles[i + 1]] && below[triangles[i + 2]])
                .SelectMany(i => new[] { triangles[i], triangles[i + 1], triangles[i + 2] }).ToArray();
            mesh.SetTriangles(kept, submesh, false);
            keptCount += kept.Length;
        }
        if (keptCount == 0) throw new InvalidOperationException("Empty first-person pig mesh.");
        mesh.RecalculateBounds();
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(Headless);
        if (existing == null) AssetDatabase.CreateAsset(mesh, Headless);
        else { EditorUtility.CopySerialized(mesh, existing); UnityEngine.Object.DestroyImmediate(mesh); }
    }

    public static void RefreshPlayerAnimation()
    {
        foreach (string path in new[] { SvinkiAssetPaths.NetworkPlayerPrefab, SvinkiAssetPaths.OfflinePlayerPrefab }) InstallPlayer(path);
        AssetDatabase.SaveAssets();
    }

    private static void InstallLegacyAnimation(GameObject root, PlayerAnimation animation)
    {
        Transform driver = root.transform.Find("Legacy Animation Driver");
        if (driver == null)
        {
            Transform backup = root.transform.Find("Character Visual Human Backup");
            if (backup == null) throw new InvalidOperationException("Missing previous animation rig.");
            driver = UnityEngine.Object.Instantiate(backup.gameObject, root.transform).transform;
            driver.name = "Legacy Animation Driver";
        }
        driver.gameObject.SetActive(true);
        foreach (Renderer r in driver.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        foreach (Collider c in driver.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (Light l in driver.GetComponentsInChildren<Light>(true)) l.enabled = false;
        Animator animator = driver.GetComponentInChildren<Animator>(true);
        animator.enabled = true; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(SvinkiAssetPaths.MannequinAnimations + "/Player.controller");
        AnimationClip idle = AssetDatabase.LoadAllAssetsAtPath(SvinkiAssetPaths.MannequinModels + "/UAL1_Standard.fbx").OfType<AnimationClip>().First(c => c.name.EndsWith("|Idle_Loop", StringComparison.Ordinal));
        idle.SampleAnimation(animator.gameObject, 0);
        var data = new SerializedObject(animation); data.FindProperty("animator").objectReferenceValue = animator; data.ApplyModifiedPropertiesWithoutUndo();
        animation.enabled = true;
    }

    private static void InstallPlayer(string path)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Transform pig = root.transform.Find("Character Visual Pig");
            if (pig == null)
            {
                var original = root.transform.Find("Character Visual");
                if (original != null) { original.name = "Character Visual Human Backup"; original.gameObject.SetActive(false); }
                var avatar = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
                pig = ((GameObject)PrefabUtility.InstantiatePrefab(avatar, root.transform)).transform;
                pig.name = "Character Visual Pig";
            }
            pig.SetSiblingIndex(0); pig.gameObject.SetActive(true);
            pig.localPosition = Vector3.zero; pig.localRotation = Quaternion.identity; pig.localScale = Vector3.one;
            var outfit = root.GetComponent<WorldOutfitRenderer>();
            if (outfit != null)
            {
                var data = new SerializedObject(outfit); data.FindProperty("characterVisual").objectReferenceValue = pig;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            var animation = root.GetComponent<PlayerAnimation>();
            if (animation != null) InstallLegacyAnimation(root, animation);
            var fps = root.GetComponent<FirstPersonBody>();
            if (fps == null) fps = root.AddComponent<FirstPersonBody>();
            var renderers = pig.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var firstPerson = new SerializedObject(fps);
            var body = FindBody(pig.gameObject);
            bool painted = HasPaintedBody(body);
            firstPerson.FindProperty("source").objectReferenceValue = body;
            // Share the imported blend-shape buffers with the world renderer.
            firstPerson.FindProperty("bodyMesh").objectReferenceValue = painted ? body.sharedMesh : AssetDatabase.LoadAssetAtPath<Mesh>(Headless);
            Transform model = pig.GetComponent<PigAppearance>().ModelRoot;
            firstPerson.FindProperty("paintedHeadCutoff").floatValue = painted
                ? model.InverseTransformPoint(body.bones.First(b => b.name == "Head").position).y + .045f : -1f;
            var parts = renderers.Where(r => r.name.StartsWith("Hoof_", StringComparison.Ordinal)).ToArray();
            var extras = firstPerson.FindProperty("additionalSources"); extras.arraySize = parts.Length;
            for (int i = 0; i < parts.Length; i++) extras.GetArrayElementAtIndex(i).objectReferenceValue = parts[i];
            firstPerson.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
