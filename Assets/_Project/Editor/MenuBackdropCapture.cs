using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class MenuBackdropCapture
{
    private const string HouseScene = "Assets/_Project/Scenes/Gameplay/GrandpasHouse.unity";
    private const string PicturePath = "Assets/_Project/Content/UI/ProjectSvin/MenuBackdrop_GrandpasHouse.png";
    private const string PictureMaterialPath = "Assets/_Project/Content/UI/ProjectSvin/MenuBackdrop_GrandpasHouse.mat";
    private const string FrontMaterialPath = "Assets/_Project/Content/UI/ProjectSvin/MenuBackdrop_GrandpasHouse_Front.mat";
    private const string BackdropPath = "Assets/Resources/UI/MenuBackdrop.asset";
    private const string GrandpaModelPath = "Assets/_Project/Content/Characters/Grandpa/Grandpa_v2.fbx";
    private const string GrandpaAnimatorPath = "Assets/_Project/Content/Characters/Grandpa/Animations/Grandpa.controller";
    private const string UnlitShader = "Universal Render Pipeline/Unlit";
    private const string GlassMaterial = "M_Glass_Window";
    private const string HouseRoot = "Grandpa's house";
    private const string GroundFloor = "Ground floor";
    private const int Width = 3200, Height = 1800;
    private const byte GlassAlpha = 56;
    private const float EntranceAhead = 0.5f, EntranceHeight = 1.7f, EntranceTilt = 0.06f, EntranceFov = 55f;
    private const float WalkInside = 0.85f, BodyRadius = 0.35f, WalkBeyond = 1.6f, SameStop = 0.4f;

    private sealed class Walk
    {
        public Vector3 origin, along;
        public float from, to;
        public float[] stops;
    }

    [MenuItem("Svinki/Меню/Фон с домом деда: снять от входа")]
    private static void FromEntrance()
    {
        if (!OpenHouse()) return;
        Scene scene = SceneManager.GetActiveScene();
        int count = Mathf.Max(1, HouseLayout.PigSpawnCount(scene));
        Vector3 centre = Vector3.zero;
        for (int i = 0; i < count; i++) centre += HouseLayout.PigSpawn(scene, i);
        centre /= count;
        Vector3 forward = Flat(HouseLayout.PigFacing(scene, centre) * Vector3.forward);
        Physics.SyncTransforms();
        Vector3 feet = centre;
        if (Physics.Raycast(centre + Vector3.up * 3f, Vector3.down, out RaycastHit floor, 10f, ~0, QueryTriggerInteraction.Ignore)) feet = floor.point;
        Vector3 position = feet + forward * EntranceAhead + Vector3.up * EntranceHeight;
        Capture(position, Quaternion.LookRotation((forward + Vector3.down * EntranceTilt).normalized, Vector3.up), EntranceFov, null);
    }

    [MenuItem("Svinki/Меню/Фон с домом деда: снять из окна Scene")]
    private static void FromSceneView()
    {
        SceneView sceneView = SceneView.lastActiveSceneView;
        if (SceneManager.GetActiveScene().path != HouseScene || sceneView == null)
        {
            EditorUtility.DisplayDialog("Фон меню", "Открой сцену GrandpasHouse, поставь вид в окне Scene так, как должен выглядеть фон, и запусти команду ещё раз.", "OK");
            return;
        }
        Transform eye = sceneView.camera.transform;
        Capture(eye.position, eye.rotation, sceneView.cameraSettings.fieldOfView, SelectedWindow());
    }

    [MenuItem("Svinki/Меню/Фон с домом деда: переснять с тем же видом")]
    private static void Again()
    {
        var backdrop = AssetDatabase.LoadAssetAtPath<MenuBackdrop>(BackdropPath);
        if (backdrop == null || Quaternion.Dot(backdrop.cameraRotation, backdrop.cameraRotation) < 0.5f)
        {
            EditorUtility.DisplayDialog("Фон меню", "Фон ещё ни разу не снимали. Сначала сними его от входа или из окна Scene.", "OK");
            return;
        }
        bool opened = SceneManager.GetActiveScene().path == HouseScene;
        MeshRenderer window = opened ? SelectedWindow() : null;
        if (!OpenHouse()) return;
        Capture(backdrop.cameraPosition, backdrop.cameraRotation, backdrop.fieldOfView, window);
    }

    [MenuItem("Svinki/Меню/Фон с домом деда: выключить")]
    private static void Disable()
    {
        var backdrop = AssetDatabase.LoadAssetAtPath<MenuBackdrop>(BackdropPath);
        if (backdrop == null) return;
        backdrop.live = false;
        EditorUtility.SetDirty(backdrop);
        AssetDatabase.SaveAssets();
    }

    private static bool OpenHouse()
    {
        if (SceneManager.GetActiveScene().path == HouseScene) return true;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
        EditorSceneManager.OpenScene(HouseScene, OpenSceneMode.Single);
        return true;
    }

    private static void Capture(Vector3 position, Quaternion rotation, float fieldOfView, MeshRenderer chosen)
    {
        MenuBackdrop backdrop = Backdrop();
        Vector3 sway = backdrop.swayDegrees;
        float pictureFieldOfView = Mathf.Min(120f, fieldOfView + 2f * (Mathf.Max(sway.x, sway.y) + sway.z + 1.5f));
        var holder = new GameObject("Menu backdrop camera") { hideFlags = HideFlags.HideAndDontSave };
        MeshRenderer window;
        Walk walk;
        try
        {
            holder.transform.SetPositionAndRotation(position, rotation);
            var eye = holder.AddComponent<Camera>();
            eye.fieldOfView = fieldOfView;
            eye.aspect = (float)Width / Height;
            eye.nearClipPlane = 0.05f;
            eye.farClipPlane = 500f;

            Physics.SyncTransforms();
            window = chosen != null ? chosen : BestWindow(eye);
            walk = window != null ? PlanWalk(eye, window) : null;

            eye.fieldOfView = pictureFieldOfView;
            Color32[] colour = Shoot(eye, true);
            Color32[] glass = ShootGlass(eye);
            for (int i = 0; i < colour.Length; i++)
            {
                Color32 mark = glass[i];
                colour[i].a = mark.r > 170 && mark.b > 170 && mark.g < 100 ? GlassAlpha : (byte)255;
            }
            var shot = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            shot.SetPixels32(colour);
            shot.Apply();
            File.WriteAllBytes(PicturePath, shot.EncodeToPNG());
            Object.DestroyImmediate(shot);
        }
        finally
        {
            Object.DestroyImmediate(holder);
        }

        Store(backdrop, position, rotation, fieldOfView, pictureFieldOfView, walk);
        if (window != null)
        {
            Selection.activeGameObject = window.gameObject;
            EditorGUIUtility.PingObject(window.gameObject);
            Debug.Log("Фон меню снят: дед ходит за окнами рядом с «" + window.name + "» (" + walk.stops.Length + " окон по пути, выделено в иерархии). Другая стена: выдели её окно и запусти «переснять с тем же видом».", backdrop);
        }
        else
        {
            Debug.LogWarning("Фон меню снят, но окон дома в кадре не видно, поэтому деда на фоне нет.", backdrop);
        }
    }

    private static Color32[] Shoot(Camera eye, bool finished)
    {
        var data = eye.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = finished;
        data.antialiasing = finished ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
        var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = finished ? 4 : 1 };
        var previous = RenderTexture.active;
        var shot = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        try
        {
            eye.targetTexture = target;
            eye.Render();
            RenderTexture.active = target;
            shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            shot.Apply();
            return shot.GetPixels32();
        }
        finally
        {
            RenderTexture.active = previous;
            eye.targetTexture = null;
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(shot);
        }
    }

    private static Color32[] ShootGlass(Camera eye)
    {
        var mark = new Material(Shader.Find(UnlitShader)) { hideFlags = HideFlags.HideAndDontSave };
        mark.SetColor("_BaseColor", Color.magenta);
        var swapped = new List<(Renderer renderer, Material[] materials)>();
        try
        {
            foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                Material[] materials = renderer.sharedMaterials;
                Material[] marked = null;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !materials[i].name.StartsWith(GlassMaterial)) continue;
                    marked ??= (Material[])materials.Clone();
                    marked[i] = mark;
                }
                if (marked == null) continue;
                swapped.Add((renderer, materials));
                renderer.sharedMaterials = marked;
            }
            return Shoot(eye, false);
        }
        finally
        {
            foreach (var (renderer, materials) in swapped) renderer.sharedMaterials = materials;
            Object.DestroyImmediate(mark);
        }
    }

    private static MeshRenderer SelectedWindow()
    {
        GameObject picked = Selection.activeGameObject;
        if (picked == null || !picked.scene.IsValid()) return null;
        foreach (MeshRenderer part in picked.GetComponentsInChildren<MeshRenderer>())
            if (IsWindow(part, false)) return part;
        return null;
    }

    private static bool IsWindow(MeshRenderer renderer, bool inHouse)
    {
        if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) return false;
        var shape = renderer.GetComponent<MeshFilter>();
        if (shape == null || shape.sharedMesh == null) return false;
        bool glass = false;
        foreach (Material material in renderer.sharedMaterials)
            if (material != null && material.name.StartsWith(GlassMaterial)) glass = true;
        if (!glass) return false;
        bool house = false;
        for (Transform step = renderer.transform; step != null; step = step.parent)
        {
            if (step.name.Contains("Cellar")) return false;
            if (step.name == HouseRoot) house = true;
        }
        return house || !inHouse;
    }

    private static bool Under(Transform part, string name)
    {
        for (Transform step = part; step != null; step = step.parent)
            if (step.name == name) return true;
        return false;
    }

    private static bool InSight(Camera eye, Bounds box, float margin)
    {
        Vector3 from = eye.transform.position;
        Vector3 middle = eye.WorldToViewportPoint(box.center);
        if (middle.z <= 0f || middle.x < margin || middle.x > 1f - margin || middle.y < margin || middle.y > 1f - margin) return false;
        return !Physics.Linecast(from, box.center, out RaycastHit cover, ~0, QueryTriggerInteraction.Ignore) || cover.distance >= Vector3.Distance(from, box.center) - 0.8f;
    }

    private static MeshRenderer BestWindow(Camera eye)
    {
        Vector3 from = eye.transform.position;
        MeshRenderer best = null;
        float bestScore = 0f;
        foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            if (!IsWindow(renderer, true) || renderer.gameObject.scene != SceneManager.GetActiveScene()) continue;
            Bounds box = renderer.bounds;
            if (Vector3.Dot(Inward(renderer, from), Flat(box.center - from)) < 0.35f) continue;
            if (!InSight(eye, box, 0.1f)) continue;
            float tall = eye.WorldToViewportPoint(new Vector3(box.center.x, box.max.y, box.center.z)).y - eye.WorldToViewportPoint(new Vector3(box.center.x, box.min.y, box.center.z)).y;
            if (tall <= 0.02f) continue;
            float middle = eye.WorldToViewportPoint(box.center).x;
            float score = tall * (1.2f - Mathf.Abs(middle - 0.5f)) * (Under(renderer.transform, GroundFloor) ? 1.5f : 1f);
            if (score <= bestScore) continue;
            bestScore = score;
            best = renderer;
        }
        return best;
    }

    private static Vector3 Inward(MeshRenderer window, Vector3 from)
    {
        Transform frame = window.transform;
        Vector3 size = Vector3.Scale(window.GetComponent<MeshFilter>().sharedMesh.bounds.size, frame.lossyScale);
        Vector3[] axes = { frame.right, frame.up, frame.forward };
        Vector3 axis = Flat(frame.forward);
        float thinnest = float.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            if (Mathf.Abs(axes[i].y) > 0.7f || Mathf.Abs(size[i]) >= thinnest) continue;
            thinnest = Mathf.Abs(size[i]);
            axis = Flat(axes[i]);
        }
        return Vector3.Dot(axis, window.bounds.center - from) >= 0f ? axis : -axis;
    }

    private static float Room(Vector3 centre, Vector3 inward)
    {
        if (!Physics.Raycast(centre + inward * 0.05f, inward, out RaycastHit block, WalkInside + BodyRadius + 0.2f, ~0, QueryTriggerInteraction.Ignore)) return WalkInside;
        return Mathf.Clamp(block.distance - BodyRadius, 0.45f, WalkInside);
    }

    private static Walk PlanWalk(Camera eye, MeshRenderer main)
    {
        Vector3 from = eye.transform.position;
        Bounds front = main.bounds;
        Vector3 inward = Inward(main, from);
        Vector3 along = Vector3.Cross(Vector3.up, inward).normalized;
        var stops = new List<float> { 0f };
        float space = Room(front.center, inward);
        foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            if (renderer == main || !IsWindow(renderer, true)) continue;
            Bounds box = renderer.bounds;
            if (Vector3.Dot(Inward(renderer, from), inward) < 0.95f) continue;
            if (Mathf.Abs(box.center.y - front.center.y) > 0.6f) continue;
            if (Mathf.Abs(Vector3.Dot(box.center - front.center, inward)) > 0.6f) continue;
            if (!InSight(eye, box, 0f)) continue;
            stops.Add(Vector3.Dot(box.center - front.center, along));
            space = Mathf.Min(space, Room(box.center, inward));
        }
        stops.Sort();
        var kept = new List<float>();
        foreach (float stop in stops)
            if (kept.Count == 0 || stop - kept[kept.Count - 1] > SameStop) kept.Add(stop);

        Vector3 stand = front.center + inward * space;
        float floor = front.min.y - 0.5f;
        RaycastHit[] hits = Physics.RaycastAll(stand, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.point.y > front.min.y + 0.05f || hit.normal.y < 0.5f) continue;
            floor = hit.point.y;
            break;
        }
        stand.y = floor;
        return new Walk
        {
            origin = stand,
            along = along,
            from = kept[0] - WalkBeyond,
            to = kept[kept.Count - 1] + WalkBeyond,
            stops = kept.ToArray()
        };
    }

    private static MenuBackdrop Backdrop()
    {
        var backdrop = AssetDatabase.LoadAssetAtPath<MenuBackdrop>(BackdropPath);
        if (backdrop != null) return backdrop;
        backdrop = ScriptableObject.CreateInstance<MenuBackdrop>();
        AssetDatabase.CreateAsset(backdrop, BackdropPath);
        return backdrop;
    }

    private static Material Unlit(string path)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find(UnlitShader));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void Store(MenuBackdrop backdrop, Vector3 position, Quaternion rotation, float fieldOfView, float pictureFieldOfView, Walk walk)
    {
        AssetDatabase.ImportAsset(PicturePath, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(PicturePath);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = true;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = false;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 4096;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        var image = AssetDatabase.LoadAssetAtPath<Texture2D>(PicturePath);

        Material picture = Unlit(PictureMaterialPath);
        picture.SetTexture("_BaseMap", image);
        picture.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(picture);

        Material front = Unlit(FrontMaterialPath);
        front.SetTexture("_BaseMap", image);
        front.SetColor("_BaseColor", Color.white);
        front.SetFloat("_Surface", 1f);
        front.SetFloat("_Blend", 0f);
        front.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        front.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        front.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        front.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        front.SetFloat("_ZWrite", 0f);
        front.SetOverrideTag("RenderType", "Transparent");
        front.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        front.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(front);

        backdrop.live = true;
        backdrop.image = image;
        backdrop.picture = picture;
        backdrop.front = walk != null ? front : null;
        backdrop.aspect = (float)Width / Height;
        backdrop.cameraPosition = position;
        backdrop.cameraRotation = rotation;
        backdrop.fieldOfView = fieldOfView;
        backdrop.pictureFieldOfView = pictureFieldOfView;
        if (backdrop.grandpaModel == null) backdrop.grandpaModel = AssetDatabase.LoadAssetAtPath<GameObject>(GrandpaModelPath);
        if (backdrop.grandpaAnimator == null) backdrop.grandpaAnimator = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(GrandpaAnimatorPath);
        backdrop.walkOrigin = walk != null ? walk.origin : Vector3.zero;
        backdrop.walkAlong = walk != null ? walk.along : Vector3.right;
        backdrop.walkFrom = walk != null ? walk.from : 0f;
        backdrop.walkTo = walk != null ? walk.to : 0f;
        backdrop.walkStops = walk != null ? walk.stops : new float[0];
        EditorUtility.SetDirty(backdrop);
        AssetDatabase.SaveAssets();
    }

    private static Vector3 Flat(Vector3 direction)
    {
        direction.y = 0f;
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
    }
}
