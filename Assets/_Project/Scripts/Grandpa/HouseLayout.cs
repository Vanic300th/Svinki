using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class HouseLayout : MonoBehaviour
{
    private static readonly List<HouseLayout> layouts = new List<HouseLayout>();

    [SerializeField] private Transform[] pigSpawns = new Transform[0];
    [SerializeField] private Transform grandpaSpawn;
    [SerializeField] private Transform[] patrolPoints = new Transform[0];
    [Tooltip("Where Grandpa carries a caught pig. Stage 1 uses plain floor points; execution places replace them later.")]
    [SerializeField] private Transform[] dropPoints = new Transform[0];
    [Tooltip("Where Grandpa naps. He faces the way the point looks.")]
    [SerializeField] private Transform[] dozePoints = new Transform[0];

    public IReadOnlyList<Transform> PatrolPoints => patrolPoints;
    public IReadOnlyList<Transform> DropPoints => dropPoints;
    public IReadOnlyList<Transform> DozePoints => dozePoints;
    public Transform GrandpaSpawn => grandpaSpawn;

    public static HouseLayout ForScene(Scene scene)
    {
        foreach (HouseLayout layout in layouts)
            if (layout != null && layout.gameObject.scene == scene) return layout;
        return null;
    }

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

    private void OnEnable() { if (!layouts.Contains(this)) layouts.Add(this); }
    private void OnDisable() => layouts.Remove(this);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => layouts.Clear();
}
