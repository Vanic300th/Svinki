using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent, DefaultExecutionOrder(1310)]
public sealed class CaptureHud : MonoBehaviour
{
    private const float ResendSeconds = 0.6f;
    private const float FlashSeconds = 0.25f;
    private const float DeathNoticeSeconds = 8f;
    private const float ZoneEdge = 0.12f;
    private const float ZoneJump = 0.3f;
    private const int PercentSteps = 20;

    [Header("Captive")]
    [SerializeField] private GameObject heldRoot;
    [SerializeField] private TMP_Text heldTitle;
    [SerializeField] private TMP_Text heldTimer;
    [SerializeField] private TMP_Text heldHint;
    [SerializeField] private GameObject rescueRoot;
    [SerializeField] private RectTransform rescueFill;
    [SerializeField] private Color firstTimerColor = new Color(1f, 0.86f, 0.3f);
    [SerializeField] private Color secondTimerColor = new Color(1f, 0.36f, 0.3f);

    [Header("Breaking free")]
    [SerializeField] private GameObject gameRoot;
    [SerializeField] private TMP_Text gameTitle;
    [SerializeField] private TMP_Text gameCount;
    [SerializeField] private Image gameFrame;
    [SerializeField] private GameObject arrowRoot;
    [SerializeField] private RectTransform arrowZone;
    [SerializeField] private RectTransform arrowMarker;
    [SerializeField] private GameObject mashRoot;
    [SerializeField] private RectTransform mashFill;
    [SerializeField] private GameObject rockRoot;
    [SerializeField] private RectTransform rockMarker;
    [SerializeField] private Image rockLeft;
    [SerializeField] private Image rockRight;
    [SerializeField] private Color frameColor = new Color(0.025f, 0.045f, 0.06f, 0.94f);
    [SerializeField] private Color hitColor = new Color(0.16f, 0.5f, 0.24f, 0.96f);
    [SerializeField] private Color missColor = new Color(0.6f, 0.14f, 0.12f, 0.96f);
    [SerializeField] private Color sideIdleColor = new Color(0.2f, 0.26f, 0.3f, 1f);
    [SerializeField] private Color sideDueColor = new Color(1f, 0.86f, 0.3f, 1f);

    [Header("Pepper")]
    [SerializeField] private GameObject pepperRoot;
    [SerializeField] private TMP_Text pepperHint;

    private GrandpaTuning tuning;
    private PlayerAvatar local;
    private NetworkGrandpa grandpa;
    private HouseRound round;
    private float nextLookup;
    private EscapeGame game;
    private byte gameRound;
    private float gameStarted, zoneCentre, fill, reportedAt, flashUntil, diedAt = -1f;
    private int streak, lastBeat;
    private bool won, flashHit;

    private void Awake()
    {
        tuning = GrandpaTuning.Current;
        Show(heldRoot, false);
        Show(gameRoot, false);
        Show(pepperRoot, false);
    }

    private void LateUpdate()
    {
        NetworkLobby lobby = NetworkLobby.Instance;
        if (Time.unscaledTime >= nextLookup)
        {
            nextLookup = Time.unscaledTime + 0.5f;
            if (local == null || !local.IsLocal || local.gameObject.scene != gameObject.scene) local = FindLocal();
            if (round == null) round = HouseRound.ForScene(gameObject.scene);
            if (grandpa == null)
                foreach (NetworkGrandpa candidate in FindObjectsByType<NetworkGrandpa>())
                    if (candidate.gameObject.scene == gameObject.scene) { grandpa = candidate; break; }
        }
        bool russian = GameLanguage.Code == "ru";
        bool over = round != null && round.Ended;
        bool visible = local != null && !over && (lobby == null || !lobby.MenuVisible && lobby.Results == null);
        PigCapture capture = visible ? local.GetComponent<PigCapture>() : null;

        bool pepper = capture != null && capture.HasPepper && local.IsAlive;
        Show(pepperRoot, pepper);
        if (pepper)
            Write(pepperHint, capture.InHands
                ? russian ? "E — перец деду в нос!" : "E — pepper in Grandpa's face!"
                : russian ? "ПЕРЕЦ В КАРМАНЕ" : "PEPPER IN POCKET");

        ShowHeld(capture, russian);
        bool input = lobby == null || lobby.InputAllowed;
        TickGame(capture, russian, input && !PlayerChat.BlocksInput && !EmoteWheel.BlocksInput);
    }

