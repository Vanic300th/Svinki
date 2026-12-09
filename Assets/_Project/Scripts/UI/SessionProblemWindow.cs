using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SessionProblemWindow : MonoBehaviour
{
    [SerializeField, Tooltip("The darkened screen with the window. Shown after a connection fails or a game ends on its own.")] private GameObject window;
    [SerializeField, Tooltip("Says whether the game could not connect or the session ended.")] private TMP_Text title;
    [SerializeField, Tooltip("What happened, in the words of the game or the host.")] private TMP_Text message;
    [SerializeField] private Button ok;

    public event Action Dismissed;

    private bool wired;

    public bool IsOpen => window.activeSelf;

    public void Show(bool visible, bool afterSession, string text)
    {
        Wire();
        if (window.activeSelf != visible) window.SetActive(visible);
        if (!visible) return;
        GameLanguage.Set(title, afterSession ? "The game was interrupted" : "Could not connect");
        GameLanguage.Set(message, text);
    }

    private void Wire()
    {
        if (wired) return;
        wired = true;
        ok.onClick.AddListener(() => Dismissed?.Invoke());
    }
}
