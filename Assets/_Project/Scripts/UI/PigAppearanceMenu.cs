using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PigAppearanceMenu : MonoBehaviour
{
    [SerializeField, Tooltip("The editor window that opens and closes.")] private GameObject panel;
    [SerializeField] private ScrollRect choices;
    [SerializeField, Tooltip("One row for every look setting.")] private PigAppearanceRow[] rows;
    [SerializeField] private Button rotateLeft;
    [SerializeField] private Button rotateRight;
    [SerializeField] private Button reset;
    [SerializeField, Tooltip("Pig, camera and lights that draw the preview picture, far away from the game world.")] private GameObject studioPrefab;
    [SerializeField, Tooltip("Degrees for one press of a rotate button.")] private float rotateStep = 30f;
    [SerializeField, Tooltip("Degrees the pig turns for one pixel of mouse drag over the preview.")] private float dragDegrees = .5f;
    [SerializeField, Tooltip("Layer only the preview camera and lights see.")] private int studioLayer = 31;
    [SerializeField, Tooltip("Preview pictures per second while the editor is open.")] private float renderRate = 15f;

    private GameObject previewWorld;
    private PigAppearance preview;
    private Camera previewCamera;
    private RawImage previewImage;
    private NetworkLobby lobby;
    private PigFace face;
    private readonly List<Button> buttons = new List<Button>();
    private float nextRender;
    private float previewYaw;
    private float previewFocus = .98f, previewDistance = 3.7f;
    private float previewOffsetX;

    private void Start()
    {
        lobby = GetComponentInParent<NetworkLobby>();
        face = PigFace.Decode(PigFace.Selected);
        CreatePreview();
        AddRow(PigLookSetting.TattooPlacement, PigLookSetting.TattooColour, "Tattoo colour");
        AddRow(PigLookSetting.HairColour, PigLookSetting.HairTips, "Hair tips");
        rotateLeft.onClick.AddListener(() => RotatePreview(-rotateStep));
        rotateRight.onClick.AddListener(() => RotatePreview(rotateStep));
        reset.onClick.AddListener(() => { if (lobby.CanCustomizeAppearance) SelectFace(0); });
        buttons.Add(rotateLeft); buttons.Add(rotateRight); buttons.Add(reset);
        foreach (var row in rows)
        {
            var bound = row;
            row.Previous.onClick.AddListener(() => Change(bound.Setting, -1));
            row.Next.onClick.AddListener(() => Change(bound.Setting, 1));
            buttons.Add(row.Previous); buttons.Add(row.Next);
        }
        Refresh();
        if (preview != null) preview.Apply(face.Encode());
        Canvas.ForceUpdateCanvases();
        choices.StopMovement();
        choices.verticalNormalizedPosition = 1;
    }

    public void SetVisible(bool visible)
    {
        if (panel == null) return;
        panel.SetActive(visible);
        if (lobby == null) return;
        bool editable = lobby.CanCustomizeAppearance;
        foreach (var button in buttons) button.interactable = editable;
        if (!editable && previewFocus != .98f) FocusFor(PigLookSetting.SkinColour);
        if (visible && previewCamera != null && Time.unscaledTime >= nextRender)
        { nextRender = Time.unscaledTime + 1f / renderRate; RenderPreviewView(); }
    }

    public void SelectFace(long code) { face = PigFace.Decode(PigFace.Sanitize(code)); Save(); FocusFor(PigLookSetting.SkinColour); }

    private void AddRow(PigLookSetting after, PigLookSetting setting, string caption)
    {
        if (Array.Exists(rows, row => row.Setting == setting) || !(Array.Find(rows, row => row.Setting == after) is PigAppearanceRow source)) return;
        Array.Resize(ref rows, rows.Length + 1);
        rows[rows.Length - 1] = source.CloneAfter(setting, caption);
    }

    private static int Step(int value, int delta, int count) => (value + delta + count) % count;
    private static string Yes(bool value) => value ? "yes" : "none";

    private void Change(PigLookSetting setting, int delta)
    {
        switch (setting)
        {
            case PigLookSetting.Eyes: face.eyes = Step(face.eyes, delta, PigFace.EyesCount); break;
            case PigLookSetting.Brows: face.brows = Step(face.brows, delta, PigFace.BrowsCount); break;
            case PigLookSetting.HairStyle: face.hairStyle = Step(face.hairStyle, delta, PigFace.HairCount); break;
            case PigLookSetting.HairColour:
            case PigLookSetting.FacialHairColour: face.hairColor = Step(face.hairColor, delta, PigFace.ColorCount); break;
            case PigLookSetting.Moustache: face.mustache = Step(face.mustache, delta, PigFace.MustacheCount); break;
            case PigLookSetting.Goatee: face.beard = !face.beard; break;
            case PigLookSetting.Glasses: face.glassesStyle = Step(face.glassesStyle, delta, PigFace.GlassesCount); break;
            case PigLookSetting.EarPiercing: face.earPiercing = !face.earPiercing; break;
            case PigLookSetting.BrowPiercing: face.browPiercing = !face.browPiercing; break;
            case PigLookSetting.NoseRing: face.nosePiercing = !face.nosePiercing; break;
            case PigLookSetting.SkinColour: face.skinColor = Step(face.skinColor, delta, PigFace.SkinColorCount); break;
            case PigLookSetting.Pattern: face.pattern = Step(face.pattern, delta, PigFace.PatternCount); break;
            case PigLookSetting.PatternColour: face.patternColor = Step(face.patternColor, delta, PigFace.ColorCount); break;
            case PigLookSetting.Tattoo: face.tattoo = Step(face.tattoo, delta, PigFace.TattooCount); break;
            case PigLookSetting.TattooPlacement: face.tattooPlacement = Step(face.tattooPlacement, delta, PigFace.PlacementCount); break;
            case PigLookSetting.TattooColour: face.tattooColor = Step(face.tattooColor, delta, PigFace.TattooColorCount); break;
            case PigLookSetting.HairTips: face.hairTipColor = Step(face.hairTipColor, delta, PigFace.TipCount); break;
        }
        Save();
        FocusFor(setting);
    }

    private string Value(PigLookSetting setting)
    {
        switch (setting)
        {
            case PigLookSetting.Eyes: return PigAppearance.EyesNames[face.eyes];
            case PigLookSetting.Brows: return PigAppearance.BrowsNames[face.brows];
            case PigLookSetting.HairStyle: return PigAppearance.HairNames[face.hairStyle];
            case PigLookSetting.HairColour:
            case PigLookSetting.FacialHairColour: return PigAppearance.HairColorNames[face.hairColor];
            case PigLookSetting.Moustache: return PigAppearance.MustacheNames[face.mustache];
            case PigLookSetting.Goatee: return Yes(face.beard);
            case PigLookSetting.Glasses: return PigAppearance.GlassesNames[face.glassesStyle];
            case PigLookSetting.EarPiercing: return Yes(face.earPiercing);
            case PigLookSetting.BrowPiercing: return Yes(face.browPiercing);
            case PigLookSetting.NoseRing: return Yes(face.nosePiercing);
            case PigLookSetting.SkinColour: return PigAppearance.ColorNames[face.skinColor];
            case PigLookSetting.Pattern: return PigAppearance.PatternNames[face.pattern];
            case PigLookSetting.PatternColour: return PigAppearance.HairColorNames[face.patternColor];
            case PigLookSetting.Tattoo: return PigAppearance.TattooNames[face.tattoo];
            case PigLookSetting.TattooColour: return PigAppearance.TattooColorNames[face.tattooColor];
            case PigLookSetting.HairTips: return PigAppearance.TipName(face.hairTipColor);
            default: return PigAppearance.PlacementNames[face.tattooPlacement];
        }
    }

    private bool Visible(PigLookSetting setting) =>
        setting == PigLookSetting.HairColour || setting == PigLookSetting.HairTips ? face.hairStyle > 0 :
        setting == PigLookSetting.TattooPlacement || setting == PigLookSetting.TattooColour ? face.tattoo > 0 : true;

    private void Refresh()
    {
        foreach (var row in rows) row.Show(Value(row.Setting), Visible(row.Setting));
    }

    private void FocusFor(PigLookSetting setting)
    {
        if (previewCamera == null) return;
        previewYaw = 0;
        previewOffsetX = 0;
        bool tattoo = setting == PigLookSetting.Tattoo || setting == PigLookSetting.TattooPlacement || setting == PigLookSetting.TattooColour;
        bool body = setting == PigLookSetting.SkinColour || setting == PigLookSetting.Pattern || setting == PigLookSetting.PatternColour || tattoo && face.tattoo == 0;
        if (tattoo && face.tattoo > 0)
        {
            previewFocus = new[] { .96f, 1.08f, .18f, .96f, .62f }[face.tattooPlacement];
            previewDistance = face.tattooPlacement == 2 ? 1.4f : 1.9f;
            previewYaw = new[] { 20, 155, 10, 180, 0 }[face.tattooPlacement];
            previewOffsetX = new[] { .48f, -.18f, .26f, 0f, 0f }[face.tattooPlacement];
        }
        else
        {
            bool tallHair = !body && PigAppearance.HairOptions[face.hairStyle] == "Pompadour";
            previewFocus = body ? .98f : tallHair ? 1.60f : 1.47f;
            previewDistance = body ? 3.7f : tallHair ? 2.25f : 2.1f;
        }
        RenderPreviewView();
    }

    public void ShowPortrait(RawImage image)
    {
        if (previewCamera == null || image == null) return;
        if (image.texture != previewCamera.targetTexture) image.texture = previewCamera.targetTexture;
        if (Time.unscaledTime < nextRender) return;
        nextRender = Time.unscaledTime + 1f / renderRate;
        Render(image, new Vector3(0f, .98f, 0f), 3.7f);
    }

    public void TurnPortrait(float pixels) => previewYaw = Mathf.Repeat(previewYaw + pixels * dragDegrees, 360);

    private void RotatePreview(float degrees)
    {
        if (previewCamera == null) return;
        previewYaw = Mathf.Repeat(previewYaw + degrees, 360);
        RenderPreviewView();
    }

    private void RenderPreviewView() => Render(previewImage, new Vector3(previewOffsetX, previewFocus, 0f), previewDistance);

    private void Render(RawImage image, Vector3 focus, float distance)
    {
        if (image != null && previewCamera.targetTexture != null)
        {
            Rect display = image.GetPixelAdjustedRect();
            if (display.width > 0 && display.height > 0)
            {
                float textureAspect = (float)previewCamera.targetTexture.width / previewCamera.targetTexture.height;
                previewCamera.aspect = display.width / display.height;
                distance *= Mathf.Max(1f, textureAspect / previewCamera.aspect);
            }
        }
        previewCamera.transform.localPosition = focus + Quaternion.Euler(0, previewYaw, 0) * new Vector3(.12f, .04f, distance);
        previewCamera.transform.LookAt(previewWorld.transform.TransformPoint(focus));
        previewCamera.Render();
    }

    private void Save()
    {
        lobby.SelectAppearance(face.Encode());
        if (preview != null) preview.Apply(face.Encode());
        Refresh();
    }

    private void CreatePreview()
    {
        previewWorld = Instantiate(studioPrefab, transform, false);
        previewWorld.name = studioPrefab.name;
        preview = previewWorld.GetComponentInChildren<PigAppearance>(true);
        previewCamera = previewWorld.GetComponentInChildren<Camera>(true);
        previewImage = panel != null ? panel.GetComponentInChildren<RawImage>(true) : null;
        if (previewImage != null)
        {
            previewImage.raycastTarget = true;
            previewImage.gameObject.AddComponent<PigPreviewDrag>().Dragged += pixels => RotatePreview(pixels * dragDegrees);
        }
        if (preview == null) return;
        foreach (Transform part in preview.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = studioLayer;
    }

    private void OnDestroy()
    {
        if (previewWorld != null) Destroy(previewWorld);
    }
}
