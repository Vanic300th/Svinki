using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-400)]
public sealed partial class LobbyPanel : MonoBehaviour
{
    [Serializable] private sealed class MediaView
    {
        public GameObject root;
        public TMP_Text title, status;
        [Tooltip("Local volume and attribution line under the controls.")] public TMP_Text help;
        public TMP_InputField url;
        public Button load, playPause, stop, volumeDown, mute, volumeUp, close;
        [Tooltip("Television only.")] public Button seek;
        [Tooltip("Television only: the picture of the video.")] public RawImage player;
    }

    [Serializable] private sealed class DrawingView
    {
        public GameObject root;
        public TMP_Text title, status;
        public RawImage surface;
        public Button draw, erase, clear, close;
    }

    private static LobbyPanel instance;
    private static int escapeFrame = -1;
    public static bool ConsumedEscape => escapeFrame == Time.frameCount;

    [SerializeField, Tooltip("Shown while any social object window is open.")] private GameObject panel;
    [SerializeField] private MediaView jukebox;
    [SerializeField] private MediaView television;
    [SerializeField] private DrawingView drawing;

    private LobbyInteractable target;
    private PlayerAvatar player;
    private GameObject window;
    private TMP_Text status;
    private RawImage preview;
    private RectTransform drawingArea;
    private CursorLockMode oldLock;
    private bool oldVisible, erase;
    private int photo;
    private float nextSend;
    private readonly List<Vector2> pending = new List<Vector2>();

