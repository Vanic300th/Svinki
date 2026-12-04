using System.Collections.Generic;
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
    [SerializeField, Tooltip("One row is made from this prefab for every message.")] private TMP_Text messagePrefab;
    [SerializeField] private Color localColor = new Color(.79f, .62f, .68f);
    [SerializeField] private Color otherColor = new Color(.97f, .91f, .89f);
    [SerializeField] private float closedHeight = 240f;
    [SerializeField] private float openHeight = 380f;

    private readonly Queue<TMP_Text> rows = new Queue<TMP_Text>();
    private bool wasOpen, wasSession;
    private string room;

    public int Count => rows.Count;
    public string[] Messages { get { var values = new List<string>(); foreach (var row in rows) values.Add(row.text); return values.ToArray(); } }

    private void Awake()
    {
        root.gameObject.SetActive(false);
        scroll.enabled = false;
        viewportImage.raycastTarget = false;
    }

    public void Append(string nickname, string message, bool local)
    {
        string clean = PlayerChat.CleanMessage(message);
        if (clean.Length == 0) return;
        bool follow = !PlayerChat.IsOpen || scroll.verticalNormalizedPosition < .1f;
        var label = Instantiate(messagePrefab, content, false);
        label.color = local ? localColor : otherColor;
        string name = PlayerChat.CleanMessage(nickname);
        label.text = (string.IsNullOrEmpty(name) ? "Player" : name) + ": " + clean;
        rows.Enqueue(label);
        while (rows.Count > Capacity) { var old = rows.Dequeue(); old.gameObject.SetActive(false); Destroy(old.gameObject); }
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Canvas.ForceUpdateCanvases();
        if (follow) scroll.verticalNormalizedPosition = 0;
    }

    private void Clear()
    {
        while (rows.Count > 0) Destroy(rows.Dequeue().gameObject);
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
        bool shown = rows.Count > 0 && PlayerRegistry.Players.Count > 0 && (lobby == null || !lobby.MenuVisible && lobby.Results == null) && !EmoteWheel.IsOpen;
        if (root.gameObject.activeSelf != shown) root.gameObject.SetActive(shown);
        viewportImage.raycastTarget = open;
        scroll.enabled = open;
        if (wasOpen == open) return;
        wasOpen = open;
        root.sizeDelta = new Vector2(root.sizeDelta.x, open ? openHeight : closedHeight);
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 0;
    }
}
