using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FishNet.Object.Synchronizing;
using TMPro;
using UnityEngine;

[Serializable] public struct LobbyScoreState { public string Player; public int Last, Best, Streak; }
public abstract class LobbyScore : LobbyInteractable
{
    [SerializeField] protected TMP_Text scoreLabel;
    protected readonly SyncVar<LobbyScoreState> score = new SyncVar<LobbyScoreState>();
    private readonly SyncDictionary<string, int> totals = new SyncDictionary<string, int>();
    private readonly SyncVar<string> leader = new SyncVar<string>();
    private readonly Dictionary<string, int> offlineTotals = new Dictionary<string, int>();
    private LobbyScoreState offlineScore;
    private string offlineLeader;
    private TextMeshPro table;
    private string shownTable, shownSign;
    public LobbyScoreState Score => Offline ? offlineScore : score.Value;
    private static bool Offline => NetworkLobby.Instance?.Offline == true;
    protected abstract string Title { get; }
    protected abstract Vector3 TableOffset { get; }

    protected void Record(string id, string player, int points)
    {
        if (!Authority || string.IsNullOrEmpty(player) || string.IsNullOrEmpty(id)) return;
        var previous = Score;
        var next = new LobbyScoreState { Player = player, Last = points, Best = Mathf.Max(previous.Best, points), Streak = previous.Player == player ? previous.Streak + 1 : 1 };
        if (Offline)
        {
            offlineScore = next;
            offlineTotals[id] = Total(id) + points;
            offlineLeader = id;
            return;
        }
        score.Value = next;
        totals[id] = Total(id) + points;
        leader.Value = id;
    }

    private int Total(string id) => Offline ? offlineTotals.TryGetValue(id, out int value) ? value : 0 : totals.TryGetValue(id, out int synced) ? synced : 0;

    private void Start()
    {
        if (scoreLabel != null) scoreLabel.richText = true;
        var holder = new GameObject("Score table");
        holder.transform.SetParent(transform, false);
        Vector3 place = transform.TransformPoint(TableOffset);
        Vector3 facing = transform.forward;
        if (gameObject.scene.GetPhysicsScene().Raycast(place - facing, facing, out var hit, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !hit.collider.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<PlayerAvatar>() == null)
            place = hit.point - facing * .02f;
        holder.transform.SetPositionAndRotation(place, transform.rotation);
        table = holder.AddComponent<TextMeshPro>();
        if (scoreLabel != null)
        {
            table.font = scoreLabel.font;
            table.fontSharedMaterial = scoreLabel.fontSharedMaterial;
            table.color = scoreLabel.color;
        }
        table.rectTransform.sizeDelta = new Vector2(1.7f, 2.2f);
        table.fontSize = 1f;
        table.alignment = TextAlignmentOptions.Top;
        table.textWrappingMode = TextWrappingModes.NoWrap;
        table.overflowMode = TextOverflowModes.Truncate;
        table.richText = true;
    }

    public override void LobbyTick(float delta)
    {
        bool russian = GameLanguage.Code == "ru";
        var last = Score;
        string sign = Title + (string.IsNullOrEmpty(last.Player) ? "" : "\n<size=60%>" + Clean(last.Player) + " +" + last.Last + "</size>");
        if (scoreLabel != null && sign != shownSign) scoreLabel.text = shownSign = sign;
        if (table == null) return;
        var lobby = NetworkLobby.Instance;
        string best = Offline ? offlineLeader : leader.Value;
        var rows = Offline || lobby == null
            ? new List<(string id, string name)> { ("offline", lobby?.Nickname ?? "Pig") }
            : lobby.Snapshot.players.Where(p => !string.IsNullOrEmpty(p.id)).Select(p => (id: p.id, name: p.nickname)).ToList();
        var text = new StringBuilder();
        text.Append(Title).Append("\n<size=55%>").Append(russian ? "очки в лобби" : "lobby points").Append("</size>\n");
        int place = 0;
        foreach (var row in rows.OrderByDescending(r => Total(r.id)).ThenBy(r => r.name))
        {
            place++;
            bool fresh = row.id == best;
            text.Append("<size=70%>");
            if (fresh) text.Append("<color=#FFD24A>");
            text.Append(place).Append(". ").Append(Clean(row.name)).Append("<pos=82%>").Append(Total(row.id));
            if (fresh) text.Append("</color>");
            text.Append("</size>\n");
        }
        string content = text.ToString();
        if (content != shownTable) table.text = shownTable = content;
    }

    private static string Clean(string name)
    {
        name = string.IsNullOrEmpty(name) ? "Pig" : name.Replace("<", "‹").Replace(">", "›");
        return name.Length > 14 ? name.Substring(0, 13) + "…" : name;
    }
}
