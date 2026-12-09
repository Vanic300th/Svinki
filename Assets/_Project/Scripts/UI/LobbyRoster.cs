using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class LobbyRoster : MonoBehaviour
{
    [SerializeField, Tooltip("The whole list. Shown in the lobby of an online session.")] private GameObject panel;
    [SerializeField, Tooltip("Players in the session and the player limit.")] private TMP_Text count;
    [SerializeField, Tooltip("One row for each player place, top to bottom.")] private LobbyRosterRow[] rows;
    [SerializeField, Min(.02f), Tooltip("Seconds between checks of who is talking.")] private float voiceInterval = .1f;

    private readonly HashSet<string> talking = new HashSet<string>();
    private float nextVoiceCheck;
    private int shownCount = -1;

    private void Awake()
    {
        Show(false);
    }

    private void Update()
    {
        var lobby = NetworkLobby.Instance;
        bool visible = lobby != null && LobbyFreightElevator.Departure != null && !lobby.Offline && !lobby.Busy && !lobby.MenuVisible &&
            !lobby.CargoOpen && !lobby.InventoryOpen && lobby.Results == null && lobby.Snapshot.phase == SessionPhase.Lobby;
        Show(visible);
        if (!visible) return;

        if (Time.unscaledTime >= nextVoiceCheck)
        {
            nextVoiceCheck = Time.unscaledTime + voiceInterval;
            FindTalking();
        }
        var snapshot = lobby.Snapshot;
        var players = snapshot.players;
        for (int i = 0; i < rows.Length; i++)
        {
            if (i >= players.Length) { rows[i].Hide(); continue; }
            var player = players[i];
            rows[i].Show(player.nickname, player.appearance, player.id == lobby.Identity, player.id == snapshot.host, talking.Contains(player.id), player.ready, player.connected);
        }
        if (shownCount == players.Length) return;
        shownCount = players.Length;
        count.text = players.Length + " / " + rows.Length;
    }

    private void FindTalking()
    {
        talking.Clear();
        foreach (PlayerAvatar avatar in PlayerRegistry.Players)
        {
            if (avatar == null || !avatar.TryGetComponent(out NetworkPlayer player)) continue;
            bool live = avatar.IsLocal
                ? ProximityVoice.Instance != null && ProximityVoice.Instance.IsTransmitting
                : avatar.TryGetComponent(out VoicePlayback voice) && voice.IsSpeaking;
            if (live) talking.Add(player.ParticipantId);
        }
    }

    private void Show(bool visible)
    {
        if (panel.activeSelf != visible) panel.SetActive(visible);
    }
}
