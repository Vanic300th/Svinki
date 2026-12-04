using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Everyone's shared photos, browsed alongside the round's outfit scores.</summary>
public sealed class ResultsPhotoAlbumsView : MonoBehaviour
{
    [SerializeField, Tooltip("Shown while the photo albums are open.")] private GameObject panel;
    [SerializeField] private TMP_Text heading, caption, empty;
    [SerializeField] private RawImage image;
    [SerializeField] private Button previous, next, back;
    [SerializeField, Tooltip("One button for each player place, top to bottom.")] private Button[] players;

    private NetworkLobby lobby;
    private OutfitRoundResults results;
    private int playerIndex, photoIndex;
    public bool Showing => panel != null && panel.activeSelf;
    public string SelectedPlayer => results != null && playerIndex < results.entries.Length ? results.entries[playerIndex].id : null;
    public int SelectedPhoto => photoIndex;

    public void Bind(NetworkLobby session)
    {
        lobby = session;
        for (int i = 0; i < players.Length; i++)
        {
            int selected = i;
            players[i].onClick.AddListener(() => SelectPlayer(selected));
        }
        previous.onClick.AddListener(() => SelectPhoto(-1));
        next.onClick.AddListener(() => SelectPhoto(1));
        back.onClick.AddListener(Hide);
        panel.SetActive(false);
    }
    public void Show(OutfitRoundResults snapshot, int selected = 0)
    { results = snapshot; playerIndex = Mathf.Clamp(selected, 0, Mathf.Max(0, (snapshot?.entries.Length ?? 1) - 1)); photoIndex = 0; panel.SetActive(true); Refresh(); }
    public void Hide() { if (panel != null) panel.SetActive(false); if (image != null) image.texture = null; }
    public void SelectPlayer(int index) { if (results == null || index < 0 || index >= results.entries.Length) return; playerIndex = index; photoIndex = 0; Refresh(); }
    public void SelectPhoto(int direction)
    { var photos = lobby.RoundPhotos(SelectedPlayer); if (photos.Count > 0) photoIndex = (photoIndex + direction + photos.Count) % photos.Count; Refresh(); }
    private void Update() { if (Showing) Refresh(); }
    private void Refresh()
    {
        if (results == null) return;
        for (int i = 0; i < players.Length; i++)
        {
            bool exists = i < results.entries.Length; players[i].gameObject.SetActive(exists); if (!exists) continue;
            var entry = results.entries[i]; int count = lobby.RoundPhotoCount(entry.id);
            GameLanguage.Set(players[i].GetComponentInChildren<TMP_Text>(), entry.nickname + "\n" + (lobby.RoundAlbumReceived(entry.id) ? count + " photos" : "Receiving album…"));
            players[i].targetGraphic.color = ProjectSvinSkin.Selection(i == playerIndex);
        }
        if (results.entries.Length == 0) return;
        var selected = results.entries[playerIndex]; var photos = lobby.RoundPhotos(selected.id); int expected = lobby.RoundPhotoCount(selected.id);
        GameLanguage.Set(heading, selected.nickname + (selected.eliminated ? " · ghost photographer" : "") + " — photo album");
        photoIndex = Mathf.Clamp(photoIndex, 0, Mathf.Max(0, photos.Count - 1)); image.texture = photos.Count > 0 ? photos[photoIndex] : null;
        image.gameObject.SetActive(photos.Count > 0); empty.gameObject.SetActive(photos.Count == 0);
        GameLanguage.Set(empty, !lobby.RoundAlbumReceived(selected.id) || expected > 0 ? "Receiving this player's photos…" : "This player did not take any photos this round.");
        GameLanguage.Set(caption, photos.Count == 0 ? "" : ("PHOTO " + (photoIndex + 1) + " / " + photos.Count + (photos.Count < expected ? " · receiving " + expected + " photos" : " · latest " + PhotoAlbum.Capacity + " pictures from this round")));
        previous.interactable = next.interactable = photos.Count > 1;
    }
}
