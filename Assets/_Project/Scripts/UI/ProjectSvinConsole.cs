using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ProjectSvinConsole : MonoBehaviour
{
    public enum Finish { Case, Inset, Hud, Display, LobbyCode }

    private static Sprite caseSprite, insetSprite, hudSprite, displaySprite, lobbyCodeSprite;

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

    private static Sprite Cached(ref Sprite sprite, string name) =>
        sprite != null ? sprite : sprite = Resources.Load<Sprite>("UI/Console/" + name);
}
