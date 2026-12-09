using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(310)]
public sealed class SpectatorCamera : MonoBehaviour
{
    private static SpectatorCamera active;
    private NetworkLobby lobby;
    private bool flying;
    private Vector3 position;
    private float yaw, pitch, nextSend;
    private StoreMap map;
    private Scene roundScene;
    private NetworkPlayer tracked;
    private float arm;
    private readonly RaycastHit[] obstacles = new RaycastHit[12];
    public static NetworkPlayer CurrentTarget => active != null ? active.tracked : null;
    public Vector3 GhostPosition => position;
    public bool HasTarget => PlayerRegistry.Players.Any(CanTrack);

    private void Awake() => lobby = GetComponent<NetworkLobby>();

    private bool CanTrack(PlayerAvatar player) => player != null && !player.IsLocal && player.isActiveAndEnabled && player.IsAlive &&
        player.gameObject.scene == roundScene && player.TryGetComponent<NetworkPlayer>(out var peer) && peer.IsClientInitialized;

    public void ToggleTracking()
    {
        if (!flying || !lobby.IsSpectator) return;
        if (tracked != null) SetTarget(null);
        else SetTarget(PlayerRegistry.Players.Where(CanTrack).OrderBy(player => (player.Position - position).sqrMagnitude)
            .FirstOrDefault()?.GetComponent<NetworkPlayer>());
    }

    private void CycleTarget()
    {
        var players = PlayerRegistry.Players.Where(CanTrack).Select(player => player.GetComponent<NetworkPlayer>())
            .OrderBy(player => player.ParticipantId, System.StringComparer.Ordinal).ToArray();
        if (players.Length == 0) { SetTarget(null); return; }
        int index = System.Array.IndexOf(players, tracked);
        SetTarget(players[(index + 1) % players.Length]);
    }

    private void SetTarget(NetworkPlayer target)
    {
        if (tracked == target) return;
        tracked = target;
        if (target == null) return;
        yaw = target.ViewYaw;
        pitch = 14f;
        arm = 0f;
    }

    private void LateUpdate()
    {
        if (!lobby.IsSpectator || lobby.Snapshot.phase != SessionPhase.Round)
        {
            if (flying)
            {
                ClearFlight();
                var local = PlayerRegistry.Players.FirstOrDefault(p => p != null && p.IsLocal && p.IsAlive);
                if (local != null) Camera.main?.GetComponent<GrayboxFirstPersonCamera>()?.SetTarget(local.transform);
            }
            return;
        }
        var camera = Camera.main;
        if (camera == null) return;
        if (!flying)
        {
            flying = true;
            active = this;
            position = camera.transform.position + Vector3.up * 1.5f;
            yaw = camera.transform.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, camera.transform.eulerAngles.x);
            camera.GetComponent<GrayboxFirstPersonCamera>()?.SetSpectatorMode();
            var pickup = camera.GetComponent<PlayerPickupInteractor>();
            if (pickup != null) pickup.enabled = false;
        }
        var scene = SceneManager.GetSceneByName(lobby.SelectedGameScene);
        if (roundScene != scene)
        {
            roundScene = scene;
            map = FindObjectsByType<StoreMap>().FirstOrDefault(m => m.gameObject.scene == scene);
            SetTarget(null);
        }

        if (tracked != null && !CanTrack(tracked.GetComponent<PlayerAvatar>())) CycleTarget();
        bool allowed = !HowToPlay.BlocksInput && !PhotoAlbum.BlocksInput && !PlayerChat.BlocksInput && !lobby.MenuVisible && !lobby.CargoOpen;
        if (allowed)
        {
            var keys = Keyboard.current;
            if (keys?.tKey.wasPressedThisFrame == true) ToggleTracking();
            if (keys?.tabKey.wasPressedThisFrame == true) CycleTarget();
            bool cursor = keys?.leftAltKey.isPressed == true || keys?.rightAltKey.isPressed == true;
            Cursor.lockState = cursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = cursor;
            if (!cursor)
            {
                if (Mouse.current != null)
                {
                    var mouse = Mouse.current.delta.ReadValue();
                    float sensitivity = camera.GetComponent<GrayboxFirstPersonCamera>()?.MouseSensitivity ?? .12f;
                    yaw += mouse.x * sensitivity;
                    pitch = Mathf.Clamp(pitch - mouse.y * sensitivity, -85f, 85f);
                }
                if (tracked == null)
                {
                    var input = GrayboxPlayerController.ReadMoveInput();
                    var travel = Quaternion.Euler(pitch, yaw, 0) * new Vector3(input.x, 0, input.y);
                    if (keys?.spaceKey.isPressed == true) travel.y += 1f;
                    if (keys?.leftCtrlKey.isPressed == true || keys?.rightCtrlKey.isPressed == true) travel.y -= 1f;
                    position += Vector3.ClampMagnitude(travel, 1f) * (keys?.leftShiftKey.isPressed == true ? 10f : 6f) * Time.unscaledDeltaTime;
                }
            }
        }

        var rotation = Quaternion.Euler(pitch, yaw, 0f);
        if (tracked != null) Follow(rotation);
        else position = ClampToMap(position, map);
        camera.transform.SetPositionAndRotation(position, rotation);
        camera.GetComponentInChildren<FlashlightController>()?.SetOn(false);
        if (Time.unscaledTime >= nextSend)
        {
            nextSend = Time.unscaledTime + .05f;
            PlayerRegistry.Players.FirstOrDefault(p => p != null && p.IsLocal)?.GetComponent<NetworkPlayer>()?.RequestGhostPose(position, yaw, pitch);
        }
    }

    private void Follow(Quaternion rotation)
    {
        var avatar = tracked.GetComponent<PlayerAvatar>();
        var ball = tracked.GetComponent<PlayerBallForm>();
        Vector3 pivot = ball?.IsBall == true ? ball.Position : avatar.Position + Vector3.up * (.97f * avatar.PigScale);
        Vector3 back = rotation * Vector3.back;
        float clear = Mathf.Lerp(1.75f, 3.15f, avatar.PigScale);
        int count = tracked.gameObject.scene.GetPhysicsScene().SphereCast(pivot, .14f, back, obstacles, clear,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = obstacles[i];
            if (hit.distance <= 0f || hit.collider is CharacterController || hit.collider.transform.IsChildOf(tracked.transform) ||
                ball?.OwnsCollider(hit.collider) == true) continue;
            clear = Mathf.Min(clear, hit.distance);
        }
        arm = clear < arm ? clear : Mathf.MoveTowards(arm, clear, Time.unscaledDeltaTime * 14f);
        position = pivot + back * arm;
    }

    private void ClearFlight()
    {
        flying = false;
        tracked = null;
        map = null;
        roundScene = default;
        if (active == this) active = null;
    }

    private void OnDisable() => ClearFlight();

    public static Vector3 ClampToMap(Vector3 value, StoreMap map)
    {
        if (map != null)
        {
            value.x = Mathf.Clamp(value.x, map.Minimum.x + .15f, map.Maximum.x - .15f);
            value.z = Mathf.Clamp(value.z, map.Minimum.y + .15f, map.Maximum.y - .15f);
        }
        return value;
    }
}
