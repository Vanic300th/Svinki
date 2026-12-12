using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent, DefaultExecutionOrder(1310)]
public sealed class CaptureHud : MonoBehaviour
{
    private const float ResendSeconds = 0.6f;
    private const float LookupSeconds = 0.5f;
    private const float DeathNoticeSeconds = 8f;
    private const float ZoneEdge = 0.12f;
    private const float ZoneJump = 0.3f;

    [Header("Captive")]
    [SerializeField] private GameObject heldRoot;
    [SerializeField] private TMP_Text heldTitle;
    [SerializeField] private TMP_Text heldHint;
    [SerializeField, Tooltip("The timer with its caption, hidden once Grandpa has cooked the pig.")] private GameObject timerRoot;
    [SerializeField] private TMP_Text heldTimer;
    [SerializeField, Tooltip("Which capture this is, such as 1 of 3.")] private TMP_Text captureCount;
    [SerializeField, Tooltip("Runs only during the last countdown.")] private Behaviour lastCountdown;
    [SerializeField] private GameObject rescueRoot;
    [SerializeField] private RectTransform rescueFill;
    [SerializeField] private Color firstTimerColor = Color.white;
    [SerializeField] private Color secondTimerColor = new Color(1f, 0.48f, 0.48f);

    [Header("Breaking free")]
    [SerializeField] private GameObject gameRoot;
    [SerializeField, Tooltip("What to press in the current game.")] private TMP_Text gameHint;
    [SerializeField, Tooltip("Pops up above the panel for a moment after a hit, a miss or a win. Its parent is moved to the top of the panel each time.")] private TMP_Text flash;
    [SerializeField] private Color hitColor = new Color(0.49f, 1f, 0.69f);
    [SerializeField] private Color missColor = new Color(1f, 0.54f, 0.48f);
    [SerializeField] private GameObject arrowRoot;
    [SerializeField] private RectTransform arrowZone;
    [SerializeField] private RectTransform arrowMarker;
    [SerializeField, Tooltip("One pip for each hit in a row the arrow game needs.")] private HudBites arrowHits;
    [SerializeField] private GameObject mashRoot;
    [SerializeField] private RectTransform mashFill;
    [SerializeField] private GameObject rockRoot;
    [SerializeField, Tooltip("Turns from side to side with the swing.")] private RectTransform rockSwing;
    [SerializeField, Tooltip("Furthest turn of the swing to each side, in degrees.")] private float rockSwingDegrees = 16f;
    [SerializeField, Tooltip("Fills with the swings caught in a row.")] private RectTransform rockFill;
    [SerializeField] private Image rockLeft;
    [SerializeField] private Image rockRight;
    [SerializeField] private Color sideIdleColor = new Color(1f, 0.95f, 0.85f);
    [SerializeField] private Color sideDueColor = new Color(0.95f, 0.71f, 0.19f);
    [SerializeField, Tooltip("Keys drawn pressed while Space is held.")] private ProjectSvinHoverGroup[] spaceKeys = new ProjectSvinHoverGroup[0];
    [SerializeField, Tooltip("Key drawn pressed while A is held.")] private ProjectSvinHoverGroup leftKey;
    [SerializeField, Tooltip("Key drawn pressed while D is held.")] private ProjectSvinHoverGroup rightKey;

    [Header("Pepper")]
    [SerializeField, Tooltip("Shown while the pig carries pepper and Grandpa does not hold it.")] private GameObject pepperRoot;
    [SerializeField, Tooltip("Shown instead while Grandpa holds the pig, when the pepper can be thrown.")] private GameObject pepperThrowRoot;

    private readonly SceneSearch<NetworkGrandpa> grandpaSearch = new SceneSearch<NetworkGrandpa>(LookupSeconds);
    private GrandpaTuning tuning;
    private PlayerAvatar local;
    private NetworkGrandpa grandpa;
    private HouseRound round;
    private float nextLookup;
    private EscapeGame game;
    private byte gameRound;
    private float gameStarted, zoneCentre, fill, reportedAt, diedAt = -1f;
    private int streak, lastBeat;
    private bool won;

