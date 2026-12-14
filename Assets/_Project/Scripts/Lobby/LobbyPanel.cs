using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-400)]
public sealed partial class LobbyPanel : MonoBehaviour
{
    private static LobbyPanel instance;

    [SerializeField, Tooltip("Shown while any social object window is open.")] private GameObject panel;
    [SerializeField, Tooltip("Window of the TV.")] private TelevisionScreen televisionScreen;
    [SerializeField, Tooltip("Window of the drawing board.")] private DrawingScreen drawingScreen;

    private LobbyInteractable target;
    private PlayerAvatar player;
    private GameObject window;
    private RectTransform drawingArea;
    private CursorLockMode oldLock;
    private bool oldVisible, erase, stroking;
    private Vector2? lastSent;
    private float nextSend, unmutedVolume = .35f;
    private string mediaInputError;
    private readonly List<Vector2> pending = new List<Vector2>();

    public static bool IsOpen => instance != null && instance.window != null;
    public static bool IsViewing(LobbyTelevision television) => instance != null && instance.window != null && instance.target == television;
    public static void Open(LobbyInteractable item, PlayerAvatar owner) { if (instance != null) instance.Show(item, owner); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        panel.SetActive(false);
        WireGameSelection();
        WireTelevision();
        WireLocker();
        WireJukebox();
        WireDrawing();
    }

    private void Show(LobbyInteractable item, PlayerAvatar owner)
    {
        Close();
        target = item;
        player = owner;
        erase = false;
        oldLock = Cursor.lockState;
        oldVisible = Cursor.visible;
        if (NetworkLobby.Instance != null) NetworkLobby.Instance.CargoOpen = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        panel.SetActive(true);
        if (item is LobbyGameSelector) OpenGameSelection();
        else if (item is LobbyJukebox box) OpenJukebox(box);
        else if (item is LobbyTelevision television) OpenTelevision(television);
        else if (item is PlayerLocker locker) OpenLocker(locker);
        else if (item is DrawingBoard board) OpenDrawing(board);
    }

    private void Activate(GameObject view)
    {
        window = view;
        window.SetActive(true);
    }

    private void WireTelevision()
    {
        televisionScreen.Back += Close;
        televisionScreen.Shown += ShowVideo;
        televisionScreen.Stop += () => target?.Request(player, LobbyAction.Stop);
        televisionScreen.PlayPause += () => target?.Request(player, LobbyAction.PlayPause);
        televisionScreen.Forward += () =>
        {
            if (target is LobbyTelevision television)
                target.Request(player, LobbyAction.Seek, index: Mathf.FloorToInt((float)television.Position) + TelevisionScreen.SeekStep);
        };
        televisionScreen.VolumeChanged += SetVolume;
        televisionScreen.Muted += ToggleMute;
    }

    private void OpenTelevision(LobbyTelevision television)
    {
        Activate(televisionScreen.gameObject);
        televisionScreen.Open();
        if (television.LocalVolume > 0) unmutedVolume = television.LocalVolume;
        var input = televisionScreen.Picture.GetComponent<YouTubePlayerInput>();
        if (input != null) input.Television = television;
    }

    private void RefreshTelevision(LobbyTelevision television)
    {
        var state = television.State;
        bool has = !string.IsNullOrEmpty(state.Url);
        televisionScreen.ShowNow(new TelevisionNow
        {
            HasVideo = has,
            Playing = state.Playing,
            Loading = television.IsPreparing,
            Title = state.Title,
            AddedBy = state.AddedBy,
            Position = television.Position,
            Duration = state.Duration
        }, television.LocalPreview);
        televisionScreen.ShowNotice(mediaInputError ?? television.LocalError);
        televisionScreen.ShowVolume(television.LocalVolume);
    }

    private void ShowVideo(string link)
    {
        if (!(target is LobbyTelevision television)) return;
        link = link?.Trim() ?? "";
        if (!MediaSourceProvider.TryResolve(link, television.Kind, out _))
        {
            mediaInputError = "Use a YouTube or compatible HTTP/HTTPS video URL";
            return;
        }
        mediaInputError = null;
        target.Request(player, LobbyAction.Load, link);
        televisionScreen.ClearLink();
    }

    private void SetVolume(float value)
    {
        if (!(target is LobbyMediaPlayer media)) return;
        media.LocalVolume = value;
        if (value > 0) unmutedVolume = value;
    }

