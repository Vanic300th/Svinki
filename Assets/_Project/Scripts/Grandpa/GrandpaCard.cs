using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum GrandpaMood : byte { Sleep, Calm, Alert, Search, Chase, Rage, Carry, Lost }

[Serializable]
public sealed class GrandpaMoodLook
{
    public GrandpaMood mood;
    [Tooltip("Grandpa's face for this mood.")] public Sprite face;
    [Tooltip("Thick frame around the card and the picture behind the face.")] public Color frame = Color.white;
    [Tooltip("Title and the darker details.")] public Color dark = Color.black;
    [Tooltip("Glow behind the face.")] public Color light = Color.white;
    [Tooltip("Shown only in this mood: the sky, the flames, marks over the head. A part may belong to several moods.")] public GameObject[] parts = new GameObject[0];
    [Tooltip("Turned on only in this mood, such as the shake of a furious grandpa.")] public Behaviour[] effects = new Behaviour[0];
}

[DisallowMultipleComponent]
public sealed class GrandpaCard : MonoBehaviour
{
    [Header("Frame and picture")]
    [SerializeField] private Graphic frame;
    [SerializeField] private Graphic backdrop;
    [SerializeField] private Graphic glow;
    [SerializeField, Tooltip("Coloured with the frame of the mood, such as question marks.")] private Graphic[] marks = new Graphic[0];
    [SerializeField, Tooltip("The face inside the picture.")] private Image faceInside;
    [SerializeField, Tooltip("The same face, drawn where the head sticks out over the card.")] private Image faceAbove;

    [Header("Text")]
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text hint;

    [Header("Caught pig")]
    [SerializeField, Tooltip("Badge with the face of the pig grandpa carries.")] private GameObject rescue;
    [SerializeField] private PigPortrait rescueFace;

    [Header("Moods")]
    [SerializeField] private GrandpaMoodLook[] looks = new GrandpaMoodLook[0];
    [SerializeField, Tooltip("Played again each time the mood changes.")] private Behaviour[] changeMotions = new Behaviour[0];

    private GrandpaMood shown;
    private bool hasShown;

    public void Show(GrandpaMood mood, string titleSource, string hintSource, long? caughtPig)
    {
        if (!hasShown || mood != shown) Wear(mood);
        GameLanguage.Set(title, titleSource);
        GameLanguage.Set(hint, hintSource);
        bool showRescue = caughtPig.HasValue;
        if (rescue != null && rescue.activeSelf != showRescue) rescue.SetActive(showRescue);
        if (showRescue && rescueFace != null) rescueFace.Show(caughtPig.Value);
    }

    private void Wear(GrandpaMood mood)
    {
        bool replay = hasShown;
        shown = mood;
        hasShown = true;
        GrandpaMoodLook worn = null;
        foreach (var look in looks)
            if (look.mood == mood) { worn = look; break; }
        foreach (var look in looks)
        {
            foreach (var part in look.parts)
            {
                bool on = worn != null && Array.IndexOf(worn.parts, part) >= 0;
                if (part != null && part.activeSelf != on) part.SetActive(on);
            }
            foreach (var effect in look.effects)
            {
                bool on = worn != null && Array.IndexOf(worn.effects, effect) >= 0;
                if (effect != null && effect.enabled != on) effect.enabled = on;
            }
        }
        if (worn == null) return;
        Tint(frame, worn.frame);
        Tint(backdrop, worn.frame);
        Tint(glow, worn.light);
        foreach (var mark in marks) Tint(mark, worn.frame);
        if (title != null) title.color = worn.dark;
        if (faceInside != null) faceInside.sprite = worn.face;
        if (faceAbove != null) faceAbove.sprite = worn.face;
        if (!replay) return;
        foreach (var motion in changeMotions)
        {
            if (motion == null || !motion.gameObject.activeInHierarchy) continue;
            motion.enabled = false;
            motion.enabled = true;
        }
    }

    private static void Tint(Graphic graphic, Color colour)
    {
        if (graphic != null) graphic.color = new Color(colour.r, colour.g, colour.b, graphic.color.a);
    }
}
