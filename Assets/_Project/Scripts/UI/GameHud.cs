using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// HUD поверх игры (префаб Assets/_Project/Prefabs/UI/GameHUD): прицел, подсказка, фонарик, уведомления.
/// Объекты собраны в префабе руками; скрипты игры только меняют текст и включают/выключают их.
/// </summary>
[DisallowMultipleComponent]
public sealed class GameHud : MonoBehaviour
{
    [Header("Crosshair")]
    [SerializeField] private GameObject crosshair;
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
    private UnityEngine.UI.Image eatingProgressFill;
    private Texture2D eatingRingTexture;
    private Sprite eatingRingSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active.Clear();

    /// <summary>HUD из той же сцены, что и объект; если такого нет — любой включённый.</summary>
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
        // В префабе всё включено, чтобы было видно при редактировании; в игре показываем по запросу.
        Show(crosshair, false);
        ProjectSvinConsole.Hud(prompt);
        ProjectSvinConsole.Hud(flashlight);
        ProjectSvinConsole.Hud(notification);
        Show(prompt, false);
        Show(flashlight, false);
        Show(notification, false);
    }

    private void OnEnable() { if (!active.Contains(this)) active.Add(this); }
    private void OnDisable() => active.Remove(this);
    private void OnDestroy()
    {
        if (eatingRingSprite != null) Destroy(eatingRingSprite);
        if (eatingRingTexture != null) Destroy(eatingRingTexture);
    }

    private void Update()
    {
        if (notification != null && notification.activeSelf && Time.time > notificationUntil)
            notification.SetActive(false);
    }

    public void SetCrosshair(bool visible) => Show(crosshair, visible);

    /// <summary>Подсказка под прицелом. Пустая строка или null — спрятать.</summary>
    public void ShowPrompt(string text, float? eatingProgress = null, Vector2Int? foodBites = null)
    {
        if (string.IsNullOrEmpty(text)) { HidePrompt(); return; }
        if (promptView != null) promptView.Show(text, eatingProgress.HasValue);
        else SetText(promptText, text);
        Show(prompt, true);
        SetEatingProgress(eatingProgress);
        SetBites(foodBites, eatingProgress);
    }

    public void HidePrompt()
    {
        Show(prompt, false);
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
        if (progress.HasValue && eatingProgressFill == null && crosshair != null)
            BuildEatingRing();
        if (eatingProgressFill == null) return;
        if (progress.HasValue) eatingProgressFill.fillAmount = Mathf.Clamp01(progress.Value);
        Show(eatingProgressFill.transform.parent.gameObject, progress.HasValue);
    }

    private void BuildEatingRing()
    {
        const int size = 64;
        eatingRingTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        var center = Vector2.one * (size - 1) * .5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float radius = Vector2.Distance(new Vector2(x, y), center);
            float alpha = Mathf.Clamp01(Mathf.Min(radius - 22f, 31f - radius));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
        }
        eatingRingTexture.SetPixels32(pixels);
        eatingRingTexture.Apply(false, true);
        eatingRingSprite = Sprite.Create(eatingRingTexture, new Rect(0, 0, size, size),
            Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect);

        var track = RingImage("Eating progress", crosshair.transform, new Color(.18f, .14f, .18f));
        var outline = track.gameObject.AddComponent<UnityEngine.UI.Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, .9f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        eatingProgressFill = RingImage("Fill", track.transform, new Color(1f, .65f, .75f));
        eatingProgressFill.type = UnityEngine.UI.Image.Type.Filled;
        eatingProgressFill.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
        eatingProgressFill.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
    }

    private UnityEngine.UI.Image RingImage(string name, Transform parent, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        image.gameObject.layer = parent.gameObject.layer;
        image.rectTransform.SetParent(parent, false);
        image.rectTransform.sizeDelta = new Vector2(56f, 56f);
        image.sprite = eatingRingSprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public void SetFlashlight(bool visible, bool isOn)
    {
        if (visible && flashlightState != null) { if (flashlightState.Selected != isOn) flashlightState.Select(isOn); }
        else if (visible) SetText(flashlightText, isOn ? flashlightOn : flashlightOff);
        Show(flashlight, visible);
    }

    /// <summary>Сообщение сверху экрана на несколько секунд («Thief stole: …»).</summary>
    public void ShowNotification(string text, float seconds)
    {
        SetText(notificationText, text);
        notificationUntil = Time.time + seconds;
        Show(notification, true);
    }

    private static void SetText(TMP_Text label, string text)
    {
        if (label != null && label.text != text) GameLanguage.Set(label, text);
    }

    private static void Show(GameObject target, bool visible)
    {
        if (target != null && target.activeSelf != visible) target.SetActive(visible);
    }
}