    public static bool Covering { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Covering = false;

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        ScreenView.Show(heldRoot, false);
        ScreenView.Show(gameRoot, false);
        ScreenView.Show(pepperRoot, false);
        ScreenView.Show(pepperThrowRoot, false);
        if (flash != null) ScreenView.Show(flash.gameObject, false);
    }

    private void OnDisable() => Covering = false;

    private void LateUpdate()
    {
        NetworkLobby lobby = NetworkLobby.Instance;
        if (Time.unscaledTime >= nextLookup)
        {
            nextLookup = Time.unscaledTime + LookupSeconds;
            if (local == null || !local.IsLocal || local.gameObject.scene != gameObject.scene) local = FindLocal();
            if (round == null) round = HouseRound.ForScene(gameObject.scene);
            grandpa = grandpaSearch.Find(gameObject.scene);
        }
        bool over = round != null && round.Ended;
        bool visible = local != null && !over && (lobby == null || !lobby.MenuVisible && lobby.Results == null);
        PigCapture capture = visible ? local.GetComponent<PigCapture>() : null;

        bool pepper = capture != null && capture.HasPepper && local.IsAlive;
        ScreenView.Show(pepperRoot, pepper && !capture.InHands);
        ScreenView.Show(pepperThrowRoot, pepper && capture.InHands);

        ShowHeld(capture);
        bool input = lobby == null || lobby.InputAllowed;
        TickGame(capture, input && !PlayerChat.BlocksInput && !EmoteWheel.BlocksInput);
    }

    private PlayerAvatar FindLocal()
    {
        foreach (PlayerAvatar player in PlayerRegistry.Players)
            if (player != null && player.IsLocal && player.gameObject.scene == gameObject.scene) return player;
        return null;
    }

    private void ShowHeld(PigCapture capture)
    {
        bool executed = capture != null && capture.IsExecuted;
        if (!executed) diedAt = -1f;
        else if (diedAt < 0f) diedAt = Time.time;
        bool show = capture != null && (capture.IsCaptive || executed && Time.time - diedAt < DeathNoticeSeconds);
        ScreenView.Show(heldRoot, show);
        Covering = show;
        if (!show) return;
        ScreenView.Show(timerRoot, !executed);
        if (executed)
        {
            GameLanguage.Set(heldTitle, "Grandpa cooked you");
            GameLanguage.Set(heldHint, "You are a ghost until the level ends.");
            ScreenView.Show(rescueRoot, false);
            return;
        }
        GameLanguage.Set(heldTitle, Title(capture.Place));
        int left = Mathf.CeilToInt(capture.Remaining);
        HudView.Write(heldTimer, left / 60 + ":" + (left % 60).ToString("00"));
        GameLanguage.Set(captureCount, "Capture " + capture.Placements + " of " + (tuning.executionSeconds.Length + 1));
        bool last = capture.Stage == CaptureStage.Second || capture.Game != EscapeGame.None;
        if (heldTimer != null) heldTimer.color = last ? secondTimerColor : firstTimerColor;
        if (lastCountdown != null && lastCountdown.enabled != last) lastCountdown.enabled = last;
        string hint;
        if (capture.BeingRescued) hint = "You are being rescued!";
        else if (capture.Game != EscapeGame.None) hint = "Everyone is caught: break free together! The timer is shared.";
        else hint = "Friends can free you. When the timer runs out, you die.";
        GameLanguage.Set(heldHint, hint);
        ScreenView.Show(rescueRoot, capture.BeingRescued);
        if (capture.BeingRescued) HudView.Fill(rescueFill, capture.RescueShare);
    }

    private static string Title(ExecutionPoint place)
    {
        if (place == null) return "You are caught";
        switch (place.Kind)
        {
            case ExecutionKind.Stove: return "You are in the oven";
            case ExecutionKind.Spit: return "You are on the spit";
            case ExecutionKind.Table: return "You are on the platter";
            default: return "You are on the rack";
        }
    }

