using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FishNet.Object;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class LobbyThrowables
{
    private const string ScenePath = "Assets/_Project/Scenes/Lobby/FriendslopLobby.unity";
    private const string PrefabPath = "Assets/_Project/Prefabs/Lobby/LobbyThrowable.prefab";
    private static readonly (string pattern, string name, float mass)[] Loose =
    {
        (@"^Bat_\d+", "Baseball bat", .9f),
        (@"^Dumbbell_\d+", "Dumbbell", 2.5f),
        (@"^Stick_\d+", "Hockey stick", .6f),
        (@"^Cardboard_box_sports_\d+", "Sports box", 1.2f),
        (@"^Shelf_cone_\d+", "Traffic cone", .5f),
        (@"^Big_plastic_bottle", "Big plastic bottle", .4f),
        (@"^Cardboard_Box_SQ01", "Small box", .4f),
        (@"^Old_Metal_Box", "Metal box", 1f),
        (@"^Mesh_pencil_cup", "Pencil cup", .3f)
    };

    [MenuItem("Svinki/Лобби/Оживить предметы и доску")]
    public static void ApplyToLobby()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject prefab = Prefab();
        var made = new List<string>();
        if (MoveBoard(scene)) made.Add("доска для рисования");
        foreach (Transform source in Candidates(scene))
        {
            var rule = Loose.First(r => Regex.IsMatch(source.name, r.pattern));
            if (Convert(source, prefab, rule.name, rule.mass)) made.Add(source.name);
        }
        Finish(scene, made);
    }

    [MenuItem("Svinki/Лобби/Сделать выделенное бросаемым")]
    public static void ApplyToSelection()
    {
        GameObject prefab = Prefab();
        var made = new List<string>();
        foreach (Transform source in Selection.transforms)
            if (Convert(source, prefab, source.name, 0f)) made.Add(source.name);
        if (made.Count > 0) Finish(Selection.transforms[0].gameObject.scene, made);
    }

    [MenuItem("Svinki/Лобби/Сделать выделенное бросаемым", true)]
    private static bool CanApplyToSelection() => Selection.transforms.Length > 0 && !Application.isPlaying;

    private static IEnumerable<Transform> Candidates(Scene scene)
    {
        var found = new List<Transform>();
        foreach (GameObject root in scene.GetRootGameObjects()) Walk(root.transform, found);
        return found;
    }

    private static void Walk(Transform node, List<Transform> found)
    {
        if (!node.gameObject.activeSelf || node.GetComponentInParent<LobbyInteractable>(true) != null) return;
        if (Loose.Any(r => Regex.IsMatch(node.name, r.pattern)) && node.GetComponentInChildren<MeshFilter>(true) != null)
        {
            found.Add(node);
            return;
        }
        foreach (Transform child in node) Walk(child, found);
    }

    private static GameObject Prefab()
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) return existing;
        var shape = new GameObject("Lobby throwable");
        shape.AddComponent<NetworkObject>();
        var body = shape.AddComponent<Rigidbody>();
        body.mass = .5f;
        body.linearDamping = .15f;
        body.angularDamping = .3f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        shape.AddComponent<BoxCollider>();
        shape.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        shape.AddComponent<LobbyProp>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(shape, PrefabPath);
        Object.DestroyImmediate(shape);
        return prefab;
    }

    private static bool Convert(Transform source, GameObject prefab, string title, float mass)
    {
        if (source == null || !source.gameObject.activeInHierarchy || source.GetComponentInParent<LobbyInteractable>(true) != null) return false;
        var bounds = WorldBounds(source);
        float largest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        if (largest < .04f || largest > 1.8f)
        {
            Debug.LogWarning("«" + source.name + "» пропущен: размер " + largest.ToString("0.00") + " м.");
            return false;
        }
        var template = Object.FindObjectsByType<LobbyProp>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(p => p.Kind == LobbyPropKind.Junk && p.gameObject.scene == source.gameObject.scene && PrefabUtility.GetCorrespondingObjectFromSource(p) == null);
        var item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, source.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(item, "Lobby throwable");
        item.name = title;
        item.transform.SetParent(template != null ? template.transform.parent : source.parent, false);
        item.transform.SetPositionAndRotation(bounds.center, Quaternion.Euler(0f, source.eulerAngles.y, 0f));
        var visual = Object.Instantiate(source.gameObject, item.transform, true);
        visual.name = "Visual";
        visual.transform.SetPositionAndRotation(source.position, source.rotation);
        foreach (var part in visual.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(part);
        foreach (var part in visual.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(part);
        var box = item.GetComponent<BoxCollider>();
        var local = LocalBounds(item.transform, visual.transform);
        box.center = local.center;
        box.size = Vector3.Max(local.size, Vector3.one * .05f);
        var body = item.GetComponent<Rigidbody>();
        body.mass = mass > 0f ? mass : Mathf.Clamp(local.size.x * local.size.y * local.size.z * 250f, .2f, 2f);
        var prop = new SerializedObject(item.GetComponent<LobbyProp>());
        if (template != null) prop.FindProperty("playBounds").boundsValue = new SerializedObject(template).FindProperty("playBounds").boundsValue;
        prop.ApplyModifiedPropertiesWithoutUndo();
        Undo.RecordObject(source.gameObject, "Lobby throwable");
        source.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(source.gameObject);
        return true;
    }

    private static bool MoveBoard(Scene scene)
    {
        var all = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
        var art = all.FirstOrDefault(t => t.name == "Kids_drawing" && t.gameObject.activeInHierarchy);
        var board = all.Select(t => t.GetComponent<DrawingBoard>()).FirstOrDefault(b => b != null);
        if (art == null || board == null) return false;
        var area = WorldBounds(art);
        var floor = all.FirstOrDefault(t => t.name == "Floor");
        Vector3 inside = (floor != null ? WorldBounds(floor).center : board.transform.position) - area.center;
        bool facesX = area.size.x < area.size.z;
        Vector3 normal = facesX ? Vector3.right * Mathf.Sign(inside.x) : Vector3.forward * Mathf.Sign(inside.z);
        float width = facesX ? area.size.z : area.size.x;
        var surface = new SerializedObject(board).FindProperty("surface").objectReferenceValue as Renderer;
        var box = board.GetComponent<BoxCollider>();
        var frame = board.transform.Cast<Transform>().FirstOrDefault(t => surface == null || t != surface.transform);
        Undo.RecordObject(board.transform, "Move drawing board");
        board.transform.SetPositionAndRotation(area.center + normal * .01f, Quaternion.LookRotation(-normal, Vector3.up));
        if (surface != null)
        {
            Undo.RecordObject(surface.transform, "Move drawing board");
            surface.transform.localPosition = new Vector3(0f, 0f, -.005f);
            surface.transform.localScale = new Vector3(width * .96f, area.size.y * .94f, 1f);
        }
        if (box != null)
        {
            Undo.RecordObject(box, "Move drawing board");
            box.center = Vector3.zero;
            box.size = new Vector3(width, area.size.y, .06f);
        }
        if (frame != null)
        {
            Undo.RecordObject(frame.gameObject, "Move drawing board");
            frame.gameObject.SetActive(false);
        }
        Undo.RecordObject(art.gameObject, "Move drawing board");
        art.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(art.gameObject);
        return true;
    }

    private static Bounds WorldBounds(Transform source)
    {
        var parts = source.GetComponentsInChildren<Renderer>(true);
        if (parts.Length == 0) return new Bounds(source.position, Vector3.zero);
        var bounds = parts[0].bounds;
        foreach (var part in parts) bounds.Encapsulate(part.bounds);
        return bounds;
    }

    private static Bounds LocalBounds(Transform space, Transform visual)
    {
        bool any = false;
        var bounds = new Bounds();
        foreach (var filter in visual.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            var mesh = filter.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = mesh.center + Vector3.Scale(mesh.extents, new Vector3(i & 1, i >> 1 & 1, i >> 2 & 1) * 2f - Vector3.one);
                var point = space.InverseTransformPoint(filter.transform.TransformPoint(corner));
                if (any) bounds.Encapsulate(point);
                else bounds = new Bounds(point, Vector3.zero);
                any = true;
            }
        }
        return bounds;
    }

    private static void Finish(Scene scene, List<string> made)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log(made.Count == 0 ? "Новых предметов для броска не нашлось." : "Бросаемыми стали: " + string.Join(", ", made) + ". Сцена сохранена.");
    }
}
