using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FishNet.Component.Transforming;
using FishNet.Object;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class GrandpaSetup
{
    public const string Folder = SvinkiAssetPaths.Characters + "/Grandpa";
    public const string ModelPath = Folder + "/Grandpa_v2.fbx";
    public const string ControllerPath = Folder + "/Animations/Grandpa.controller";
    public const string UpperBodyMaskPath = Folder + "/Animations/GrandpaUpperBody.mask";
    public const string WeaponPath = Folder + "/Weapons/Weapon_WalkingStick_v2.fbx";
    public const string PrefabPath = SvinkiAssetPaths.OnlinePrefabs + "/Grandpa.prefab";
    public const string TuningPath = "Assets/Resources/" + GrandpaTuning.ResourcePath + ".asset";
    public const string PigStruggleSource = SvinkiAssetPaths.Characters + "/Pigs/Animations/Pig_Anims.fbx";
    public const string PigStruggleTake = "Pig_Struggle";
    public const string PigStruggleClip = SvinkiAssetPaths.Characters + "/Pigs/Animations/Pig_Struggle_Carried.anim";
    public const string HouseNavMeshPath = SvinkiAssetPaths.Environment + "/GrandpasHouse/Navigation/HouseGrandpa.asset";
    public const string GameplayRootName = "Grandpa's Fridge - gameplay";
    public const string HouseThingsName = "House things";

    public const float AgentHeight = 3.6f;
    public const float AgentRadius = 0.7f;

    private const string RoomShellPrefix = "Room_";
    private const string RoomDoorPrefix = "Door_";
    private const float WallProbeHeight = 1f;

    private static readonly string[] OneShots =
    {
        "Catch", "Catch_Miss", "Melee_Chop", "Jump",
        "Release_Fire", "Release_Floor", "Release_Table", "Release_Throw",
        "Shotgun_Reload", "Shotgun_Shoot",
        "Emote_FistShake", "Emote_Fuck", "Emote_HairPull", "Emote_Happy", "Emote_Stomp", "Emote_OutOfBreath_Out",
        "Slip_Fall", "Trip_Fall"
    };

    [MenuItem("Svinki/Grandpa's Fridge/Build Grandpa Prefab")]
    public static void BuildAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        int agentType = EnsureAgentType();
        AnimationClip struggle = BuildPigStruggleClip();
        GrandpaTuning tuning = EnsureTuning();
        if (tuning.pigStruggleClip != struggle)
        {
            tuning.pigStruggleClip = struggle;
            EditorUtility.SetDirty(tuning);
        }
        AnimatorController controller = BuildController();
        BuildPrefab(controller, agentType);
        EnsurePigCapture();
        AssetDatabase.SaveAssets();
        EditorApplication.ExecuteMenuItem("Tools/Fish-Networking/Utility/Refresh Default Prefabs");
        AssetDatabase.SaveAssets();
        Debug.Log("Grandpa's Fridge: agent type, tuning, controller and prefab are up to date.");
    }

    public static void EnsurePigCapture()
    {
        foreach (string path in new[] { SvinkiAssetPaths.NetworkPlayerPrefab, SvinkiAssetPaths.OfflinePlayerPrefab })
        {
            GameObject pig = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (pig.GetComponent<PigCapture>() != null) continue;
                pig.AddComponent<PigCapture>();
                PrefabUtility.SaveAsPrefabAsset(pig, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(pig); }
        }
    }

    public static int EnsureAgentType()
    {
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
        var names = settings.FindProperty("m_SettingNames");
        var entries = settings.FindProperty("m_Settings");
        int index = -1;
        for (int i = 0; i < names.arraySize; i++)
            if (names.GetArrayElementAtIndex(i).stringValue == GrandpaTuning.AgentTypeName) { index = i; break; }

        if (index < 0)
        {
            int created = NavMesh.CreateSettings().agentTypeID;
            settings.Update();
            names = settings.FindProperty("m_SettingNames");
            entries = settings.FindProperty("m_Settings");
            for (int i = 0; i < entries.arraySize; i++)
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("agentTypeID").intValue == created) { index = i; break; }
            if (index < 0) throw new InvalidOperationException("Unity did not register the new NavMesh agent type.");
            while (names.arraySize <= index) names.InsertArrayElementAtIndex(names.arraySize);
            names.GetArrayElementAtIndex(index).stringValue = GrandpaTuning.AgentTypeName;
        }

        var entry = entries.GetArrayElementAtIndex(index);
        entry.FindPropertyRelative("agentRadius").floatValue = AgentRadius;
        entry.FindPropertyRelative("agentHeight").floatValue = AgentHeight;
        entry.FindPropertyRelative("agentSlope").floatValue = 45f;
        entry.FindPropertyRelative("agentClimb").floatValue = 0.75f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        return entry.FindPropertyRelative("agentTypeID").intValue;
    }

    public static GrandpaTuning EnsureTuning()
    {
        var tuning = AssetDatabase.LoadAssetAtPath<GrandpaTuning>(TuningPath);
        if (tuning != null) return tuning;
        SvinkiAssetPaths.EnsureFolder(TuningPath.Substring(0, TuningPath.LastIndexOf('/')));
        tuning = ScriptableObject.CreateInstance<GrandpaTuning>();
        AssetDatabase.CreateAsset(tuning, TuningPath);
        return tuning;
    }

    public static AnimatorController BuildController()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__preview", StringComparison.Ordinal))
            .ToDictionary(clip => clip.name);
        AnimationClip Clip(string name) => clips.TryGetValue(name, out var clip) ? clip
            : throw new InvalidOperationException("Grandpa clip missing: " + name + ". Re-import " + ModelPath + ".");

        string folder = ControllerPath.Substring(0, ControllerPath.LastIndexOf('/'));
        SvinkiAssetPaths.EnsureFolder(folder);
        AvatarMask upperBody = BuildUpperBodyMask();

        string scratchFolder = folder + "/Rebuild";
        string scratch = scratchFolder + "/" + Path.GetFileName(ControllerPath);
        AssetDatabase.DeleteAsset(scratchFolder);
        SvinkiAssetPaths.EnsureFolder(scratchFolder);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(scratch);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter(new AnimatorControllerParameter { name = "LocomotionRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        controller.AddParameter("Gait", AnimatorControllerParameterType.Float);

        BlendTree Tree(string name, string parameter)
        {
            var tree = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = parameter, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, controller);
            return tree;
        }
        BlendTree Walk(string name, string idle, string walk)
        {
            BlendTree tree = Tree(name, "Speed");
            tree.AddChild(Clip(idle), 0f);
            tree.AddChild(Clip(walk), 1f);
            return tree;
        }

        var machine = controller.layers[0].stateMachine;
        BlendTree gaits = Tree(GrandpaAnimator.LocomotionState, "Gait");
        gaits.AddChild(Walk("Normal", "Idle", "Walk"), 0f);
        gaits.AddChild(Walk("Carry", "Carry_Idle", "Carry_Walk"), 1f);
        gaits.AddChild(Walk("Crouch", "Crouch_Idle", "Crouch_Walk"), 2f);
        var locomotion = machine.AddState(GrandpaAnimator.LocomotionState, new Vector3(300, 0));
        locomotion.motion = gaits;
        locomotion.speedParameterActive = true;
        locomotion.speedParameter = "LocomotionRate";
        machine.defaultState = locomotion;

        for (int i = 0; i < OneShots.Length; i++)
        {
            var state = machine.AddState(OneShots[i], new Vector3(650, i * 55 - 200));
            state.motion = Clip(OneShots[i]);
            Return(state, locomotion, 0.92f, 0.15f);
        }

        var breathIn = machine.AddState("Emote_OutOfBreath_In", new Vector3(950, 0));
        breathIn.motion = Clip("Emote_OutOfBreath_In");
        var breathLoop = machine.AddState("Emote_OutOfBreath", new Vector3(950, 60));
        breathLoop.motion = Clip("Emote_OutOfBreath");
        Return(breathIn, breathLoop, 1f, 0.05f);

        var aim = machine.AddState("Shotgun_Aim", new Vector3(950, 120));
        aim.motion = Clip("Shotgun_Aim");

        var upperMachine = new AnimatorStateMachine { name = "Upper body", hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(upperMachine, controller);
        var empty = upperMachine.AddState(GrandpaAnimator.EmptyState, new Vector3(300, 0));
        upperMachine.defaultState = empty;
        var sweep = upperMachine.AddState("Melee_Sweep", new Vector3(300, 80));
        sweep.motion = Clip("Melee_Sweep");
        Return(sweep, empty, 0.85f, 0.12f);
        controller.AddLayer(new AnimatorControllerLayer
        {
            name = "Upper body", defaultWeight = 1f, avatarMask = upperBody,
            blendingMode = AnimatorLayerBlendingMode.Override, stateMachine = upperMachine
        });

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        if (File.Exists(ControllerPath))
        {
            File.Copy(scratch, ControllerPath, true);
            AssetDatabase.ImportAsset(ControllerPath, ImportAssetOptions.ForceUpdate);
        }
        else AssetDatabase.MoveAsset(scratch, ControllerPath);
        AssetDatabase.DeleteAsset(scratchFolder);
        return AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
    }

    private static void Return(AnimatorState from, AnimatorState to, float exitTime, float duration)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = true;
        transition.exitTime = exitTime;
        transition.hasFixedDuration = true;
        transition.duration = duration;
    }

    private static AvatarMask BuildUpperBodyMask()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath);
        if (mask == null)
        {
            SvinkiAssetPaths.EnsureFolder(UpperBodyMaskPath.Substring(0, UpperBodyMaskPath.LastIndexOf('/')));
            mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, UpperBodyMaskPath);
        }
        var paths = new List<string>();
        foreach (Transform bone in model.GetComponentsInChildren<Transform>(true))
            if (bone != model.transform) paths.Add(AnimationUtility.CalculateTransformPath(bone, model.transform));
        mask.transformCount = paths.Count;
        for (int i = 0; i < paths.Count; i++)
        {
            mask.SetTransformPath(i, paths[i]);
            mask.SetTransformActive(i, paths[i].EndsWith("/Spine", StringComparison.Ordinal) || paths[i].Contains("/Spine/"));
        }
        EditorUtility.SetDirty(mask);
        return mask;
    }

    public static AnimationClip BuildPigStruggleClip()
    {
        var source = AssetDatabase.LoadAllAssetsAtPath(PigStruggleSource).OfType<AnimationClip>()
            .FirstOrDefault(clip => clip.name == PigStruggleTake)
            ?? throw new InvalidOperationException("Pig clip missing: " + PigStruggleTake + ". Re-import " + PigStruggleSource + ".");
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(PigStruggleClip);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, PigStruggleClip);
        }
        clip.ClearCurves();
        clip.frameRate = source.frameRate;
        // The carried take uses the same joint axes as the current rig. Its
        // position and scale curves belong to the old model's bone lengths.
        foreach (var binding in AnimationUtility.GetCurveBindings(source))
        {
            if (!binding.path.StartsWith("Pig_Rig/Root/", StringComparison.Ordinal) ||
                !binding.propertyName.StartsWith("m_LocalRotation.", StringComparison.Ordinal)) continue;
            AnimationUtility.SetEditorCurve(clip, binding, AnimationUtility.GetEditorCurve(source, binding));
        }
        clip.EnsureQuaternionContinuity();
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    public static GameObject BuildPrefab(RuntimeAnimatorController controller, int agentType)
    {
        var tuning = EnsureTuning();
        Scene workspace = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Grandpa");
        SceneManager.MoveGameObjectToScene(root, workspace);
        try
        {
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0, AgentHeight / 2f, 0);
            capsule.height = AgentHeight;
            capsule.radius = AgentRadius;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.agentTypeID = agentType;
            agent.radius = AgentRadius;
            agent.height = AgentHeight;
            agent.speed = tuning.patrolSpeed;
            agent.acceleration = tuning.acceleration;
            agent.angularSpeed = tuning.angularSpeed;
            agent.stoppingDistance = 0.3f;
            agent.autoBraking = true;
            agent.enabled = false;

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            Transform Bone(string name) => model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
            Transform weaponSocket = Bone("WeaponSocket_R");
            var weaponAsset = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath);
            if (weaponSocket != null && weaponAsset != null)
            {
                var weapon = (GameObject)PrefabUtility.InstantiatePrefab(weaponAsset, weaponSocket);
                weapon.name = "Weapon";
                weapon.transform.localPosition = Vector3.zero;
                weapon.transform.localRotation = Quaternion.identity;
                weapon.transform.localScale = Vector3.one / weaponSocket.lossyScale.x;
                foreach (var collider in weapon.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            }

            var visuals = root.AddComponent<GrandpaAnimator>();
            var visualData = new SerializedObject(visuals);
            visualData.FindProperty("animator").objectReferenceValue = animator;
            visualData.FindProperty("pigSocket").objectReferenceValue = Bone("PigSocket");
            visualData.FindProperty("head").objectReferenceValue = Bone("Head");
            visualData.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<GrandpaBrain>();
            var networkObject = root.AddComponent<NetworkObject>();
            var previous = AssetDatabase.LoadAssetAtPath<NetworkObject>(PrefabPath);
            if (previous != null && previous.AssetPathHash != 0)
            {
                var objectData = new SerializedObject(networkObject);
                SerializedProperty hash = objectData.FindProperty("<AssetPathHash>k__BackingField");
                if (hash != null)
                {
                    hash.ulongValue = previous.AssetPathHash;
                    objectData.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            var networkTransform = root.AddComponent<NetworkTransform>();
            var transformData = new SerializedObject(networkTransform);
            transformData.FindProperty("_synchronizeScale").boolValue = false;
            transformData.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<NetworkGrandpa>();

            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(workspace);
        }
    }

    [MenuItem("Svinki/Grandpa's Fridge/Prepare house")]
    public static void PrepareHouseMenu() => Debug.Log(PrepareHouse());

    public static string PrepareHouse()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) throw new InvalidOperationException("Build the Grandpa prefab first.");
        int agentType = EnsureAgentType();

        string scenePath = SvinkiAssetPaths.GrandpaHouseScene;
        Scene house = SceneManager.GetSceneByPath(scenePath);
        bool opened = !house.IsValid() || !house.isLoaded;
        if (opened) house = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        else if (house.isDirty) throw new InvalidOperationException("Save or discard the house changes first.");
        Scene previous = SceneManager.GetActiveScene();
        try
        {
            SceneManager.SetActiveScene(house);
            GameObject built = house.GetRootGameObjects().FirstOrDefault(g => g.name == GrandpaHouseBuilder.RootName);
            if (built == null) throw new InvalidOperationException("Build the house first: Svinki > Grandpa's Fridge > Build house.");
            Transform building = built.transform;
            Physics.SyncTransforms();

            GameObject gameplay = house.GetRootGameObjects().FirstOrDefault(g => g.name == GameplayRootName);
            if (gameplay == null)
            {
                gameplay = new GameObject(GameplayRootName);
                SceneManager.MoveGameObjectToScene(gameplay, house);
            }

            Transform Named(string name) => building.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
            Transform grandpaSpawn = Named("GrandpaSpawn");
            Transform routes = Named(GrandpaHouseBuilder.RoutesName);
            int routeCount = routes != null ? routes.childCount : 0;
            var layout = gameplay.GetComponent<HouseLayout>();
            if (layout == null) layout = gameplay.AddComponent<HouseLayout>();
            var layoutData = new SerializedObject(layout);
            SetArray(layoutData.FindProperty("pigSpawns"), Enumerable.Range(0, 6).Select(i => Named("PlayerSpawn" + i)).Where(t => t != null));
            SetArray(layoutData.FindProperty("patrolPoints"), routes != null ? routes.Cast<Transform>() : Enumerable.Empty<Transform>());
            layoutData.FindProperty("grandpaSpawn").objectReferenceValue = grandpaSpawn;
            layoutData.ApplyModifiedPropertiesWithoutUndo();

            NavMeshSurface surface = building.GetComponents<NavMeshSurface>().FirstOrDefault(s => s.agentTypeID == agentType);
            if (surface == null) surface = building.gameObject.AddComponent<NavMeshSurface>();
            surface.agentTypeID = agentType;
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.12f;
            HouseDoor[] cupboardDoors = building.GetComponentsInChildren<HouseDoor>(true);
            foreach (HouseDoor door in cupboardDoors) door.Turn(0f);
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            foreach (HouseDoor door in cupboardDoors)
            {
                if (!door.StartsOpen) continue;
                door.Turn(1f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(door.transform);
            }
            Physics.SyncTransforms();
            SvinkiAssetPaths.EnsureFolder(HouseNavMeshPath.Substring(0, HouseNavMeshPath.LastIndexOf('/')));
            var stored = AssetDatabase.LoadAssetAtPath<NavMeshData>(HouseNavMeshPath);
            if (stored == null) AssetDatabase.CreateAsset(surface.navMeshData, HouseNavMeshPath);
            else
            {
                EditorUtility.CopySerialized(surface.navMeshData, stored);
                stored.name = Path.GetFileNameWithoutExtension(HouseNavMeshPath);
                surface.RemoveData();
                surface.navMeshData = stored;
                surface.AddData();
                EditorUtility.SetDirty(stored);
            }
            AssetDatabase.SaveAssetIfDirty(surface.navMeshData);

            var filter = new NavMeshQueryFilter { agentTypeID = agentType, areaMask = NavMesh.AllAreas };
            Vector3 start = grandpaSpawn != null ? grandpaSpawn.position : Vector3.zero;
            if (!NavMesh.SamplePosition(start, out NavMeshHit startHit, 3f, filter))
                throw new InvalidOperationException("Grandpa's spawn point is not on his NavMesh.");

            GameObject grandpa = gameplay.transform.Cast<Transform>().Select(t => t.gameObject)
                .FirstOrDefault(g => PrefabUtility.GetCorrespondingObjectFromSource(g) == prefab);
            if (grandpa == null) grandpa = (GameObject)PrefabUtility.InstantiatePrefab(prefab, gameplay.transform);
            grandpa.name = "Grandpa";
            grandpa.transform.SetPositionAndRotation(startHit.position, grandpaSpawn != null ? grandpaSpawn.rotation : Quaternion.identity);

            Transform clock = gameplay.transform.Find("House round");
            if (clock == null)
            {
                clock = new GameObject("House round").transform;
                clock.SetParent(gameplay.transform, false);
            }
            if (clock.GetComponent<NetworkObject>() == null) clock.gameObject.AddComponent<NetworkObject>();
            if (clock.GetComponent<HouseRound>() == null) clock.gameObject.AddComponent<HouseRound>();

            if (gameplay.GetComponent<HouseNoise>() == null) gameplay.AddComponent<HouseNoise>();
            if (gameplay.GetComponent<HouseTraces>() == null) gameplay.AddComponent<HouseTraces>();

            Transform loose = gameplay.transform.Find(HouseThingsName);
            if (loose == null)
            {
                loose = new GameObject(HouseThingsName).transform;
                loose.SetParent(gameplay.transform, false);
            }
            if (loose.GetComponent<NetworkObject>() == null) loose.gameObject.AddComponent<NetworkObject>();
            var things = loose.GetComponent<HouseThings>();
            if (things == null) things = loose.gameObject.AddComponent<HouseThings>();
            string bodies = GrandpaThingSetup.Prepare(building);
            var thingsData = new SerializedObject(things);
            SetArray(thingsData.FindProperty("things"), building.GetComponentsInChildren<HouseThing>(true));
            thingsData.ApplyModifiedPropertiesWithoutUndo();
            var doors = loose.GetComponent<HouseDoors>();
            if (doors == null) doors = loose.gameObject.AddComponent<HouseDoors>();
            var doorsData = new SerializedObject(doors);
            SetArray(doorsData.FindProperty("leaves"), building.GetComponentsInChildren<HouseDoor>(true));
            doorsData.ApplyModifiedPropertiesWithoutUndo();

            Transform Child(Transform parent, string name)
            {
                Transform child = parent.Find(name);
                if (child != null) return child;
                child = new GameObject(name).transform;
                child.SetParent(parent, false);
                return child;
            }
            bool OnHisFloor(Vector3 wanted, out Vector3 snapped)
            {
                bool found = NavMesh.SamplePosition(wanted, out NavMeshHit hit, 1.5f, filter) && Mathf.Abs(hit.position.y - wanted.y) < 1f;
                snapped = found ? hit.position : wanted;
                return found;
            }

            var reachPath = new NavMeshPath();
            bool Reachable(Vector3 point) => NavMesh.CalculatePath(startHit.position, point, filter, reachPath) &&
                reachPath.status == NavMeshPathStatus.PathComplete;
            void Clear(Transform parent)
            {
                for (int i = parent.childCount - 1; i >= 0; i--) Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
            Transform naps = Child(gameplay.transform, "Doze points");
            Clear(naps);
            var dozePoints = new List<Transform>();
            void Nap(string name, Vector3 wanted, float yaw)
            {
                if (!OnHisFloor(wanted, out Vector3 position) || !Reachable(position)) return;
                Transform point = Child(naps, name);
                point.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                dozePoints.Add(point);
            }
            Transform dozeMarkers = Named(GrandpaHouseBuilder.DozeMarkersName);
            if (dozeMarkers != null)
                foreach (Transform marker in dozeMarkers) Nap(marker.name, marker.position, marker.eulerAngles.y);
            layoutData.Update();
            SetArray(layoutData.FindProperty("dozePoints"), dozePoints);
            layoutData.ApplyModifiedPropertiesWithoutUndo();

            Transform hides = Child(gameplay.transform, "Hiding spots");
            Clear(hides);
            int hidingSpots = 0;
            bool Walled(Vector3 standing, Vector3 center)
            {
                Vector3 from = standing + Vector3.up * WallProbeHeight;
                Vector3 line = new Vector3(center.x, from.y, center.z) - from;
                float length = line.magnitude;
                if (length < 0.01f) return false;
                foreach (RaycastHit hit in Physics.RaycastAll(from, line / length, length, ~0, QueryTriggerInteraction.Ignore))
                {
                    GameObject shell = PrefabUtility.GetOutermostPrefabInstanceRoot(hit.collider.gameObject);
                    if (shell != null && (shell.name.StartsWith(RoomShellPrefix) || shell.name.StartsWith(RoomDoorPrefix))) return true;
                }
                return false;
            }
            bool LookOut(Vector3 center, float floor, out Vector3 standing)
            {
                standing = center;
                float best = float.PositiveInfinity;
                bool clearFound = false;
                for (float radius = 1.5f; radius <= 5.01f; radius += 0.5f)
                    for (int step = 0; step < 24; step++)
                    {
                        Vector3 wanted = center + Quaternion.Euler(0f, step * 15f, 0f) * Vector3.forward * radius;
                        wanted.y = floor;
                        if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 0.4f, filter) || Mathf.Abs(hit.position.y - wanted.y) > 0.6f) continue;
                        if (!Reachable(hit.position) || Walled(hit.position, center)) continue;
                        Vector3 eye = hit.position + Vector3.up * 1.2f;
                        bool clear = !Physics.Linecast(eye, center, ~0, QueryTriggerInteraction.Ignore);
                        float distance = Vector3.Distance(hit.position, center);
                        if (clear && !clearFound || clear == clearFound && distance < best)
                        {
                            clearFound |= clear;
                            best = distance;
                            standing = hit.position;
                        }
                    }
                return !float.IsPositiveInfinity(best);
            }
            bool InFront(Vector3 center, float floor, HouseDoor[] fronts, out Vector3 standing)
            {
                standing = center;
                if (fronts.Length == 0) return false;
                Vector3 face = Vector3.zero;
                foreach (HouseDoor front in fronts) face += front.GetComponent<Collider>().bounds.center;
                Vector3 outward = face / fronts.Length - center;
                outward.y = 0f;
                float depth = outward.magnitude;
                if (depth < 0.05f) return false;
                for (float beyond = 1.5f; beyond <= 3.01f; beyond += 0.5f)
                {
                    Vector3 wanted = center + outward / depth * (depth + beyond);
                    wanted.y = floor;
                    if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 0.7f, filter) || Mathf.Abs(hit.position.y - wanted.y) > 0.9f) continue;
                    if (!Reachable(hit.position) || Walled(hit.position, center)) continue;
                    standing = hit.position;
                    return true;
                }
                return false;
            }
            void Hide(string name, Vector3 center, Vector3 size, Quaternion turn, Transform owner, float floor)
            {
                var area = new Bounds(center, Vector3.zero);
                for (int corner = 0; corner < 8; corner++)
                    area.Encapsulate(center + turn * Vector3.Scale(size * 0.5f,
                        new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f)));
                area.Expand(0.1f);
                HouseDoor[] fronts = owner == null ? new HouseDoor[0] : owner.GetComponentsInChildren<HouseDoor>(true)
                    .Where(front => front.GetComponent<Collider>() != null && front.GetComponent<Collider>().bounds.Intersects(area)).ToArray();
                if (!InFront(center, floor, fronts, out Vector3 standing) && !LookOut(center, floor, out standing)) return;
                Transform spot = Child(owner != null ? owner : hides, name);
                spot.SetPositionAndRotation(center, turn);
                spot.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
                var zone = spot.GetComponent<BoxCollider>();
                if (zone == null) zone = spot.gameObject.AddComponent<BoxCollider>();
                zone.isTrigger = true;
                zone.center = Vector3.zero;
                Vector3 grown = spot.lossyScale;
                zone.size = new Vector3(size.x / grown.x, size.y / grown.y, size.z / grown.z);
                var hiding = spot.GetComponent<HidingSpot>();
                if (hiding == null) hiding = spot.gameObject.AddComponent<HidingSpot>();
                Transform check = Child(spot, "Check point");
                Vector3 look = center - standing; look.y = 0f;
                check.SetPositionAndRotation(standing, look.sqrMagnitude > 0.001f ? Quaternion.LookRotation(look) : Quaternion.identity);
                var hidingData = new SerializedObject(hiding);
                hidingData.FindProperty("checkPoint").objectReferenceValue = check;
                hidingData.FindProperty("requiresCrouch").boolValue = false;
                SetArray(hidingData.FindProperty("doors"), fronts);
                hidingData.ApplyModifiedPropertiesWithoutUndo();
                hidingSpots++;
            }
            foreach (HidingSpot old in building.GetComponentsInChildren<HidingSpot>(true)) Object.DestroyImmediate(old.gameObject);
            Transform hideMarkers = Named(GrandpaHouseBuilder.HideMarkersName);
            if (hideMarkers != null)
                foreach (Transform marker in hideMarkers)
                    Hide(marker.name, marker.position, marker.localScale, Quaternion.identity, null, marker.position.y - 0.9f);
            foreach (Transform box in building.GetComponentsInChildren<Transform>(true).Where(part => part.name.StartsWith(GrandpaHouseKitColliders.HidePrefix)))
            {
                GameObject owner = PrefabUtility.GetOutermostPrefabInstanceRoot(box.gameObject);
                float floor = owner != null ? owner.transform.position.y : box.position.y - 0.9f;
                Hide("Hiding place " + box.name, box.position, box.lossyScale, box.rotation, owner != null ? owner.transform : box.parent, floor);
            }

            var unreachable = new List<string>();
            var path = new NavMeshPath();
            foreach (Transform point in (routes != null ? routes.Cast<Transform>() : Enumerable.Empty<Transform>())
                .Concat(new[] { Named("PlayerSpawn1") }.Where(t => t != null)))
            {
                bool reached = NavMesh.SamplePosition(point.position, out NavMeshHit end, 2.5f, filter) &&
                    NavMesh.CalculatePath(startHit.position, end.position, filter, path) && path.status == NavMeshPathStatus.PathComplete;
                if (!reached) unreachable.Add(point.name);
            }

            string food = GrandpaFoodSetup.Place(gameplay.transform, loose.gameObject, filter);
            string capture = GrandpaCaptureSetup.Place(gameplay.transform, building, loose.gameObject, filter, startHit.position);
            string round = GrandpaRoundSetup.Place(gameplay.transform, building);
            AssignSceneIds(house);
            EditorSceneManager.MarkSceneDirty(house);
            EditorSceneManager.SaveScene(house);
            return "House prepared: Grandpa NavMesh baked, " + routeCount + " route points, " +
                dozePoints.Count + " doze points, " + hidingSpots + " hiding spots, " + bodies + ", " + food + ", " + capture + ", " + round + ", " +
                (unreachable.Count == 0 ? "every route point is reachable." : "UNREACHABLE: " + string.Join(", ", unreachable));
        }
        finally
        {
            if (previous.IsValid() && previous != house) SceneManager.SetActiveScene(previous);
            if (opened) EditorSceneManager.CloseScene(house, true);
        }
    }

    private static void SetArray(SerializedProperty property, IEnumerable<Object> values)
    {
        Object[] items = values.ToArray();
        property.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    private static void AssignSceneIds(Scene scene)
    {
        MethodInfo create = typeof(NetworkObject).GetMethod("CreateSceneId", BindingFlags.Static | BindingFlags.NonPublic);
        MethodInfo serialize = typeof(NetworkObject).GetMethod("ReserializeEditorSetValues", BindingFlags.Instance | BindingFlags.NonPublic);
        if (create == null || serialize == null) throw new InvalidOperationException("FishNet scene ID API changed.");
        create.Invoke(null, new object[] { scene, false, 0 });
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (NetworkObject networkObject in root.GetComponentsInChildren<NetworkObject>(true))
                serialize.Invoke(networkObject, new object[] { true, false });
    }
}
