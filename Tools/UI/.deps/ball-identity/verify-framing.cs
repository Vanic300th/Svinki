var player=PlayerRegistry.Players.First(p=>p.IsLocal);
var source=player.GetComponentInChildren<PigAppearance>(true);
var w=UnityEngine.Object.FindAnyObjectByType<MannequinWardrobe>();
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var preview=(PigAppearance)typeof(MannequinWardrobe).GetField("preview",flags).GetValue(w);
var camera=(Camera)typeof(MannequinWardrobe).GetField("portraitCamera",flags).GetValue(w);
var sync=typeof(MannequinWardrobe).GetMethod("LateUpdate",flags);
long original=source.FaceCode;var rows=new List<object>();
try
{
 for(int i=0;i<PigFace.HairCount;i++)
 {
  var face=PigFace.Decode(original);face.hairStyle=i;source.Apply(face.Encode());
  for(int n=0;n<180;n++)sync.Invoke(w,null);
  float minX=1,minY=1,maxX=0,maxY=0;
  foreach(var r in preview.GetComponentsInChildren<Renderer>())
  {
   if(!r.enabled)continue;var b=r.bounds;
   for(int v=0;v<8;v++)
   {
    var p=camera.WorldToViewportPoint(new Vector3((v&1)==0?b.min.x:b.max.x,(v&2)==0?b.min.y:b.max.y,(v&4)==0?b.min.z:b.max.z));
    minX=Mathf.Min(minX,p.x);maxX=Mathf.Max(maxX,p.x);minY=Mathf.Min(minY,p.y);maxY=Mathf.Max(maxY,p.y);
   }
  }
  if(minX<0||minY<0||maxX>1||maxY>1)throw new Exception("Portrait clips style "+i+": "+minX+","+maxX+","+minY+","+maxY);
  rows.Add(new{hair=PigAppearance.HairOptions[i],minX,maxX,minY,maxY});
 }
}
finally{source.Apply(original);for(int n=0;n<180;n++)sync.Invoke(w,null);}
return rows.ToArray();
