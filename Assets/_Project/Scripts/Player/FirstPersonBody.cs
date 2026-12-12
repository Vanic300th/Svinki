using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(200)]
public sealed class FirstPersonBody : MonoBehaviour
{
    [SerializeField] private SkinnedMeshRenderer source;
    [SerializeField] private Mesh bodyMesh;
    [SerializeField] private float paintedHeadCutoff = -1f;
    [SerializeField] private SkinnedMeshRenderer[] additionalSources;
    [SerializeField] private SkinnedMeshRenderer body;
    [SerializeField] private SkinnedMeshRenderer[] additionalBodies = new SkinnedMeshRenderer[0];
    private NetworkPlayer player;
    private PigCapture capture;
    private MaterialPropertyBlock appearanceColors;

    private void Awake() { player = GetComponent<NetworkPlayer>(); capture = GetComponent<PigCapture>(); }

    private void LateUpdate()
    {
        bool local = (player == null || player.IsOwner) && GetComponent<PlayerAvatar>()?.IsAlive != false;
        bool carried = capture != null && capture.IsHeld;
        if (!local || source == null || bodyMesh == null || GetComponent<PlayerBallForm>()?.IsBall == true || carried)
        {
            if (body != null) body.enabled = false;
            foreach (var part in additionalBodies) part.enabled = false;
            return;
        }
        if (paintedHeadCutoff > 0f && body.sharedMesh != source.sharedMesh)
            body.sharedMesh = source.sharedMesh;
        body.enabled = true;
        Follow(body, source);
        for (int i = 0; i < additionalBodies.Length; i++)
        { additionalBodies[i].enabled = true; Follow(additionalBodies[i], additionalSources[i]); }
        Camera camera = Camera.main;
        if (camera != null && (!camera.TryGetComponent<GrayboxFirstPersonCamera>(out var view) || !view.UsesEmoteView(transform)))
            camera.cullingMask |= 1 << body.gameObject.layer;
    }
    private void Follow(SkinnedMeshRenderer skin, SkinnedMeshRenderer original)
    {
        if (appearanceColors == null) appearanceColors = new MaterialPropertyBlock();
        for (int i = 0; i < original.sharedMaterials.Length; i++)
        {
            original.GetPropertyBlock(appearanceColors, i);
            if (skin == body && paintedHeadCutoff > 0f)
                appearanceColors.SetFloat("_FirstPersonCutoff", paintedHeadCutoff);
            skin.SetPropertyBlock(appearanceColors, i);
        }
        int shapes = skin.sharedMesh.blendShapeCount;
        if (shapes == original.sharedMesh.blendShapeCount)
            for (int i = 0; i < shapes; i++) skin.SetBlendShapeWeight(i, original.GetBlendShapeWeight(i));
        skin.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
        skin.transform.localScale = new Vector3(
            original.transform.lossyScale.x / transform.lossyScale.x,
            original.transform.lossyScale.y / transform.lossyScale.y,
            original.transform.lossyScale.z / transform.lossyScale.z);
    }
}
