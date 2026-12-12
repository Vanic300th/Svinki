using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class GameHud : MonoBehaviour
{
    [Header("Crosshair")]
    [SerializeField] private GameObject crosshair;
    [SerializeField, Tooltip("Fill of the ring around the crosshair that shows how far the eating has got. Its parent is the whole ring. Leave empty to show no ring.")] private UnityEngine.UI.Image eatingProgressFill;
    [Header("Prompt under the crosshair")]
    [SerializeField] private GameObject prompt;
    [SerializeField] private TMP_Text promptText;
    [SerializeField, Tooltip("Splits the prompt into a key cap, an action and a note. Leave empty to show the plain text.")] private HudPrompt promptView;
    [SerializeField, Tooltip("Pips under the prompt that count the bites of the food in view. Leave empty to show no bites.")] private HudBites bites;
    [Header("Flashlight status")]
    [SerializeField] private GameObject flashlight;
    [SerializeField] private TMP_Text flashlightText;
    [SerializeField] private string flashlightOn = "Flashlight [F]: ON";
    [SerializeField] private string flashlightOff = "Flashlight [F]: OFF";
    [SerializeField, Tooltip("Lit while the flashlight is on. Leave empty to write the state into the text.")] private ProjectSvinChoice flashlightState;
    [Header("Notification at the top")]
    [SerializeField] private GameObject notification;
    [SerializeField] private TMP_Text notificationText;

    private static readonly List<GameHud> active = new List<GameHud>();
    private float notificationUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active.Clear();

    public static GameHud Find(Component near)
    {
        GameHud any = null;
        foreach (GameHud hud in active)
        {
            if (hud == null) continue;
            if (near != null && hud.gameObject.scene == near.gameObject.scene) return hud;
            if (any == null) any = hud;
        }
        return any;
    }

    private void Awake()
    {
        ScreenView.Show(crosshair, false);
        ScreenView.Show(prompt, false);
        ScreenView.Show(flashlight, false);
        ScreenView.Show(notification, false);
    }

    private void OnEnable() { if (!active.Contains(this)) active.Add(this); }
    private void OnDisable() => active.Remove(this);

    private void Update()
    {
        if (notification != null && notification.activeSelf && Time.time > notificationUntil)
            notification.SetActive(false);
    }

    public void SetCrosshair(bool visible) => ScreenView.Show(crosshair, visible);

    public void ShowPrompt(string text, float? eatingProgress = null, Vector2Int? foodBites = null)
    {
        if (string.IsNullOrEmpty(text)) { HidePrompt(); return; }
        if (promptView != null) promptView.Show(text, eatingProgress.HasValue);
        else SetText(promptText, text);
        ScreenView.Show(prompt, true);
        SetEatingProgress(eatingProgress);
        SetBites(foodBites, eatingProgress);
    }

    public void HidePrompt()
    {
        ScreenView.Show(prompt, false);
        SetEatingProgress(null);
        SetBites(null, null);
    }

    private void SetBites(Vector2Int? foodBites, float? progress)
    {
        if (bites == null) return;
        if (foodBites.HasValue) bites.Show(foodBites.Value.x, foodBites.Value.y, progress ?? 0f);
        else bites.Hide();
    }

    private void SetEatingProgress(float? progress)
    {
        if (eatingProgressFill == null) return;
        if (progress.HasValue) eatingProgressFill.fillAmount = Mathf.Clamp01(progress.Value);
        ScreenView.Show(eatingProgressFill.transform.parent.gameObject, progress.HasValue);
    }

    public void SetFlashlight(bool visible, bool isOn)
    {
        if (visible && flashlightState != null) { if (flashlightState.Selected != isOn) flashlightState.Select(isOn); }
        else if (visible) SetText(flashlightText, isOn ? flashlightOn : flashlightOff);
        ScreenView.Show(flashlight, visible);
    }

    public void ShowNotification(string text, float seconds)
    {
        SetText(notificationText, text);
        notificationUntil = Time.time + seconds;
        ScreenView.Show(notification, true);
    }

    private static void SetText(TMP_Text label, string text)
    {
        if (label != null && label.text != text) GameLanguage.Set(label, text);
    }
}
