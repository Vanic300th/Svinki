var scene=UnityEngine.SceneManagement.SceneManager.CreateScene("Bounce verification",new UnityEngine.SceneManagement.CreateSceneParameters(UnityEngine.SceneManagement.LocalPhysicsMode.Physics3D));
var physics=scene.GetPhysicsScene();var owned=new List<UnityEngine.Object>();
try
{
 var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);owned.Add(floor);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(floor,scene);floor.transform.position=new Vector3(0,-.05f,0);floor.transform.localScale=new Vector3(20,.1f,20);
 var bodies=new List<Rigidbody>();
 foreach(var row in new[]{new[]{.82f,.15f},new[]{.58f,.3f}})
 {
  var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);owned.Add(go);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);go.transform.position=new Vector3(bodies.Count*4,2,0);go.transform.localScale=Vector3.one*.86f;
  var mat=new PhysicsMaterial{bounciness=row[0],bounceCombine=PhysicsMaterialCombine.Maximum};owned.Add(mat);go.GetComponent<Collider>().sharedMaterial=mat;
  var body=go.AddComponent<Rigidbody>();body.mass=3;body.linearDamping=row[1];body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;bodies.Add(body);
 }
 var bounced=new bool[2];var ended=new bool[2];var heights=new float[2];
 for(int step=0;step<150;step++)
 {
  physics.Simulate(.02f);
  for(int i=0;i<2;i++)
  {
   if(!bounced[i]&&bodies[i].linearVelocity.y>.3f)bounced[i]=true;
   if(bounced[i]&&!ended[i]){heights[i]=Mathf.Max(heights[i],bodies[i].position.y-.43f);if(bodies[i].linearVelocity.y<=0)ended[i]=true;}
  }
 }
 if(heights[1]>=heights[0]||heights[1]<=0)throw new Exception("Bounce tuning invalid");
 return new{oldRebound=heights[0],newRebound=heights[1],reduction=1-heights[1]/heights[0]};
}
finally
{
 foreach(var obj in owned)UnityEngine.Object.Destroy(obj);
 UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
}
