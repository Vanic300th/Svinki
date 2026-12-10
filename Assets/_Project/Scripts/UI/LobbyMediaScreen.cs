using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public abstract class LobbyMediaScreen : LobbyScreen
{
    [Header("Volume")]
    [SerializeField, Tooltip("Volume of the TV or the music only for you.")] private Slider volume;
    [SerializeField] private Button mute;
    [SerializeField] private GameObject soundIcon;
    [SerializeField] private GameObject mutedIcon;
    [SerializeField] private TMP_Text volumeValue;

    public event Action<float> VolumeChanged;
    public event Action Muted;

    private int shownPercent = -1;

    public void ShowVolume(float value)
    {
        if (!Mathf.Approximately(volume.value, value)) volume.SetValueWithoutNotify(value);
        ScreenView.Show(soundIcon, value > 0);
        ScreenView.Show(mutedIcon, value <= 0);
        int percent = Mathf.RoundToInt(value * 100);
        if (percent == shownPercent) return;
        shownPercent = percent;
        ScreenView.Literal(volumeValue, percent + "%");
    }

    protected override void Wire()
    {
        base.Wire();
        volume.onValueChanged.AddListener(value => VolumeChanged?.Invoke(value));
        mute.onClick.AddListener(() => Muted?.Invoke());
    }
}
