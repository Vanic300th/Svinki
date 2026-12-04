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

    [SerializeField, Tooltip("Made once for this pig in its scene: a screen overlay with the nickname and the distance.")] private Canvas nameplatePrefab;
    [SerializeField] private float visibleDistance = 180f;
    [SerializeField, Tooltip("Opacity of the nickname at the visible distance.")] private float farOpacity = .65f;
    [SerializeField] private Color outlineColor = Color.black;
    [SerializeField, Range(0f, 1f)] private float outlineWidth = .25f;

    private NetworkPlayer player;
    private CharacterController body;
    private PlayerKnockdown knockdown;
    private Renderer[] avatarParts;
    private Canvas canvas;
    private TextMeshProUGUI label;
    private Vector2 plateSize;

    private void Awake()
    {
        player = GetComponent<NetworkPlayer>(); body = GetComponent<CharacterController>(); knockdown = GetComponent<PlayerKnockdown>();
        var pig = GetComponentInChildren<PigAppearance>(true);
        avatarParts = pig != null ? pig.ModelRoot.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
    }

    private void LateUpdate()
    {
        if (player == null || !player.IsClientStarted) return;
        if (canvas == null)
        {
            canvas = Instantiate(nameplatePrefab);
            SceneManager.MoveGameObjectToScene(canvas.gameObject, gameObject.scene);
            label = canvas.GetComponentInChildren<TextMeshProUGUI>(true);
            label.outlineColor = outlineColor; label.outlineWidth = outlineWidth;
            plateSize = label.rectTransform.sizeDelta;
        }
        Camera camera = Camera.main;
        var lobby = NetworkLobby.Instance;
        float distance = camera != null ? Vector3.Distance(camera.transform.position, transform.position) : 999;
        canvas.enabled = !player.IsOwner && !player.IsDead && SpectatorCamera.CurrentTarget != player && camera != null && distance < visibleDistance &&
            lobby?.Results == null && lobby?.MenuVisible != true;
        if (!canvas.enabled) return;
        Vector3 anchor = knockdown != null ? knockdown.HeadPosition : transform.position;
        float capsuleTop = body != null ? body.center.y + body.height * .5f : 1.8f;
        float top = knockdown != null && knockdown.VisualAmount > .1f ? anchor.y : transform.TransformPoint(new Vector3(0, capsuleTop, 0)).y;
        foreach (Renderer part in avatarParts)
            if (part != null && part.enabled && part.gameObject.activeInHierarchy) top = Mathf.Max(top, part.bounds.max.y);
        anchor.y = top + .25f;
        Vector3 screen = camera.WorldToScreenPoint(anchor);
        if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height)
        { canvas.enabled = false; return; }
        if (layoutFrame != Time.frameCount) { occupied.Clear(); layoutFrame = Time.frameCount; }
        Rect box = new Rect(screen.x - plateSize.x * .5f, screen.y, plateSize.x, plateSize.y);
        for (int attempt = 0; attempt < 6; attempt++)
        {
            bool overlap = false; foreach (Rect other in occupied) if (box.Overlaps(other)) { overlap = true; break; }
            if (!overlap) break;
            box.y += 40;
        }
        box.y = Mathf.Min(box.y, Screen.height - plateSize.y - 2); occupied.Add(box);
        label.rectTransform.anchoredPosition = new Vector2(screen.x, box.y + plateSize.y * .5f);
        var tint = PlayerIdentityColor.For(player);
        tint.a = Mathf.Lerp(1, farOpacity, Mathf.Clamp01(distance / visibleDistance));
        label.color = tint;
        label.text = (string.IsNullOrWhiteSpace(player.ParticipantName) ? "Pig" : player.ParticipantName) + "\n" + Mathf.RoundToInt(distance) + " m";
    }

    private void OnDisable() { if (canvas != null) canvas.enabled = false; }
    private void OnDestroy() { if (canvas != null) Destroy(canvas.gameObject); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { occupied.Clear(); layoutFrame = -1; }
}
