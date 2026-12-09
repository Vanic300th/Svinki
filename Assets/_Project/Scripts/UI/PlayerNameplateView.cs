using TMPro;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(Canvas))]
public sealed class PlayerNameplateView : MonoBehaviour
{
    [SerializeField, Tooltip("The pill that follows the pig's head. Anchored to the bottom left of the screen, with its pivot at the bottom centre.")] private RectTransform plate;
    [SerializeField, Tooltip("Fades the plate with distance.")] private CanvasGroup fade;
    [SerializeField, Tooltip("Nickname, drawn in the player's own colour.")] private TextMeshProUGUI nickname;
    [SerializeField, Tooltip("Distance to the pig in metres.")] private TMP_Text distance;
    [SerializeField, Tooltip("Shown while the player's microphone is live.")] private GameObject talking;

    private Canvas canvas;
    private string shownName;
    private bool named;
    private int shownMeters = -1;

    public TextMeshProUGUI Nickname => nickname;
    public Vector2 ScreenSize => plate.rect.size * Root.scaleFactor;

    public bool Visible
    {
        get => Root.enabled;
        set { if (Root.enabled != value) Root.enabled = value; }
    }

    private Canvas Root
    {
        get
        {
            if (canvas == null) canvas = GetComponent<Canvas>();
            return canvas;
        }
    }

    public void Show(Vector2 screenPoint, string playerName, int meters, Color colour, float opacity, bool live)
    {
        plate.anchoredPosition = screenPoint / Root.scaleFactor;
        if (!named || playerName != shownName)
        {
            named = true; shownName = playerName;
            if (string.IsNullOrEmpty(playerName)) GameLanguage.Set(nickname, "Pig");
            else GameLanguage.SetLiteral(nickname, playerName);
        }
        colour.a = 1;
        if (nickname.color != colour) nickname.color = colour;
        if (meters != shownMeters)
        {
            shownMeters = meters;
            GameLanguage.Set(distance, meters + " m");
        }
        if (!Mathf.Approximately(fade.alpha, opacity)) fade.alpha = opacity;
        if (talking.activeSelf != live) talking.SetActive(live);
    }
}
