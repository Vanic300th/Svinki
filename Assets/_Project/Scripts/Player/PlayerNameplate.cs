using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Screen overlay deliberately remains visible through geometry.</summary>
[DisallowMultipleComponent, DefaultExecutionOrder(1200)]
public sealed class PlayerNameplate : MonoBehaviour
{
    private static readonly List<Rect> occupied = new List<Rect>();
    private static int layoutFrame = -1;

    [SerializeField, Tooltip("Made once for this pig in its scene: a screen overlay with the nickname, the distance and a microphone badge.")] private Canvas nameplatePrefab;
    [SerializeField] private float visibleDistance = 180f;
    [SerializeField, Tooltip("Opacity of the plate at the visible distance.")] private float farOpacity = .65f;
    [SerializeField, Min(0), Tooltip("Screen pixels between plates of pigs standing close together.")] private float stackGap = 4f;

    private NetworkPlayer player;
    private CharacterController body;
    private PlayerKnockdown knockdown;
    private VoicePlayback voice;
    private Renderer[] avatarParts;
    private PlayerNameplateView view;
    private TextMeshProUGUI label;

    public TextMeshProUGUI Nickname => label;

    private void Awake()
    {
        player = GetComponent<NetworkPlayer>(); body = GetComponent<CharacterController>(); knockdown = GetComponent<PlayerKnockdown>();
        var pig = GetComponentInChildren<PigAppearance>(true);
        avatarParts = pig != null ? pig.ModelRoot.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
    }

    private void LateUpdate()
    {
        if (player == null || !player.IsClientStarted) return;
        if (view == null)
        {
            var canvas = Instantiate(nameplatePrefab);
            SceneManager.MoveGameObjectToScene(canvas.gameObject, gameObject.scene);
            view = canvas.GetComponent<PlayerNameplateView>();
            label = view.Nickname;
        }
        if (voice == null) TryGetComponent(out voice);
        Camera camera = Camera.main;
        var lobby = NetworkLobby.Instance;
        float distance = camera != null ? Vector3.Distance(camera.transform.position, transform.position) : 999;
        view.Visible = !player.IsOwner && !player.IsDead && SpectatorCamera.CurrentTarget != player && camera != null && distance < visibleDistance &&
            lobby?.Results == null && lobby?.MenuVisible != true && !GrandpaRoundHud.ResultsShown;
        if (!view.Visible) return;
        Vector3 anchor = knockdown != null ? knockdown.HeadPosition : transform.position;
        float capsuleTop = body != null ? body.center.y + body.height * .5f : 1.8f;
        float top = knockdown != null && knockdown.VisualAmount > .1f ? anchor.y : transform.TransformPoint(new Vector3(0, capsuleTop, 0)).y;
        foreach (Renderer part in avatarParts)
            if (part != null && part.enabled && part.gameObject.activeInHierarchy) top = Mathf.Max(top, part.bounds.max.y);
        anchor.y = top + .25f;
        Vector3 screen = camera.WorldToScreenPoint(anchor);
        if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height)
        { view.Visible = false; return; }
        if (layoutFrame != Time.frameCount) { occupied.Clear(); layoutFrame = Time.frameCount; }
        Vector2 size = view.ScreenSize;
        Rect box = new Rect(screen.x - size.x * .5f, screen.y, size.x, size.y);
        for (int attempt = 0; attempt < 6; attempt++)
        {
            bool overlap = false; foreach (Rect other in occupied) if (box.Overlaps(other)) { overlap = true; break; }
            if (!overlap) break;
            box.y += size.y + stackGap;
        }
        box.y = Mathf.Min(box.y, Screen.height - size.y - 2); occupied.Add(box);
        string nickname = string.IsNullOrWhiteSpace(player.ParticipantName) ? null : player.ParticipantName;
        view.Show(new Vector2(screen.x, box.y), nickname, Mathf.RoundToInt(distance), PlayerIdentityColor.For(player),
            Mathf.Lerp(1, farOpacity, Mathf.Clamp01(distance / visibleDistance)), voice != null && voice.IsSpeaking);
    }

    private void OnDisable() { if (view != null) view.Visible = false; }
    private void OnDestroy() { if (view != null) Destroy(view.gameObject); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { occupied.Clear(); layoutFrame = -1; }
}
