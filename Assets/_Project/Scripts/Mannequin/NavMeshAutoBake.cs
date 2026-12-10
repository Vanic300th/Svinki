using Unity.AI.Navigation;
using UnityEngine;

[DefaultExecutionOrder(-1000)]
[RequireComponent(typeof(NavMeshSurface))]
public class NavMeshAutoBake : MonoBehaviour
{
    [SerializeField] private bool bakeOnPlay = true;

    private void Awake()
    {
        if (!bakeOnPlay) return;
        IgnorePickups();
        IgnoreUnreadableDecor();
        GetComponent<NavMeshSurface>().BuildNavMesh();
    }

    private void IgnorePickups()
    {
        foreach (PickupItem pickup in FindObjectsByType<PickupItem>(FindObjectsInactive.Include))
        {
            if (pickup.gameObject.scene != gameObject.scene) continue;
            if (pickup.TryGetComponent(out NavMeshModifier modifier)) continue;
            modifier = pickup.gameObject.AddComponent<NavMeshModifier>();
            modifier.ignoreFromBuild = true;
        }
    }

    private void IgnoreUnreadableDecor()
    {
        foreach (MeshFilter filter in FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
        {
            if (filter.gameObject.scene != gameObject.scene) continue;
            Mesh mesh = filter.sharedMesh;
            if (mesh == null || mesh.isReadable) continue;
            if (filter.TryGetComponent(out Collider _)) continue;
            if (filter.TryGetComponent(out NavMeshModifier modifier)) continue;
            modifier = filter.gameObject.AddComponent<NavMeshModifier>();
            modifier.ignoreFromBuild = true;
            modifier.applyToChildren = false;
        }
    }
}
