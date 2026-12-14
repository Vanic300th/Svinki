using UnityEngine;
using UnityEngine.UI;

public sealed partial class SessionMenu
{
    private Button[] frameRateButtons;
    private ProjectSvinChoice voiceActivationSwitch;

    private void WireSettings()
    {
        settingsClose.onClick.AddListener(() => settingsPanel.SetActive(false));
        if (settingsDone != null) settingsDone.onClick.AddListener(() => settingsPanel.SetActive(false));
        mouseSensitivity.Bind(.25f, 3f, MouseSettings.Multiplier, MouseSettings.Set);
        mouseReset.onClick.AddListener(() => mouseSensitivity.Slider.value = 1f);
        if (cameraShake == null) cameraShake = CreateCameraShakeRow();
        if (cameraShake != null) cameraShake.Bind(0f, 1f, CameraShakeSettings.Strength, CameraShakeSettings.Set);
        musicVolume.Bind(0f, 1f, MusicSettings.Volume, MusicSettings.Set);
        CreateVoiceActivationRow();
        if (streamerMusic != null)
        {
            streamerMusicSwitch.Select(MusicSettings.StreamerSafe);
            streamerMusic.onClick.AddListener(() =>
            {
                MusicSettings.SetStreamerSafe(!MusicSettings.StreamerSafe);
                streamerMusicSwitch.Select(MusicSettings.StreamerSafe);
            });
        }
        CreateInterfaceRow();
        minimapSize.Bind(HudDisplaySettings.MinimumScale, HudDisplaySettings.MaximumScale, HudDisplaySettings.MinimapScale, HudDisplaySettings.SetMinimap);
        portraitSize.Bind(HudDisplaySettings.MinimumScale, HudDisplaySettings.MaximumScale, HudDisplaySettings.PigScale, HudDisplaySettings.SetPig);
        CreateFrameRateRow();
        englishLanguage.onClick.AddListener(() => GameLanguage.Select("en"));
        russianLanguage.onClick.AddListener(() => GameLanguage.Select("ru"));
    }

    private void CreateFrameRateRow()
    {
        var after = portraitSize.transform;
        var row = new GameObject("FPS limit", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        row.layer = after.gameObject.layer;
        row.transform.SetParent(after.parent, false);
        row.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
        var layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(26, 14, 4, 4);
        layout.spacing = 6;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childForceExpandWidth = false;
        var title = Instantiate(minimapSize.transform.Find("Left"), row.transform, false);
        var size = title.GetComponent<LayoutElement>();
        size.minWidth = size.preferredWidth = 250;
        title.GetComponentInChildren<GameLocalizedText>(true).Set("FPS limit");
        frameRateButtons = new Button[FrameRateSettings.Options.Count];
        for (int i = 0; i < frameRateButtons.Length; i++)
        {
            int limit = FrameRateSettings.Options[i];
            bool unlimited = limit == FrameRateSettings.Unlimited;
            var button = Instantiate(englishLanguage, row.transform, false);
            button.name = unlimited ? "Unlimited" : limit + " FPS";
            var element = button.GetComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = unlimited ? 200 : 82;
            foreach (GameLocalizedText label in button.GetComponentsInChildren<GameLocalizedText>(true))
                label.Set(unlimited ? "Unlimited" : limit.ToString(), !unlimited);
            button.onClick.AddListener(() =>
            {
                FrameRateSettings.Set(limit);
                RefreshFrameRate();
            });
            frameRateButtons[i] = button;
        }
        RefreshFrameRate();
    }

    private void RefreshFrameRate()
    {
        if (frameRateButtons == null) return;
        for (int i = 0; i < frameRateButtons.Length; i++)
            ShowChoice(frameRateButtons[i], FrameRateSettings.Options[i] == FrameRateSettings.Selected);
    }

    private void CreateVoiceActivationRow()
    {
        if (streamerMusic == null) return;
        Button row = Instantiate(streamerMusic, streamerMusic.transform.parent, false);
        row.name = "Voice activation";
        row.transform.SetSiblingIndex(streamerMusic.transform.GetSiblingIndex() + 1);
        row.transform.Find("Left/Label")?.GetComponent<GameLocalizedText>()?.Set("Voice activation");
        row.transform.Find("Left/Note")?.GetComponent<GameLocalizedText>()?.Set("The microphone turns on by itself when you speak, no need to hold B");
        voiceActivationSwitch = row.transform.Find("Switch")?.GetComponent<ProjectSvinChoice>();
        voiceActivationSwitch?.Select(VoiceSettings.Activation);
        row.onClick.AddListener(() =>
        {
            VoiceSettings.SetActivation(!VoiceSettings.Activation);
            voiceActivationSwitch?.Select(VoiceSettings.Activation);
        });
    }

    private void CreateInterfaceRow()
    {
        if (minimapSize == null) return;
        SettingsSliderRow row = Instantiate(minimapSize, minimapSize.transform.parent, false);
        row.name = "Interface size";
        row.transform.SetSiblingIndex(minimapSize.transform.GetSiblingIndex());
        row.ShowLabel("Interface size");
        row.Bind(HudDisplaySettings.InterfaceMinimum, HudDisplaySettings.InterfaceMaximum, HudDisplaySettings.InterfaceScale, HudDisplaySettings.SetInterface);
    }

    private SettingsSliderRow CreateCameraShakeRow()
    {
        if (minimapSize == null || mouseSensitivity == null) return null;
        Transform after = mouseSensitivity.transform;
        SettingsSliderRow row = Instantiate(minimapSize, after.parent, false);
        row.name = "Camera shake";
        row.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
        row.ShowLabel("Camera shake");
        return row;
    }

    private void RefreshLanguage()
    {
        shownSummary = null;
        Refresh();
        ShowChoice(englishLanguage, GameLanguage.Code == "en");
        ShowChoice(russianLanguage, GameLanguage.Code == "ru");
        RefreshFrameRate();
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
        if (voiceActivationSwitch != null && voiceActivationSwitch.Selected != VoiceSettings.Activation) voiceActivationSwitch.Select(VoiceSettings.Activation);
    }
}
