using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class SessionMenu
{
    private const int ClassStats = 4;

    [Header("Grandpa's Fridge selection")]
    [SerializeField] private GameObject grandpaSelection;
    [SerializeField] private GameObject roleChoices;
    [SerializeField] private TMP_Text roleTimer;
    [SerializeField] private Button choosePig;
    [SerializeField] private Button chooseGrandpa;
    [SerializeField] private GameObject classChoices;
    [SerializeField] private TMP_Text classRole;
    [SerializeField, Tooltip("Cards in the order of the pig classes, from the smallest.")] private PigClassCard[] classCards;
    [SerializeField] private TMP_Text classTimer;
    [SerializeField] private Button confirmClass;

    private TMP_Text confirmClassLabel;
    private float[][] classStats;

    private void WireGrandpaSelection()
    {
        choosePig.onClick.AddListener(() => lobby.VolunteerForGrandpa(false));
        chooseGrandpa.onClick.AddListener(() => lobby.VolunteerForGrandpa(true));
        for (int i = 0; i < classCards.Length; i++)
        {
            int card = i;
            classCards[i].Button.onClick.AddListener(() => ChooseClassCard(card));
        }
        confirmClass.onClick.AddListener(lobby.ConfirmGrandpaClass);
        confirmClassLabel = confirmClass.GetComponentInChildren<TMP_Text>(true);
        grandpaSelection.SetActive(false);
    }

    private PigClassPreset CardClass(int card)
    {
        var presets = PigClassPreset.Presets;
        return card >= 0 && card < presets.Length ? presets[card] : null;
    }

    private void ChooseClassCard(int card)
    {
        var preset = CardClass(card);
        if (preset != null && !lobby.PigClassFull(preset.Id)) lobby.ChoosePigClass(preset.Id);
    }

    private bool UpdateGrandpaRoleMenu()
    {
        bool choosingRole = lobby.ChoosingGrandpaRole;
        bool choosingClass = lobby.ChoosingGrandpaClass;
        bool visible = choosingRole || choosingClass;
        bool panelChanged = choosingRole != roleChoices.activeSelf || choosingClass != classChoices.activeSelf;
        if (panelChanged)
        {
            roleChoices.SetActive(choosingRole);
            classChoices.SetActive(choosingClass);
        }
        if (grandpaSelection.activeSelf != visible) grandpaSelection.SetActive(visible);
        if (!visible) return false;
        if (panelChanged)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            sessionEvents.SetSelectedGameObject(null);
        }

        if (choosingClass) UpdateGrandpaClassChoices();
        else UpdateGrandpaRoleChoices();
        return true;
    }

    private void UpdateGrandpaRoleChoices()
    {
        var choice = lobby.LocalGrandpaChoice;
        bool volunteer = choice?.wantsGrandpa == true;
        bool ticking = lobby.Snapshot.grandpaSelectionDeadline > 0;
        int remaining = lobby.GrandpaChoiceRemaining;
        bool canChoose = choice?.connected == true && (!ticking || remaining > 0);

        GameLanguage.Set(roleTimer, ticking ? "Roles assigned in " + remaining + " s" : "Waiting for players to load…");
        choosePig.interactable = chooseGrandpa.interactable = canChoose;
        choosePig.targetGraphic.color = ProjectSvinSkin.Selection(!volunteer);
        chooseGrandpa.targetGraphic.color = ProjectSvinSkin.Selection(volunteer);
    }

    private void UpdateGrandpaClassChoices()
    {
        var choice = lobby.LocalGrandpaChoice;
        var role = lobby.AssignedGrandpaRole;
        bool hunter = role == GrandpaRole.Hunter;
        bool solo = lobby.ChoosingSoloGrandpaClass;
        bool ready = choice?.grandpaClassReady == true;
        int remaining = lobby.GrandpaChoiceRemaining;

        GameLanguage.Set(classRole, hunter ? "Role · Grandpa" : "Role · Pig");
        for (int i = 0; i < classCards.Length; i++)
        {
            var card = classCards[i];
            if (hunter)
            {
                if (i == 0) card.Show(GameLanguage.Text("Standard Grandpa"), GameLanguage.Text("Selected"), "", null, true, false);
                else card.Hide();
                continue;
            }
            var preset = CardClass(i);
            if (preset == null) { card.Hide(); continue; }
            bool full = lobby.PigClassFull(preset.Id);
            card.Show(preset.DisplayName, preset.Description, full ? "Already " + preset.MaxPerTeam + " in the team" : "",
                StatsFor(i), lobby.ChosenPigClassId == preset.Id, !ready && !full);
        }

        bool ticking = lobby.Offline || lobby.Snapshot.grandpaSelectionDeadline > 0;
        GameLanguage.Set(classTimer, solo ? "" : !ticking ? "Waiting for players to load…" : "Round starts in " + remaining + " s");
        GameLanguage.Set(confirmClassLabel, solo ? "Start" : ready ? "Waiting for the others…" : "Confirm class");
        confirmClass.interactable = lobby.Offline ? !lobby.Busy :
            role != GrandpaRole.None && choice?.connected == true && !ready && (solo || remaining > 0) &&
            (hunter || !lobby.PigClassFull(lobby.ChosenPigClassId));
    }

    private float[] StatsFor(int card)
    {
        var presets = PigClassPreset.Presets;
        if (classStats == null || classStats.Length != presets.Length) classStats = CompareClasses(presets);
        return card < classStats.Length ? classStats[card] : null;
    }

    private static float[][] CompareClasses(PigClassPreset[] presets)
    {
        var raw = new float[presets.Length][];
        for (int i = 0; i < presets.Length; i++)
        {
            var preset = presets[i];
            raw[i] = new[] { preset.MovementMultiplier, -(preset.FootstepLoudness + preset.Visibility), preset.EatingSpeed, preset.HeavyCarrySpeed };
        }
        var bars = new float[presets.Length][];
        for (int i = 0; i < presets.Length; i++) bars[i] = new float[ClassStats];
        for (int stat = 0; stat < ClassStats; stat++)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < presets.Length; i++) { low = Mathf.Min(low, raw[i][stat]); high = Mathf.Max(high, raw[i][stat]); }
            for (int i = 0; i < presets.Length; i++)
                bars[i][stat] = high - low < .001f ? .6f : Mathf.Lerp(.2f, 1f, (raw[i][stat] - low) / (high - low));
        }
        for (int i = 0; i < presets.Length; i++)
            if (!presets[i].CanLiftHeavy) bars[i][ClassStats - 1] = 0f;
        return bars;
    }
}
