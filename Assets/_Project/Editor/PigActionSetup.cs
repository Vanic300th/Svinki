using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class PigActionSetup
{
    public const string SourceModel = SvinkiAssetPaths.Characters + "/Pigs/Animations/Pig_Actions.fbx";
    public const string AnimatorModel = SvinkiAssetPaths.Characters + "/Pigs/Animations/Pig_Anims.fbx";
    public const string PigModel = SvinkiAssetPaths.Characters + "/Pigs/Pig_Modular.fbx";
    public const string AnimationFolder = SvinkiAssetPaths.Characters + "/Pigs/Animations";
    public const string ClipFolder = AnimationFolder + "/Actions";
    public const string AnimatorClipFolder = AnimationFolder + "/Animator";
    public const string SetPath = AnimationFolder + "/PigAnimationSet.asset";
    public const string AvatarPrefab = "Assets/Resources/Pigs/PigAvatar.prefab";
    private const string Rig = "Pig_Rig/";
    private const string RootBone = Rig + "Root";
    private const string HipsBone = RootBone + "/Hips";
    private const float RotationTolerance = .4f;
    private const float PositionTolerance = .002f;
    private static readonly string[] PlateDishes = { "Pasta", "Noodles", "Eggs", "Beans", "Pancakes" };
    private static readonly string[] Quat = { "x", "y", "z", "w" };
    private static readonly string[] Vec = { "x", "y", "z" };

    private enum Fit { Free, Pinned, Landing }

    private static readonly (string take, Fit fit)[] AnimatorTakes =
    {
        ("Pig_Throw", Fit.Free),
        ("Pig_Eat_Walk", Fit.Free),
        ("Pig_Eat_Jog", Fit.Free),
        ("Pig_Eat_Sprint", Fit.Free),
        ("Pig_Eat_Crouch", Fit.Free),
        ("Pig_Eat_CrouchWalk", Fit.Free),
        ("Pig_Struggle", Fit.Pinned),
        ("Pig_Hook_Oven", Fit.Pinned),
        ("Pig_Hook_Spit", Fit.Pinned),
        ("Pig_Hook_Table", Fit.Pinned),
        ("Pig_Hook_Rack", Fit.Pinned),
        ("Pig_BreakFree", Fit.Landing),
        ("Pig_Escape", Fit.Free)
    };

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

        var animator = BuildAnimator(rest);
        var set = LoadSet();
        Fill(set.pickup, built, "Pig_Pickup");
        Fill(set.throwItem, animator, "Pig_Throw", AnimatorModel);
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
        Fill(set.eatWalk, animator, "Pig_Eat_Walk", AnimatorModel);
        Fill(set.eatJog, animator, "Pig_Eat_Jog", AnimatorModel);
        Fill(set.eatSprint, animator, "Pig_Eat_Sprint", AnimatorModel);
        Fill(set.eatCrouch, animator, "Pig_Eat_Crouch", AnimatorModel);
        Fill(set.eatCrouchWalk, animator, "Pig_Eat_CrouchWalk", AnimatorModel);
        foreach (var entry in new[] { set.eatWalk, set.eatJog, set.eatSprint, set.eatCrouch, set.eatCrouchWalk }) entry.upperBodyOnMove = true;
        Fill(set.struggle, animator, "Pig_Struggle", AnimatorModel);
        Fill(set.inOven, animator, "Pig_Hook_Oven", AnimatorModel);
        Fill(set.onSpit, animator, "Pig_Hook_Spit", AnimatorModel);
        Fill(set.onTable, animator, "Pig_Hook_Table", AnimatorModel);
        Fill(set.onRack, animator, "Pig_Hook_Rack", AnimatorModel);
        Fill(set.breakFree, animator, "Pig_BreakFree", AnimatorModel);
        Fill(set.escape, animator, "Pig_Escape", AnimatorModel);
        if (set.plateFoods == null || set.plateFoods.Length == 0)
            set.plateFoods = PlateDishes.Select(d => AssetDatabase.LoadAssetAtPath<FoodDefinition>(SvinkiAssetPaths.Content + "/Food/Definitions/" + d + ".asset"))
                .Where(d => d != null).ToArray();
        EditorUtility.SetDirty(set);
        AttachToAvatar(set);
        AssetDatabase.SaveAssets();

        var report = new StringBuilder("Pig action clips built:");
        foreach (var pair in built.Concat(animator))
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

    private static void Fill(PigAnimationSet.Entry entry, SortedDictionary<string, Built> built, string name, string from = SourceModel)
    {
        if (!built.TryGetValue(name, out var result)) throw new InvalidOperationException("Clip missing in " + from + ": " + name);
        entry.clip = result.clip;
        entry.bones = result.bones;
        entry.movesHips = result.hips;
    }

    private static SortedDictionary<string, Built> BuildAnimator(Dictionary<string, Pose> rest)
    {
        PrepareAnimatorImporter();
        var bind = ReadBind(AnimatorModel);
        var sources = AssetDatabase.LoadAllAssetsAtPath(AnimatorModel).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal))
            .ToDictionary(c => c.name, StringComparer.Ordinal);
        if (!AssetDatabase.IsValidFolder(AnimatorClipFolder)) AssetDatabase.CreateFolder(AnimationFolder, "Animator");
        var built = new SortedDictionary<string, Built>(StringComparer.Ordinal);
        foreach (var (take, fit) in AnimatorTakes)
            if (sources.TryGetValue(take, out var source)) built[take] = Retarget(source, rest, bind, fit);
        return built;
    }

    private static void PrepareAnimatorImporter()
    {
        var importer = AssetImporter.GetAtPath(AnimatorModel) as ModelImporter
            ?? throw new InvalidOperationException("Missing " + AnimatorModel);
        bool changed = false;
        if (importer.animationType != ModelImporterAnimationType.Generic) { importer.animationType = ModelImporterAnimationType.Generic; changed = true; }
        if (!importer.importAnimation) { importer.importAnimation = true; changed = true; }
        if (importer.animationCompression != ModelImporterAnimationCompression.Off) { importer.animationCompression = ModelImporterAnimationCompression.Off; changed = true; }
        var takes = importer.defaultClipAnimations;
        var named = importer.clipAnimations;
        bool current = named.Length == takes.Length &&
            takes.All(take => named.Any(clip => clip.takeName == take.takeName && clip.name == TakeName(take.takeName)));
        if (!current)
        {
            foreach (var take in takes) take.name = TakeName(take.takeName);
            importer.clipAnimations = takes;
            changed = true;
        }

        if (changed) importer.SaveAndReimport();
    }

    private static string TakeName(string take) => take.Substring(take.LastIndexOf('|') + 1);

    private static Dictionary<string, Pose> ReadBind(string modelPath)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath) ?? throw new InvalidOperationException("Missing " + modelPath);
        var world = new Dictionary<Transform, Matrix4x4>();
        foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.sharedMesh == null) continue;
            Matrix4x4 meshToModel = model.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            var poses = skin.sharedMesh.bindposes;
            var bones = skin.bones;
            for (int i = 0; i < bones.Length && i < poses.Length; i++)
                if (bones[i] != null && !world.ContainsKey(bones[i])) world[bones[i]] = meshToModel * poses[i].inverse;
        }

        var bind = new Dictionary<string, Pose>(StringComparer.Ordinal);
        foreach (var pair in world)
        {
            Transform bone = pair.Key;
            Matrix4x4 parent = world.TryGetValue(bone.parent, out var placed) ? placed
                : model.transform.worldToLocalMatrix * bone.parent.localToWorldMatrix;
            Matrix4x4 local = parent.inverse * pair.Value;
            bind[AnimationUtility.CalculateTransformPath(bone, model.transform)] = new Pose(local.GetColumn(3), local.rotation);
        }

        if (!bind.ContainsKey(HipsBone)) throw new InvalidOperationException(modelPath + " has no skinned pig body to read the rest pose from.");
        return bind;
    }

    private static Built Retarget(AnimationClip source, Dictionary<string, Pose> rest, Dictionary<string, Pose> bind, Fit fit)
    {
        string path = AnimatorClipFolder + "/" + source.name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, path);
        }

        clip.ClearCurves();
        clip.frameRate = source.frameRate;
        int frames = Mathf.Max(1, Mathf.RoundToInt(source.length * source.frameRate));
        float step = source.length / frames;
        var bones = new List<string>();
        bool hipsMove = false;
        var paths = AnimationUtility.GetCurveBindings(source)
            .Where(b => b.type == typeof(Transform) && b.path.StartsWith(RootBone + "/", StringComparison.Ordinal))
            .Select(b => b.path).Distinct().ToArray();
        foreach (string bonePath in paths)
        {
            if (!rest.TryGetValue(bonePath, out var target) || !bind.TryGetValue(bonePath, out var from)) continue;
            bool isHips = bonePath == HipsBone;
            var rotation = Curves(source, bonePath, "m_LocalRotation.", Quat);
            if (rotation != null)
            {
                Quaternion Sample(float t) => new Quaternion(rotation[0].Evaluate(t), rotation[1].Evaluate(t), rotation[2].Evaluate(t), rotation[3].Evaluate(t));
                Quaternion offset = target.rotation * Quaternion.Inverse(isHips && fit == Fit.Pinned ? Sample(0f) : from.rotation);
                var values = new Quaternion[frames + 1];
                float worst = 0f;
                for (int f = 0; f <= frames; f++)
                {
                    Quaternion turned = offset * Sample(f * step);
                    if (f > 0 && Quaternion.Dot(turned, values[f - 1]) < 0f) turned = new Quaternion(-turned.x, -turned.y, -turned.z, -turned.w);
                    values[f] = turned;
                    worst = Mathf.Max(worst, Quaternion.Angle(target.rotation, turned));
                }

                if (worst > RotationTolerance)
                {
                    Set(clip, bonePath, "m_LocalRotation.x", Linear(values.Select(q => q.x).ToArray(), step));
                    Set(clip, bonePath, "m_LocalRotation.y", Linear(values.Select(q => q.y).ToArray(), step));
                    Set(clip, bonePath, "m_LocalRotation.z", Linear(values.Select(q => q.z).ToArray(), step));
                    Set(clip, bonePath, "m_LocalRotation.w", Linear(values.Select(q => q.w).ToArray(), step));
                    bones.Add(bonePath);
                }
            }

            if (!isHips || fit == Fit.Pinned) continue;
            var position = Curves(source, bonePath, "m_LocalPosition.", Vec);
            if (position == null) continue;
            Vector3 At(float t) => new Vector3(position[0].Evaluate(t), position[1].Evaluate(t), position[2].Evaluate(t));
            float size = from.position.y > .001f ? target.position.y / from.position.y : 1f;
            Vector3 anchor = fit == Fit.Landing ? At(source.length) : from.position;
            var points = new Vector3[frames + 1];
            float farthest = 0f;
            for (int f = 0; f <= frames; f++)
            {
                points[f] = target.position + (At(f * step) - anchor) * size;
                farthest = Mathf.Max(farthest, Vector3.Distance(points[f], target.position));
            }

            if (farthest <= PositionTolerance) continue;
            Set(clip, bonePath, "m_LocalPosition.x", Linear(points.Select(p => p.x).ToArray(), step));
            Set(clip, bonePath, "m_LocalPosition.y", Linear(points.Select(p => p.y).ToArray(), step));
            Set(clip, bonePath, "m_LocalPosition.z", Linear(points.Select(p => p.z).ToArray(), step));
            hipsMove = true;
        }

        clip.EnsureQuaternionContinuity();
        EditorUtility.SetDirty(clip);
        return new Built { clip = clip, bones = bones.ToArray(), hips = hipsMove };
    }

    private static AnimationCurve Linear(float[] values, float step)
    {
        var keys = new Keyframe[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            float before = i > 0 ? (values[i] - values[i - 1]) / step : 0f;
            float after = i < values.Length - 1 ? (values[i + 1] - values[i]) / step : before;
            keys[i] = new Keyframe(i * step, values[i], i > 0 ? before : after, after);
        }

        return new AnimationCurve(keys);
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
