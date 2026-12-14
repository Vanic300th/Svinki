using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public sealed class GrandpaResultsRow
{
    public GameObject root;
    public TMP_Text rank;
    public TMP_Text name;
    public TMP_Text eaten;
    public RectTransform bar;
    public GameObject badge;
    public TMP_Text badgeText;
    [Tooltip("Head of the pig on the photo.")] public PigPortrait face;
    [Tooltip("Picture behind the head. Each card keeps its own crop of it.")] public RawImage photo;
    [Tooltip("Number magnet, shown from the second place on.")] public Image place;
    [Tooltip("Parts shown on the first place only, such as the rosette and the gold frame.")] public GameObject[] first = new GameObject[0];
    [Tooltip("Rubber stamp telling whether the pig got out or was caught.")] public GameObject stamp;
    public TMP_Text stampText;
    [Tooltip("Parts of the stamp painted in its ink.")] public Graphic[] stampInk = new Graphic[0];
}

[DisallowMultipleComponent, DefaultExecutionOrder(1305)]
public sealed class GrandpaRoundHud : MonoBehaviour
{
    private const float LookupSeconds = 0.5f;
    private const float WholeTolerance = 0.01f;
    private const float TitleSmallest = 8f;
    private const int ReasonSize = 62;

    [Header("Clock")]
    [SerializeField] private GameObject clockRoot;
    [SerializeField] private TMP_Text clockTime;
    [SerializeField, Tooltip("Hand on the dial. Turns once over the whole round, from twelve back to twelve.")] private RectTransform clockHand;

    [Header("Grandpa")]
    [SerializeField] private GameObject grandpaRoot;
    [SerializeField] private GrandpaCard card;
    [SerializeField, Range(0f, 100f), Tooltip("Anger from which a chase shows the furious card.")] private float furiousAnger = 67f;

    [Header("Quota")]
    [SerializeField] private GameObject quotaRoot;
    [SerializeField] private TMP_Text quotaTitle;
    [SerializeField, Tooltip("Food eaten so far, written large.")] private TMP_Text quotaCount;
    [SerializeField, Tooltip("The quota after the slash.")] private TMP_Text quotaTotal;
    [SerializeField] private RectTransform quotaFill;
    [SerializeField] private Image quotaFillImage;
    [SerializeField] private Color fillingColor = new Color(0.84f, 0.15f, 0.18f);
    [SerializeField] private Color metColor = new Color(0.12f, 0.54f, 0.48f);

    [Header("Burrow")]
    [SerializeField] private GameObject burrowRoot;
    [SerializeField] private TMP_Text burrowHint;

    [Header("Hiding")]
    [SerializeField, Tooltip("Shown while the local pig sits in a hiding spot.")] private GameObject hiddenRoot;

    [Header("Results")]
    [SerializeField] private GameObject resultsRoot;
    [SerializeField] private TMP_Text resultsLevel;
    [SerializeField] private TMP_Text resultsTitle;
    [SerializeField] private TMP_Text resultsReason;
    [SerializeField, Tooltip("The word before the eaten count.")] private TMP_Text resultsEaten;
    [SerializeField, Tooltip("Food eaten by everyone, written large.")] private TMP_Text resultsEatenCount;
    [SerializeField, Tooltip("The quota after the slash.")] private TMP_Text resultsEatenQuota;
    [SerializeField] private RectTransform resultsFill;
    [SerializeField] private Image resultsFillImage;
    [SerializeField] private TMP_Text resultsHeader;
    [SerializeField] private GrandpaResultsRow[] rows = new GrandpaResultsRow[0];
    [SerializeField] private TMP_Text resultsCountdown;
    [SerializeField] private Color winColor = new Color(0.36f, 0.86f, 0.46f);
    [SerializeField] private Color loseColor = new Color(1f, 0.36f, 0.3f);

