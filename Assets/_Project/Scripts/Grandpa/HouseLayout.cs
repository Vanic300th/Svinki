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

    public IReadOnlyList<Transform> PatrolPoints => patrolPoints;
    public IReadOnlyList<Transform> DozePoints => dozePoints;

    public static HouseLayout ForScene(Scene scene) => SceneRegistry<HouseLayout>.ForScene(scene);

    public static Vector3 PigSpawn(Scene scene, int slot)
    {
        slot = Mathf.Max(0, slot);
        HouseLayout layout = scene.IsValid() ? ForScene(scene) : null;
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
