using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum TraceKind : byte { Anomaly = 0, Breakage = 1 }

public sealed class HouseTrace
{
    public Vector3 Position;
    public TraceKind Kind;
    public float Anger;
    public bool Noticed;
}

[DisallowMultipleComponent]
public sealed class HouseTraces : MonoBehaviour
{
    private static readonly List<HouseTraces> instances = new List<HouseTraces>();

    private readonly List<HouseTrace> traces = new List<HouseTrace>();
    private GrandpaTuning tuning;

    public IReadOnlyList<HouseTrace> All => traces;

    private static bool Authority
    {
        get
        {
            NetworkLobby lobby = NetworkLobby.Instance;
            return lobby == null || lobby.Offline || lobby.IsHost;
        }
    }

    public static HouseTraces ForScene(Scene scene)
    {
        foreach (HouseTraces registry in instances)
            if (registry != null && registry.gameObject.scene == scene) return registry;
        return null;
    }

    private void Awake() => tuning = GrandpaTuning.Current;
    private void OnEnable() { if (!instances.Contains(this)) instances.Add(this); }
    private void OnDisable() => instances.Remove(this);

    public HouseTrace Leave(Vector3 position, TraceKind kind)
    {
        if (!Authority) return null;
        var trace = new HouseTrace
        {
            Position = position, Kind = kind,
            Anger = kind == TraceKind.Breakage ? tuning.angerPerBreak : tuning.angerPerAnomaly
        };
        traces.Add(trace);
        return trace;
    }

    public void Forget(HouseTrace trace)
    {
        if (Authority && trace != null) traces.Remove(trace);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instances.Clear();
}
