var player=PlayerRegistry.Players.First(p=>p.IsLocal);
var source=player.EyeCamera;
var go=new GameObject("Transient mirror photo proof");
var camera=go.AddComponent<Camera>();camera.CopyFrom(source);camera.enabled=false;
camera.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
camera.aspect=1.5f;camera.fieldOfView=PlayerPhotoCamera.PhotoFieldOfView;
var data=go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
data.renderPostProcessing=source.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing;
var target=RenderTexture.GetTemporary(900,600,24,RenderTextureFormat.ARGB32);
var previous=RenderTexture.active;
var photo=player.GetComponent<PlayerPhotoCamera>();
var held=(Transform)typeof(PlayerPhotoCamera).GetField("model",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(photo);
bool visible=held!=null&&held.gameObject.activeSelf;
var mirror=UnityEngine.Object.FindAnyObjectByType<PlanarMirror>();
var reflection=mirror.GetComponentInChildren<Camera>();
float before=reflection.fieldOfView; bool culling=GL.invertCulling;
Texture2D image=null;object result=null;
try
{
 if(visible)held.gameObject.SetActive(false);
 var request=new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest {destination=target};
 float photoFov=0;string photoTexture=null;
 using(PlanarMirror.ForPhoto(camera,900,600))
 {
  photoFov=reflection.fieldOfView;photoTexture=reflection.targetTexture.width+"x"+reflection.targetTexture.height;
  UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,request);
 }
 RenderTexture.active=target;
 image=new Texture2D(900,600,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,900,600),0,0);image.Apply();
 System.IO.File.WriteAllBytes(System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(),"ArtSource/UI/ProjectSvin/mirror-photo.png"),image.EncodeToPNG());
 result=new { before,photoFov,after=reflection.fieldOfView,photoTexture,restoredTexture=reflection.targetTexture.width+"x"+reflection.targetTexture.height,cullingRestored=culling==GL.invertCulling,photoCount=PhotoAlbum.Instance.Count,frame=Time.frameCount};
}
finally
{
 if(visible)held.gameObject.SetActive(true);
 RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);
 if(image!=null)UnityEngine.Object.Destroy(image);UnityEngine.Object.Destroy(go);
}
return result;
