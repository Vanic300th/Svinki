using TMPro;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(TMP_Text))]
public sealed class GameVersionLabel : MonoBehaviour
{
    [SerializeField, Tooltip("English line after the version number. Russian comes from the language table.")] private string note = "co-op for up to 6 pigs";

    private void OnEnable()
    {
        GameLanguage.Set(GetComponent<TMP_Text>(), "v" + Application.version + " · " + note);
    }
}
