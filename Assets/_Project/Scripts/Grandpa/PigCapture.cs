using FishNet.Object;
using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(165)]
public sealed class PigCapture : MonoBehaviour
{
    private const float AttachSeconds = 0.18f;

    private PlayerAvatar avatar;
    private NetworkPlayer network;
    private CharacterController controller;
    private Transform visual, headBone;
    private Quaternion visualRestRotation;
    private GrandpaAnimator holder;
    private bool held;
    private float heldSince;
    private Vector3 grabPosition;
    private Quaternion grabRotation;

    public bool IsHeld => held;
    private PlayerAvatar Avatar
    {
        get
        {
            if (avatar == null) avatar = GetComponent<PlayerAvatar>();
            return avatar;
        }
    }
    public GrandpaAnimator Holder => holder;
    public bool Authority => network == null || network.IsServerInitialized;
    public Vector3 EyePosition => headBone != null ? headBone.position + Vector3.up * 0.15f : transform.position + Vector3.up;

    private void Awake()
    {
        network = GetComponent<NetworkPlayer>();
        controller = GetComponent<CharacterController>();
        var appearance = GetComponentInChildren<PigAppearance>(true);
        if (appearance == null) return;
        SkinnedMeshRenderer body = null;
        foreach (SkinnedMeshRenderer skin in appearance.ModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (skin.name == "Body") { body = skin; break; }
        Transform rig = null;
        if (body != null)
            foreach (Transform bone in body.bones)
            {
                if (bone == null) continue;
                if (bone.name == "Head") headBone = bone;
                if (rig == null)
                    for (Transform parent = bone; parent != null && parent != transform; parent = parent.parent)
                        if (parent.name == "Pig_Rig") { rig = parent; break; }
            }
        visual = rig != null && rig.parent != null ? rig.parent : appearance.ModelRoot;
        visualRestRotation = visual.localRotation;
    }

    public bool TryHold(GrandpaAnimator by)
    {
        if (!Authority || held || by == null || Avatar == null || !Avatar.IsAlive) return false;
        if (network != null) return network.ServerSetCapture(by.GetComponent<NetworkObject>(), Vector3.zero);
        GetComponent<PlayerBallForm>()?.Exit();
        GetComponent<PlayerKnockdown>()?.SetDown(false, Vector3.zero);
        Apply(by, Vector3.zero);
        return true;
    }

    public void Release(Vector3 floorPoint)
    {
        if (!Authority || !held) return;
        if (network != null) network.ServerSetCapture(null, floorPoint);
        else Apply(null, floorPoint);
    }

    public void Apply(GrandpaAnimator next, Vector3 releasePosition)
    {
        bool nextHeld = next != null;
        if (nextHeld == held && next == holder) return;
        if (nextHeld)
        {
            holder = next; held = true; heldSince = Time.time;
            if (visual != null) { grabPosition = visual.position; grabRotation = visual.rotation; }
            if (controller != null) controller.enabled = false;
            return;
        }
        holder = null; held = false;
        if (visual != null) visual.localRotation = visualRestRotation;
        if (float.IsFinite(releasePosition.x) && float.IsFinite(releasePosition.y) && float.IsFinite(releasePosition.z))
            transform.position = releasePosition;
        if (controller != null)
            controller.enabled = Avatar != null && Avatar.IsAlive && GetComponent<PlayerBallForm>()?.IsBall != true;
    }

    private void LateUpdate()
    {
        if (!held) return;
        if (holder == null)
        {
            if (Authority) Release(transform.position);
            else { held = false; if (visual != null) visual.localRotation = visualRestRotation; }
            return;
        }
        Transform socket = holder.PigSocket != null ? holder.PigSocket : holder.transform;
        transform.SetPositionAndRotation(holder.transform.position, holder.transform.rotation);
        if (visual == null) return;
        float blend = Mathf.SmoothStep(0f, 1f, (Time.time - heldSince) / AttachSeconds);
        visual.SetPositionAndRotation(Vector3.Lerp(grabPosition, socket.position, blend),
            Quaternion.Slerp(grabRotation, socket.rotation, blend));
        AnimationClip pose = GrandpaTuning.Current.pigStruggleClip;
        if (pose != null && pose.length > 0f) pose.SampleAnimation(visual.gameObject, Mathf.Repeat(Time.time - heldSince, pose.length));
    }

    private void OnDisable()
    {
        if (!held) return;
        held = false; holder = null;
        if (visual != null) visual.localRotation = visualRestRotation;
    }
}
