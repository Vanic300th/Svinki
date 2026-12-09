using System;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class HudBites : MonoBehaviour
{
    [Serializable]
    public struct Pip
    {
        [Tooltip("The whole pip, hidden when fewer steps are needed.")] public GameObject root;
        [Tooltip("Fills while this step is under way. Leave empty for pips that only switch on.")] public Image fill;
        [Tooltip("Shown once this step is done.")] public GameObject eaten;
    }

    [SerializeField, Tooltip("One pip for each step, such as a bite of food or a hit in a row, left to right.")] private Pip[] pips = new Pip[0];

    public void Show(int eaten, int total, float current)
    {
        int shown = Mathf.Clamp(total, 0, pips.Length);
        Toggle(gameObject, shown > 0);
        for (int i = 0; i < pips.Length; i++)
        {
            Toggle(pips[i].root, i < shown);
            if (i >= shown) continue;
            Toggle(pips[i].eaten, i < eaten);
            if (pips[i].fill == null) continue;
            bool filling = i == eaten && current > 0;
            Toggle(pips[i].fill.gameObject, filling);
            if (filling) pips[i].fill.fillAmount = Mathf.Clamp01(current);
        }
    }

    public void Hide() => Toggle(gameObject, false);

    private static void Toggle(GameObject part, bool visible)
    {
        if (part != null && part.activeSelf != visible) part.SetActive(visible);
    }
}
