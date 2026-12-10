using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum JukeboxListenState : byte { Idle, Loading, Playing }
public enum JukeboxAddState : byte { Ready, Pending, Queued, Playing }

[DisallowMultipleComponent]
public sealed class JukeboxTrackRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Listen")]
    [SerializeField, Tooltip("Plays the track only for you, so you can hear it before adding it.")] private Button listen;
    [SerializeField, Tooltip("Lit look of the row while the track plays only for you.")] private ProjectSvinChoice look;
    [SerializeField, Tooltip("Shown on the lit button while the track plays.")] private GameObject listening;
    [SerializeField, Tooltip("Shown on the lit button while the track loads.")] private GameObject loading;

    [Header("Track")]
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text artist;
    [SerializeField] private TMP_Text duration;
    [SerializeField, Tooltip("Opens the page of the track in the browser. Shown while the pointer is over the row.")] private Button web;

    [Header("Add")]
    [SerializeField] private Button add;
    [SerializeField, Tooltip("Green look of a track that is queued or playing.")] private ProjectSvinChoice addLook;
    [SerializeField] private TMP_Text readyLabel;
    [SerializeField] private GameObject readyIcon;
    [SerializeField] private GameObject waitIcon;
    [SerializeField] private TMP_Text doneLabel;
    [SerializeField] private GameObject queuedIcon;
    [SerializeField] private GameObject playingIcon;

    public event Action Listen;
    public event Action Add;
    public event Action Open;

    private bool wired, hovered, shown;
    private string shownTitle, shownArtist;
    private int shownSeconds;
    private JukeboxListenState shownState;
    private JukeboxAddState shownAdding;

    private void Wire()
    {
        if (wired) return;
        wired = true;
        listen.onClick.AddListener(() => Listen?.Invoke());
        add.onClick.AddListener(() => Add?.Invoke());
        web.onClick.AddListener(() => Open?.Invoke());
    }

    private void Awake() => Wire();

    public void Show(string trackTitle, string trackArtist, int seconds, JukeboxListenState state, JukeboxAddState adding)
    {
        Wire();
        ScreenView.Show(gameObject, true);
        ScreenView.Show(web.gameObject, hovered);
        if (shown && trackTitle == shownTitle && trackArtist == shownArtist && seconds == shownSeconds && state == shownState && adding == shownAdding) return;
        shown = true;
        shownTitle = trackTitle; shownArtist = trackArtist; shownSeconds = seconds; shownState = state; shownAdding = adding;
        ScreenView.Literal(title, trackTitle);
        ScreenView.Literal(artist, trackArtist);
        ScreenView.Literal(duration, ScreenView.Clock(seconds));
        bool lit = state != JukeboxListenState.Idle;
        if (look.Selected != lit) look.Select(lit);
        ScreenView.Show(listening, state == JukeboxListenState.Playing);
        ScreenView.Show(loading, state == JukeboxListenState.Loading);
        bool done = adding == JukeboxAddState.Queued || adding == JukeboxAddState.Playing;
        if (addLook.Selected != done) addLook.Select(done);
        bool ready = adding == JukeboxAddState.Ready;
        if (add.interactable != ready) add.interactable = ready;
        ScreenView.Show(readyIcon, ready);
        ScreenView.Show(waitIcon, adding == JukeboxAddState.Pending);
        GameLanguage.Set(readyLabel, adding == JukeboxAddState.Pending ? "Adding…" : "Queue");
        ScreenView.Show(queuedIcon, adding == JukeboxAddState.Queued);
        ScreenView.Show(playingIcon, adding == JukeboxAddState.Playing);
        GameLanguage.Set(doneLabel, adding == JukeboxAddState.Playing ? "Playing" : "Queued");
    }

    public void Hide()
    {
        hovered = false;
        shown = false;
        ScreenView.Show(gameObject, false);
    }

    public void OnPointerEnter(PointerEventData data)
    {
        hovered = true;
        ScreenView.Show(web.gameObject, true);
    }

    public void OnPointerExit(PointerEventData data)
    {
        if (!data.fullyExited) return;
        hovered = false;
        ScreenView.Show(web.gameObject, false);
    }
}
