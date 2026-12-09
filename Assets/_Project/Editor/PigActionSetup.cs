using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class PigActionSetup
{
    public const string SourceModel = SvinkiAssetPaths.Characters + "/Pigs/Animations/Pig_Actions.fbx";
    public const string PigModel = SvinkiAssetPaths.Characters + "/Pigs/Pig_Modular.fbx";
    public const string AnimationFolder = SvinkiAssetPaths.Characters + "/Pigs/Animations";
    public const string ClipFolder = AnimationFolder + "/Actions";
    public const string SetPath = AnimationFolder + "/PigAnimationSet.asset";
    public const string AvatarPrefab = "Assets/Resources/Pigs/PigAvatar.prefab";
    private const string Rig = "Pig_Rig/";
    private const string RootBone = Rig + "Root";
    private const float RotationTolerance = .4f;
    private const float PositionTolerance = .002f;
    private static readonly string[] PlateDishes = { "Pasta", "Noodles", "Eggs", "Beans", "Pancakes" };
    private static readonly string[] Quat = { "x", "y", "z", "w" };
    private static readonly string[] Vec = { "x", "y", "z" };

    private struct Built
    {
        public AnimationClip clip;
        public string[] bones;
        public bool hips;
    }

    [MenuItem("Svinki/Pigs/Build pig action clips")]
    public static void BuildMenu() => Debug.Log(Build());

    public static string Build()
    {
        PrepareImporter();
        var rest = ReadRest();
        var sources = AssetDatabase.LoadAllAssetsAtPath(SourceModel).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
        if (sources.Length == 0)
            throw new InvalidOperationException("No clips in " + SourceModel + ". Run ArtSource/Pigs/Animations/build_pig_actions.py in Blender first.");
        if (!AssetDatabase.IsValidFolder(ClipFolder)) AssetDatabase.CreateFolder(AnimationFolder, "Actions");

        var built = new SortedDictionary<string, Built>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            string name = source.name.Contains("|") ? source.name.Substring(source.name.LastIndexOf('|') + 1) : source.name;
            built[name] = Convert(source, name, rest);
        }

        var set = LoadSet();
        Fill(set.pickup, built, "Pig_Pickup");
        Fill(set.throwItem, built, "Pig_Throw");
        var fidgets = new List<PigAnimationSet.Entry>();
        foreach (var pair in built.Where(p => p.Key.StartsWith("Pig_Idle_", StringComparison.Ordinal)))
        {
            var entry = set.idleFidgets?.FirstOrDefault(e => e != null && e.clip == pair.Value.clip) ??
                new PigAnimationSet.Entry { fadeIn = .3f, fadeOut = .3f };
            Fill(entry, built, pair.Key);
            fidgets.Add(entry);
        }

        set.idleFidgets = fidgets.ToArray();
        Fill(set.eatCrunchy, built, "Pig_Eat_Crunchy");
        Fill(set.eatSoft, built, "Pig_Eat_Soft");
        Fill(set.eatPlate, built, "Pig_Eat_Plate");
        Fill(set.eatDrink, built, "Pig_Eat_Drink");
        Fill(set.eatBigDish, built, "Pig_Eat_BigDish");
        Fill(set.carryHeavy, built, "Pig_Carry_Heavy");
        Fill(set.carryDrag, built, "Pig_Carry_Drag");
        Fill(set.fear, built, "Pig_Fear");
        set.fear.additive = true;
        if (set.plateFoods == null || set.plateFoods.Length == 0)
            set.plateFoods = PlateDishes.Select(d => AssetDatabase.LoadAssetAtPath<FoodDefinition>(SvinkiAssetPaths.Content + "/Food/Definitions/" + d + ".asset"))
                .Where(d => d != null).ToArray();
        EditorUtility.SetDirty(set);
        AttachToAvatar(set);
        AssetDatabase.SaveAssets();

        var report = new StringBuilder("Pig action clips built:");
        foreach (var pair in built)
            report.Append("\n  ").Append(pair.Key).Append(": ").Append(pair.Value.bones.Length).Append(" bones")
                .Append(pair.Value.hips ? ", hips move" : "").Append(", ").Append(pair.Value.clip.length.ToString("0.00")).Append(" s");
        return report.ToString();
    }

    private static void PrepareImporter()
    {
        var importer = AssetImporter.GetAtPath(SourceModel) as ModelImporter
            ?? throw new InvalidOperationException("Missing " + SourceModel);
        bool changed = false;
        if (importer.animationType != ModelImporterAnimationType.Generic) { importer.animationType = ModelImporterAnimationType.Generic; changed = true; }
        if (importer.avatarSetup != ModelImporterAvatarSetup.NoAvatar) { importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar; changed = true; }
        if (!importer.importAnimation) { importer.importAnimation = true; changed = true; }
        if (importer.animationCompression != ModelImporterAnimationCompression.Off) { importer.animationCompression = ModelImporterAnimationCompression.Off; changed = true; }
        if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
        if (changed) importer.SaveAndReimport();
    }

    private static Dictionary<string, Pose> ReadRest()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(PigModel) ?? throw new InvalidOperationException("Missing " + PigModel);
        var rest = new Dictionary<string, Pose>(StringComparer.Ordinal);
        foreach (var bone in model.GetComponentsInChildren<Transform>(true))
            rest[AnimationUtility.CalculateTransformPath(bone, model.transform)] = new Pose(bone.localPosition, bone.localRotation);
        if (!rest.ContainsKey(RootBone)) throw new InvalidOperationException(PigModel + " has no " + RootBone);
        return rest;
    }

    private static Built Convert(AnimationClip source, string name, Dictionary<string, Pose> rest)
    {
        string path = ClipFolder + "/" + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, path);
        }

        clip.ClearCurves();
        clip.frameRate = source.frameRate;
        var bindings = AnimationUtility.GetCurveBindings(source).Where(b => b.type == typeof(Transform)).ToArray();
        var paths = bindings.Select(b => b.path).Where(p => p.Length > 0).Distinct().ToArray();
        var bones = new List<string>();
        bool hipsMove = false;
        foreach (string sourcePath in paths)
        {
            string bonePath = sourcePath.StartsWith(Rig, StringComparison.Ordinal) ? sourcePath : Rig + sourcePath;
            if (!rest.TryGetValue(bonePath, out var pose)) continue;
            var rotation = Curves(source, sourcePath, "m_LocalRotation.", Quat);
            if (rotation != null)
            {
                float worst = Times(rotation).Max(t => Quaternion.Angle(pose.rotation,
                    new Quaternion(rotation[0].Evaluate(t), rotation[1].Evaluate(t), rotation[2].Evaluate(t), rotation[3].Evaluate(t))));
                if (bonePath == RootBone && worst > .5f)
                    throw new InvalidOperationException(name + ": Root is turned " + worst.ToString("0.0") +
                        "° away from Pig_Modular. The Blender export axes do not match the pig model.");
                if (worst > RotationTolerance)
                {
                    for (int i = 0; i < 4; i++) Set(clip, bonePath, "m_LocalRotation." + Quat[i], rotation[i]);
                    bones.Add(bonePath);
                }
            }

            if (!bonePath.EndsWith("/Hips", StringComparison.Ordinal)) continue;
            var position = Curves(source, sourcePath, "m_LocalPosition.", Vec);
            if (position == null) continue;
            Vector3 At(float t) => new Vector3(position[0].Evaluate(t), position[1].Evaluate(t), position[2].Evaluate(t));
            if (Vector3.Distance(At(0f), pose.position) > .05f)
                throw new InvalidOperationException(name + ": Hips start " + Vector3.Distance(At(0f), pose.position).ToString("0.000") +
                    " m away from Pig_Modular. The Blender export scale does not match the pig model.");
            if (Times(position).Max(t => Vector3.Distance(At(t), pose.position)) <= PositionTolerance) continue;
            for (int i = 0; i < 3; i++) Set(clip, bonePath, "m_LocalPosition." + Vec[i], position[i]);
            hipsMove = true;
        }

        clip.EnsureQuaternionContinuity();
        EditorUtility.SetDirty(clip);
        return new Built { clip = clip, bones = bones.ToArray(), hips = hipsMove };
    }

    private static AnimationCurve[] Curves(AnimationClip source, string path, string prefix, string[] axes)
    {
        var curves = new AnimationCurve[axes.Length];
        for (int i = 0; i < axes.Length; i++)
        {
            curves[i] = AnimationUtility.GetEditorCurve(source, EditorCurveBinding.FloatCurve(path, typeof(Transform), prefix + axes[i]));
            if (curves[i] == null) return null;
        }

        return curves;
    }

    private static IEnumerable<float> Times(AnimationCurve[] curves) =>
        curves.SelectMany(c => c.keys.Select(k => k.time)).Distinct();

    private static void Set(AnimationClip clip, string path, string property, AnimationCurve curve) =>
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property), curve);

    private static PigAnimationSet LoadSet()
    {
        var set = AssetDatabase.LoadAssetAtPath<PigAnimationSet>(SetPath);
        if (set != null) return set;
        set = ScriptableObject.CreateInstance<PigAnimationSet>();
        set.pickup.fadeIn = .1f;
        AssetDatabase.CreateAsset(set, SetPath);
        return set;
    }

    private static void Fill(PigAnimationSet.Entry entry, SortedDictionary<string, Built> built, string name)
    {
        if (!built.TryGetValue(name, out var result)) throw new InvalidOperationException("Clip missing in " + SourceModel + ": " + name);
        entry.clip = result.clip;
        entry.bones = result.bones;
        entry.movesHips = result.hips;
    }

    private static void AttachToAvatar(PigAnimationSet set)
    {
        var root = PrefabUtility.LoadPrefabContents(AvatarPrefab);
        try
        {
            var motion = root.GetComponentInChildren<PigMotion>(true) ?? throw new InvalidOperationException(AvatarPrefab + " has no PigMotion");
            var layer = motion.GetComponent<PigClipLayer>();
            bool changed = layer == null;
            if (changed) layer = motion.gameObject.AddComponent<PigClipLayer>();
            var serialized = new SerializedObject(layer);
            var animations = serialized.FindProperty("animations");
            changed |= animations.objectReferenceValue != set;
            animations.objectReferenceValue = set;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (changed) PrefabUtility.SaveAsPrefabAsset(root, AvatarPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
