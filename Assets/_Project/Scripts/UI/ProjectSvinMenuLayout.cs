using TMPro;
using UnityEngine;

public sealed class ProjectSvinMenuLayout : MonoBehaviour
{
    public GameObject menuPanel, appearancePanel, background;
    public TMP_Text projectTitle, gameTitle, status, appearanceTitle;
    public TMP_InputField nickname, joinCode;
    public UnityEngine.UI.Button[] mainButtons;
    public RectTransform appearanceChoices, previewRect;
    public UnityEngine.UI.Button rotateLeft, rotateRight;
    public UnityEngine.UI.Button appearanceChoiceTemplate;
    public UnityEngine.UI.Button playButton, playBackButton;
    public GameObject playOptionsPanel;
    public UnityEngine.UI.Button customizeButton, appearanceClose;
    public GameObject appearanceOverlay;
    public UnityEngine.UI.Button russianLanguageButton, englishLanguageButton;
    [Tooltip("Shown only on the main menu, hidden while connecting and during a session.")]
    public GameObject[] homeOnly;
    [Tooltip("The friend's code field stays on screen instead of appearing after Join by Code is pressed.")]
    public bool joinCodeAlwaysShown;
    private void LateUpdate()
    {
        if (appearanceOverlay == null || appearancePanel == null) return;
        var available = ((RectTransform)transform).rect.size;
        var size = appearancePanel.GetComponent<RectTransform>().rect.size;
        float fit = Mathf.Min(1, (available.x - 64) / Mathf.Max(1, size.x), (available.y - 64) / Mathf.Max(1, size.y));
        appearancePanel.transform.localScale = Vector3.one * Mathf.Max(.25f, fit);
    }
}