    private PlayerAvatar FindLocal()
    {
        foreach (PlayerAvatar player in PlayerRegistry.Players)
            if (player != null && player.IsLocal && player.gameObject.scene == gameObject.scene) return player;
        return null;
    }

    private void ShowHeld(PigCapture capture, bool russian)
    {
        bool executed = capture != null && capture.IsExecuted;
        if (!executed) diedAt = -1f;
        else if (diedAt < 0f) diedAt = Time.time;
        bool show = capture != null && (capture.IsCaptive || executed && Time.time - diedAt < DeathNoticeSeconds);
        Show(heldRoot, show);
        if (!show) return;
        if (executed)
        {
            Write(heldTitle, russian ? "ДЕД ТЕБЯ ПРИГОТОВИЛ" : "GRANDPA COOKED YOU");
            Write(heldTimer, "");
            Write(heldHint, russian ? "До конца уровня ты призрак." : "You are a ghost until the level ends.");
            Show(rescueRoot, false);
            return;
        }
        Write(heldTitle, capture.Place != null ? capture.Place.HeldTitle(russian) : russian ? "ТЫ В ПЛЕНУ" : "YOU ARE CAUGHT");
        int left = Mathf.CeilToInt(capture.Remaining);
        Write(heldTimer, left / 60 + ":" + (left % 60).ToString("00"));
        bool last = capture.Stage == CaptureStage.Second;
        if (heldTimer != null) heldTimer.color = last ? secondTimerColor : firstTimerColor;
        string hint;
        if (capture.BeingRescued) hint = russian ? "Тебя спасают!" : "You are being rescued!";
        else if (capture.Game != EscapeGame.None) hint = russian ? "Ты один: вырывайся сам!" : "You are alone: break free yourself!";
        else if (last) hint = russian ? "Последний отсчёт. Не спасут — ты погибнешь." : "Last countdown. No rescue means you die.";
        else hint = russian ? "Друзья могут тебя спасти. Потом начнётся последний отсчёт." : "Friends can free you. Then the last countdown begins.";
        Write(heldHint, hint);
        Show(rescueRoot, capture.BeingRescued);
        if (capture.BeingRescued) Fill(rescueFill, capture.RescueShare);
    }

