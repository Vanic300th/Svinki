using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-450)]
public sealed class HowToPlay : MonoBehaviour
{
    public static HowToPlay Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.root != null && Instance.root.activeSelf;
    public static bool BlocksInput => IsOpen || dismissedFrame == Time.frameCount;
    public static bool ConsumedEscape => escapeFrame == Time.frameCount;
    private static int dismissedFrame = -1, escapeFrame = -1;

    [SerializeField, Tooltip("The darkened screen with the guide window.")] private GameObject root;
    [SerializeField, Tooltip("English title; SVINKI is replaced by the game name from the theme.")] private TMP_Text heading;
    [SerializeField, Tooltip("Tabs in page order.")] private Button[] tabs;
    [SerializeField, Tooltip("Pages in tab order; only the chosen one is shown.")] private GameObject[] pages;
    [SerializeField] private TMP_Text footer;
    [SerializeField] private Button continueButton;

    private NetworkLobby lobby;
    private TMP_Text continueLabel;
    private Action pending;
    private bool acknowledged;
    private CursorLockMode previousLock;
    private bool previousVisible;
    public int Page { get; private set; }
    public bool Acknowledged => acknowledged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; dismissedFrame = escapeFrame = -1; }

    private void Awake()
    {
        root.SetActive(false);
        if (Instance != null && Instance != this) { enabled = false; return; }
        Instance = this;
    }

    private void Start()
    {
        lobby = GetComponentInParent<NetworkLobby>();
        continueLabel = continueButton.GetComponentInChildren<TMP_Text>(true);
        continueButton.onClick.AddListener(Continue);
        for (int i = 0; i < tabs.Length; i++)
        {
            int page = i;
            tabs[i].onClick.AddListener(() => SelectPage(page));
        }
        GameLanguage.Changed += RefreshHeading;
        RefreshHeading();
        SelectPage(0);
    }

    public void BeforeStart(Action action) { if (acknowledged) { action(); return; } Show(action); }

    public void Show(Action action = null)
    {
        if (!IsOpen) { previousLock = Cursor.lockState; previousVisible = Cursor.visible; }
        pending = action; root.SetActive(true); Cursor.lockState = CursorLockMode.None; Cursor.visible = true; SelectPage(0);
        GameLanguage.Set(continueLabel, pending == null ? "Close" : "Continue");
    }

    public void SelectPage(int index)
    {
        Page = Mathf.Clamp(index, 0, pages.Length - 1);
        for (int i = 0; i < pages.Length; i++) if (pages[i].activeSelf != (i == Page)) pages[i].SetActive(i == Page);
        for (int i = 0; i < tabs.Length; i++) tabs[i].targetGraphic.color = ProjectSvinSkin.Selection(i == Page);
        GameLanguage.Set(footer, "Page " + (Page + 1) + " / " + pages.Length + "  ·  Use the tabs  ·  F1 — guide  ·  Esc — back");
    }

    public void Continue() { acknowledged = true; var action = pending; Close(); action?.Invoke(); }

    public void Close()
    {
        pending = null; root.SetActive(false); dismissedFrame = Time.frameCount;
        bool free = lobby == null || lobby.MenuVisible || lobby.Results != null || !lobby.Offline && !lobby.InSession;
        Cursor.lockState = free ? CursorLockMode.None : previousLock; Cursor.visible = free || previousVisible;
    }

    private void Update()
    {
        var keys = Keyboard.current; if (keys == null || lobby == null) return;
        if (IsOpen)
        {
            if (keys.escapeKey.wasPressedThisFrame) { escapeFrame = Time.frameCount; Close(); }
            else if (keys.f1Key.wasPressedThisFrame) Close();
        }
        else if (keys.f1Key.wasPressedThisFrame && !PhotoAlbum.BlocksInput && !PlayerChat.BlocksInput && !EmoteWheel.BlocksInput && !lobby.InventoryOpen && !lobby.CargoOpen) Show();
    }

    private void RefreshHeading()
    {
        var theme = ProjectSvinTheme.Current;
        string brand = theme != null ? theme.projectName + " " + theme.gameName : "Project S.V.I.N.";
        GameLanguage.SetLiteral(heading, GameLanguage.Text("HOW TO PLAY SVINKI").Replace("SVINKI", brand));
    }

    private void OnDestroy() { GameLanguage.Changed -= RefreshHeading; if (Instance == this) Instance = null; }
}