    private static string Hint(EscapeGame game)
    {
        switch (game)
        {
            case EscapeGame.Arrow: return "Stop the arrow in the zone — Space";
            case EscapeGame.Mash: return "Mash Space as fast as you can";
            default: return "Rock it: A and D in turn";
        }
    }

    private void TickGame(PigCapture capture, bool input)
    {
        EscapeGame current = capture != null && !capture.IsExecuted ? capture.Game : EscapeGame.None;
        ScreenView.Show(gameRoot, current != EscapeGame.None);
        if (current == EscapeGame.None)
        {
            game = EscapeGame.None;
            return;
        }
        if (game != current || gameRound != capture.GameRound)
        {
            game = current;
            gameRound = capture.GameRound;
            gameStarted = Time.time;
            streak = 0;
            lastBeat = 0;
            fill = 0f;
            won = false;
            zoneCentre = Random.Range(ZoneEdge, 1f - ZoneEdge);
            ScreenView.Show(arrowRoot, game == EscapeGame.Arrow);
            ScreenView.Show(mashRoot, game == EscapeGame.Mash);
            ScreenView.Show(rockRoot, game == EscapeGame.Rock);
            GameLanguage.Set(gameHint, Hint(game));
        }
        Keyboard keys = input ? Keyboard.current : null;
        foreach (ProjectSvinHoverGroup key in spaceKeys) Hold(key, keys != null && keys.spaceKey.isPressed);
        Hold(leftKey, keys != null && keys.aKey.isPressed);
        Hold(rightKey, keys != null && keys.dKey.isPressed);
        float elapsed = Time.time - gameStarted;
        switch (game)
        {
            case EscapeGame.Arrow: TickArrow(capture, keys, elapsed); break;
            case EscapeGame.Mash: TickMash(capture, keys); break;
            case EscapeGame.Rock: TickRock(capture, keys, elapsed); break;
        }
        if (won && Time.time - reportedAt >= ResendSeconds) Report(capture, true);
    }

    private void TickArrow(PigCapture capture, Keyboard keys, float elapsed)
    {
        float anger = grandpa != null ? Mathf.Clamp01(grandpa.Anger / 100f) : 0f;
        float width = Mathf.Lerp(tuning.arrowZoneShare, tuning.angryArrowZoneShare, anger);
        float marker = Mathf.PingPong(elapsed / Mathf.Max(0.05f, tuning.arrowSweepSeconds), 1f);
        if (!won && keys != null && keys.spaceKey.wasPressedThisFrame)
        {
            if (Mathf.Abs(marker - zoneCentre) <= width * 0.5f)
            {
                streak++;
                float next = Random.Range(ZoneEdge, 1f - ZoneEdge);
                if (Mathf.Abs(next - marker) < ZoneJump) next = marker < 0.5f ? Mathf.Min(1f - ZoneEdge, marker + ZoneJump) : Mathf.Max(ZoneEdge, marker - ZoneJump);
                zoneCentre = next;
                if (streak >= ArrowHitsNeeded(capture)) Win(capture);
                else Flash("Got it!", true);
            }
            else Miss(capture);
        }
        if (arrowZone != null)
        {
            arrowZone.anchorMin = new Vector2(Mathf.Clamp01(zoneCentre - width * 0.5f), 0f);
            arrowZone.anchorMax = new Vector2(Mathf.Clamp01(zoneCentre + width * 0.5f), 1f);
            arrowZone.offsetMin = arrowZone.offsetMax = Vector2.zero;
        }
        if (arrowMarker != null)
        {
            arrowMarker.anchorMin = arrowMarker.anchorMax = new Vector2(marker, 0.5f);
            arrowMarker.anchoredPosition = Vector2.zero;
        }
        if (arrowHits != null)
        {
            // Пипсов в префабе фиксированное число: при большем числе попаданий показываем долю.
            int needed = ArrowHitsNeeded(capture), pips = Mathf.Min(needed, arrowHits.Capacity);
            int shown = needed <= pips ? Mathf.Min(streak, needed) : Mathf.FloorToInt(Mathf.Min(streak, needed) * pips / (float)needed);
            arrowHits.Show(shown, pips, 0f);
        }
    }

