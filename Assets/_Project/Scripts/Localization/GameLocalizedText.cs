using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;

/// <summary>Preserves the canonical source even when an inactive panel changes locale.</summary>
[DisallowMultipleComponent]
public sealed class GameLocalizedText : MonoBehaviour
{
    [SerializeField, Tooltip("English source text, translated through the GameUI table. Leave empty when a script sets the text.")]
    private string source;
    [SerializeField, Tooltip("Show the source exactly as written, without translation.")]
    private bool literal;
    private TMP_Text label;
    private LocalizeStringEvent localize;
    private bool direct;
    private bool assigned;
    private void Awake() => Initialize();
    private void Initialize()
    {
        if (label != null) return;
        label = GetComponent<TMP_Text>();
        localize = GetComponent<LocalizeStringEvent>() ?? gameObject.AddComponent<LocalizeStringEvent>();
        localize.OnUpdateString.AddListener(Apply);
        if (!string.IsNullOrEmpty(source)) assigned = true;
    }
    private void Start()
    {
        if (label.GetComponent<ProjectSvinElement>()?.preserveFontSize == true) return;
        label.fontSizeMax = label.fontSize; label.fontSizeMin = label.fontSize * .7f; label.enableAutoSizing = true;
    }
    private void OnEnable() { Initialize(); GameLanguage.Changed += Refresh; if (assigned) Refresh(); }
    private void OnDisable() => GameLanguage.Changed -= Refresh;
    public void Set(string value, bool keepLiteral = false) { Initialize(); if (assigned && source == value && literal == keepLiteral) return; source = value; literal = keepLiteral; assigned = true; Refresh(); }
    private void Refresh()
    {
        if (!assigned || source == null) return;
        localize.enabled = false;
        if (!GameLanguage.Ready || source.Length == 0) { label.text = source; return; }
        var skin = label.GetComponent<ProjectSvinElement>();
        if (skin == null || skin.useThemeFont)
            label.font = skin != null && skin.ResolvedFont != null ? skin.ResolvedFont :
                ProjectSvinTheme.Current != null ? ProjectSvinTheme.Current.FontFor(ProjectSvinElement.RoleFor(label)) : GameLanguage.Font;
        direct = GameLanguage.Reference(source, out string key, out object[] arguments);
        if (literal) { direct = true; key = "passthrough"; arguments = new object[] { source }; }
        localize.StringReference = new UnityEngine.Localization.LocalizedString(GameLanguage.Table,key) { Arguments = arguments };
        localize.enabled = true;
    }
    private void Apply(string value) => label.text = direct ? value : GameLanguage.Text(source);
}
