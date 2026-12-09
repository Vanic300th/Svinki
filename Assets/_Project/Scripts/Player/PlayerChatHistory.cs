using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PlayerChatHistory : MonoBehaviour
{
    public const int Capacity = 50;

    [SerializeField] private RectTransform root;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private RectTransform content;
    [SerializeField, Tooltip("Catches the mouse wheel only while the chat is open.")] private Image viewportImage;
    [SerializeField, Tooltip("One row is made from this prefab for every message. With rich text on, the sender's name takes the sender's colour.")] private TMP_Text messagePrefab;
    [SerializeField] private Color localColor = new Color(.79f, .62f, .68f);
    [SerializeField] private Color otherColor = new Color(.97f, .91f, .89f);
    [SerializeField] private float closedHeight = 240f;
    [SerializeField] private float openHeight = 380f;
    [SerializeField, Tooltip("How far the history moves up while typing, to make room for the message field.")] private float openRaise;

    private readonly Queue<(TMP_Text label, string text)> rows = new Queue<(TMP_Text, string)>();
    private bool wasOpen, wasSession;
    private string room;
    private float restY;

    public int Count => rows.Count;
    public string[] Messages { get { var values = new List<string>(); foreach (var row in rows) values.Add(row.text); return values.ToArray(); } }

    private void Awake()
    {
        root.gameObject.SetActive(false);
        scroll.enabled = false;
        viewportImage.raycastTarget = false;
        restY = root.anchoredPosition.y;
    }

    public void Append(string nickname, string message, bool local, Color? nameColor = null)
    {
        string clean = PlayerChat.CleanMessage(message);
        if (clean.Length == 0) return;
        bool follow = !PlayerChat.IsOpen || scroll.verticalNormalizedPosition < .1f;
        var label = Instantiate(messagePrefab, content, false);
        label.color = local ? localColor : otherColor;
        string name = PlayerChat.CleanMessage(nickname);
        if (string.IsNullOrEmpty(name)) name = "Player";
        string text = name + ": " + clean;
        if (!label.richText) label.text = text;
        else if (nameColor.HasValue) label.text = "<color=#" + ColorUtility.ToHtmlStringRGB(nameColor.Value) + "><b>" + Literal(name + ":") + "</b></color> " + Literal(clean);
        else label.text = Literal(text);
        rows.Enqueue((label, text));
        while (rows.Count > Capacity) { var old = rows.Dequeue().label; old.gameObject.SetActive(false); Destroy(old.gameObject); }
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Canvas.ForceUpdateCanvases();
        if (follow) scroll.verticalNormalizedPosition = 0;
    }

    private static string Literal(string text) => "<noparse>" + Regex.Replace(text, "</noparse>", "", RegexOptions.IgnoreCase) + "</noparse>";

    private void Clear()
    {
        while (rows.Count > 0) Destroy(rows.Dequeue().label.gameObject);
    }

    private void Update()
    {
        var lobby = NetworkLobby.Instance;
        bool session = lobby != null && (lobby.Offline || lobby.InSession);
        string nextRoom = lobby == null ? "" : lobby.Offline ? "offline" : lobby.Snapshot.code;
        if (wasSession && (!session || room != nextRoom)) Clear();
        wasSession = session;
        room = nextRoom;
        bool open = PlayerChat.IsOpen;
        bool shown = rows.Count > 0 && PlayerRegistry.Players.Count > 0 && (lobby == null || !lobby.MenuVisible && lobby.Results == null) && !EmoteWheel.IsOpen && !LobbyPanel.IsOpen;
        if (root.gameObject.activeSelf != shown) root.gameObject.SetActive(shown);
        viewportImage.raycastTarget = open;
        scroll.enabled = open;
        if (wasOpen == open) return;
        wasOpen = open;
        root.anchoredPosition = new Vector2(root.anchoredPosition.x, restY + (open ? openRaise : 0));
        root.sizeDelta = new Vector2(root.sizeDelta.x, open ? openHeight : closedHeight);
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 0;
    }
}
