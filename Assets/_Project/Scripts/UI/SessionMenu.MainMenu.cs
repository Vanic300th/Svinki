using TMPro;
using UnityEngine.UI;

public sealed partial class SessionMenu
{
    private void WireMainMenu()
    {
        var main = editableMenu.mainButtons;
        if (editableMenu.playButton != null) editableMenu.playButton.onClick.AddListener(() => { choosingPlay = true; Refresh(); });
        if (editableMenu.playBackButton != null) editableMenu.playBackButton.onClick.AddListener(() => { choosingPlay = false; enteringJoinCode = false; Refresh(); });
        if (editableMenu.customizeButton != null) editableMenu.customizeButton.onClick.AddListener(OpenAppearance);
        if (editableMenu.appearanceClose != null) editableMenu.appearanceClose.onClick.AddListener(CloseAppearance);
        if (appearanceDone != null) appearanceDone.onClick.AddListener(CloseAppearance);
        if (editableMenu.russianLanguageButton != null) editableMenu.russianLanguageButton.onClick.AddListener(() => GameLanguage.Select("ru"));
        if (editableMenu.englishLanguageButton != null) editableMenu.englishLanguageButton.onClick.AddListener(() => GameLanguage.Select("en"));
        main[0].onClick.AddListener(() => guide.BeforeStart(() => { lobby.Nickname = nickname.text; lobby.CreateOnline(); }));
        main[1].onClick.AddListener(OpenOrSubmitJoinCode);
        main[2].onClick.AddListener(() => guide.BeforeStart(lobby.StartOffline));
        main[3].onClick.AddListener(() => guide.Show());
        main[4].onClick.AddListener(ToggleSettings);
        main[5].onClick.AddListener(QuitGame);
        nickname.onEndEdit.AddListener(value => lobby.Nickname = value);
        code.onValueChanged.AddListener(value => { if (value != value.ToUpperInvariant()) code.SetTextWithoutNotify(value.ToUpperInvariant()); });
        code.onSubmit.AddListener(_ => SubmitJoinCode());
    }

    private void OpenOrSubmitJoinCode()
    {
        if (editableMenu.joinCodeAlwaysShown && !string.IsNullOrWhiteSpace(code.text)) enteringJoinCode = true;
        if (enteringJoinCode)
        {
            SubmitJoinCode();
            return;
        }

        enteringJoinCode = true;
        Refresh();
        code.Select();
        code.ActivateInputField();
    }

    private void SubmitJoinCode()
    {
        string roomCode = code.text.Trim();
        if (!enteringJoinCode && !editableMenu.joinCodeAlwaysShown || lobby.Busy || string.IsNullOrEmpty(roomCode)) return;

        guide.BeforeStart(() =>
        {
            lobby.Nickname = nickname.text;
            lobby.JoinOnline(roomCode);
        });
    }

    private ProjectSvinTheme MenuTheme()
    {
        var scope = editableMenu.GetComponentInChildren<ProjectSvinThemeScope>(true);
        return scope != null && scope.theme != null ? scope.theme : ProjectSvinTheme.Current;
    }

    private void RefreshMenuText()
    {
        var theme = MenuTheme();
        if (theme == null) return;
        if (editableMenu.projectTitle != null) GameLanguage.SetLiteral(editableMenu.projectTitle, theme.projectName);
        if (title != null) GameLanguage.SetLiteral(title, theme.gameName);
        if (editableMenu.appearanceTitle != null) GameLanguage.SetLiteral(editableMenu.appearanceTitle, theme.Label("YOUR PIG"));
        if (pigCaption != null) GameLanguage.SetLiteral(pigCaption, theme.Label("YOUR PIG"));
        if (editableMenu.playButton != null) GameLanguage.SetLiteral(editableMenu.playButton.GetComponentInChildren<TMP_Text>(true), theme.Label("Play"));
        if (editableMenu.playBackButton != null) GameLanguage.SetLiteral(editableMenu.playBackButton.GetComponentInChildren<TMP_Text>(true), theme.Label("Back"));
        if (editableMenu.customizeButton != null) GameLanguage.SetLiteral(editableMenu.customizeButton.GetComponentInChildren<TMP_Text>(true), theme.Label("Customize"));
        if (editableMenu.appearanceClose != null && editableMenu.appearanceClose.GetComponentInChildren<TMP_Text>(true) is TMP_Text closeLabel) GameLanguage.SetLiteral(closeLabel, "×");
        for (int i = 0; i < MainButtonLabels.Length; i++) GameLanguage.SetLiteral(editableMenu.mainButtons[i].GetComponentInChildren<TMP_Text>(true), theme.Label(MainButtonLabels[i]));
        RefreshLanguageButton(editableMenu.russianLanguageButton, "ru", theme);
        RefreshLanguageButton(editableMenu.englishLanguageButton, "en", theme);
    }

    private static void RefreshLanguageButton(Button button, string language, ProjectSvinTheme theme)
    {
        if (button == null) return;
        if (button.TryGetComponent(out ProjectSvinChoice choice)) { choice.Select(GameLanguage.Code == language); return; }
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label == null) return;
        bool selected = GameLanguage.Code == language;
        label.color = selected ? theme.primary : theme.muted;
        label.fontStyle = selected ? FontStyles.Underline : FontStyles.Normal;
    }
}
