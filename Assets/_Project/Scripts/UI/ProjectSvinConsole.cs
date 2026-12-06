using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Opt-in surfaces for the in-game console UI. Unmarked canvases retain their theme.</summary>
[DisallowMultipleComponent]
public sealed class ProjectSvinConsole : MonoBehaviour
{
    public enum Finish { Case, Inset, Hud, Display, LobbyCode }

    private static Sprite caseSprite, insetSprite, keySprite, warningSprite, hudSprite, displaySprite, lobbyCodeSprite, pigSprite, grandpaSprite;

    public static void Mount(GameObject window, Finish finish = Finish.Case)
    {
        if (window == null) return;
        if (window.GetComponent<ProjectSvinConsole>() == null)
            window.AddComponent<ProjectSvinConsole>();
        var image = window.GetComponent<Image>();
        if (image == null)
        {
            image = window.AddComponent<Image>();
            image.raycastTarget = false;
        }
        Surface(image, finish);
        foreach (var element in window.GetComponentsInChildren<ProjectSvinElement>(true))
            if (element.gameObject != window) element.Apply();
    }

    public static void Hud(GameObject panel)
    {
        if (panel != null && panel.TryGetComponent<Image>(out var image))
            Surface(image, Finish.Hud);
    }

    public static void Surface(Image image, Finish finish)
    {
        var sprite = finish switch
        {
            Finish.Inset => Cached(ref insetSprite, "Inset"),
            Finish.Hud => Cached(ref hudSprite, "Hud"),
            Finish.Display => Cached(ref displaySprite, "Display"),
            Finish.LobbyCode => Cached(ref lobbyCodeSprite, "LobbyCode"),
            _ => Cached(ref caseSprite, "Case")
        };
        if (sprite == null) return;
        var binding = ProjectSvinSkin.Bind(image, ProjectSvinRole.Panel);
        binding.useThemeColor = false;
        binding.useThemeSprite = false;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = finish == Finish.Hud ? new Color(1, 1, 1, .94f) : Color.white;
    }

    internal static Sprite ResolveSprite(Image image, ProjectSvinTheme theme, ProjectSvinRole role)
    {
        if (image == null || image.GetComponent<Mask>() != null) return null;
        var existing = image.sprite;
        if (existing != null && (existing == keySprite || existing == insetSprite)) return existing;
        if (existing != null && existing != theme.panelShape && existing != theme.buttonShape)
            return null;
        if (role == ProjectSvinRole.Button || role == ProjectSvinRole.PrimaryButton)
            return Cached(ref keySprite, "Key");
        if (role == ProjectSvinRole.Panel && image.rectTransform.rect.height >= 65)
            return Cached(ref insetSprite, "Inset");
        if (image.TryGetComponent<TMP_InputField>(out _))
            return Cached(ref keySprite, "Key");
        return null;
    }

    internal static void WarningKey(Image image)
    {
        var sprite = Cached(ref warningSprite, "Warning");
        if (sprite == null) return;
        image.GetComponent<ProjectSvinElement>().useThemeSprite = false;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
    }

    internal static Sprite Portrait(bool grandpa) =>
        grandpa ? Cached(ref grandpaSprite, "Grandpa") : Cached(ref pigSprite, "Pig");

    private static Sprite Cached(ref Sprite sprite, string name) =>
        sprite != null ? sprite : sprite = Resources.Load<Sprite>("UI/Console/" + name);
}
