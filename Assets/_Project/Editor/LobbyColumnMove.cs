using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Переносит кирпичную колонну, что закрывала лифт выбора игры, к стене справа от лифта
// (место с граффити и баскетбольными мячами). Меш колонны лежит внутри модели
// LockerRoom_Architecture.fbx, поэтому переносим его как переопределение в сцене,
// вместе с коллайдером «Column gym». Мячи сдвигаются из-под колонны.
public static class LobbyColumnMove
{
    private const string ScenePath = "Assets/_Project/Scenes/Lobby/FriendslopLobby.unity";
    private const string ColliderName = "Column gym";
    // В пространстве родителя коллайдера (зал лобби): у стены лифта (x = -4.14), правее проёма.
    private static readonly Vector3 Target = new Vector3(-3.15f, 2.43f, 2.3f);
    private static readonly Vector3 BallShift = new Vector3(1.3f, 0f, 0f);

    [MenuItem("Svinki/Лобби/Перенести колонну от лифта")]
    public static void Move()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Transform[] all = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
        Transform collider = all.FirstOrDefault(t => t.name == ColliderName);
        if (collider == null) { Debug.LogError("Не нашёл коллайдер «" + ColliderName + "»."); return; }

        Vector3 from = collider.position;
        Vector3 to = collider.parent != null ? collider.parent.TransformPoint(Target) : Target;
        Vector3 delta = to - from;
        if (delta.sqrMagnitude < 0.01f) { Debug.Log("Колонна уже на новом месте."); return; }

        Transform column = all.Where(t => t.name.StartsWith("Column_") && t.GetComponentInChildren<Renderer>(true) != null)
            .OrderBy(t => Flat(Centre(t) - from)).FirstOrDefault();
        if (column == null || Flat(Centre(column) - from) > 1.5f)
        {
            Debug.LogError("Не нашёл меш колонны (Column_1 / Column_2) рядом с коллайдером.");
            return;
        }

        Undo.RecordObjects(new Object[] { collider, column }, "Move lobby column");
        collider.position = to;
        column.position += delta;
        foreach (Transform ball in all.Where(t => t.name.StartsWith("Basketball ")))
        {
            if (Flat(ball.position - to) > 1.6f) continue;
            Undo.RecordObject(ball, "Move lobby column");
            ball.position += collider.parent != null ? collider.parent.TransformVector(BallShift) : BallShift;
        }
        foreach (GameObject moved in new[] { collider.gameObject, column.gameObject })
            PrefabUtility.RecordPrefabInstancePropertyModifications(moved.transform);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Колонна «" + column.name + "» перенесена на " + delta + ". Сцена сохранена.");
    }

    private static Vector3 Centre(Transform t)
    {
        Renderer[] parts = t.GetComponentsInChildren<Renderer>(true);
        if (parts.Length == 0) return t.position;
        Bounds bounds = parts[0].bounds;
        foreach (Renderer part in parts) bounds.Encapsulate(part.bounds);
        return bounds.center;
    }

    private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
}
