using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerChatBubble : MonoBehaviour
{
    [SerializeField] private RectTransform bubble;
    [SerializeField] private Canvas canvas;
    [SerializeField, Tooltip("Its left, right, top and bottom offsets are the bubble padding.")] private TMP_Text label;
    [SerializeField] private float minimumHeight = 68f;
    [SerializeField] private float visibleSeconds = 6f;
    [SerializeField] private float visibleDistance = 30f;
    [SerializeField, Tooltip("Height above the top of the pig's body, metres.")] private float heightAboveHead = .38f;
    [SerializeField, Tooltip("Height above the head of a knocked down pig, metres.")] private float heightAboveFallenHead = .65f;

    private Transform owner;
    private CharacterController body;
    private PlayerKnockdown knockdown;
    private float visibleUntil;

    public static void Show(GameObject player, string message)
    {
        if (player == null || PlayerChat.Instance == null) return;
        var avatar = player.GetComponent<PlayerAvatar>();
        var network = player.GetComponent<NetworkPlayer>();
        string nickname = network?.ParticipantName ?? NetworkLobby.Instance?.Nickname ?? "Player";
        PlayerChat.Instance.GetComponent<PlayerChatHistory>()?.Append(nickname, message, avatar != null && avatar.IsLocal, PlayerIdentityColor.For(network));
        var chat = player.GetComponentInChildren<PlayerChatBubble>(true);
        if (chat == null) chat = Instantiate(PlayerChat.Instance.BubblePrefab, player.transform, false);
        chat.ShowMessage(message);
    }

    private void ShowMessage(string message)
    {
        if (owner == null)
        {
            owner = transform.parent;
            body = owner.GetComponent<CharacterController>();
            knockdown = owner.GetComponent<PlayerKnockdown>();
        }
        label.text = message;
        var padding = label.rectTransform.sizeDelta;
        Vector2 preferred = label.GetPreferredValues(message, bubble.sizeDelta.x + padding.x, 0);
        bubble.sizeDelta = new Vector2(bubble.sizeDelta.x, Mathf.Max(minimumHeight, preferred.y - padding.y));
        visibleUntil = Time.unscaledTime + visibleSeconds;
        gameObject.SetActive(true);
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime >= visibleUntil) { gameObject.SetActive(false); return; }
        Camera camera = Camera.main;
        canvas.enabled = camera != null && Vector3.Distance(camera.transform.position, owner.position) <= visibleDistance;
        if (!canvas.enabled) return;
        float top = body != null ? body.center.y + body.height * .5f : 1.8f;
        bubble.position = owner.TransformPoint(new Vector3(0, top + heightAboveHead, 0));
        if (knockdown != null && knockdown.VisualAmount > .1f) bubble.position = knockdown.HeadPosition + Vector3.up * heightAboveFallenHead;
        bubble.rotation = camera.transform.rotation;
    }
}