    private void TickGame(PigCapture capture, bool russian, bool input)
    {
        EscapeGame current = capture != null && !capture.IsExecuted ? capture.Game : EscapeGame.None;
        Show(gameRoot, current != EscapeGame.None);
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
            Show(arrowRoot, game == EscapeGame.Arrow);
            Show(mashRoot, game == EscapeGame.Mash);
            Show(rockRoot, game == EscapeGame.Rock);
        }
        Keyboard keys = input ? Keyboard.current : null;
        float elapsed = Time.time - gameStarted;
        switch (game)
        {
            case EscapeGame.Arrow: TickArrow(capture, keys, elapsed, russian); break;
            case EscapeGame.Mash: TickMash(capture, keys, russian); break;
            case EscapeGame.Rock: TickRock(capture, keys, elapsed, russian); break;
        }
        if (gameFrame != null)
            gameFrame.color = Time.time < flashUntil ? flashHit ? hitColor : missColor : frameColor;
        if (won && Time.time - reportedAt >= ResendSeconds) Report(capture, true);
    }

    private void TickArrow(PigCapture capture, Keyboard keys, float elapsed, bool russian)
    {
        float anger = grandpa != null ? Mathf.Clamp01(grandpa.Anger / 100f) : 0f;
        float width = Mathf.Lerp(tuning.arrowZoneShare, tuning.angryArrowZoneShare, anger);
        float marker = Mathf.PingPong(elapsed / Mathf.Max(0.05f, tuning.arrowSweepSeconds), 1f);
        if (!won && keys != null && keys.spaceKey.wasPressedThisFrame)
        {
            if (Mathf.Abs(marker - zoneCentre) <= width * 0.5f)
            {
                streak++;
                Flash(true);
                float next = Random.Range(ZoneEdge, 1f - ZoneEdge);
                if (Mathf.Abs(next - marker) < ZoneJump) next = marker < 0.5f ? Mathf.Min(1f - ZoneEdge, marker + ZoneJump) : Mathf.Max(ZoneEdge, marker - ZoneJump);
                zoneCentre = next;
                if (streak >= tuning.arrowHitsNeeded) Win(capture);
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
        Write(gameTitle, russian ? "ВЫРЫВАЙСЯ! ПРОБЕЛ, когда стрелка в зоне" : "BREAK FREE! SPACE when the marker is in the zone");
        Write(gameCount, Mathf.Min(streak, tuning.arrowHitsNeeded) + " / " + tuning.arrowHitsNeeded);
    }

    private void TickMash(PigCapture capture, Keyboard keys, bool russian)
    {
        if (!won)
        {
            fill = Mathf.Max(0f, fill - tuning.mashDrainPerSecond * Time.deltaTime);
            if (keys != null && keys.spaceKey.wasPressedThisFrame) fill += tuning.mashFillPerPress;
            if (fill >= 1f) Win(capture);
        }
        Fill(mashFill, fill);
        Write(gameTitle, russian ? "ВЫРЫВАЙСЯ! Быстро жми ПРОБЕЛ" : "BREAK FREE! Mash SPACE");
        Write(gameCount, Mathf.RoundToInt(Mathf.Clamp01(fill) * PercentSteps) * (100 / PercentSteps) + "%");
    }

    private void TickRock(PigCapture capture, Keyboard keys, float elapsed, bool russian)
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
                    Flash(true);
                    if (streak >= tuning.rockBeatsNeeded) Win(capture);
                }
                else
                {
                    lastBeat = nearest;
                    Miss(capture);
                }
            }
        }
        float swing = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * elapsed / beat);
        if (rockMarker != null)
        {
            rockMarker.anchorMin = rockMarker.anchorMax = new Vector2(swing, 0.5f);
            rockMarker.anchoredPosition = Vector2.zero;
        }
        bool due = Mathf.Abs(elapsed - nearest * beat) <= half && nearest >= 1;
        if (rockLeft != null) rockLeft.color = due && nearest % 2 == 0 ? sideDueColor : sideIdleColor;
        if (rockRight != null) rockRight.color = due && nearest % 2 == 1 ? sideDueColor : sideIdleColor;
        Write(gameTitle, russian ? "ВЫРЫВАЙСЯ! Жми A и D в такт качанию" : "BREAK FREE! Press A and D in time with the swing");
        Write(gameCount, Mathf.Min(streak, tuning.rockBeatsNeeded) + " / " + tuning.rockBeatsNeeded);
    }

    private void Win(PigCapture capture)
    {
        won = true;
        Flash(true);
        Report(capture, true);
    }

    private void Miss(PigCapture capture)
    {
        streak = 0;
        Flash(false);
        if (capture.IsCaptive) Report(capture, false);
    }

    private void Report(PigCapture capture, bool success)
    {
        if (success) reportedAt = Time.time;
        var player = capture.GetComponent<NetworkPlayer>();
        if (player != null) player.RequestEscape(gameRound, success);
        else HouseExecutions.ForScene(capture.gameObject.scene)?.Escape(capture.GetComponent<PlayerAvatar>(), gameRound, success);
    }

    private void Flash(bool hit)
    {
        flashHit = hit;
        flashUntil = Time.time + FlashSeconds;
    }

    private static void Fill(RectTransform bar, float share)
    {
        if (bar == null) return;
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(Mathf.Clamp01(share), 1f);
        bar.offsetMin = bar.offsetMax = Vector2.zero;
    }

    private static void Write(TMP_Text label, string text)
    {
        if (label != null && label.text != text) GameLanguage.SetLiteral(label, text);
    }

    private static void Show(GameObject target, bool visible)
    {
        if (target != null && target.activeSelf != visible) target.SetActive(visible);
    }
}
