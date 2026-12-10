using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-600)]
public sealed class LockerPhotoViewer : MonoBehaviour
{
    private static LockerPhotoViewer instance;
    private static int escapeFrame = -1;

    [SerializeField, Tooltip("Shown while a photo is enlarged.")] private GameObject panel;
    [SerializeField] private RectTransform window;
    [SerializeField] private RawImage photo;
    [SerializeField] private AspectRatioFitter photoShape;
    [SerializeField] private Button fullScreen;
    [SerializeField] private Button close;
    [SerializeField, Tooltip("Window size when it is not full screen.")] private Vector2 windowSize = new Vector2(1050, 800);

    private bool full, oldCargo, oldVisible;
    private CursorLockMode oldLock;

    public static bool IsOpen => instance != null && instance.panel.activeSelf;
    public static bool ConsumedEscape => escapeFrame == Time.frameCount;

    public static void Open(Texture image)
    {
        if (image == null || instance == null) return;
        instance.Show(image);
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        panel.SetActive(false);
        fullScreen.onClick.AddListener(() => { full = !full; Resize(); });
        close.onClick.AddListener(Close);
    }

    private void Show(Texture image)
    {
        Close(); oldLock = Cursor.lockState; oldVisible = Cursor.visible;
        oldCargo = NetworkLobby.Instance?.CargoOpen == true;
        if (NetworkLobby.Instance != null) NetworkLobby.Instance.CargoOpen = true;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        photo.texture = image;
        photoShape.aspectRatio = (float)image.width / image.height;
        full = false; Resize();
        panel.SetActive(true);
    }

    private void Resize()
    {
        window.anchorMin = full ? Vector2.zero : Vector2.one * .5f; window.anchorMax = full ? Vector2.one : Vector2.one * .5f;
        window.offsetMin = full ? Vector2.zero : -windowSize * .5f; window.offsetMax = full ? Vector2.zero : windowSize * .5f;
    }

    private void Update()
    {
        if (!panel.activeSelf) return;
        if (photo.texture == null) { Close(); return; }
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) { escapeFrame = Time.frameCount; WindowInput.ConsumeEscape(); Close(); }
    }

    private void Close()
    {
        if (!panel.activeSelf) return;
        panel.SetActive(false);
        if (NetworkLobby.Instance != null) NetworkLobby.Instance.CargoOpen = oldCargo;
        Cursor.lockState = oldLock; Cursor.visible = oldVisible;
    }

    private void OnDestroy() { if (instance == this) { Close(); instance = null; } }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() { instance = null; escapeFrame = -1; }
}
