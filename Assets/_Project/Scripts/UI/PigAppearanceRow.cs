using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum PigLookSetting { Eyes, Brows, HairStyle, HairColour, Moustache, Goatee, FacialHairColour, Glasses, EarPiercing, BrowPiercing, NoseRing, SkinColour, Pattern, PatternColour, Tattoo, TattooPlacement, TattooColour }

[DisallowMultipleComponent]
public sealed class PigAppearanceRow : MonoBehaviour
{
    [SerializeField] private PigLookSetting setting;
    [SerializeField, Tooltip("English name of the setting; the label shows it with the chosen value and translates both.")] private string caption = "Eyes";
    [SerializeField] private TMP_Text label;
    [SerializeField] private Button previous;
    [SerializeField] private Button next;

    public PigLookSetting Setting => setting;
    public Button Previous => previous;
    public Button Next => next;

    public PigAppearanceRow CloneAfter(PigLookSetting newSetting, string newCaption)
    {
        var row = Instantiate(this, transform.parent, false);
        row.name = row.caption = newCaption;
        row.setting = newSetting;
        row.previous.name = "Previous " + newCaption;
        row.next.name = "Next " + newCaption;
        row.transform.SetSiblingIndex(transform.GetSiblingIndex() + 1);
        return row;
    }

    public void Show(string value, bool visible)
    {
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        if (visible) GameLanguage.Set(label, caption + ": " + value);
    }
}
