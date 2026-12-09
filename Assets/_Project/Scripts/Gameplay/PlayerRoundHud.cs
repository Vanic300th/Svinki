using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(1300)]
public sealed class PlayerRoundHud : MonoBehaviour
{
    private const float HouseFloorMargin = 1.25f;
    private const string PlayerSymbol = "▲", CartSymbol = "■", FinishSymbol = "R", LiftSymbol = "L";

    [Header("Minimap")]
    [SerializeField] private RectTransform minimap;
    [SerializeField] private TMP_Text mapTitle;
    [SerializeField] private TMP_Text mapLegend;
    [SerializeField] private StoreMinimapGraphic graphic;
    [SerializeField, Tooltip("One marker is made from this prefab for every player, cart and lift shown on the map.")] private TMP_Text markerPrefab;
    [SerializeField] private float playerMarkerSize = 21f;
    [SerializeField] private float cartMarkerSize = 15f;
    [SerializeField] private Color cartMarkerColor = new Color(1f, .82f, .22f);
    [SerializeField, Tooltip("Size of the finish and lift letters.")] private float exitMarkerSize = 18f;
    [SerializeField] private Color exitMarkerColor = new Color(.4f, 1f, .58f);

    [Header("Status")]
    [SerializeField] private GameObject statusRoot;
    [SerializeField] private TMP_Text status;
    [SerializeField] private Color statusColor = Color.white;
    [SerializeField, Tooltip("Status colour when one more hit eliminates the pig.")] private Color lastHitColor = new Color(1f, .65f, .3f);

    [Header("Spectating")]
    [SerializeField] private GameObject spectatorRoot;
    [SerializeField] private TMP_Text spectating;
    [SerializeField, Tooltip("Shown to an eliminated pig in a single player round.")] private Button restart;
    [SerializeField, Tooltip("Shown to a ghost in an online round: follow a player or fly free.")] private Button tracking;
    [SerializeField] private TMP_Text trackingLabel;

    private NetworkLobby lobby;
    private SpectatorCamera spectatorCamera;
    private StoreMap currentMap;
    private Scene mapScene;
    private StoreMap[] sceneMaps = System.Array.Empty<StoreMap>();
    private int shownFloor = -1;
    private readonly Dictionary<Object, TMP_Text> markers = new Dictionary<Object, TMP_Text>();

    private void Start()
    {
        lobby = GetComponentInParent<NetworkLobby>();
        if (lobby == null) { enabled = false; return; }
        restart.onClick.AddListener(lobby.RestartOfflineRound);
        spectatorCamera = lobby.GetComponent<SpectatorCamera>();
        if (spectatorCamera != null) tracking.onClick.AddListener(spectatorCamera.ToggleTracking);
    }

    private void LateUpdate()
    {
        minimap.localScale = Vector3.one * HudDisplaySettings.MinimapScale;
        bool playing = lobby.Results == null && (lobby.Offline || lobby.Snapshot.phase == SessionPhase.Round || lobby.Snapshot.phase == SessionPhase.Lobby) && !lobby.MenuVisible;
        var local = PlayerRegistry.Players.FirstOrDefault(p => p != null && p.IsLocal);
        bool houseOver = local != null && HouseRound.ForScene(local.gameObject.scene)?.Ended == true;
        bool safeRoom = local != null && local.gameObject.scene.name == NetworkLobby.FriendslopSceneName;
        Show(minimap.gameObject, playing && !CaptureHud.Covering && !houseOver);
        Show(statusRoot, playing && !safeRoom && !GrandpaRoundHud.ClockShown && !houseOver);
        Show(spectatorRoot, playing && lobby.IsSpectator && !houseOver);
        Show(restart.gameObject, playing && lobby.Offline && lobby.IsEliminated && !houseOver);
        bool ghost = playing && !lobby.Offline && lobby.IsSpectator && !houseOver;
        Show(tracking.gameObject, ghost && spectatorCamera != null);
        if (ghost && spectatorCamera != null)
        {
            var target = SpectatorCamera.CurrentTarget;
            tracking.interactable = target != null || spectatorCamera.HasTarget;
            GameLanguage.Set(trackingLabel, target != null ? "Free flight [T]" : "Follow a player [T]");
        }
        if (!playing) return;
        var life = local != null ? local.GetComponent<PlayerKnockdown>() : null;
        if (!safeRoom) ShowStatus(local, life);
        if (lobby.Offline) GameLanguage.Set(spectating, "ELIMINATED\nStart the next round to play again");
        else if (ghost)
        {
            var target = SpectatorCamera.CurrentTarget;
            string flight = target != null
                ? string.Format(GameLanguage.Text("Following {0}"), target.ParticipantName)
                : GameLanguage.Text("Ghost flight · WASD — move · Space / Ctrl — up / down · Shift — faster");
            GameLanguage.SetLiteral(spectating, flight + "\n" + GameLanguage.Text("Tab — cycle players · Hold Alt for the cursor"));
        }
        if (lobby.Offline && lobby.IsEliminated && !lobby.MenuVisible) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        ShowMap(local, safeRoom);
    }

