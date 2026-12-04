using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows the captured end-of-round outfits rather than the players' live inventory.</summary>
public sealed class OutfitResultsView : MonoBehaviour
{
    [Serializable] private sealed class Metric
    {
        public TMP_Text value;
        [Tooltip("Bar that grows with the score, anchored to the left of its track.")] public RectTransform fill;
    }

    [SerializeField, Tooltip("Shown while the round results are on screen.")] private GameObject panel;
    [SerializeField] private FinalRunwayView runway;
    [SerializeField] private ResultsPhotoAlbumsView albums;
    [SerializeField] private TMP_Text heading, playerName, score, verdict, strength, improvement, clothes, continueLabel;
    [SerializeField, Tooltip("One button for each player place, top to bottom.")] private Button[] players;
    [SerializeField, Tooltip("Compatibility, colours, patterns and completeness, in this order.")] private Metric[] metrics;
    [SerializeField] private Button openAlbums, turnLeft, turnRight, next, mainMenu;
    [SerializeField, Tooltip("Camera and lights that draw the presented outfit, far away from the game world.")] private GameObject studioPrefab;
    [SerializeField, Tooltip("Layer only the presentation camera and lights see.")] private int studioLayer = 30;
    [SerializeField, Tooltip("Pictures per second while the results are open.")] private float renderRate = 15;

    private NetworkLobby lobby;
    private GameObject studio, model;
    private Camera cameraPreview;
    private OutfitRoundResults shown;
    private float yaw, nextRender;
    private int selectedPlayer;

    public void Bind(NetworkLobby session)
    {
        lobby = session;
        openAlbums.onClick.AddListener(() => albums.Show(shown, selectedPlayer));
        for (int i = 0; i < players.Length; i++)
        {
            int index = i;
            players[i].onClick.AddListener(() => Select(index));
        }
        turnLeft.onClick.AddListener(() => Rotate(-30));
        turnRight.onClick.AddListener(() => Rotate(30));
        next.onClick.AddListener(lobby.ContinueAfterResults);
        mainMenu.onClick.AddListener(lobby.Leave);
        runway.Bind(lobby);
        albums.Bind(lobby);
        studio = Instantiate(studioPrefab);
        studio.name = studioPrefab.name;
        DontDestroyOnLoad(studio);
        cameraPreview = studio.GetComponentInChildren<Camera>(true);
        panel.SetActive(false);
    }

    public void SetVisible(bool visible)
    {
        if (lobby == null) return;
        panel.SetActive(visible);
        if (!visible) { shown = null; runway.Hide(); albums.Hide(); return; }
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        var results = lobby.Results;
        if (results != null && (shown == null || results.round != shown.round || results.entries.Length != shown.entries.Length))
        {
            shown = results;
            GameLanguage.Set(heading, "OUTFIT RESULTS · ROUND " + results.round);
            for (int i = 0; i < players.Length; i++)
            {
                bool exists = i < results.entries.Length;
                players[i].gameObject.SetActive(exists);
                if (exists) GameLanguage.Set(players[i].GetComponentInChildren<TMP_Text>(), (i + 1) + ". " + results.entries[i].nickname + "\n" + (results.entries[i].eliminated ? "Ghost · eliminated" : results.entries[i].rating.score + " / 100"));
            }
            Select(0);
            runway.Begin(results);
        }
        shown = results; runway.Tick(results);
        next.interactable = !runway.Showing && lobby.RunwayElapsed >= results.entries.Length * FinalRunwayView.SecondsPerPlayer && (lobby.Offline || lobby.IsHost);
        GameLanguage.Set(continueLabel, lobby.Offline ? lobby.IsEliminated ? "Next Round" : "Keep Searching" : lobby.IsHost ? "Next Round" : "Waiting for host");
        if (Time.unscaledTime >= nextRender && cameraPreview != null)
        { nextRender = Time.unscaledTime + 1f / renderRate; cameraPreview.Render(); }
    }

    private void Select(int index)
    {
        selectedPlayer = index;
        if (shown == null || index >= shown.entries.Length)
        {
            GameLanguage.Set(playerName, "No players with clothes yet");
            GameLanguage.Set(score, "— / 100"); GameLanguage.Set(verdict, ""); GameLanguage.Set(strength, ""); GameLanguage.Set(improvement, ""); GameLanguage.Set(clothes, "");
            ClearModel(); return;
        }
        var entry = shown.entries[index]; var rating = entry.rating;
        if (entry.eliminated) GameLanguage.Set(playerName, entry.nickname + " · ghost");
        else GameLanguage.SetLiteral(playerName, entry.nickname);
        GameLanguage.Set(score, rating.score + " / 100"); GameLanguage.Set(verdict, rating.verdict);
        GameLanguage.Set(strength, rating.strength); GameLanguage.Set(improvement, rating.improvement);
        GameLanguage.Set(clothes, entry.eliminated ? "Eliminated · original pig appearance" : entry.names.Length == 0 ? "No clothes found yet" : string.Join("\n", entry.names));
        int[] measures = { rating.matching, rating.palette, rating.patterns, rating.completeness };
        for (int i = 0; i < measures.Length && i < metrics.Length; i++)
        {
            metrics[i].fill.anchorMax = new Vector2(measures[i] / 100f, 1);
            GameLanguage.Set(metrics[i].value, measures[i] + "%");
        }
        for (int i = 0; i < players.Length; i++) players[i].targetGraphic.color = ProjectSvinSkin.Selection(i == index);
        ClearModel();
        var prefab = Resources.Load<GameObject>("Pigs/PigAvatar");
        if (prefab == null) return;
        model = Instantiate(prefab, studio.transform);
        model.name = "Presented outfit";
        var motion = model.GetComponent<PigMotion>(); if (motion != null) motion.enabled = false;
        var appearance = model.GetComponent<PigAppearance>();
        appearance?.Apply(entry.appearance);
        var rules = OutfitRatingCatalog.Load();
        foreach (string asset in entry.clothing)
        {
            var definition = rules?.FindClothing(asset); if (definition == null) continue;
            var holder = new GameObject(definition.DisplayName);
            if (!PigClothingBinding.TryAttach(definition, appearance.ModelRoot, holder.transform)) Destroy(holder);
        }
        foreach (Transform part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = studioLayer;
        if (entry.eliminated) { model.name = "Presented ghost pig"; model.AddComponent<RunwayGhost>().Apply(); }
        yaw = 0; Rotate(0);
    }

    private void ClearModel() { if (model != null) { model.SetActive(false); Destroy(model); model = null; } }

    private void Rotate(float degrees)
    {
        if (cameraPreview == null) return;
        yaw = Mathf.Repeat(yaw + degrees, 360);
        cameraPreview.transform.localPosition = Quaternion.Euler(0, yaw, 0) * new Vector3(.1f, 1.02f, 3.7f);
        cameraPreview.transform.LookAt(studio.transform.position + Vector3.up * .98f);
        cameraPreview.Render();
    }

    private void OnDestroy() { if (studio != null) Destroy(studio); }
}
