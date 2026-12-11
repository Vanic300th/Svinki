var box=UnityEngine.Object.FindAnyObjectByType<LobbyJukebox>();var p=PlayerRegistry.Players.First(a=>a.IsLocal);
System.Collections.IEnumerator Probe()
{
 box.Apply(p,LobbyAction.Load,"http://127.0.0.1:8437/delayed.wav",0,null);
 yield return new WaitForSecondsRealtime(1);
 bool waits=box.IsPreparing&&!box.State.Ready&&box.Position==0;
 float deadline=Time.unscaledTime+12;
 while(!box.State.Ready&&box.LocalError==null&&Time.unscaledTime<deadline)yield return null;
 double readyPosition=box.Position;
 yield return new WaitForSecondsRealtime(.8f);
 var audio=box.GetComponent<AudioSource>();
 UnityEditor.SessionState.SetString("svin.music.buffer-test",$"waits={waits}; ready={box.State.Ready}; positionAtReady={readyPosition:F3}; playing={audio.isPlaying}; audioTime={audio.time:F3}; syncTime={box.Position:F3}; error={box.LocalError}");
 box.Apply(p,LobbyAction.Stop,"",0,null);
}
box.StartCoroutine(Probe());return "Started 3-second delayed audio fixture";
