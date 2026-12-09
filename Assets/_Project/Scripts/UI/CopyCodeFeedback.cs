using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CopyCodeFeedback : MonoBehaviour
{
    [SerializeField, Tooltip("Label of the copy button.")] private TMP_Text label;
    [SerializeField, Tooltip("Code tiles that hop when the code is copied.")] private SessionCodeTiles tiles;
    [SerializeField, Tooltip("English label of the button. Russian comes from the language table.")] private string idle = "Copy";
    [SerializeField, Tooltip("English label right after copying. Russian comes from the language table.")] private string copied = "Copied!";
    [SerializeField, Min(.1f), Tooltip("How long the button says the code is copied, in seconds.")] private float copiedSeconds = 1.6f;

    private float copiedUntil = -1;

    public void Play()
    {
        copiedUntil = Time.unscaledTime + copiedSeconds;
        GameLanguage.Set(label, copied);
        if (tiles != null) tiles.Hop();
    }

    private void Update()
    {
        if (copiedUntil >= 0 && Time.unscaledTime >= copiedUntil) Restore();
    }

    private void OnDisable()
    {
        if (copiedUntil >= 0) Restore();
    }

    private void Restore()
    {
        copiedUntil = -1;
        GameLanguage.Set(label, idle);
    }
}
