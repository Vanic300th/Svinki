using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PigPortrait : MonoBehaviour
{
    [SerializeField, Tooltip("Shows the drawn head of the pig.")] private RawImage picture;
    [SerializeField, Tooltip("Shown until the head is drawn.")] private GameObject placeholder;
    [SerializeField, Tooltip("Draws the head without the coloured backdrop, for heads that stand on a picture.")] private bool cutout;

    private long shown;
    private bool asked;

    public void Show(long appearance)
    {
        shown = appearance;
        asked = true;
        Texture head = cutout ? PigPortraits.Cutout(appearance) : PigPortraits.Head(appearance);
        bool ready = head != null;
        if (picture.texture != head) picture.texture = head;
        if (picture.enabled != ready) picture.enabled = ready;
        if (placeholder.activeSelf == ready) placeholder.SetActive(!ready);
    }

    private void LateUpdate()
    {
        if (asked && !picture.enabled) Show(shown);
    }
}
