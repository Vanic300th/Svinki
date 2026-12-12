using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class RoundFinishStation : MonoBehaviour
{
    [SerializeField] private Vector3 zoneCenterOffset = new Vector3(0, -.95f, -2.2f);
    [SerializeField] private float radius = 3.3f;
    public LobbyFreightElevator Elevator => GetComponent<LobbyFreightElevator>();
    public Vector3 Center => Elevator != null ? Elevator.transform.position : transform.position + zoneCenterOffset;
    private void OnEnable() => SceneRegistry<RoundFinishStation>.Add(this);
    private void OnDisable() => SceneRegistry<RoundFinishStation>.Remove(this);
    public static RoundFinishStation ForScene(Scene scene) => SceneRegistry<RoundFinishStation>.ForScene(scene);
    public bool Contains(PlayerAvatar player)
    {
        if (player == null || !player.IsAlive || player.gameObject.scene != gameObject.scene || player.GetComponent<PlayerKnockdown>()?.IsDown == true) return false;
        if (Elevator != null) return Elevator.Contains(player.Position);
        Vector3 delta = player.Position - Center;
        return Mathf.Abs(delta.y) < 1.8f && new Vector2(delta.x, delta.z).sqrMagnitude <= radius * radius;
    }
    public void Press()
    {
        if (Elevator != null) return;
        var lobby = NetworkLobby.Instance;
        if (lobby != null) lobby.FinishReady(!lobby.IsFinishReady);
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => SceneRegistry<RoundFinishStation>.Clear();
}
