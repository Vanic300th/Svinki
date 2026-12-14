using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SettingsSliderRow : MonoBehaviour
{
    [SerializeField] private Slider slider;
    [SerializeField, Tooltip("Shows the current value in percent.")] private TMP_Text value;

    private Action<float> changed;

    public Slider Slider => slider;

    public void Bind(float minimum, float maximum, float current, Action<float> onChanged)
    {
        changed = onChanged;
        slider.minValue = minimum;
        slider.maxValue = maximum;
        slider.SetValueWithoutNotify(current);
        slider.onValueChanged.RemoveListener(Changed);
        slider.onValueChanged.AddListener(Changed);
        ShowValue(current);
    }

    public void ShowLabel(string source)
    {
        foreach (GameLocalizedText label in GetComponentsInChildren<GameLocalizedText>(true))
            if (label.gameObject != value.gameObject) label.Set(source);
    }

    private void Changed(float amount)
    {
        changed?.Invoke(amount);
        ShowValue(amount);
    }

    private void ShowValue(float amount)
    {
        string text = Mathf.RoundToInt(amount * 100f) + "%";
        if (value.text != text) value.text = text;
    }
}