    private void ShowStatus(PlayerAvatar local, PlayerKnockdown life)
    {
        var housePlayer = local?.GetComponent<NetworkPlayer>();
        bool soloHouse = lobby.Offline && local != null && local.gameObject.scene.name == SessionGameModes.GrandpaScene;
        if ((soloHouse || housePlayer != null && housePlayer.HouseRole != GrandpaRole.None) && !lobby.IsEliminated)
        {
            string role = housePlayer?.HouseRole == GrandpaRole.Hunter
                ? GameLanguage.Text("ROLE · GRANDPA")
                : PigClassPreset.For(local)?.DisplayName ?? GameLanguage.Text("PIG");
            var houseRound = HouseRound.ForScene(local.gameObject.scene);
            var caught = local.GetComponent<PigCapture>();
            if (caught != null && caught.InHands) role = GameLanguage.Text("GRANDPA GOT YOU!");
            else if (caught != null && caught.IsCaptive)
                role = string.Format(GameLanguage.Text("CAPTURE {0} / {1}"), caught.Placements, GrandpaTuning.Current.executionSeconds.Length + 1);
            else if (houseRound != null && houseRound.Running)
            {
                if (HidingSpot.Hiding(local) != null) role = GameLanguage.Text("HIDDEN");
                int left = Mathf.CeilToInt(houseRound.Remaining);
                role += "  ·  " + left / 60 + ":" + (left % 60).ToString("00");
            }
            if (status.text != role) GameLanguage.SetLiteral(status, role);
        }
        else GameLanguage.Set(status, lobby.IsEliminated ? "ELIMINATED" : life != null ? "HITS LEFT  " + life.HitsRemaining + " / 2" : "SPECTATOR");
        status.color = life != null && life.Hits == 1 ? lastHitColor : statusColor;
    }

    private void ShowMap(PlayerAvatar local, bool safeRoom)
    {
        var target = SpectatorCamera.CurrentTarget;
        var reference = target != null ? target.gameObject.scene : local != null ? local.gameObject.scene : SceneManager.GetSceneByName(lobby.SelectedGameScene);
        if (!reference.IsValid() || !reference.isLoaded) return;
        bool house = reference.name == SessionGameModes.GrandpaScene;
        bool sceneChanged = mapScene != reference;
        if (sceneChanged)
        {
            mapScene = reference;
            var maps = reference.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<StoreMap>());
            sceneMaps = (house ? maps.OrderBy(map => map.transform.position.y) : maps).ToArray();
        }
        float height = target != null ? target.transform.position.y : local != null ? local.Position.y : 0f;
        int floor = house ? HouseFloorIndex(height) : 0;
        var map = sceneMaps.Length == 0 ? null : sceneMaps[floor];
        if (sceneChanged || currentMap != map)
        {
            currentMap = map;
            graphic.Bind(currentMap);
        }
        if (house && (sceneChanged || floor != shownFloor))
        {
            int storey = floor - HouseGroundIndex();
            GameLanguage.Set(mapTitle, storey < 0 ? "Grandpa's house · Basement" : "Grandpa's house · Floor " + (storey + 1));
            GameLanguage.Set(mapLegend, "Players on this floor ▲");
        }
        else if (!house && sceneChanged)
        {
            GameLanguage.Set(mapTitle, safeRoom ? "LOBBY MAP · NORTH" : "STORE MAP · NORTH");
            GameLanguage.Set(mapLegend, safeRoom ? "Players ▲ · Freight lift L\nEnter the lift together to start" : "Players ▲ · Carts ■ · Return lift L\nNames match player colours");
        }
        shownFloor = floor;
        if (target != null) graphic.Follow(target.transform.position);
        else if (local != null) graphic.Follow(local.Position);
        foreach (var marker in markers.Values) if (marker != null) marker.gameObject.SetActive(false);
        foreach (var player in PlayerRegistry.Players.Where(p => p != null && p.IsAlive && p.gameObject.scene == reference))
        {
            if (house && HouseFloorIndex(player.Position.y) != floor) continue;
            Mark(player, player.Position, PlayerSymbol, PlayerIdentityColor.For(player.GetComponent<NetworkPlayer>()), -player.transform.eulerAngles.y, playerMarkerSize);
        }
        foreach (var cart in ShoppingCart.All.Where(c => c != null && c.gameObject.scene == reference)) Mark(cart, cart.transform.position, CartSymbol, cartMarkerColor, 0, cartMarkerSize);
        var ready = RoundFinishStation.ForScene(reference);
        if (ready != null && ready.Elevator == null) Mark(ready, ready.transform.position, FinishSymbol, exitMarkerColor, 0, exitMarkerSize);
        var lift = FindObjectsByType<LobbyFreightElevator>().FirstOrDefault(l => l.gameObject.scene == reference);
        if (lift != null) Mark(lift, lift.transform.position, LiftSymbol, exitMarkerColor, 0, exitMarkerSize);
        foreach (var key in markers.Keys.Where(k => k == null).ToArray()) { if (markers[key] != null) Destroy(markers[key].gameObject); markers.Remove(key); }
    }

    private int HouseFloorIndex(float height)
    {
        int floor = 0;
        for (int i = 1; i < sceneMaps.Length; i++) if (height >= sceneMaps[i].transform.position.y - HouseFloorMargin) floor = i;
        return floor;
    }

    private int HouseGroundIndex()
    {
        int ground = 0;
        for (int i = 1; i < sceneMaps.Length; i++) if (sceneMaps[i].transform.position.y < .5f) ground = i;
        return ground;
    }

    private void Mark(Object key, Vector3 position, string symbol, Color color, float angle, float size)
    {
        if (!markers.TryGetValue(key, out var label))
        {
            label = Instantiate(markerPrefab, graphic.transform, false);
            markers.Add(key, label);
        }
        var projected = graphic.Project(position);
        label.gameObject.SetActive(currentMap != null && graphic.rectTransform.rect.Contains(projected));
        if (label.text != symbol) label.text = symbol;
        label.fontSize = size;
        label.color = color;
        label.rectTransform.anchoredPosition = projected;
        label.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
    }

    private static void Show(GameObject target, bool visible)
    {
        if (target.activeSelf != visible) target.SetActive(visible);
    }
}
