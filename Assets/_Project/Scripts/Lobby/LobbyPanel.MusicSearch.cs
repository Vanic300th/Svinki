using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class LobbyPanel
{
 [Serializable] private sealed class MusicView
 {
  [Tooltip("Found tracks appear here as rows.")] public RectTransform pane;
  public TMP_Text heading;
  public TMP_InputField search;
  public Button searchButton, youtube, source, license;
  public TMP_Text searchStatus, youtubeHelp;
  [Tooltip("One found track: the button adds it to the queue.")] public Button trackPrefab;
  [Tooltip("Opens the track page in the browser.")] public Button webPrefab;
  public Vector2 firstRow = new Vector2(-20, 25);
  public float rowStep = 65;
  [Tooltip("Position of the WEB button relative to its track row.")] public float webOffset = 230;
 }
 [SerializeField] private MusicView music;
 private string mediaInputError;
 private readonly IMusicCatalogProvider musicCatalog=new CcMixterMusicCatalog();
 private TMP_Text musicAttribution;
 private Coroutine musicSearch;
 private bool searching;
 private readonly List<GameObject> searchRows=new List<GameObject>();
 private float nextSearch;
 private int searchRevision;
 private static string MusicText(string english,string russian)=>GameLanguage.Code=="ru"?russian:english;
 private void WireMusicSearch()
 {
  music.search.onSubmit.AddListener(_=>BeginMusicSearch());
  music.search.onValueChanged.AddListener(value=>music.youtube.interactable=!string.IsNullOrWhiteSpace(value));
  music.searchButton.onClick.AddListener(BeginMusicSearch);
  music.youtube.onClick.AddListener(()=>Application.OpenURL(MediaSourceProvider.YouTubeSearchUrl(music.search.text)));
  music.source.onClick.AddListener(()=>{if(target is LobbyMediaPlayer media&&media.LocalCatalogTrack!=null)Application.OpenURL(media.LocalCatalogTrack.Source);});
  music.license.onClick.AddListener(()=>{if(target is LobbyMediaPlayer media&&media.LocalCatalogTrack!=null)Application.OpenURL(media.LocalCatalogTrack.LicenseUrl);});
 }
 private void OpenMusicSearch()
 {
  searching=true;
  GameLanguage.SetLiteral(music.heading,MusicText("FREE MUSIC","СВОБОДНАЯ МУЗЫКА")+"\n"+musicCatalog.Name);
  GameLanguage.SetLiteral((TMP_Text)music.search.placeholder,MusicText("Search ccMixter · song / artist","Поиск в ccMixter · песня / автор"));
  GameLanguage.SetLiteral(music.searchButton.GetComponentInChildren<TMP_Text>(true),MusicText("SEARCH CCMIXTER","НАЙТИ В CCMIXTER"));
  GameLanguage.SetLiteral(music.youtube.GetComponentInChildren<TMP_Text>(true),MusicText("SEARCH YOUTUBE","НАЙТИ НА YOUTUBE"));
  GameLanguage.SetLiteral(music.youtubeHelp,MusicText("YouTube opens in your browser. Paste a video link into the TV to watch in-game.","YouTube откроется в браузере. Ссылку на видео можно вставить в телевизор."));
  GameLanguage.SetLiteral(music.searchStatus,MusicText("CC BY catalog · not all commercial releases","Каталог CC BY · не все популярные песни"));
  music.search.SetTextWithoutNotify("");
  music.youtube.interactable=false;
  nextSearch=0;BeginMusicSearch();
 }
 private void BeginMusicSearch()
 {
  if(!searching)return;
  int revision=++searchRevision;
  if(musicSearch!=null)StopCoroutine(musicSearch);
  ClearMusicRows();GameLanguage.SetLiteral(music.searchStatus,MusicText("Searching ","Ищем в ")+musicCatalog.Name+"…");
  musicSearch=StartCoroutine(SearchMusic(music.search.text,revision));
 }
 private IEnumerator SearchMusic(string query,int revision)
 {
  if(Time.unscaledTime<nextSearch)yield return new WaitForSecondsRealtime(nextSearch-Time.unscaledTime);
  nextSearch=Time.unscaledTime+2;
  yield return musicCatalog.Search(query,(tracks,error)=>
  {
   if(!searching||revision!=searchRevision)return;
   GameLanguage.SetLiteral(music.searchStatus,error??(tracks.Count==0?MusicText("No matches in ccMixter. Try YouTube below.","В ccMixter ничего не найдено. Попробуй YouTube ниже."):MusicText("Click a track to add it · WEB opens source","Нажми на трек, чтобы добавить · WEB — источник")));
   for(int i=0;i<tracks.Count;i++)
   {
    var track=tracks[i];var position=music.firstRow-new Vector2(0,i*music.rowStep);
    var add=Instantiate(music.trackPrefab,music.pane,false);add.name=track.Title+"\n"+track.Artist+" · "+track.LicenseName;
    ((RectTransform)add.transform).anchoredPosition=position;add.GetComponentInChildren<TMP_Text>(true).text=add.name;
    add.onClick.AddListener(()=>{mediaInputError=null;target?.Request(player,LobbyAction.Load,track.Url);GameLanguage.SetLiteral(music.searchStatus,MusicText("Track requested","Трек запрошен"));});searchRows.Add(add.gameObject);
    var source=Instantiate(music.webPrefab,music.pane,false);source.name="WEB";
    ((RectTransform)source.transform).anchoredPosition=position+new Vector2(music.webOffset,0);
    source.onClick.AddListener(()=>Application.OpenURL(track.Source));searchRows.Add(source.gameObject);
   }
  });
  if(revision==searchRevision)musicSearch=null;
 }
 private void ClearMusicRows(){foreach(var row in searchRows)if(row!=null)Destroy(row);searchRows.Clear();}
 private void CancelMusicSearch()
 {searchRevision++;if(musicSearch!=null)StopCoroutine(musicSearch);musicSearch=null;ClearMusicRows();searching=false;musicAttribution=null;}
}
