using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerKeyHints : MonoBehaviour
{
    [SerializeField, Tooltip("The whole row. Hidden while a menu, a station window or another full-screen view is open.")] private GameObject row;
    [SerializeField] private GameObject emotes;
    [SerializeField, Tooltip("Push-to-talk hint. Hidden in single player, where there is no voice.")] private GameObject voice;
    [SerializeField] private TMP_Text voiceLabel;
    [SerializeField, Tooltip("Lights the key while the microphone is live.")] private GameObject voiceLive;
    [SerializeField] private GameObject chat;
    [SerializeField] private TMP_Text chatLabel;
    [SerializeField] private TMP_Text menuLabel;
    [SerializeField, Tooltip("Shown only while a message is being typed.")] private GameObject history;

    private ProjectSvinElement voiceSkin;
    private ProjectSvinRole voiceRole;
    private float voiceOpacity;
    private bool live;

    private void Awake()
    {
        if (voiceLabel != null && voiceLabel.TryGetComponent(out voiceSkin)) { voiceRole = voiceSkin.role; voiceOpacity = voiceSkin.opacity; }
        if (voiceLive != null) voiceLive.SetActive(false);
    }

    private void Update()
    {
        var lobby = NetworkLobby.Instance;
        var local = LocalPlayer();
        bool shown = lobby != null && local != null && !lobby.MenuVisible && lobby.Results == null && !lobby.InventoryOpen && !lobby.CargoOpen &&
            !EmoteWheel.IsOpen && !LobbyPanel.IsOpen && !PhotoAlbum.IsOpen && !LockerPhotoViewer.IsOpen;
        Show(row, shown);
        if (!shown) return;
        bool typing = PlayerChat.IsOpen;
        Show(emotes, !typing && EmoteWheel.Available);
        Show(chat, typing || PlayerChat.Available);
        Show(history, typing);
        GameLanguage.Set(chatLabel, typing ? "send" : "chat");
        GameLanguage.Set(menuLabel, typing ? "close" : "menu");
        var network = local.GetComponent<NetworkPlayer>();
        bool talking = !typing && !lobby.Offline && network != null;
        Show(voice, talking);
        if (talking) ShowVoice(network);
    }

    private void ShowVoice(NetworkPlayer player)
    {
        var microphone = ProximityVoice.Instance;
        bool on = microphone != null && microphone.IsTransmitting;
        if (player.IsDead) GameLanguage.Set(voiceLabel, "voice off while spectating");
        else if (on) GameLanguage.Set(voiceLabel, "on air · 25 m");
        else if (microphone == null || microphone.Status == "HOLD B · VOICE · 25 m" || microphone.Status.StartsWith("MIC LIVE")) GameLanguage.Set(voiceLabel, "voice · 25 m");
        else GameLanguage.SetLiteral(voiceLabel, GameLanguage.Text(microphone.Status).ToLowerInvariant());
        if (live == on) return;
        live = on;
        if (voiceLive != null) voiceLive.SetActive(on);
        if (voiceSkin == null) return;
        voiceSkin.role = on ? ProjectSvinRole.Accent : voiceRole;
        voiceSkin.opacity = on ? 1 : voiceOpacity;
        voiceSkin.Apply();
    }

    private static PlayerAvatar LocalPlayer()
    {
        foreach (var player in PlayerRegistry.Players)
            if (player != null && player.IsLocal) return player;
        return null;
    }

    private static void Show(GameObject part, bool visible)
    {
        if (part != null && part.activeSelf != visible) part.SetActive(visible);
    }
}
