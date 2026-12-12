using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class HouseLayout : MonoBehaviour
{
    [SerializeField] private Transform[] pigSpawns = new Transform[0];
    [SerializeField] private Transform grandpaSpawn;
    [SerializeField] private Transform[] patrolPoints = new Transform[0];
    [Tooltip("Where Grandpa naps. He faces the way the point looks.")]
    [SerializeField] private Transform[] dozePoints = new Transform[0];
    [Tooltip("Pigs start the level facing this point (the porch). Empty: the object named Porch in the scene.")]
    [SerializeField] private Transform pigFacing;
    private Transform porch;
    private bool porchSearched;

    public IReadOnlyList<Transform> PatrolPoints => patrolPoints;
    public IReadOnlyList<Transform> DozePoints => dozePoints;

    public static HouseLayout ForScene(Scene scene) => SceneRegistry<HouseLayout>.ForScene(scene);

    // Работает и до OnEnable (например, из Awake других объектов сцены).
    public static HouseLayout Find(Scene scene)
    {
        if (!scene.IsValid()) return null;
        HouseLayout layout = ForScene(scene);
        if (layout != null) return layout;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            layout = root.GetComponentInChildren<HouseLayout>(true);
            if (layout != null) return layout;
        }
        return null;
    }

    public static int PigSpawnCount(Scene scene)
    {
        HouseLayout layout = Find(scene);
        return layout != null && layout.pigSpawns.Length > 0 ? layout.pigSpawns.Length : 6;
    }

    // Свинка появляется лицом ко входу в дом (крыльцо), чтобы первым кадром видеть дом, а не забор.
    public static Quaternion PigFacing(Scene scene, Vector3 from)
    {
        HouseLayout layout = Find(scene);
        if (layout == null || !layout.FacingPoint(out Vector3 target)) return Quaternion.identity;
        Vector3 flat = target - from;
        flat.y = 0f;
        return flat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flat.normalized, Vector3.up) : Quaternion.identity;
    }

    private bool porchFound;
    private Vector3 porchPoint;

    // Точка задана в инспекторе, иначе центр всех мешей объекта Porch (его pivot стоит в начале координат).
    private bool FacingPoint(out Vector3 point)
    {
        point = default;
        if (pigFacing != null) { point = pigFacing.position; return true; }
        if (!porchSearched)
        {
            porchSearched = true;
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    if (child.name == "Porch") { porch = child; break; }
                if (porch != null) break;
            }
            if (porch != null)
            {
                bool any = false;
                Bounds bounds = default;
                foreach (Renderer part in porch.GetComponentsInChildren<Renderer>(true))
                {
                    if (!any) { bounds = part.bounds; any = true; }
                    else bounds.Encapsulate(part.bounds);
                }
                porchPoint = any ? bounds.center : porch.position;
                porchFound = true;
            }
        }
        point = porchPoint;
        return porchFound;
    }

    public static Vector3 PigSpawn(Scene scene, int slot)
    {
        slot = Mathf.Max(0, slot);
        HouseLayout layout = Find(scene);
        if (layout != null && layout.pigSpawns.Length > 0)
        {
            Transform point = layout.pigSpawns[slot % layout.pigSpawns.Length];
            if (point != null) return point.position;
        }
        return new Vector3((slot % 3 - 1) * 1.5f, .05f, -3 + slot / 3 * 1.5f);
    }

    private void OnEnable() => SceneRegistry<HouseLayout>.Add(this);
    private void OnDisable() => SceneRegistry<HouseLayout>.Remove(this);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => SceneRegistry<HouseLayout>.Clear();
}
