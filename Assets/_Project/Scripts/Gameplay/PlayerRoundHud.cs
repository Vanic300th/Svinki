using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(1300)]
public sealed class PlayerRoundHud : MonoBehaviour
{
    private const float HouseFloorMargin = 1.25f;
    private NetworkLobby lobby;
    private TMP_FontAsset font;
    private GameObject minimap, statusRoot, spectatorRoot;
    private StoreMap currentMap;
    private Scene mapScene;
    private StoreMap[] sceneMaps = System.Array.Empty<StoreMap>();
    private StoreMinimapGraphic graphic;
    private TMP_Text status, spectating, mapTitle, mapLegend, grandpaStatus;
    private GameObject grandpaRoot;
    private NetworkGrandpa grandpa;
    private float nextGrandpaLookup;
    private UnityEngine.UI.Button restart;
    private readonly Dictionary<Object, TMP_Text> markers = new Dictionary<Object, TMP_Text>();
    public void Build(Transform canvas, TMP_FontAsset textFont, NetworkLobby session)
    {
        lobby = session; font = textFont;
        minimap = Rect("Minimap", canvas, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -22), new Vector2(340, 400)).gameObject;
        minimap.AddComponent<UnityEngine.UI.Image>().color = new Color(.025f, .045f, .06f, .94f);
        mapTitle = Text(Rect("Title", minimap.transform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -9), new Vector2(320, 30)), "STORE MAP · NORTH", 20);
        var viewport = Rect("Map viewport", minimap.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(315, 315));
        viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
        graphic = Rect("Floorplan", viewport, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(315, 315)).gameObject.AddComponent<StoreMinimapGraphic>();
        graphic.raycastTarget = false;
        mapLegend = Text(Rect("Legend", minimap.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 8), new Vector2(320, 42)), "Players ▲ · Carts ■ · Lift L\nNames match player colours", 16);
        statusRoot = Rect("Round health", canvas, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -82), new Vector2(390, 49)).gameObject;
        statusRoot.AddComponent<UnityEngine.UI.Image>().color = new Color(.025f, .045f, .06f, .94f);
        status = Text(Rect("Hits remaining", statusRoot.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(365, 40)), "HITS LEFT  2 / 2", 23);
        status.textWrappingMode = TextWrappingModes.NoWrap;
        grandpaRoot = Rect("Grandpa status", canvas, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -137), new Vector2(390, 42)).gameObject;
        grandpaRoot.AddComponent<UnityEngine.UI.Image>().color = new Color(.025f, .045f, .06f, .94f);
        grandpaStatus = Text(Rect("Grandpa state", grandpaRoot.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(365, 34)), "", 20);
        grandpaStatus.textWrappingMode = TextWrappingModes.NoWrap;
        grandpaRoot.SetActive(false);
        spectatorRoot = Rect("Spectator banner", canvas, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 95), new Vector2(880, 95)).gameObject;
        spectatorRoot.AddComponent<UnityEngine.UI.Image>().color = new Color(.025f, .045f, .06f, .94f);
        spectating = Text(Rect("Spectator status", spectatorRoot.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(850, 85)), "", 24);
        var rect = Rect("Restart single player", canvas, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 36), new Vector2(300, 54));
        var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>(); image.color = new Color(.18f, .30f, .36f);
        restart = rect.gameObject.AddComponent<UnityEngine.UI.Button>(); restart.targetGraphic = image;
        Text(Rect("Label", rect, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(280, 48)), "NEXT ROUND", 24);
        restart.onClick.AddListener(() => lobby.RestartOfflineRound());
    }
    private void ShowGrandpa(PlayerAvatar local)
    {
        bool house = local != null && local.gameObject.scene.name == SessionGameModes.GrandpaScene;
        if (house && grandpa == null && Time.unscaledTime >= nextGrandpaLookup)
        {
            nextGrandpaLookup = Time.unscaledTime + .5f;
            grandpa = FindObjectsByType<NetworkGrandpa>().FirstOrDefault(g => g.gameObject.scene == local.gameObject.scene);
        }
        var houseRound = house ? HouseRound.ForScene(local.gameObject.scene) : null;
        bool show = house && grandpa != null && houseRound != null && houseRound.Running;
        if (grandpaRoot.activeSelf != show) grandpaRoot.SetActive(show);
        if (!show) return;
        bool ru = GameLanguage.Code == "ru";
        string text; Color colour;
        switch (grandpa.State)
        {
            case GrandpaState.Waiting:
            case GrandpaState.Doze: text = ru ? "ДЕД ДРЕМЛЕТ" : "GRANDPA DOZES"; colour = new Color(.62f, .78f, 1f); break;
            case GrandpaState.Patrol: text = ru ? "ДЕД БРОДИТ ПО ДОМУ" : "GRANDPA WANDERS"; colour = Color.white; break;
            case GrandpaState.Listen:
            case GrandpaState.CheckNoise:
            case GrandpaState.Inspect: text = ru ? "ДЕД НАСТОРОЖИЛСЯ" : "GRANDPA IS ALERT"; colour = new Color(1f, .9f, .35f); break;
            case GrandpaState.Investigate:
            case GrandpaState.Search:
            case GrandpaState.CheckHide:
            case GrandpaState.GiveUp: text = ru ? "ДЕД ИЩЕТ" : "GRANDPA SEARCHES"; colour = new Color(1f, .65f, .3f); break;
            case GrandpaState.Carry:
            case GrandpaState.Release: text = ru ? "ДЕД НЕСЁТ СВИНЬЮ" : "GRANDPA CARRIES A PIG"; colour = new Color(1f, .42f, .38f); break;
            default: text = ru ? "ДЕД ГОНИТСЯ!" : "GRANDPA CHASES!"; colour = new Color(1f, .42f, .38f); break;
        }
        if (grandpaStatus.text != text) GameLanguage.SetLiteral(grandpaStatus, text);
        grandpaStatus.color = colour;
    }
    private void LateUpdate()
    {
        if (lobby == null || minimap == null) return;
        minimap.transform.localScale = Vector3.one * HudDisplaySettings.MinimapScale;
        bool playing = lobby.Results == null && (lobby.Offline || lobby.Snapshot.phase == SessionPhase.Round || lobby.Snapshot.phase == SessionPhase.Lobby) && !lobby.MenuVisible;
        minimap.SetActive(playing); statusRoot.SetActive(playing); spectatorRoot.SetActive(playing && lobby.IsSpectator); if (!playing && grandpaRoot.activeSelf) grandpaRoot.SetActive(false);
        restart.gameObject.SetActive(playing && lobby.Offline && lobby.IsEliminated);
        if (!playing) return;
        var local = PlayerRegistry.Players.FirstOrDefault(p => p != null && p.IsLocal);
        var life = local != null ? local.GetComponent<PlayerKnockdown>() : null;
        bool safeRoom = local != null && local.gameObject.scene.name == NetworkLobby.FriendslopSceneName;
        var housePlayer = local?.GetComponent<NetworkPlayer>();
        bool soloHouse = lobby.Offline && local != null && local.gameObject.scene.name == SessionGameModes.GrandpaScene;
        if ((soloHouse || housePlayer != null && housePlayer.HouseRole != GrandpaRole.None) && !lobby.IsEliminated)
        {
            bool ru = GameLanguage.Code == "ru";
            string role = housePlayer?.HouseRole == GrandpaRole.Hunter
                ? ru ? "РОЛЬ · ДЕД" : "ROLE · GRANDPA"
                : PigClassPreset.Find(soloHouse ? PigClassPreset.DefaultId : housePlayer.PigClassId)?.DisplayName ?? (ru ? "СВИНЬЯ" : "PIG");
            var houseRound = HouseRound.ForScene(local.gameObject.scene);
            if (local.GetComponent<PigCapture>()?.IsHeld == true) role = ru ? "ДЕД ТЕБЯ ПОЙМАЛ!" : "GRANDPA GOT YOU!";
            else if (houseRound != null && houseRound.Running)
            {
                if (HidingSpot.Hiding(local) != null) role = ru ? "В УКРЫТИИ" : "HIDDEN";
                int left = Mathf.CeilToInt(houseRound.Remaining);
                role += "  ·  " + left / 60 + ":" + (left % 60).ToString("00");
            }
            if (status.text != role) GameLanguage.SetLiteral(status, role);
        }
        else GameLanguage.Set(status, safeRoom ? "SAFE ROOM" : lobby.IsEliminated ? "ELIMINATED" : life != null ? "HITS LEFT  " + life.HitsRemaining + " / 2" : "SPECTATOR");
        status.color = life != null && life.Hits == 1 ? new Color(1, .65f, .3f) : Color.white;
        ShowGrandpa(local);
        var target = SpectatorCamera.CurrentTarget;
        GameLanguage.Set(spectating, lobby.Offline ? "ELIMINATED\nStart the next round to play again" :
            "Ghost flight · WASD — move · Space / Ctrl — up / down · Shift — faster");
        if (lobby.Offline && lobby.IsEliminated && !lobby.MenuVisible) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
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
        if (house)
        {
            bool ru = GameLanguage.Code == "ru";
            int storey = floor - HouseGroundIndex();
            string title = storey < 0 ? (ru ? "ДОМ ДЕДА · ПОДВАЛ" : "HOUSE MAP · BASEMENT")
                : ru ? $"ДОМ ДЕДА · ЭТАЖ {storey + 1}" : $"HOUSE MAP · FLOOR {storey + 1}";
            string legend = ru ? "Игроки на этаже ▲" : "Players on this floor ▲";
            if (mapTitle.text != title) GameLanguage.SetLiteral(mapTitle, title);
            if (mapLegend.text != legend) GameLanguage.SetLiteral(mapLegend, legend);
        }
        else if (sceneChanged)
        {
            GameLanguage.Set(mapTitle, safeRoom ? "LOBBY MAP · NORTH" : "STORE MAP · NORTH");
            GameLanguage.Set(mapLegend, safeRoom ? "Players ▲ · Freight lift L\nEnter the lift together to start" : "Players ▲ · Carts ■ · Return lift L\nNames match player colours");
        }
        if (target != null) graphic.Follow(target.transform.position);
        else if (local != null) graphic.Follow(local.Position);
        foreach (var marker in markers.Values) if (marker != null) marker.gameObject.SetActive(false);
        foreach (var player in PlayerRegistry.Players.Where(p => p != null && p.IsAlive && p.gameObject.scene == reference))
        {
            if (house && HouseFloorIndex(player.Position.y) != floor) continue;
            Mark(player, player.Position, "▲", PlayerIdentityColor.For(player.GetComponent<NetworkPlayer>()), -player.transform.eulerAngles.y, 21);
        }
        foreach (var cart in ShoppingCart.All.Where(c => c != null && c.gameObject.scene == reference)) Mark(cart, cart.transform.position, "■", new Color(1, .82f, .22f), 0, 15);
        var ready = RoundFinishStation.ForScene(reference); if (ready != null && ready.Elevator == null) Mark(ready, ready.transform.position, "R", new Color(.4f, 1, .58f), 0, 18);
        var lift = FindObjectsByType<LobbyFreightElevator>().FirstOrDefault(l => l.gameObject.scene == reference);
        if (lift != null) Mark(lift, lift.transform.position, "L", new Color(.4f, 1, .58f), 0, 18);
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
            label = Text(Rect("Map marker", graphic.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(22, 22)), symbol, size);
            markers.Add(key, label);
        }
        var projected = graphic.Project(position);
        label.gameObject.SetActive(currentMap != null && graphic.rectTransform.rect.Contains(projected));
        label.color = color; label.rectTransform.anchoredPosition = projected;
        label.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
    }
    private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        var obj = new GameObject(name, typeof(RectTransform)); obj.transform.SetParent(parent, false);
        var rect = (RectTransform)obj.transform; rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot; rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
    }
    private TMP_Text Text(RectTransform rect, string text, float size)
    {
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>(); label.font = font; label.fontSize = size; GameLanguage.Set(label, text);
        label.color = Color.white; label.raycastTarget = false; label.richText = false; label.alignment = TextAlignmentOptions.Center; return label;
    }
}
