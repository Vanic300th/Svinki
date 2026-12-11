using UnityEngine.UI;

public sealed partial class SessionMenu
{
    private void WireSettings()
    {
        settingsClose.onClick.AddListener(() => settingsPanel.SetActive(false));
        if (settingsDone != null) settingsDone.onClick.AddListener(() => settingsPanel.SetActive(false));
        mouseSensitivity.Bind(.25f, 3f, MouseSettings.Multiplier, MouseSettings.Set);
        mouseReset.onClick.AddListener(() => mouseSensitivity.Slider.value = 1f);
        musicVolume.Bind(0f, 1f, MusicSettings.Volume, MusicSettings.Set);
        if (streamerMusic != null)
        {
            streamerMusicSwitch.Select(MusicSettings.StreamerSafe);
            streamerMusic.onClick.AddListener(() =>
            {
                MusicSettings.SetStreamerSafe(!MusicSettings.StreamerSafe);
                streamerMusicSwitch.Select(MusicSettings.StreamerSafe);
            });
        }
        minimapSize.Bind(HudDisplaySettings.MinimumScale, HudDisplaySettings.MaximumScale, HudDisplaySettings.MinimapScale, HudDisplaySettings.SetMinimap);
        portraitSize.Bind(HudDisplaySettings.MinimumScale, HudDisplaySettings.MaximumScale, HudDisplaySettings.PigScale, HudDisplaySettings.SetPig);
        englishLanguage.onClick.AddListener(() => GameLanguage.Select("en"));
        russianLanguage.onClick.AddListener(() => GameLanguage.Select("ru"));
    }

    private void RefreshLanguage()
    {
        shownSummary = null;
        Refresh();
        ShowChoice(englishLanguage, GameLanguage.Code == "en");
        ShowChoice(russianLanguage, GameLanguage.Code == "ru");
    }

    private static void ShowChoice(Button button, bool selected)
    {
        ProjectSvinChoice.Mark(button, selected);
    }

    private void ToggleSettings()
    {
        settingsPanel.SetActive(!settingsPanel.activeSelf);
        if (!settingsPanel.activeSelf) return;
        RefreshLanguage();
        if (streamerMusicSwitch != null && streamerMusicSwitch.Selected != MusicSettings.StreamerSafe) streamerMusicSwitch.Select(MusicSettings.StreamerSafe);
    }
}