    private void TickMash(PigCapture capture, Keyboard keys)
    {
        if (!won)
        {
            fill = Mathf.Max(0f, fill - tuning.mashDrainPerSecond * Time.deltaTime);
            if (keys != null && keys.spaceKey.wasPressedThisFrame)
                fill += tuning.mashFillPerPress * Mathf.Max(0.2f, 1f - tuning.mashSlowdownPerCatch * capture.ExtraCatches);
            if (fill >= 1f) Win(capture);
        }
        HudView.Fill(mashFill, fill);
    }

    private void TickRock(PigCapture capture, Keyboard keys, float elapsed)
    {
        float beat = Mathf.Max(0.1f, tuning.rockBeatSeconds);
        float half = tuning.rockWindowShare * beat * 0.5f;
        int nearest = Mathf.RoundToInt(elapsed / beat);
        if (!won)
        {
            if (streak > 0 && elapsed > (lastBeat + 1) * beat + half) streak = 0;
            bool left = keys != null && keys.aKey.wasPressedThisFrame;
            bool right = keys != null && keys.dKey.wasPressedThisFrame;
            if (left || right)
            {
                bool rightSide = nearest % 2 == 1;
                if (nearest >= 1 && nearest != lastBeat && Mathf.Abs(elapsed - nearest * beat) <= half && left != right && right == rightSide)
                {
                    streak = lastBeat == nearest - 1 || streak == 0 ? streak + 1 : 1;
                    lastBeat = nearest;
                    if (streak >= RockBeatsNeeded(capture)) Win(capture);
                }
                else
                {
                    lastBeat = nearest;
                    Miss(capture);
                }
            }
        }
        float swing = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * elapsed / beat);
        if (rockSwing != null) rockSwing.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(rockSwingDegrees, -rockSwingDegrees, swing));
        bool due = Mathf.Abs(elapsed - nearest * beat) <= half && nearest >= 1;
        if (rockLeft != null) rockLeft.color = due && nearest % 2 == 0 ? sideDueColor : sideIdleColor;
        if (rockRight != null) rockRight.color = due && nearest % 2 == 1 ? sideDueColor : sideIdleColor;
        HudView.Fill(rockFill, Mathf.Min(streak, RockBeatsNeeded(capture)) / (float)RockBeatsNeeded(capture));
    }

    // Чем чаще дед ловит свинку, тем больше точных попаданий нужно, чтобы вырваться.
    private int ArrowHitsNeeded(PigCapture capture) => tuning.arrowHitsNeeded + tuning.arrowHitsPerCatch * capture.ExtraCatches;
    private int RockBeatsNeeded(PigCapture capture) => tuning.rockBeatsNeeded + tuning.rockBeatsPerCatch * capture.ExtraCatches;

    private void Win(PigCapture capture)
    {
        won = true;
        Flash("Free!", true);
        Report(capture, true);
    }

    private void Miss(PigCapture capture)
    {
        streak = 0;
        Flash("Miss!", false);
        if (capture.IsCaptive) Report(capture, false);
    }

    private void Report(PigCapture capture, bool success)
    {
        if (success) reportedAt = Time.time;
        var player = capture.GetComponent<NetworkPlayer>();
        if (player != null) player.RequestEscape(gameRound, success);
        else HouseExecutions.ForScene(capture.gameObject.scene)?.Escape(capture.GetComponent<PlayerAvatar>(), gameRound, success);
    }

    private void Flash(string text, bool good)
    {
        if (flash == null) return;
        if (gameRoot != null && flash.transform.parent != null)
        {
            var panel = (RectTransform)gameRoot.transform;
            Rect box = panel.rect;
            flash.transform.parent.position = panel.TransformPoint(new Vector3(box.center.x, box.yMax, 0f));
        }
        GameLanguage.Set(flash, text);
        flash.color = good ? hitColor : missColor;
        flash.gameObject.SetActive(false);
        flash.gameObject.SetActive(true);
    }

    private static void Hold(ProjectSvinHoverGroup key, bool down)
    {
        if (key != null) key.Hold(down);
    }
}
