using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PigClassCard : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text description;
    [SerializeField, Tooltip("Team limit or why the class is closed.")] private TMP_Text footer;
    [SerializeField, Tooltip("Shown while the footer has text, such as the plate behind the team limit.")] private GameObject footerPlate;
    [SerializeField] private GameObject selectedFrame;
    [SerializeField, Tooltip("Lifts the card while it is picked. Keep it on an object without pictures so the pointer never reaches it.")] private ProjectSvinHoverGroup pickedLift;
    [SerializeField] private GameObject stats;
    [SerializeField, Tooltip("Bar fills in the order speed, stealth, appetite, strength. Each one stretches from the left edge of its bar.")] private RectTransform[] statFills;
    [SerializeField, Tooltip("Faces of the friends who look at or took this class. A friend still looking is drawn faded.")] private GameVoteBadge friends;

    [Header("Closed")]
    [SerializeField, Tooltip("Fades the card while it cannot be picked and is not the picked one.")] private CanvasGroup fade;
    [SerializeField, Range(0, 1)] private float closedOpacity = .55f;

    public Button Button => button;
    public GameVoteBadge Friends => friends;

    public void Show(string name, string about, string noteSource, float[] values, bool picked, bool available)
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (title.text != name) title.text = name;
        if (description.text != about) description.text = about;
        GameLanguage.Set(footer, noteSource);
        if (footerPlate != null && footerPlate.activeSelf == string.IsNullOrEmpty(noteSource)) footerPlate.SetActive(!string.IsNullOrEmpty(noteSource));
        bool hasStats = values != null && statFills != null && values.Length == statFills.Length;
        if (stats != null && stats.activeSelf != hasStats) stats.SetActive(hasStats);
        if (hasStats)
            for (int i = 0; i < statFills.Length; i++)
            {
                var reach = statFills[i].anchorMax;
                if (!Mathf.Approximately(reach.x, values[i])) statFills[i].anchorMax = new Vector2(values[i], reach.y);
            }
        if (selectedFrame != null && selectedFrame.activeSelf != picked) selectedFrame.SetActive(picked);
        if (pickedLift != null) pickedLift.Hold(picked);
        if (button.interactable != available) button.interactable = available;
        if (fade != null)
        {
            float opacity = available || picked ? 1 : closedOpacity;
            if (!Mathf.Approximately(fade.alpha, opacity)) fade.alpha = opacity;
        }
    }

    public void Hide()
    {
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }
}