    [Header("Result photos")]
    [SerializeField, Tooltip("Row of photo cards. It is scaled down when the cards are wider than the room below.")] private RectTransform resultsPhotos;
    [SerializeField, Min(1f), Tooltip("Width the row of photos may take before it is scaled down.")] private float resultsPhotosRoom = 1120f;
    [SerializeField, Tooltip("Number magnets by place, starting with the second.")] private Sprite[] placeMagnets = new Sprite[0];
    [SerializeField, Tooltip("Picture behind a pig that got out through the burrow.")] private Texture escapedPhoto;
    [SerializeField, Tooltip("Picture behind a pig Grandpa cooked.")] private Texture caughtPhoto;
    [SerializeField, Tooltip("Picture behind a pig still in the house when the round ended.")] private Texture insidePhoto;
    [SerializeField] private Color escapedInk = new Color(0.12f, 0.54f, 0.48f);
    [SerializeField] private Color caughtInk = new Color(0.84f, 0.15f, 0.18f);

    private readonly List<HouseEater> ranking = new List<HouseEater>();
    private readonly SceneSearch<NetworkGrandpa> grandpaSearch = new SceneSearch<NetworkGrandpa>(LookupSeconds);
    private HouseRound round;
    private NetworkGrandpa grandpa;
    private float nextLookup;
    private LayoutElement reasonBox;
    private float reasonLine;
    private string fittedReason;
    private int shownSeconds = -1;
    private int shownEaten = -1;
    private int shownQuota = -1;

