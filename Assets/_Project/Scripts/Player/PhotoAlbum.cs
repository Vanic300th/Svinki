using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

[DefaultExecutionOrder(-350)]
public sealed partial class PhotoAlbum : MonoBehaviour
{
    public const int Capacity = 12;
    public const int PhotoWidth = 450, PhotoHeight = 300, JpegQuality = 42;
    public static PhotoAlbum Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panel != null && Instance.panel.activeSelf;
    public static bool BlocksInput => IsOpen || dismissedFrame == Time.frameCount;
    private static int dismissedFrame = -1;
    [SerializeField, HideInInspector] private List<Texture2D> photos = new List<Texture2D>();
    public int Count => photos.Count;
    public IReadOnlyList<Texture2D> Photos => photos;
    [SerializeField, Tooltip("Canvas of the album and the viewfinder; its scale sizes the viewfinder frame.")] private Canvas cameraCanvas;
    [SerializeField, Tooltip("Shown while the album is open.")] private GameObject panel;
    [SerializeField] private TMP_Text caption;
    [SerializeField] private RawImage preview;
    [SerializeField] private Button roundOrSaved, previous, next, close;
    [SerializeField, Tooltip("Shown while the photo camera is in hand.")] private GameObject viewfinder;
    [SerializeField, Tooltip("Frame resized to what the photo will contain.")] private RectTransform finderFrame;
    [SerializeField] private TMP_Text hint;
    private UnityEngine.SceneManagement.Scene roundScene;
    private int selected;
    private CursorLockMode oldLock;
    private bool oldVisible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        dismissedFrame = -1;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        roundOrSaved.onClick.AddListener(ToggleArchive);
        previous.onClick.AddListener(() => Select(-1));
        next.onClick.AddListener(() => Select(1));
        close.onClick.AddListener(Close);
        panel.SetActive(false);
        viewfinder.SetActive(false);
    }

    private void OnEnable() { if (Instance == null) Instance = this; }
    private void Start() => Refresh();

    public void Capture(Camera source, Transform heldModel)
    {
        var go = new GameObject("Photo capture camera");
        var camera = go.AddComponent<Camera>();
        camera.CopyFrom(source);
        camera.enabled = false;
        camera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        camera.aspect = 1.5f;
        camera.fieldOfView = PlayerPhotoCamera.PhotoFieldOfView;
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = source.GetUniversalAdditionalCameraData().renderPostProcessing;
        var target = RenderTexture.GetTemporary(PhotoWidth, PhotoHeight, 24, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        bool shown = heldModel != null && heldModel.gameObject.activeSelf;
        Texture2D image = null;
        try
        {
            if (shown) heldModel.gameObject.SetActive(false);
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            if (!RenderPipeline.SupportsRenderRequest(camera, request)) return;
            using (PlanarMirror.ForPhoto(camera, PhotoWidth, PhotoHeight))
                RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
            image = new Texture2D(PhotoWidth, PhotoHeight, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, PhotoWidth, PhotoHeight), 0, 0);
            image.Apply(false, false);
            ApplyPhotoNoise(image);
            if (photos.Count == Capacity)
            {
                Destroy(photos[0]);
                photos.RemoveAt(0);
            }
            photos.Add(image);
            StoreCapture(image);
            NetworkLobby.Instance?.ShareRoundPhoto(image);
            image = null;
            selected = archive ? 0 : photos.Count - 1;
            Refresh();
        }
        finally
        {
            if (shown && heldModel != null) heldModel.gameObject.SetActive(true);
            if (image != null) Destroy(image);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Destroy(go);
        }
    }

    private static void ApplyPhotoNoise(Texture2D image)
    {
        var random = new System.Random(System.Environment.TickCount);
        var pixels = image.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            var pixel = pixels[i];
            int grain = random.Next(-8, 9);
            pixel.r = (byte)Mathf.Clamp(pixel.r + grain + random.Next(-3, 4), 0, 255);
            pixel.g = (byte)Mathf.Clamp(pixel.g + grain + random.Next(-3, 4), 0, 255);
            pixel.b = (byte)Mathf.Clamp(pixel.b + grain + random.Next(-3, 4), 0, 255);
            pixels[i] = pixel;
        }
        image.SetPixels32(pixels);
        image.Apply(false, false);
        if (!image.LoadImage(image.EncodeToJPG(JpegQuality), false))
            throw new System.InvalidOperationException("Could not process camera photo.");
        image.filterMode = FilterMode.Point;
        image.wrapMode = TextureWrapMode.Clamp;
    }

    public static byte[] EncodePhoto(Texture2D image)
    {
        for (int quality = JpegQuality; quality >= 6; quality -= 6)
        {
            var bytes = image.EncodeToJPG(quality);
            if (bytes.Length <= PhotoDatabase.MaximumBytes) return bytes;
        }
        return image.EncodeToJPG(1);
    }

    private PlayerAvatar LocalPlayer()
    {
        foreach (var p in PlayerRegistry.Players) if (p != null && p.IsLocal) return p;
        return null;
    }

    private void Update()
    {
        if (panel == null) return;
        var lobby = NetworkLobby.Instance;
        var keys = Keyboard.current;
        var local = LocalPlayer();
        var scene = local != null ? local.gameObject.scene : default;
        if (scene.IsValid() && scene != roundScene)
        {
            if (SessionGameModes.IsModelScene(scene.name)) ResetRound();
            roundScene = scene;
        }
        if (IsOpen)
        {
            if (LocalPlayer() == null || lobby != null && (lobby.MenuVisible || lobby.Results != null))
            {
                Close();
                return;
            }
            if (keys?.escapeKey.wasPressedThisFrame == true)
            {
                WindowInput.ConsumeEscape();
                Close();
            }
            else if (keys?.pKey.wasPressedThisFrame == true) Close();
            else if (keys?.leftArrowKey.wasPressedThisFrame == true) Select(-1);
            else if (keys?.rightArrowKey.wasPressedThisFrame == true) Select(1);
        }
        else if (keys?.pKey.wasPressedThisFrame == true && LocalPlayer() != null
            && !HowToPlay.BlocksInput && !PlayerChat.BlocksInput && !EmoteWheel.BlocksInput
            && (lobby == null
                || !lobby.MenuVisible && !lobby.InventoryOpen && !lobby.CargoOpen && lobby.Results == null
                    && (lobby.Offline || lobby.Snapshot.phase == SessionPhase.Round || lobby.Snapshot.phase == SessionPhase.Lobby)))
            Open();
        var photo = LocalPlayer()?.GetComponent<PlayerPhotoCamera>();
        bool visible = photo != null && photo.Equipped && !IsOpen
            && !HowToPlay.BlocksInput && !PlayerChat.BlocksInput && !EmoteWheel.BlocksInput
            && (lobby == null || lobby.InputAllowed);
        viewfinder.SetActive(visible);
        if (visible && local.EyeCamera != null)
        {
            float height = local.EyeCamera.pixelHeight * Mathf.Tan(PlayerPhotoCamera.PhotoFieldOfView * .5f * Mathf.Deg2Rad)
                / Mathf.Tan(local.EyeCamera.fieldOfView * .5f * Mathf.Deg2Rad)
                / cameraCanvas.scaleFactor;
            finderFrame.sizeDelta = new Vector2(height * 1.5f, height);
        }
        if (visible)
            GameLanguage.Set(hint, photo.CooldownRemaining > 0
                ? "SHUTTER READY IN  " + Mathf.CeilToInt(photo.CooldownRemaining) + "s"
                : "LMB — take photo   ·   K / RMB — stow   ·   P — album (" + Count + ")");
    }

    public void Open()
    {
        if (panel == null) return;
        oldLock = Cursor.lockState;
        oldVisible = Cursor.visible;
        panel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Refresh();
    }

    public void Close()
    {
        if (panel != null) panel.SetActive(false);
        dismissedFrame = Time.frameCount;
        Cursor.lockState = oldLock;
        Cursor.visible = oldVisible;
    }

    public void Select(int direction)
    {
        int count = archive ? SavedCount : photos.Count;
        if (count > 0) selected = (selected + direction + count) % count;
        Refresh();
    }

    private void Refresh()
    {
        if (caption == null) return;
        int count = archive ? SavedCount : photos.Count;
        selected = Mathf.Clamp(selected, 0, Mathf.Max(0, count - 1));
        GameLanguage.Set(caption, PersistenceError
            ?? (count == 0
                ? "No photos yet. Press K to equip your camera, then LMB."
                : (archive ? "SAVED PHOTO " : "ROUND PHOTO ") + (selected + 1) + " / " + count
                    + (archive ? " · Saved on this computer" : " · Latest " + Capacity + " this round")));
        preview.texture = count == 0 ? null : archive ? SavedPhoto(selected) : photos[selected];
        preview.gameObject.SetActive(count > 0);
    }

    public void ResetRound()
    {
        if (IsOpen) Close();
        if (preview != null) preview.texture = null;
        foreach (var image in photos) if (image != null) Destroy(image);
        photos.Clear();
        selected = 0;
        Refresh();
    }

    private void OnDestroy()
    {
        ResetRound();
        DisposeArchive();
        if (Instance == this) Instance = null;
    }
}