    public static bool IsViewing(LobbyTelevision television) => instance != null && instance.window != null && instance.target == television;
    public static void Open(LobbyInteractable item, PlayerAvatar owner) { if (instance != null) instance.Show(item, owner); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; escapeFrame = -1; }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        panel.SetActive(false);
        WireGameSelection();
        WireMedia(jukebox, true);
        WireMedia(television, false);
        WireLocker();
        WireMusicSearch();
        drawing.close.onClick.AddListener(Close);
        drawing.draw.onClick.AddListener(() => erase = false);
        drawing.erase.onClick.AddListener(() => erase = true);
        drawing.clear.onClick.AddListener(() => target?.Request(player, LobbyAction.ClearBoard));
    }

    private void Show(LobbyInteractable item, PlayerAvatar owner)
    {
        Close(); target = item; player = owner; photo = 0; erase = false;
        oldLock = Cursor.lockState; oldVisible = Cursor.visible;
        if (NetworkLobby.Instance != null) NetworkLobby.Instance.CargoOpen = true;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        panel.SetActive(true);
        if (item is LobbyGameSelector) OpenGameSelection();
        else if (item is LobbyJukebox box) OpenMedia(jukebox, box);
        else if (item is LobbyMediaPlayer media) OpenMedia(television, media);
        else if (item is PlayerLocker locker) OpenLocker(locker);
        else if (item is DrawingBoard board) OpenDrawing(board);
    }

    private void Activate(GameObject view, TMP_Text title, TMP_Text viewStatus)
    {
        window = view;
        window.SetActive(true);
        status = viewStatus;
        GameLanguage.Set(title, target.name.ToUpperInvariant());
        GameLanguage.Set(status, "");
    }

    private void WireMedia(MediaView view, bool music)
    {
        view.close.onClick.AddListener(Close);
        view.load.onClick.AddListener(() => LoadUrl(view));
        view.playPause.onClick.AddListener(() => target?.Request(player, LobbyAction.PlayPause));
        view.stop.onClick.AddListener(() => target?.Request(player, music ? LobbyAction.Skip : LobbyAction.Stop));
        if (view.seek != null) view.seek.onClick.AddListener(() => { if (target is LobbyMediaPlayer media) target.Request(player, LobbyAction.Seek, index: Mathf.FloorToInt((float)media.Position) + 10); });
        view.volumeDown.onClick.AddListener(() => { if (target is LobbyMediaPlayer media) media.LocalVolume -= .1f; });
        view.mute.onClick.AddListener(() => { if (target is LobbyMediaPlayer media) media.LocalVolume = 0; });
        view.volumeUp.onClick.AddListener(() => { if (target is LobbyMediaPlayer media) media.LocalVolume += .1f; });
    }

    private void OpenMedia(MediaView view, LobbyMediaPlayer media)
    {
        Activate(view.root, view.title, view.status);
        view.url.SetTextWithoutNotify("");
        preview = view.player;
        if (preview != null)
        {
            preview.texture = media.LocalPreview;
            var input = preview.GetComponent<YouTubePlayerInput>();
            if (input != null) input.Television = media as LobbyTelevision;
        }
        if (media is LobbyJukebox) { musicAttribution = view.help; OpenMusicSearch(); }
        else GameLanguage.Set(view.help, "YouTube plays while the screen is visible · local volume");
    }

    private void LoadUrl(MediaView view)
    {
        if (!(target is LobbyMediaPlayer media)) return;
        bool tv = media is LobbyTelevision;
        if (!MediaSourceProvider.TryResolve(view.url.text, media.Kind, out _)) { mediaInputError = tv ? "Use a YouTube or compatible HTTP/HTTPS video URL" : "Use a ccMixter track page or direct HTTP/HTTPS audio URL"; return; }
        mediaInputError = null;
        target.Request(player, LobbyAction.Load, view.url.text);
    }

    private void OpenDrawing(DrawingBoard board)
    {
        Activate(drawing.root, drawing.title, drawing.status);
        preview = drawing.surface;
        preview.texture = board.Texture;
        drawingArea = preview.rectTransform;
        drawing.clear.interactable = NetworkLobby.Instance?.Offline == true || NetworkLobby.Instance?.IsHost == true;
    }

    private void Update()
    {
        if (window == null) return;
        if (LockerPhotoViewer.IsOpen || LockerPhotoViewer.ConsumedEscape) return;
        var lobby = NetworkLobby.Instance;
        if (target == null || player == null || !player.IsAlive || lobby != null && (lobby.Results != null || lobby.MenuVisible) ||
            Vector3.Distance(player.Position, target.transform.position) > 6) { Close(); return; }
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) { escapeFrame = Time.frameCount; Close(); return; }
        if (target is LobbyGameSelector)
        {
            RefreshGameSelection();
        }
        else if (target is LobbyMediaPlayer media)
        {
            string queue = media is LobbyJukebox box ? "\n" + GameLanguage.Text("QUEUE") + "\n" + string.Join("\n", box.Queue.Take(3).Select((t, i) => (i + 1) + ". " + t.Title + " — " + t.Player)) + (box.Queue.Count() > 3 ? "\n" + GameLanguage.Text("… " + (box.Queue.Count() - 3) + " more queued") : "") : "";
            string problem = GameLanguage.Text(mediaInputError ?? media.LocalError);
            GameLanguage.SetLiteral(status, (media.State.Title ?? GameLanguage.Text("No media")) + " — " + (media.State.AddedBy ?? "") + "\n" + FormatTime(media.Position) + " / " + FormatTime(media.State.Duration) +
                " · " + GameLanguage.Text("volume " + Mathf.RoundToInt(media.LocalVolume * 100) + "%") + (media.IsPreparing ? " · " + GameLanguage.Text("buffering…") : "") + (problem.Length > 0 ? "\n" + problem : queue));
            if (preview != null) preview.texture = media.LocalPreview;
            if (musicAttribution != null) GameLanguage.Set(musicAttribution, media.LocalCatalogTrack != null ? "ccMixter · " + media.LocalCatalogTrack.Credit + " · " + media.LocalCatalogTrack.LicenseName : "Music continues after closing this menu · local volume");
        }
        else if (target is PlayerLocker locker)
        {
            int count = PhotoAlbum.Instance?.SavedCount ?? 0; photo = Mathf.Clamp(photo, 0, Mathf.Max(0, count - 1));
            preview.texture = count > 0 ? PhotoAlbum.Instance.SavedPhoto(photo) : null;
            GameLanguage.Set(status, PhotoAlbum.Instance?.PersistenceError ?? (count == 0 ? "No saved photos yet. K — camera · LMB — shutter" : "SAVED PHOTO " + (photo + 1) + " / " + count));
            RefreshLocker(locker);
        }
        else if (target is DrawingBoard board)
        {
            GameLanguage.SetLiteral(status, GameLanguage.Text(erase ? "ERASE" : "DRAW") + " · " + GameLanguage.Text(board.CommandCount + " commands · hold LMB"));
            ReadPointer();
        }
    }

    private void ReadPointer()
    {
        if (Mouse.current == null || drawingArea == null) return;
        if (Mouse.current.leftButton.isPressed && RectTransformUtility.ScreenPointToLocalPointInRectangle(drawingArea, Mouse.current.position.ReadValue(), null, out var point))
        {
            var rect = drawingArea.rect;
            Vector2 normalized = new Vector2((point.x - rect.xMin) / rect.width, (point.y - rect.yMin) / rect.height);
            if (normalized.x >= 0 && normalized.x <= 1 && normalized.y >= 0 && normalized.y <= 1 &&
                (pending.Count == 0 || Vector2.Distance(pending[pending.Count - 1], normalized) > .004f)) pending.Add(normalized);
            if (pending.Count >= 24 || Time.unscaledTime >= nextSend) FlushPoints();
        }
        else if (Time.unscaledTime >= nextSend) FlushPoints();
    }

    private void FlushPoints()
    {
        if (pending.Count == 0) return;
        target.Request(player, LobbyAction.Stroke, erase ? "erase" : "draw", erase ? 10 : 3, pending.ToArray());
        pending.Clear(); nextSend = Time.unscaledTime + .12f;
    }

    private void Close()
    {
        if (window == null) return;
        CancelMusicSearch();
        window.SetActive(false); panel.SetActive(false); window = null;
        target = null; player = null; preview = null; drawingArea = null; pending.Clear(); mediaInputError = null;
        if (NetworkLobby.Instance != null) NetworkLobby.Instance.CargoOpen = false;
        Cursor.lockState = oldLock; Cursor.visible = oldVisible;
    }

    private static string FormatTime(double value) => !double.IsFinite(value) || value < 0 ? "00:00" : ((int)value / 60).ToString("00") + ":" + ((int)value % 60).ToString("00");

    private void OnDestroy() { Close(); if (instance == this) instance = null; }
}