    public static bool ClockShown { get; private set; }
    public static bool ResultsShown { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => ClockShown = ResultsShown = false;

    private void Awake()
    {
        ScreenView.Show(clockRoot, false);
        ScreenView.Show(grandpaRoot, false);
        ScreenView.Show(quotaRoot, false);
        ScreenView.Show(burrowRoot, false);
        ScreenView.Show(hiddenRoot, false);
        ScreenView.Show(resultsRoot, false);
        if (resultsReason != null && resultsReason.TryGetComponent(out reasonBox)) reasonLine = reasonBox.preferredHeight;
    }

    private void OnDisable() => ClockShown = ResultsShown = false;

    private void LateUpdate()
    {
        if (Time.unscaledTime >= nextLookup)
        {
            nextLookup = Time.unscaledTime + LookupSeconds;
            if (round == null) round = HouseRound.ForScene(gameObject.scene);
            grandpa = grandpaSearch.Find(gameObject.scene);
        }
        NetworkLobby lobby = NetworkLobby.Instance;
        bool visible = round != null && (lobby == null || !lobby.MenuVisible && lobby.Results == null);
        bool running = visible && round.Running;
        ClockShown = running;
        bool open = running && !CaptureHud.Covering;
        ShowClock(open);
        ShowGrandpa(open && grandpa != null);
        ShowQuota(open);
        ShowHiding(open);
        ShowResults(visible && round.Ended);
    }

    private void ShowClock(bool shown)
    {
        ScreenView.Show(clockRoot, shown);
        if (!shown) return;
        int left = Mathf.CeilToInt(round.Remaining);
        if (shownSeconds != left)
        {
            shownSeconds = left;
            HudView.Write(clockTime, left / 60 + ":" + (left % 60).ToString("00"));
        }
        ClockDial.Point(clockHand, 1f - round.Remaining / Mathf.Max(1f, GrandpaTuning.Current.levelSeconds));
    }

    private void ShowGrandpa(bool shown)
    {
        ScreenView.Show(grandpaRoot, shown);
        if (!shown || card == null) return;
        GrandpaMood mood;
        string title, hint;
        long? caught = null;
        switch (grandpa.State)
        {
            case GrandpaState.Waiting:
            case GrandpaState.Doze: mood = GrandpaMood.Sleep; title = "Grandpa is dozing"; hint = "Keep it down, he may wake up"; break;
            case GrandpaState.Patrol: mood = GrandpaMood.Calm; title = "Grandpa is wandering"; hint = "Stay out of his sight"; break;
            case GrandpaState.Listen:
            case GrandpaState.CheckNoise:
            case GrandpaState.Scold:
            case GrandpaState.Inspect: mood = GrandpaMood.Alert; title = "Grandpa heard something"; hint = "Freeze or hide"; break;
            case GrandpaState.Investigate:
            case GrandpaState.Search:
            case GrandpaState.CheckHide: mood = GrandpaMood.Search; title = "Grandpa is searching"; hint = "He is checking hiding spots"; break;
            case GrandpaState.GiveUp: mood = GrandpaMood.Lost; title = "Grandpa lost the trail"; hint = "You can breathe again"; break;
            case GrandpaState.Carry:
            case GrandpaState.Release: mood = GrandpaMood.Carry; title = "Grandpa carries a pig"; hint = Rescue(out caught); break;
            case GrandpaState.Gloat: mood = GrandpaMood.Carry; title = "Grandpa admires his catch"; hint = "Rescue the caught pig!"; break;
            case GrandpaState.Fumble: mood = GrandpaMood.Lost; title = "Grandpa dropped the pig"; hint = "Run while you can!"; break;
            case GrandpaState.Sneeze: mood = GrandpaMood.Lost; title = "Grandpa sneezes"; hint = "The pepper worked, run!"; break;
            case GrandpaState.Slipped: mood = GrandpaMood.Lost; title = "Grandpa slipped"; hint = "Run while he gets up!"; break;
            case GrandpaState.Tripped: mood = GrandpaMood.Lost; title = "Grandpa tripped"; hint = "Run while he gets up!"; break;
            case GrandpaState.Winded: mood = GrandpaMood.Lost; title = "Grandpa is out of breath"; hint = "Run while he catches his breath!"; break;
            default:
                bool furious = grandpa.Anger >= furiousAnger;
                mood = furious ? GrandpaMood.Rage : GrandpaMood.Chase;
                title = furious ? "Grandpa is furious!" : "Grandpa is chasing!";
                hint = furious ? "Better stay out of reach" : "Run for cover!";
                break;
        }
        card.Show(mood, title, hint, caught);
    }

    private static string Rescue(out long? caught)
    {
        caught = null;
        foreach (PlayerAvatar pig in PlayerRegistry.Players)
        {
            if (pig == null) continue;
            PigCapture capture = pig.GetComponent<PigCapture>();
            if (capture == null || !capture.InHands) continue;
            PigAppearance look = pig.GetComponentInChildren<PigAppearance>();
            if (look != null) caught = look.FaceCode;
            if (pig.IsLocal) return "That's you! Break free!";
            string name = pig.GetComponent<NetworkPlayer>()?.ParticipantName;
            return string.IsNullOrWhiteSpace(name) ? "A pig is in trouble, go help!" : name + " is in trouble, go help!";
        }
        return "A pig is in trouble, go help!";
    }

    private void ShowQuota(bool shown)
    {
        ScreenView.Show(quotaRoot, shown);
        bool open = shown && round.QuotaMet;
        ScreenView.Show(burrowRoot, open);
        if (!shown) return;
        GameLanguage.Set(quotaTitle, open ? "Quota met!" : "Eaten together");
        int eaten = Whole(round.Eaten);
        int quota = Whole(round.Quota);
        if (shownEaten != eaten)
        {
            shownEaten = eaten;
            HudView.Write(quotaCount, eaten.ToString());
        }
        if (shownQuota != quota)
        {
            shownQuota = quota;
            HudView.Write(quotaTotal, "/ " + quota);
        }
        HudView.Fill(quotaFill, round.Quota > 0f ? round.Eaten / round.Quota : 0f);
        if (quotaFillImage != null) quotaFillImage.color = open ? metColor : fillingColor;
        if (!open) return;
        GameLanguage.Set(burrowHint, round.Leaving
            ? "Leaving in " + Mathf.CeilToInt(round.LeavingRemaining)
            : "At the burrow: " + round.AtBurrow + " of " + round.Living);
    }

    private void ShowHiding(bool running)
    {
        bool hidden = false;
        if (running)
            foreach (PlayerAvatar pig in PlayerRegistry.Players)
                if (pig != null && pig.IsLocal) { hidden = HidingSpot.Hiding(pig) != null; break; }
        ScreenView.Show(hiddenRoot, hidden);
    }

    private void ShowResults(bool shown)
    {
        ResultsShown = shown;
        ScreenView.Show(resultsRoot, shown);
        if (!shown) return;
        bool won = round.Succeeded;
        bool alone = round.EaterCount <= 1;
        string title, reason;
        switch (round.End)
        {
            case HouseRoundEnd.Escaped:
                title = "Level complete!";
                reason = alone ? "The pig got out through the burrow." : "The pigs got out through the burrow.";
                break;
            case HouseRoundEnd.TimeUp:
                title = round.QuotaMet ? "Full, but didn't escape" : "Quota missed";
                reason = round.QuotaMet ? "Time ran out before everyone got out through the burrow." : "Time is up.";
                break;
            default:
                title = alone ? "Grandpa caught you" : "Grandpa caught everyone";
                reason = "Not a single pig is left free.";
                break;
        }
        GameLanguage.Set(resultsLevel, "LEVEL " + round.Level);
        GameLanguage.Set(resultsTitle, title);
        if (resultsTitle != null) resultsTitle.color = won ? winColor : loseColor;
        reason += "\n" + "Team score: " + round.Score + " (" + Mathf.RoundToInt(round.ScoreShare * 100f) + "%)";
        if (round.Dead > 0) reason += "\n" + "Dead: " + round.Dead + " (−" + Mathf.RoundToInt(round.Dead * HouseRound.DeathPenaltyShare * 100f) + "%)";
        GameLanguage.Set(resultsReason, reason);
        if (reasonBox != null && resultsReason.text != fittedReason)
        {
            fittedReason = resultsReason.text;
            HudView.FitLines(resultsReason, reasonBox, reasonLine);
        }
        GameLanguage.Set(resultsEaten, "Eaten");
        HudView.Write(resultsEatenCount, Whole(round.Eaten).ToString());
        HudView.Write(resultsEatenQuota, "/ " + Whole(round.Quota));
        HudView.Fill(resultsFill, round.Quota > 0f ? round.Eaten / round.Quota : 0f);
        if (resultsFillImage != null) resultsFillImage.color = round.QuotaMet ? winColor : loseColor;
        GameLanguage.Set(resultsHeader, "WHO ATE HOW MUCH");

        Rank();
        float best = ranking.Count > 0 ? ranking[0].Eaten : 0f;
        for (int i = 0; i < rows.Length; i++)
        {
            GrandpaResultsRow row = rows[i];
            if (row == null) continue;
            bool used = i < ranking.Count;
            ScreenView.Show(row.root, used);
            if (!used) continue;
            HouseEater eater = ranking[i];
            HudView.Write(row.rank, (i + 1).ToString());
            HudView.Write(row.name, string.IsNullOrEmpty(eater.Name) ? "?" : eater.Name);
            HudView.Write(row.eaten, Whole(eater.Eaten) + " (+" + eater.Points + ")");
            HudView.Fill(row.bar, best > 0f ? eater.Eaten / best : 0f);
            bool top = i == 0 && ranking.Count > 1 && eater.Eaten > 0f;
            var award = (PigTitle)eater.Title;
            ScreenView.Show(row.badge, top || award != PigTitle.None);
            if (award != PigTitle.None) ShowTitle(row.badgeText, award);
            else if (top) ShowTitle(row.badgeText, GameLanguage.Text("Top eater").ToUpperInvariant());
            ShowPlace(row, i, ranking.Count > 1);
            ShowPhoto(row, eater);
        }
        FitPhotos();
        int left = Mathf.CeilToInt(round.ResultsRemaining);
        GameLanguage.Set(resultsCountdown, "Back to the lobby in " + left);
    }

    private static void ShowTitle(TMP_Text label, PigTitle title) =>
        ShowTitle(label, "<b>" + GameLanguage.Text(PigTitles.Name(title)).ToUpperInvariant() + "</b>\n<size=" + ReasonSize + "%><cspace=0>" +
            GameLanguage.Text(PigTitles.Reason(title)) + "</cspace></size>");

    private static void ShowTitle(TMP_Text label, string text)
    {
        if (label == null) return;
        if (!label.richText || !label.enableAutoSizing || (label.fontStyle & FontStyles.UpperCase) != 0)
        {
            float size = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
            label.richText = true;
            label.fontStyle &= ~FontStyles.UpperCase;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = TitleSmallest;
        }
        HudView.Write(label, text);
    }

    private void ShowPlace(GrandpaResultsRow row, int index, bool ranked)
    {
        foreach (GameObject part in row.first) ScreenView.Show(part, ranked && index == 0);
        if (row.place == null) return;
        Sprite magnet = ranked && index >= 1 && index - 1 < placeMagnets.Length ? placeMagnets[index - 1] : null;
        if (magnet != null && row.place.sprite != magnet) row.place.sprite = magnet;
        ScreenView.Show(row.place.gameObject, magnet != null);
    }

    private void ShowPhoto(GrandpaResultsRow row, HouseEater eater)
    {
        PlayerAvatar pig = Pig(eater.Id);
        PigFate fate = round.Fate(pig);
        bool caught = fate == PigFate.Dead || fate == PigFate.Captive;
        bool escaped = fate == PigFate.Escaped;
        if (row.face != null) row.face.Show(Appearance(pig, eater.Id));
        Texture picture = caught ? caughtPhoto : escaped ? escapedPhoto : insidePhoto;
        if (row.photo != null && row.photo.texture != picture) row.photo.texture = picture;
        bool stamped = caught || escaped;
        ScreenView.Show(row.stamp, stamped);
        if (!stamped) return;
        GameLanguage.Set(row.stampText, fate == PigFate.Dead ? "Dead" : fate == PigFate.Captive ? "Caught" : "Escaped");
        Color ink = caught ? caughtInk : escapedInk;
        foreach (Graphic part in row.stampInk)
            if (part != null && part.color != ink) part.color = ink;
    }

    private PlayerAvatar Pig(string id)
    {
        foreach (PlayerAvatar pig in PlayerRegistry.Players)
        {
            if (pig == null || pig.gameObject.scene != gameObject.scene) continue;
            NetworkPlayer network = pig.GetComponent<NetworkPlayer>();
            bool named = network != null && !string.IsNullOrEmpty(network.ParticipantId);
            if (named ? network.ParticipantId == id : pig.IsLocal) return pig;
        }
        return null;
    }

    private static long Appearance(PlayerAvatar pig, string id)
    {
        PigAppearance look = pig != null ? pig.GetComponentInChildren<PigAppearance>() : null;
        if (look != null) return look.FaceCode;
        NetworkLobby lobby = NetworkLobby.Instance;
        if (lobby != null && lobby.Snapshot != null)
            foreach (ParticipantSnapshot player in lobby.Snapshot.players)
                if (player != null && player.id == id) return player.appearance;
        return 0L;
    }

    private void FitPhotos()
    {
        if (resultsPhotos == null) return;
        float needed = LayoutUtility.GetPreferredWidth(resultsPhotos);
        float scale = needed > resultsPhotosRoom ? resultsPhotosRoom / needed : 1f;
        if (!Mathf.Approximately(resultsPhotos.localScale.x, scale)) resultsPhotos.localScale = new Vector3(scale, scale, 1f);
    }

    private void Rank()
    {
        ranking.Clear();
        for (int i = 0; i < round.EaterCount; i++) ranking.Add(round.Eater(i));
        ranking.Sort((a, b) => a.Eaten != b.Eaten ? b.Eaten.CompareTo(a.Eaten) : string.CompareOrdinal(a.Name, b.Name));
    }

    private static int Whole(float value) => Mathf.FloorToInt(value + WholeTolerance);
}
