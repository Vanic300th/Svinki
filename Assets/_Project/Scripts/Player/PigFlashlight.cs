using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(210)]
public sealed class PigFlashlight : MonoBehaviour
{
    [SerializeField, Tooltip("The torch in the pig's left hoof.")] private Flashlight torch;

    private PlayerAvatar avatar;
    private NetworkPlayer network;
    private PigCapture capture;
    private PlayerKnockdown knockdown;
    private Quaternion handRest = Quaternion.identity;
    private float limp;
    private float aimDistance = 4f;
    private int aimMask;

    public Flashlight Torch => torch;

    private PlayerAvatar Avatar
    {
        get
        {
            if (avatar == null) avatar = GetComponent<PlayerAvatar>();
            return avatar;
        }
    }

    private void Awake()
    {
        network = GetComponent<NetworkPlayer>();
        capture = GetComponent<PigCapture>();
        knockdown = GetComponent<PlayerKnockdown>();
        aimMask = Flashlight.ProbeMask;
        if (torch != null) handRest = torch.transform.localRotation;
    }

    private void LateUpdate()
    {
        if (torch == null) return;
        bool local = network == null || network.IsOwner;
        bool held = capture != null && capture.IsHeld;
        bool down = knockdown != null && knockdown.IsDown;
        bool alive = Avatar == null || Avatar.IsAlive;
        bool pinned = capture != null && (capture.IsCaptive || capture.IsExecuted);
        bool lit = alive && !pinned && (local ? FlashlightController.LocalIsOn : network.FlashlightOn);
        if (torch.gameObject.activeSelf != lit) torch.gameObject.SetActive(lit);
        float tuck = held || down ? 1f : 0f;
        if (!lit || !torch.isActiveAndEnabled)
        {
            limp = tuck;
            return;
        }
        FlashlightTuning tuning = FlashlightTuning.Current;
        limp = Mathf.MoveTowards(limp, tuck, Time.deltaTime / tuning.limpBlendSeconds);
        Transform socket = torch.transform.parent;
        Quaternion dangling = socket != null ? socket.rotation * handRest : torch.transform.rotation;
        Quaternion aimed = limp < 1f ? Aim(local, tuning) : dangling;
        torch.transform.rotation = Quaternion.Slerp(aimed, dangling, limp);
        bool shining = !local || held;
        torch.Show(true, shining);
        torch.Settle(held ? tuning.carriedBrightness : 1f, transform, gameObject.scene.GetPhysicsScene());
    }

    private Quaternion Aim(bool local, FlashlightTuning tuning)
    {
        Vector3 eye;
        Quaternion look;
        Camera view = local ? Camera.main : null;
        if (view != null)
        {
            eye = view.transform.position;
            look = view.transform.rotation;
        }
        else if (network != null)
        {
            eye = network.EyePosition;
            look = network.EyeRotation;
        }
        else
        {
            eye = transform.position + Vector3.up * 1.6f;
            look = transform.rotation;
        }
        Vector3 forward = look * Vector3.forward;
        float wanted = tuning.range;
        if (gameObject.scene.GetPhysicsScene().Raycast(eye, forward, out RaycastHit hit, tuning.range, aimMask,
                QueryTriggerInteraction.Ignore))
            wanted = hit.distance;
        wanted = Mathf.Max(wanted, tuning.aimMinimumDistance);
        aimDistance = Mathf.Lerp(aimDistance, wanted, 1f - Mathf.Exp(-tuning.aimSmoothing * Time.deltaTime));
        Vector3 direction = eye + forward * aimDistance - torch.transform.position;
        return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction, look * Vector3.up) : look;
    }
}
