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
    [SerializeField] private GameObject selectedFrame;
    [SerializeField] private GameObject stats;
    [SerializeField, Tooltip("Bar fills in the order speed, stealth, appetite, strength. Each one stretches from the left edge of its bar.")] private RectTransform[] statFills;

    public Button Button => button;

    public void Show(string name, string about, string noteSource, float[] values, bool picked, bool available)
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (title.text != name) title.text = name;
        if (description.text != about) description.text = about;
        GameLanguage.Set(footer, noteSource);
        bool hasStats = values != null && statFills != null && values.Length == statFills.Length;
        if (stats != null && stats.activeSelf != hasStats) stats.SetActive(hasStats);
        if (hasStats)
            for (int i = 0; i < statFills.Length; i++)
            {
                var reach = statFills[i].anchorMax;
                if (!Mathf.Approximately(reach.x, values[i])) statFills[i].anchorMax = new Vector2(values[i], reach.y);
            }
        if (selectedFrame != null && selectedFrame.activeSelf != picked) selectedFrame.SetActive(picked);
        if (button.interactable != available) button.interactable = available;
    }

    public void Hide()
    {
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }
}
