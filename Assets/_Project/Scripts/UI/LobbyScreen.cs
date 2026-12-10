using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public abstract class LobbyScreen : MonoBehaviour
{
    [Header("Problems")]
    [SerializeField, Tooltip("Problem with the video, the music, saved photos or outfits, shown in place of the help line.")] private GameObject notice;
    [SerializeField] private TMP_Text noticeText;
    [SerializeField, Tooltip("Shown while there is no problem to report.")] private GameObject help;

    [Header("Footer")]
    [SerializeField] private Button back;

    public event Action Back;

    private bool wired;

    public void ShowNotice(string text)
    {
        bool visible = !string.IsNullOrEmpty(text);
        ScreenView.Show(notice, visible);
        ScreenView.Show(help, !visible);
        if (visible) GameLanguage.Set(noticeText, text);
    }

    protected void WireOnce()
    {
        if (wired) return;
        wired = true;
        Wire();
    }

    protected virtual void Wire() => back.onClick.AddListener(() => Back?.Invoke());
}
