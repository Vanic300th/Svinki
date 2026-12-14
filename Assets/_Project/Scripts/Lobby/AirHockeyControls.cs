using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(450)]
public sealed class AirHockeyControls : MonoBehaviour
{
    private static AirHockeyControls instance;
    private AirHockeyTable table;
    private PlayerAvatar player;
    private Camera eye;
    private GrayboxFirstPersonCamera look;
    private FlashlightController torch;
    private bool lookEnabled, cursorVisible, cargoOpen, torchWasOn;
    private CursorLockMode cursorLock;
    private float oldFov, openedAt, nextSend;
    private string shownStatus, shownLanguage;
    private int side, openedFrame, oldMask;
    [SerializeField, Tooltip("Score and controls shown while playing.")] private GameObject hud;
    [SerializeField] private TMP_Text caption;

    public static void Open(AirHockeyTable target, PlayerAvatar owner)
    {
        if (target == null || owner == null || !target.CanPlayFrom(owner) || instance == null) return;
        instance.Begin(target, owner);
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        hud.SetActive(false);
    }

    private void Begin(AirHockeyTable target, PlayerAvatar owner)
    {
        Close();
        eye = owner.EyeCamera;
        if (eye == null) return;
        table = target; player = owner; side = table.PreferredSide(owner);
        look = eye.GetComponent<GrayboxFirstPersonCamera>();
        lookEnabled = look != null && look.enabled;
        cursorLock = Cursor.lockState; cursorVisible = Cursor.visible; oldFov = eye.fieldOfView; oldMask = eye.cullingMask;
        int bodyLayer = LayerMask.NameToLayer("FirstPersonBody");
        if (bodyLayer >= 0) eye.cullingMask &= ~(1 << bodyLayer);
        cargoOpen = NetworkLobby.Instance != null && NetworkLobby.Instance.CargoOpen;
        if (NetworkLobby.Instance != null) NetworkLobby.Instance.CargoOpen = true;
        if (look != null) look.enabled = false;
        torch = eye.GetComponentInChildren<FlashlightController>(true);
        torchWasOn = torch != null && torch.IsOn;
        if (torch != null) torch.SetOn(false);
        Cursor.lockState = CursorLockMode.Confined; Cursor.visible = true;
        openedFrame = Time.frameCount;
        openedAt = Time.unscaledTime; nextSend = openedAt + .12f;
        hud.SetActive(true);
        target.Request(owner, LobbyAction.Toggle, index: side);
    }

    private void Update()
    {
        if (table == null) { if (player != null) Close(); return; }
        var lobby = NetworkLobby.Instance;
        if (player == null || !player.IsAlive || player.GetComponent<PlayerKnockdown>()?.IsDown == true ||
            player.gameObject.scene != table.gameObject.scene || !table.CanPlayFrom(player) ||
            Vector3.Distance(player.Position, table.transform.position) > 6 ||
            lobby != null && (lobby.MenuVisible || lobby.Results != null)) { Close(); return; }
        if (Time.frameCount == openedFrame) return;
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true || Keyboard.current?.eKey.wasPressedThisFrame == true)
        { WindowInput.ConsumeEscape(); Close(); return; }
        int seat = table.Seat(player);
        if (seat < 0)
        {
            if (Time.unscaledTime - openedAt > 2f) { GameHud.Find(player)?.ShowNotification("Both paddles are occupied", 2); Close(); }
            return;
        }
        side = seat;
        ShowCaption();
        if (Mouse.current == null || Time.unscaledTime < nextSend) return;
        var ray = eye.ScreenPointToRay(Mouse.current.position.ReadValue());
        var plane = new Plane(table.transform.up, table.transform.TransformPoint(new Vector3(0, table.SurfaceHeight, 0)));
        if (!plane.Raycast(ray, out float distance)) return;
        Vector2 point = table.EncodePointer(table.transform.InverseTransformPoint(ray.GetPoint(distance)), side);
        table.Request(player, LobbyAction.Stroke, points: new[] { point });
        table.Aim(point, side);
        nextSend = Time.unscaledTime + .04f;
    }

    private void ShowCaption()
    {
        string status = table.Status;
        if (status == shownStatus && GameLanguage.Code == shownLanguage) return;
        shownStatus = status; shownLanguage = GameLanguage.Code;
        var lines = (status + "\nMove mouse — move paddle · E / Esc — leave").Split('\n');
        GameLanguage.SetLiteral(caption, string.Join("\n", lines.Select(GameLanguage.Text)));
    }

    private void LateUpdate()
    {
        if (table == null || eye == null) return;
        int bodyLayer = LayerMask.NameToLayer("FirstPersonBody");
        if (bodyLayer >= 0) eye.cullingMask &= ~(1 << bodyLayer);
        var center = table.transform.TransformPoint(new Vector3(0, table.SurfaceHeight, 0));
        var up = side == 0 ? table.transform.forward : -table.transform.forward;
        eye.fieldOfView = Mathf.Clamp(2 * Mathf.Atan(3.2f / 3.4f) * Mathf.Rad2Deg, 75, 95);
        eye.transform.SetPositionAndRotation(center + table.transform.up * 3.4f,
            Quaternion.LookRotation(-table.transform.up, up));
    }

    public void Close()
    {
        if (player == null && table == null) return;
        if (table != null && player != null) table.Request(player, LobbyAction.Reset);
        if (eye != null) { eye.fieldOfView = oldFov; eye.cullingMask = oldMask; }
        if (look != null) look.enabled = lookEnabled;
        if (torch != null) torch.SetOn(torchWasOn);
        torch = null;
        if (NetworkLobby.Instance != null) NetworkLobby.Instance.CargoOpen = cargoOpen;
        Cursor.lockState = cursorLock; Cursor.visible = cursorVisible;
        table = null; player = null; eye = null; shownStatus = null;
        if (hud != null) hud.SetActive(false);
    }
    private void OnDisable() => Close();
    private void OnDestroy() { if (instance == this) instance = null; }
}
