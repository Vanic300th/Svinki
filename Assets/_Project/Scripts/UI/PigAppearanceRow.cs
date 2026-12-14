using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum PigLookSetting { Eyes, Brows, HairStyle, HairColour, Moustache, Goatee, FacialHairColour, Glasses, EarPiercing, BrowPiercing, NoseRing, SkinColour, Pattern, PatternColour, Tattoo, TattooPlacement, TattooColour, HairTips }

[DisallowMultipleComponent]
public sealed class PigAppearanceRow : MonoBehaviour
{
    [SerializeField] private PigLookSetting setting;
    [SerializeField, Tooltip("English name of the setting; the label shows it with the chosen value and translates both.")] private string caption = "Eyes";
    [SerializeField] private TMP_Text label;
    [SerializeField, Tooltip("Shows only the chosen value. Leave empty to show the setting and the value together in the label.")] private TMP_Text valueLabel;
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
        if (!visible) return;
        if (valueLabel == null) { GameLanguage.Set(label, caption + ": " + value); return; }
        GameLanguage.Set(label, caption);
        GameLanguage.Set(valueLabel, value);
    }
}
