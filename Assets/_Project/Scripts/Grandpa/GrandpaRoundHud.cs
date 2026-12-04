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
}

[DisallowMultipleComponent, DefaultExecutionOrder(1305)]
public sealed class GrandpaRoundHud : MonoBehaviour
{
    private const float LookupSeconds = 0.5f;
    private const float WholeTolerance = 0.01f;

    [Header("Grandpa")]
    [SerializeField] private GameObject grandpaRoot;
    [SerializeField] private TMP_Text grandpaState;
    [SerializeField] private Color dozeColor = new Color(0.62f, 0.78f, 1f);
    [SerializeField] private Color wanderColor = Color.white;
    [SerializeField] private Color alertColor = new Color(1f, 0.9f, 0.35f);
    [SerializeField] private Color searchColor = new Color(1f, 0.65f, 0.3f);
    [SerializeField] private Color dangerColor = new Color(1f, 0.42f, 0.38f);
    [SerializeField] private Color reliefColor = new Color(0.55f, 1f, 0.6f);

    [Header("Quota")]
    [SerializeField] private GameObject quotaRoot;
    [SerializeField] private TMP_Text quotaTitle;
    [SerializeField] private TMP_Text quotaCount;
    [SerializeField] private RectTransform quotaFill;
    [SerializeField] private Image quotaFillImage;
    [SerializeField] private GameObject burrowRoot;
    [SerializeField] private TMP_Text burrowHint;
    [SerializeField] private Color quotaTextColor = new Color(0.78f, 0.85f, 0.9f);
    [SerializeField] private Color fillingColor = new Color(1f, 0.86f, 0.3f);
    [SerializeField] private Color metColor = new Color(0.36f, 0.86f, 0.46f);

    [Header("Results")]
    [SerializeField] private GameObject resultsRoot;
    [SerializeField] private TMP_Text resultsLevel;
    [SerializeField] private TMP_Text resultsTitle;
    [SerializeField] private TMP_Text resultsReason;
    [SerializeField] private TMP_Text resultsEaten;
    [SerializeField] private RectTransform resultsFill;
    [SerializeField] private Image resultsFillImage;
    [SerializeField] private TMP_Text resultsHeader;
    [SerializeField] private GrandpaResultsRow[] rows = new GrandpaResultsRow[0];
    [SerializeField] private TMP_Text resultsCountdown;
    [SerializeField] private Color winColor = new Color(0.36f, 0.86f, 0.46f);
    [SerializeField] private Color loseColor = new Color(1f, 0.36f, 0.3f);

    private readonly List<HouseEater> ranking = new List<HouseEater>();
    private HouseRound round;
    private NetworkGrandpa grandpa;
    private float nextLookup;