    private void ToggleMute()
    {
        if (!(target is LobbyMediaPlayer media)) return;
        if (media.LocalVolume > 0)
        {
            unmutedVolume = media.LocalVolume;
            media.LocalVolume = 0;
        }
        else media.LocalVolume = Mathf.Max(.05f, unmutedVolume);
    }

    private void WireDrawing()
    {
        drawingScreen.Back += Close;
        drawingScreen.Pen += () =>
        {
            erase = false;
            drawingScreen.ShowTool(false);
        };
        drawingScreen.Eraser += () =>
        {
            erase = true;
            drawingScreen.ShowTool(true);
        };
        drawingScreen.Clear += () => target?.Request(player, LobbyAction.ClearBoard);
    }

    private void OpenDrawing(DrawingBoard board)
    {
        Activate(drawingScreen.gameObject);
        drawingScreen.Open(board.Texture, NetworkLobby.Instance?.Offline == true || NetworkLobby.Instance?.IsHost == true);
        drawingArea = drawingScreen.Area;
    }

    private void Update()
    {
        if (window == null) return;
        if (LockerPhotoViewer.IsOpen || LockerPhotoViewer.ConsumedEscape) return;
        var lobby = NetworkLobby.Instance;
        if (target == null || player == null || !player.IsAlive || lobby != null && (lobby.Results != null || lobby.MenuVisible) ||
            !gamesFromMenu && Vector3.Distance(player.Position, target.transform.position) > 6)
        {
            Close();
            return;
        }
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
        {
            WindowInput.ConsumeEscape();
            if (target is LobbyGameSelector) LeaveGameSelection();
            else Close();
            return;
        }
        if (target is LobbyGameSelector) RefreshGameSelection();
        else if (target is LobbyJukebox box) RefreshJukebox(box);
        else if (target is LobbyTelevision television) RefreshTelevision(television);
        else if (target is PlayerLocker locker) RefreshLocker(locker);
        else if (target is DrawingBoard board)
        {
            drawingScreen.ShowStrokes(board.CommandCount);
            ReadPointer();
        }
    }

    private void ReadPointer()
    {
        if (Mouse.current == null || drawingArea == null) return;
        if (!Mouse.current.leftButton.isPressed) stroking = false;
        else if ((stroking || pending.Count == 0)
            && RectTransformUtility.ScreenPointToLocalPointInRectangle(drawingArea, Mouse.current.position.ReadValue(), null, out var point))
        {
            var rect = drawingArea.rect;
            Vector2 normalized = new Vector2((point.x - rect.xMin) / rect.width, (point.y - rect.yMin) / rect.height);
            if (normalized.x < 0 || normalized.x > 1 || normalized.y < 0 || normalized.y > 1) stroking = false;
            else
            {
                if (!stroking)
                {
                    stroking = true;
                    lastSent = null;
                }
                if (pending.Count == 0 && lastSent.HasValue) pending.Add(lastSent.Value);
                if (pending.Count < 32 && (pending.Count == 0 || Vector2.Distance(pending[pending.Count - 1], normalized) > .004f))
                    pending.Add(normalized);
            }
        }
        if (Time.unscaledTime >= nextSend) FlushPoints();
    }

    private void FlushPoints()
    {
        if (pending.Count == 0) return;
        if (pending.Count == 1 && lastSent.HasValue && pending[0] == lastSent.Value)
        {
            pending.Clear();
            return;
        }
        target.Request(player, LobbyAction.Stroke, erase ? "erase" : "draw", erase ? 10 : 3, pending.ToArray());
        lastSent = pending[pending.Count - 1];
        pending.Clear();
        nextSend = Time.unscaledTime + .1f;
    }

    private void Close()
    {
        if (window == null) return;
        if (window == games.gameObject) NetworkLobby.Instance?.ChoosingGame(false);
        CloseJukebox();
        var input = televisionScreen.Picture.GetComponent<YouTubePlayerInput>();
        if (input != null) input.Television = null;
        window.SetActive(false);
        panel.SetActive(false);
        window = null;
        gamesFromMenu = false;
        target = null;
        player = null;
        drawingArea = null;
        pending.Clear();
        stroking = false;
        lastSent = null;
        mediaInputError = null;
        if (NetworkLobby.Instance != null) NetworkLobby.Instance.CargoOpen = false;
        Cursor.lockState = oldLock;
        Cursor.visible = oldVisible;
    }

    private void OnDestroy()
    {
        Close();
        if (instance == this) instance = null;
    }
}
