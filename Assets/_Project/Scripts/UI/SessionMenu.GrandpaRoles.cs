using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class SessionMenu
{
    private const int ClassStats = 4;

    [Header("Grandpa's Fridge selection")]
    [SerializeField] private GameObject grandpaSelection;
    [SerializeField] private GameObject roleChoices;
    [SerializeField, Tooltip("Time left until the roles are drawn.")] private TMP_Text roleTimer;
    [SerializeField, Tooltip("Words above the time, such as what the time counts down to.")] private TMP_Text roleTimerLabel;
    [SerializeField, Tooltip("Hand on the role clock. Turns once over the whole choice, from twelve back to twelve.")] private RectTransform roleHand;
    [SerializeField] private PigClassCard pigRole;
    [SerializeField] private PigClassCard grandpaRole;
    [SerializeField] private GameObject classChoices;
    [SerializeField] private TMP_Text classRole;
    [SerializeField, Tooltip("Cards in the order of the pig classes, from the smallest.")] private PigClassCard[] classCards;
    [SerializeField, Tooltip("The only card Grandpa sees, in place of the pig classes.")] private PigClassCard grandpaClass;
    [SerializeField, Tooltip("Clock with the time left, hidden in a game alone.")] private GameObject classClock;
    [SerializeField, Tooltip("Time left until the round starts.")] private TMP_Text classTimer;
    [SerializeField, Tooltip("Words above the time, such as what the time counts down to.")] private TMP_Text classTimerLabel;
    [SerializeField, Tooltip("Hand on the class clock. Turns once over the whole choice, from twelve back to twelve.")] private RectTransform classHand;
    [SerializeField] private Button confirmClass;

    private TMP_Text confirmClassLabel, classRoster;
    private float[][] classStats;

    private void WireGrandpaSelection()
    {
        pigRole.Button.onClick.AddListener(() => lobby.VolunteerForGrandpa(false));
        grandpaRole.Button.onClick.AddListener(() => lobby.VolunteerForGrandpa(true));
        for (int i = 0; i < classCards.Length; i++)
        {
            int card = i;
            classCards[i].Button.onClick.AddListener(() => ChooseClassCard(card));
        }
        confirmClass.onClick.AddListener(lobby.ConfirmGrandpaClass);
        confirmClassLabel = confirmClass.GetComponentInChildren<TMP_Text>(true);
        classRoster = Instantiate(classTimer, classTimer.transform.parent, false);
        classRoster.name = "Friends' class choices";
        classRoster.transform.SetSiblingIndex(classTimer.transform.GetSiblingIndex());
        if (classRoster.TryGetComponent<GameLocalizedText>(out var translator)) translator.enabled = false;
        var rosterLayout = classRoster.GetComponent<LayoutElement>() ?? classRoster.gameObject.AddComponent<LayoutElement>();
        rosterLayout.minHeight = 24f;
        rosterLayout.preferredHeight = 54f;
        classRoster.enableAutoSizing = true;
        classRoster.fontSizeMin = 14f;
        classRoster.fontSizeMax = 20f;
        classRoster.richText = false;
        classRoster.text = "";
        classRoster.gameObject.SetActive(false);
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

        ShowCountdown(roleTimer, roleTimerLabel, ticking, remaining, "Roles are drawn in");
        ClockDial.Point(roleHand, ticking ? lobby.GrandpaChoiceProgress : 0f);
        pigRole.Show(GameLanguage.Text("Play as a pig"), GameLanguage.Text(PigRoleAbout), "", null, !volunteer, canChoose);
        grandpaRole.Show(GameLanguage.Text("Volunteer for Grandpa"), GameLanguage.Text(GrandpaRoleAbout), "", null, volunteer, canChoose);
    }

    private const string PigRoleAbout = "Sneak in, eat everything on the shopping list and save your friends.";
    private const string GrandpaRoleAbout = "Catch the pigs before they eat everything on the shopping list.";

    private static void ShowCountdown(TMP_Text time, TMP_Text label, bool ticking, int remaining, string source)
    {
        GameLanguage.Set(label, ticking ? source : "Waiting for players to load…");
        GameLanguage.SetLiteral(time, ticking ? Mathf.Max(0, remaining) / 60 + ":" + (Mathf.Max(0, remaining) % 60).ToString("00") : "–:––");
    }

    private void UpdateGrandpaClassChoices()
    {
        var choice = lobby.LocalGrandpaChoice;
        var role = lobby.AssignedGrandpaRole;
        bool hunter = role == GrandpaRole.Hunter;
        bool solo = lobby.ChoosingSoloGrandpaClass;
        bool ready = choice?.grandpaClassReady == true;
        int remaining = lobby.GrandpaChoiceRemaining;

        GameLanguage.Set(classRole, hunter ? "Role: grandpa" : "Role: pig");
        if (hunter) grandpaClass.Show(GameLanguage.Text("Standard Grandpa"), GameLanguage.Text(GrandpaRoleAbout), "", null, true, false);
        else grandpaClass.Hide();
        for (int i = 0; i < classCards.Length; i++)
        {
            var card = classCards[i];
            if (hunter) { card.Hide(); continue; }
            var preset = CardClass(i);
            if (preset == null) { card.Hide(); continue; }
            bool full = lobby.PigClassFull(preset.Id);
            card.Show(preset.DisplayName, preset.Description, TeamLimit(preset),
                StatsFor(i), lobby.ChosenPigClassId == preset.Id, !ready && !full);
        }

        ShowFriendsClasses();

        bool ticking = lobby.Offline || lobby.Snapshot.grandpaSelectionDeadline > 0;
        if (classClock != null && classClock.activeSelf == solo) classClock.SetActive(!solo);
        if (!solo)
        {
            ShowCountdown(classTimer, classTimerLabel, ticking, remaining, "Starts in");
            ClockDial.Point(classHand, lobby.GrandpaChoiceProgress);
        }
        GameLanguage.Set(confirmClassLabel, solo ? "Start" : ready ? "Waiting for the others…" : "Ready!");
        confirmClass.interactable = lobby.Offline ? !lobby.Busy :
            role != GrandpaRole.None && choice?.connected == true && !ready && (solo || remaining > 0) &&
            (hunter || !lobby.PigClassFull(lobby.ChosenPigClassId));
    }

    private string TeamLimit(PigClassPreset preset)
    {
        if (lobby.Offline || preset.MaxPerTeam <= 0) return "";
        int taken = 0;
        foreach (var player in lobby.Snapshot.players)
            if (player.grandpaClassReady && player.pigClassId == preset.Id) taken++;
        return "At most " + preset.MaxPerTeam + " · " + taken + " of " + preset.MaxPerTeam + " taken";
    }

    private void ShowFriendsClasses()
    {
        if (lobby.Offline) return;
        var choices = lobby.Snapshot.players.Where(player => player.id != lobby.Identity && player.connected &&
            !player.spectator && player.grandpaRole != GrandpaRole.None).Select(player =>
        {
            string name;
            if (player.grandpaRole == GrandpaRole.Hunter) name = GameLanguage.Text("Standard Grandpa");
            else
            {
                string key = player.grandpaClassReady ? player.pigClassId : player.classPreviewId;
                name = PigClassPreset.Find(key)?.DisplayName ?? GameLanguage.Text("Choosing a class…");
            }
            return player.nickname + "  —  " + name + (player.grandpaClassReady ? " ✓" : "");
        }).ToArray();
        classRoster.gameObject.SetActive(choices.Length > 0);
        GameLanguage.SetLiteral(classRoster, string.Join("    ·    ", choices));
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
