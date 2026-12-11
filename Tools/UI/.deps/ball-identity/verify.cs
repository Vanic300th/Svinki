var player=PlayerRegistry.Players.First(p=>p.IsLocal);
var ball=player.GetComponent<PlayerBallForm>();
var source=player.GetComponentInChildren<PigAppearance>(true);
var wardrobe=UnityEngine.Object.FindAnyObjectByType<MannequinWardrobe>();
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var portrait=(PigAppearance)typeof(MannequinWardrobe).GetField("preview",flags).GetValue(wardrobe);
var syncPortrait=typeof(MannequinWardrobe).GetMethod("LateUpdate",flags);
var syncBall=typeof(PlayerBallForm).GetMethod("LateUpdate",flags);
long original=source.FaceCode;
var tested=new List<string>();
try
{
 for(int h=0;h<PigFace.HairCount;h++)
 {
  var face=PigFace.Decode(original);face.hairStyle=h;face.eyes=h%PigFace.EyesCount;face.brows=h%PigFace.BrowsCount;
  source.Apply(face.Encode());syncPortrait.Invoke(wardrobe,null);syncBall.Invoke(ball,null);
  string eye="Eyes__"+new[]{"Open","Squint","Bulging"}[face.eyes];
  string brow="Brows__"+new[]{"Neutral","Raised","Confident","Unibrow","Thick","Angry"}[face.brows];
  var active=portrait.GetComponentsInChildren<Transform>().Select(t=>t.name).ToArray();
  if(!active.Contains(eye)||!active.Contains(brow)||(h>0&&!active.Contains("Hair__"+PigAppearance.HairOptions[h])))throw new Exception("Missing portrait feature "+h);
  var visual=UnityEngine.Object.FindObjectsByType<Rigidbody>().First(r=>r.name=="Player ball");
  var expected=source.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.enabled&&r.name!="Body"&&!r.name.StartsWith("Hoof_")).Select(r=>r.name).OrderBy(n=>n).ToArray();
  var actual=visual.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name!="Player ball").Select(r=>r.name).OrderBy(n=>n).ToArray();
  if(!expected.SequenceEqual(actual))throw new Exception("Missing ball feature "+h);
  tested.Add(PigAppearance.HairOptions[h]);
 }
}
finally{source.Apply(original);syncPortrait.Invoke(wardrobe,null);syncBall.Invoke(ball,null);}
var pickups=ClothingPickup.All.Where(c=>c!=null&&c.gameObject.scene==player.gameObject.scene&&c.IsOnFloor).ToArray();
int before=pickups.Length;
if(ball.Enter())throw new Exception("Repeated entry should be refused");
if(before!=ClothingPickup.All.Count(c=>c!=null&&c.gameObject.scene==player.gameObject.scene&&c.IsOnFloor))throw new Exception("Repeated entry duplicated clothing");
ball.Exit();
foreach(var pickup in pickups)pickup.Item.PickUp(player.gameObject);
if(player.Outfit.Count!=4)throw new Exception("Dropped clothing could not be picked up again");
var cc=player.GetComponent<CharacterController>();cc.enabled=false;
var position=player.Position;player.transform.position=position+Vector3.up*30;
Physics.SyncTransforms();
bool airborne=ball.Enter();
if(airborne||player.Outfit.Count!=4)throw new Exception("Failed placement removed clothing or entered ball");
player.transform.position=position;cc.enabled=true;Physics.SyncTransforms();
int countBefore=ClothingPickup.All.Count;
if(!ball.Enter()||player.Outfit.Count!=0)throw new Exception("Second transformation failed to drop clothes");
if(ClothingPickup.All.Count!=countBefore)throw new Exception("Hidden pickups were not reused");
ball.Exit();
return new{testedStyles=tested.ToArray(),clothesDropped=pickups.Length,pickupsReusable=true,failedPlacementKeepsOutfit=true,repeatedEntryNoDuplication=true,exitRestoresPig=source.gameObject.activeSelf,outfit=player.Outfit.Count,frames=Time.frameCount};
