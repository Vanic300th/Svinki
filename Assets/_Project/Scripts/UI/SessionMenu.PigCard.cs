using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class SessionMenu
{
    private const float CardWidth = 380f, CardMargin = 120f, PortraitHeight = 440f;
    private GameObject pigCard;
    private TMP_Text pigCaption;
    private RawImage pigPortrait;

    private void CreatePigCard()
    {
        pigCard = new GameObject("Your Pig", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        pigCard.layer = panel.layer;
        var card = (RectTransform)pigCard.transform;
        card.SetParent(panel.transform, false);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(1f, .5f);
        card.anchoredPosition = new Vector2(-CardMargin, 0f);
        card.sizeDelta = new Vector2(CardWidth, 0f);
        var layout = pigCard.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 12;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        pigCard.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        if (editableMenu.appearanceTitle != null)
        {
            pigCaption = Instantiate(editableMenu.appearanceTitle, card, false);
            pigCaption.name = "Caption";
            pigCaption.alignment = TextAlignmentOptions.Center;
        }

        var portrait = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement), typeof(PigPreviewDrag));
        portrait.layer = pigCard.layer;
        portrait.transform.SetParent(card, false);
        portrait.GetComponent<LayoutElement>().preferredHeight = PortraitHeight;
        pigPortrait = portrait.GetComponent<RawImage>();
        portrait.GetComponent<PigPreviewDrag>().Dragged += appearanceMenu.TurnPortrait;

        float fieldHeight = Mathf.Max(56f, ((RectTransform)nickname.transform).rect.height);
        nickname.transform.SetParent(card, false);
        if (!nickname.TryGetComponent(out LayoutElement field)) field = nickname.gameObject.AddComponent<LayoutElement>();
        field.preferredHeight = fieldHeight;
        field.ignoreLayout = false;
        pigCard.SetActive(false);
    }

    private void ShowPigCard(bool shown)
    {
        if (pigCard == null) return;
        if (pigCard.activeSelf != shown) pigCard.SetActive(shown);
        Show(nickname, true);
    }

    private void ShowPigPortrait()
    {
        if (pigCard != null && pigCard.activeInHierarchy) appearanceMenu.ShowPortrait(pigPortrait);
    }
}
