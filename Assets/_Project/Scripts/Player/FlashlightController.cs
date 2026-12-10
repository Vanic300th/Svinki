using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[DefaultExecutionOrder(205)]
public sealed class FlashlightController : MonoBehaviour
{
    [SerializeField] private bool startOn = true;
    [SerializeField, Tooltip("HUD этой сцены (префаб GameHUD). Пусто — найдётся сам")]
    private GameHud hud;

    private static FlashlightController local;
    private Camera view;
    private Flashlight torch;
    private bool isOn;
    private GrayboxPlayerController motor;
    private PigCapture capture;
    private PlayerBallForm ball;
    private FlashlightAim aim;
    private float lowered = 1f, stride;

    public bool IsOn => isOn;
    public void SetOn(bool value) => isOn = value;

    public static bool LocalIsOn
    {
        get
        {
            Camera main = Camera.main;
            if (main == null) return false;
            if (local == null || local.view != main) local = main.GetComponentInChildren<FlashlightController>();
            return local != null && local.isOn;
        }
    }

    private void Awake()
    {
        view = GetComponentInParent<Camera>();
        Light sceneLight = GetComponent<Light>();
        if (sceneLight != null) sceneLight.enabled = false;
        aim = new FlashlightAim();
        isOn = startOn;
    }

    private void LateUpdate()
    {
        UpdateHud();
        if (view == null) return;
        FindLocalPig();
        if (torch == null) torch = CreateTorch();
        if (torch == null) return;
        float speed = motor != null ? motor.MotionSpeed : 0f;
        stride += Time.deltaTime * Mathf.Lerp(3f, 11f, Mathf.Clamp01(speed / 10f));
        lowered = Mathf.MoveTowards(lowered, isOn ? 0f : 1f, Time.deltaTime * 4f);
        bool away = capture != null && capture.IsHeld || ball != null && ball.IsBall;
        bool visible = !away && lowered < 1f;
        if (torch.gameObject.activeSelf != visible) torch.gameObject.SetActive(visible);
        if (!visible) return;

        FlashlightTuning tuning = FlashlightTuning.Current;
        float bob = Mathf.Clamp01(speed / 5f) * 0.006f;
        bool looking = !PlayerChat.BlocksInput && !EmoteWheel.BlocksInput && Mouse.current != null;
        Vector2 mouse = looking ? Mouse.current.delta.ReadValue() : Vector2.zero;
        Vector3 sway = new Vector3(Mathf.Clamp(-mouse.x * 0.00015f, -0.015f, 0.015f),
            Mathf.Sin(stride) * bob - lowered * lowered * 0.3f, 0f);
        transform.localPosition = Vector3.Lerp(transform.localPosition, tuning.firstPersonGrip + sway, Time.deltaTime * 12f);
        PhysicsScene physics = (motor != null ? motor.gameObject.scene : view.gameObject.scene).GetPhysicsScene();
        Transform eye = view.transform;
        Quaternion toward = Quaternion.Inverse(eye.rotation) * aim.Toward(eye.position, eye.rotation, transform.position, physics);
        Quaternion target = toward * Quaternion.Euler(lowered * 50f + Mathf.Clamp(mouse.y * 0.015f, -2f, 2f),
            Mathf.Clamp(-mouse.x * 0.015f, -2f, 2f), Mathf.Sin(stride * 0.5f) * bob * 80f);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, target, Time.deltaTime * 12f);
        torch.Show(isOn, true);
        torch.Settle(1f, motor != null ? motor.transform : null, physics);
    }

    private void FindLocalPig()
    {
        if (motor != null && motor.isActiveAndEnabled) return;
        motor = null;
        capture = null;
        ball = null;
        foreach (PlayerAvatar player in PlayerRegistry.Players)
        {
            if (player == null || !player.IsLocal) continue;
            motor = player.GetComponent<GrayboxPlayerController>();
            capture = player.GetComponent<PigCapture>();
            ball = player.GetComponent<PlayerBallForm>();
            break;
        }
    }

    private Flashlight CreateTorch()
    {
        Flashlight prefab = FlashlightTuning.Current.model;
        if (prefab == null) return null;
        Flashlight made = Instantiate(prefab, transform, false);
        made.name = "First Person Flashlight";
        made.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        int layer = Mathf.Max(0, LayerMask.NameToLayer("FirstPersonBody"));
        foreach (Transform part in made.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = layer;
        foreach (Renderer part in made.GetComponentsInChildren<Renderer>(true)) part.shadowCastingMode = ShadowCastingMode.Off;
        made.gameObject.SetActive(false);
        return made;
    }

    public static Transform CreateModel(Transform parent, string name)
    {
        Flashlight prefab = FlashlightTuning.Current.model;
        if (prefab == null)
        {
            var empty = new GameObject(name).transform;
            empty.SetParent(parent, false);
            return empty;
        }
        Flashlight made = Instantiate(prefab, parent, false);
        made.name = name;
        made.Show(true, false);
        return made.transform;
    }

    private void Update()
    {
        if (EmoteWheel.BlocksInput || PlayerChat.BlocksInput || NetworkLobby.Instance != null && !NetworkLobby.Instance.InputAllowed) return;
        if (Keyboard.current == null || !Keyboard.current.fKey.wasPressedThisFrame) return;
        if (GetComponentInParent<PlayerPickupInteractor>()?.FoodUsesF == true) return;
        isOn = !isOn;
    }

    private void UpdateHud()
    {
        if (hud == null) hud = GameHud.Find(this);
        if (hud == null) return;
        var lobby = NetworkLobby.Instance;
        hud.SetFlashlight((lobby == null || lobby.InputAllowed && !lobby.MenuVisible) && !CaptureHud.Covering && !GrandpaRoundHud.ResultsShown, isOn);
    }

    private void OnDisable()
    {
        if (hud != null) hud.SetFlashlight(false, isOn);
        if (torch != null) torch.Show(false, false);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLocal() => local = null;
}
