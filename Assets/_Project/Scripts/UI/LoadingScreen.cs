using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class LoadingScreen : MonoBehaviour
{
    [SerializeField, Tooltip("Everything shown while the game connects or loads a place.")] private GameObject screen;
    [SerializeField, Tooltip("What is happening now, such as connecting to the host.")] private TMP_Text status;
    [SerializeField, Tooltip("Stops connecting. Shown only while joining an online game.")] private Button cancel;
    [SerializeField, Tooltip("Card with the tip. Hidden when there are no tips.")] private GameObject tipCard;
    [SerializeField] private TMP_Text tip;
    [SerializeField, Tooltip("Tips in English. The Russian text comes from the game's string table.")] private string[] tips = new string[0];
    [SerializeField, Min(2), Tooltip("Seconds each tip stays on the screen.")] private float tipSeconds = 7;

    public event Action Cancelled;

    private int tipIndex;
    private float nextTip;
    private bool wired;

    public bool Visible => screen.activeSelf;

    public void Show(bool visible, string message, bool canCancel)
    {
        Wire();
        if (screen.activeSelf != visible)
        {
            screen.SetActive(visible);
            if (visible) ShowTip(UnityEngine.Random.Range(0, Mathf.Max(1, tips.Length)));
        }
        if (!visible) return;
        GameLanguage.Set(status, message);
        if (cancel.gameObject.activeSelf != canCancel) cancel.gameObject.SetActive(canCancel);
    }

    private void Wire()
    {
        if (wired) return;
        wired = true;
        cancel.onClick.AddListener(() => Cancelled?.Invoke());
    }

    private void Update()
    {
        if (screen.activeSelf && tips.Length > 1 && Time.unscaledTime >= nextTip) ShowTip(tipIndex + 1);
    }

    private void ShowTip(int index)
    {
        bool any = tips.Length > 0;
        if (tipCard.activeSelf != any) tipCard.SetActive(any);
        if (!any) return;
        tipIndex = index % tips.Length;
        GameLanguage.Set(tip, tips[tipIndex]);
        nextTip = Time.unscaledTime + tipSeconds;
    }
}