    private void Awake()
    {
        Show(grandpaRoot, false);
        Show(quotaRoot, false);
        Show(burrowRoot, false);
        Show(resultsRoot, false);
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime >= nextLookup)
        {
            nextLookup = Time.unscaledTime + LookupSeconds;
            if (round == null) round = HouseRound.ForScene(gameObject.scene);
            if (grandpa == null)
                foreach (NetworkGrandpa candidate in FindObjectsByType<NetworkGrandpa>())
                    if (candidate.gameObject.scene == gameObject.scene) { grandpa = candidate; break; }
        }
        NetworkLobby lobby = NetworkLobby.Instance;
        bool visible = round != null && (lobby == null || !lobby.MenuVisible && lobby.Results == null);
        bool russian = GameLanguage.Code == "ru";
        ShowGrandpa(visible && round.Running && grandpa != null, russian);
        ShowQuota(visible && round.Running, russian);
        ShowResults(visible && round.Ended, russian);
    }

    private void ShowGrandpa(bool shown, bool russian)
    {
        Show(grandpaRoot, shown);
        if (!shown) return;
        string text;
        Color colour;
        switch (grandpa.State)
        {
            case GrandpaState.Waiting:
            case GrandpaState.Doze: text = russian ? "ДЕД ДРЕМЛЕТ" : "GRANDPA DOZES"; colour = dozeColor; break;
            case GrandpaState.Patrol: text = russian ? "ДЕД БРОДИТ ПО ДОМУ" : "GRANDPA WANDERS"; colour = wanderColor; break;
            case GrandpaState.Listen:
            case GrandpaState.CheckNoise:
            case GrandpaState.Inspect: text = russian ? "ДЕД НАСТОРОЖИЛСЯ" : "GRANDPA IS ALERT"; colour = alertColor; break;
            case GrandpaState.Investigate:
            case GrandpaState.Search:
            case GrandpaState.CheckHide:
            case GrandpaState.GiveUp: text = russian ? "ДЕД ИЩЕТ" : "GRANDPA SEARCHES"; colour = searchColor; break;
            case GrandpaState.Carry:
            case GrandpaState.Release: text = russian ? "ДЕД НЕСЁТ СВИНЬЮ" : "GRANDPA CARRIES A PIG"; colour = dangerColor; break;
            case GrandpaState.Gloat: text = russian ? "ДЕД ЛЮБУЕТСЯ ДОБЫЧЕЙ" : "GRANDPA ADMIRES HIS CATCH"; colour = searchColor; break;
            case GrandpaState.Fumble: text = russian ? "ДЕД УПУСТИЛ СВИНЬЮ" : "GRANDPA DROPPED THE PIG"; colour = reliefColor; break;
            case GrandpaState.Sneeze: text = russian ? "ДЕД ЧИХАЕТ" : "GRANDPA SNEEZES"; colour = reliefColor; break;
            default: text = russian ? "ДЕД ГОНИТСЯ!" : "GRANDPA CHASES!"; colour = dangerColor; break;
        }
        Write(grandpaState, text);
        if (grandpaState != null) grandpaState.color = colour;
    }

    private void ShowQuota(bool shown, bool russian)
    {
        Show(quotaRoot, shown);
        bool open = shown && round.QuotaMet;
        Show(burrowRoot, open);
        if (!shown) return;
        Write(quotaTitle, open ? russian ? "НОРМА НАБРАНА" : "QUOTA MET" : russian ? "НОРМА" : "QUOTA");
        if (quotaTitle != null) quotaTitle.color = open ? metColor : quotaTextColor;
        Write(quotaCount, Whole(round.Eaten) + " / " + Whole(round.Quota));
        Fill(quotaFill, round.Quota > 0f ? round.Eaten / round.Quota : 0f);
        if (quotaFillImage != null) quotaFillImage.color = open ? metColor : fillingColor;
        if (!open) return;
        string hint = round.Leaving
            ? (russian ? "УХОДИМ ЧЕРЕЗ " : "LEAVING IN ") + Mathf.CeilToInt(round.LeavingRemaining)
            : russian ? "ВСЕ К НОРЕ  ·  У НОРЫ " + round.AtBurrow + " ИЗ " + round.Living
                : "ALL TO THE BURROW  ·  " + round.AtBurrow + " OF " + round.Living + " THERE";
        Write(burrowHint, hint);
        if (burrowHint != null) burrowHint.color = round.Leaving ? fillingColor : metColor;
    }

    private void ShowResults(bool shown, bool russian)
    {
        Show(resultsRoot, shown);
        if (!shown) return;
        bool won = round.Succeeded;
        bool alone = round.EaterCount <= 1;
        string title, reason;
        switch (round.End)
        {
            case HouseRoundEnd.Escaped:
                title = russian ? "УРОВЕНЬ ПРОЙДЕН" : "LEVEL COMPLETE";
                reason = alone ? russian ? "Свинья ушла через нору." : "The pig got out through the burrow."
                    : russian ? "Свиньи ушли через нору." : "The pigs got out through the burrow.";
                break;
            case HouseRoundEnd.TimeUp:
                title = won ? russian ? "УРОВЕНЬ ПРОЙДЕН" : "LEVEL COMPLETE" : russian ? "НОРМА НЕ НАБРАНА" : "QUOTA MISSED";
                reason = won ? russian ? "Время вышло, но норма набрана." : "Time is up, but the quota is met."
                    : russian ? "Время вышло." : "Time is up.";
                break;
            default:
                title = alone ? russian ? "ДЕД ТЕБЯ ПОЙМАЛ" : "GRANDPA CAUGHT YOU" : russian ? "ДЕД ПОЙМАЛ ВСЕХ" : "GRANDPA CAUGHT EVERYONE";
                reason = russian ? "На свободе не осталось ни одной свиньи." : "Not a single pig is left free.";
                break;
        }
        Write(resultsLevel, (russian ? "УРОВЕНЬ " : "LEVEL ") + round.Level);
        Write(resultsTitle, title);
        if (resultsTitle != null) resultsTitle.color = won ? winColor : loseColor;
        Write(resultsReason, reason);
        Write(resultsEaten, russian ? "Съедено " + Whole(round.Eaten) + " из " + Whole(round.Quota)
            : "Eaten " + Whole(round.Eaten) + " of " + Whole(round.Quota));
        Fill(resultsFill, round.Quota > 0f ? round.Eaten / round.Quota : 0f);
        if (resultsFillImage != null) resultsFillImage.color = round.QuotaMet ? winColor : loseColor;
        Write(resultsHeader, russian ? "КТО СКОЛЬКО СЪЕЛ" : "WHO ATE HOW MUCH");

        Rank();
        float best = ranking.Count > 0 ? ranking[0].Eaten : 0f;
        for (int i = 0; i < rows.Length; i++)
        {
            GrandpaResultsRow row = rows[i];
            if (row == null) continue;
            bool used = i < ranking.Count;
            Show(row.root, used);
            if (!used) continue;
            HouseEater eater = ranking[i];
            Write(row.rank, (i + 1).ToString());
            Write(row.name, string.IsNullOrEmpty(eater.Name) ? "?" : eater.Name);
            Write(row.eaten, Whole(eater.Eaten).ToString());
            Fill(row.bar, best > 0f ? eater.Eaten / best : 0f);
            bool top = i == 0 && ranking.Count > 1 && eater.Eaten > 0f;
            Show(row.badge, top);
            if (top) Write(row.badgeText, russian ? "ГЛАВНЫЙ ОБЖОРА" : "TOP EATER");
        }
        int left = Mathf.CeilToInt(round.ResultsRemaining);
        Write(resultsCountdown, russian ? "Возвращаемся в лобби через " + left : "Back to the lobby in " + left);
    }

    private void Rank()
    {
        ranking.Clear();
        for (int i = 0; i < round.EaterCount; i++) ranking.Add(round.Eater(i));
        ranking.Sort((a, b) => a.Eaten != b.Eaten ? b.Eaten.CompareTo(a.Eaten) : string.CompareOrdinal(a.Name, b.Name));
    }

    private static int Whole(float value) => Mathf.FloorToInt(value + WholeTolerance);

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
