using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(210)]
public sealed class PigFlashlight : MonoBehaviour
{
    public const string HoldingHand = "Hand_R";

    [SerializeField, Tooltip("The torch in the pig's hoof. It moves to the right hoof when the game starts.")] private Flashlight torch;

    private PlayerAvatar avatar;
    private NetworkPlayer network;
    private PigCapture capture;
    private PlayerKnockdown knockdown;
    private FlashlightAim aim;
    private Quaternion handRest = Quaternion.identity;
    private float limp;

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
        aim = new FlashlightAim();
        if (torch == null) return;
        handRest = torch.transform.localRotation;
        MoveToHoldingHand();
    }

    private void MoveToHoldingHand()
    {
        Transform socket = torch.transform.parent;
        if (socket == null || socket.parent == null || socket.parent.name == HoldingHand) return;
        foreach (Transform bone in socket.parent.root.GetComponentsInChildren<Transform>(true))
            if (bone.name == HoldingHand)
            {
                socket.SetParent(bone, false);
                return;
            }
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
        Quaternion aimed = limp < 1f ? Aim(local) : dangling;
        torch.transform.rotation = Quaternion.Slerp(aimed, dangling, limp);
        bool shining = !local || held || LocalView(local)?.ShowsEmoteBody(transform) == true;
        torch.Show(true, shining);
        torch.Settle(held ? tuning.carriedBrightness : 1f, transform, gameObject.scene.GetPhysicsScene());
    }

    private static GrayboxFirstPersonCamera LocalView(bool local) =>
        local && Camera.main != null && Camera.main.TryGetComponent<GrayboxFirstPersonCamera>(out var view) ? view : null;

    private Quaternion Aim(bool local)
    {
        Vector3 eye;
        Quaternion look;
        Camera view = local ? Camera.main : null;
        GrayboxFirstPersonCamera firstPerson = LocalView(local);
        if (firstPerson != null && firstPerson.UsesEmoteView(transform))
        {
            eye = firstPerson.ActorEye;
            look = firstPerson.LookRotation;
        }
        else if (view != null)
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
        return aim.Toward(eye, look, torch.transform.position, gameObject.scene.GetPhysicsScene());
    }
}
