using Jint;
using Jint.Native;
using NUnit.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // Chapter 1e (technical-artist): field camera shots and the tile road mask. Framing is checked on the portrait battle viewport the HUD v5
 // gives the camera (rect height 574/844 of a 1170x2532 Game view) with the rig's width lock (referenceAspect 9/8).
 public sealed class ChapterFieldLookTests {
  const float RectHeight=574f/844f,ReferenceAspect=9f/8f;
  static readonly float Aspect=1170f/(2532f*RectHeight),ReferenceViewport=ReferenceAspect/RectHeight;
  // A pack must be on screen before the hero enters its activation ring: ring (2.5 m) + widest clearing half width (2.75 m).
  const float PackSightAhead=2.5f+2.75f;

  static ChapterShotFraming Measure(ChapterShotValues v)=>ChapterCameraShots.Measure(v,Aspect,ReferenceViewport);

  [Test] public void Field_shots_make_the_hero_bigger_and_still_show_the_next_pack(){
   // The 1c boss preset the chapter first borrowed (Battle3DView.KitBossQuarter until cleanup 5, 2026-12-07).
   var old=new BattleCameraController.Preset(55,55,12,28,new Vector3(-.8f,.8f,0));
   var before=ChapterCameraShots.Measure(old.pitch,old.verticalFov,old.distance,old.pivotOffset.y,0,Aspect,ReferenceViewport);
   ChapterShotFraming near=Measure(ChapterCameraShots.Near),mid=Measure(ChapterCameraShots.Mid),far=Measure(ChapterCameraShots.Far);
   Assert.That(before.heroFraction,Is.InRange(.04f,.065f),"1c boss preset: hero about 5 % of the battle area");
   Assert.That(mid.heroFraction,Is.InRange(.085f,.12f),"default shot: hero about 10 %");
   Assert.Greater(mid.heroFraction,before.heroFraction*1.8f,"default at least 1.8x the 1c size");
   Assert.Greater(near.heroFraction,mid.heroFraction);Assert.Greater(mid.heroFraction,far.heroFraction);
   foreach(var f in new[]{near,mid,far}){
    Assert.GreaterOrEqual(f.ahead,PackSightAhead,"ground ahead (screen up) reaches past a pack's ring");
    Assert.GreaterOrEqual(f.halfWidth,2.2f,"hero plus a body on each side across the narrow width");
    Assert.GreaterOrEqual(f.behind,1.2f,"some ground below the hero, even fully leaned up-screen");
   }
  }

  [Test] public void Shot_values_resolve_per_tile(){
   var p=ChapterCameraShots.Preset(ChapterShot.Mid,"A");var v=ChapterCameraShots.Mid;
   Assert.AreEqual(ChapterCameraShots.TileAYaw,p.yaw);Assert.AreEqual(v.pitch,p.pitch);
   Assert.AreEqual(v.verticalFov,p.verticalFov);Assert.AreEqual(v.distance,p.distance);
   Assert.AreEqual(0,(p.pivotOffset-(new Vector3(1,0,0)*v.screenUp+Vector3.up*v.lift)).magnitude,1e-4f,"yaw 90: screen up = +x, plus the lift");
   Assert.AreEqual(ChapterCameraShots.FallbackYaw,ChapterCameraShots.Preset(ChapterShot.Far,"B").yaw,"a tile without an entry keeps the boss yaw");
   Assert.AreEqual(ChapterCameraShots.TileAYaw-ChapterCameraShots.LightAuthoredYaw,ChapterCameraShots.LightYawDelta("A"));
   Assert.AreEqual(ChapterShot.Mid,ChapterCameraShots.Default);
   Assert.AreEqual(ChapterShot.Far,ChapterCameraShots.Next(ChapterShot.Mid));Assert.AreEqual(ChapterShot.Near,ChapterCameraShots.Next(ChapterShot.Far));
   Assert.AreEqual("기본",ChapterCameraShots.Label(ChapterShot.Mid));
  }

  [Test] public void Rig_leans_toward_the_facing_without_turning(){
   var go=new GameObject("chapter lead rig");var camGo=new GameObject("cam");
   try{
    var cam=camGo.AddComponent<Camera>();cam.aspect=Aspect;var rig=go.AddComponent<BattleCameraController>();rig.Bind(cam);rig.externallyDriven=true;
    ChapterCamera.Configure(rig,"A",ChapterShot.Mid);rig.SetPose(Vector3.zero,1,0,0);rig.FacingWorld=new Vector2(0,1);
    for(int i=0;i<200;i++)rig.Tick(.05f);
    Assert.AreEqual(ChapterCameraShots.Mid.lead,rig.CurrentLead.z,.02f,"settled lead toward +z");Assert.AreEqual(0,rig.CurrentLead.x,.02f);
    Assert.AreEqual(ChapterCameraShots.Mid.lead,rig.transform.position.z,.05f,"follow point = feet + lead (+ screen-up shift on x)");
    Assert.AreEqual(ChapterCameraShots.Mid.screenUp,rig.transform.position.x,.05f);
    var e=rig.transform.eulerAngles;Assert.AreEqual(ChapterCameraShots.TileAYaw,e.y,.01f);Assert.AreEqual(ChapterCameraShots.Mid.pitch,e.x,.01f);
    rig.FacingWorld=new Vector2(-1,0);rig.Tick(.05f);
    Assert.Greater(rig.CurrentLead.z,ChapterCameraShots.Mid.lead*.8f,"a turn eases the lead (no snap)");
    Assert.AreEqual(ChapterCameraShots.TileAYaw,rig.transform.eulerAngles.y,.01f,"yaw fixed");
    rig.quarterLead=0;rig.Tick(.05f);Assert.AreEqual(Vector3.zero,rig.CurrentLead,"lead off");
   }finally{Object.DestroyImmediate(go);Object.DestroyImmediate(camGo);}
  }

  [TestCase(ChapterShot.Near)] [TestCase(ChapterShot.Mid)] [TestCase(ChapterShot.Far)]
  public void Town_walk_keeps_the_field_shot_depth_and_hero_scale(ChapterShot shot){
   var go=new GameObject("field and town camera");
   try{
    var camera=new GameObject("camera").AddComponent<Camera>();camera.rect=new Rect(0,0,1,RectHeight);camera.aspect=Aspect;
    var rig=go.AddComponent<BattleCameraController>();rig.Bind(camera);rig.externallyDriven=true;
    var foot=Vector3.zero;var head=Vector3.up*ChapterCameraShots.HeroHeight;
    void Settle(string tile,Vector2 facing){
     ChapterCamera.Configure(rig,tile,shot);rig.SetPose(foot,1,0,0);rig.FacingWorld=facing;rig.Tick(.05f);
    }
    float PixelHeight()=>camera.WorldToViewportPoint(head).y-camera.WorldToViewportPoint(foot).y;
    Settle("A",Vector2.up);
    var rotation=camera.transform.rotation;float scale=PixelHeight(),depth=camera.WorldToViewportPoint(foot).z,zoom=rig.CurrentDistance,fov=camera.fieldOfView;
    foreach(var facing in new[]{Vector2.right,Vector2.left,Vector2.up,Vector2.down}){
     Settle("hub",facing);
     Assert.That(Quaternion.Angle(rotation,camera.transform.rotation),Is.LessThan(.001f));
     Assert.AreEqual(zoom,rig.CurrentDistance,.001f);Assert.AreEqual(fov,camera.fieldOfView,.001f);
     Assert.AreEqual(depth,camera.WorldToViewportPoint(foot).z,.001f);Assert.AreEqual(scale,PixelHeight(),.0001f);
     Assert.AreEqual(facing.y*ChapterCameraShots.Values(shot).lead,rig.CurrentLead.z,.001f);
    }
    Settle("A",Vector2.right);
    Assert.AreEqual(ChapterCameraShots.Values(shot).lead,rig.CurrentLead.x,.001f);
   }finally{Object.DestroyImmediate(go);}
  }

  static ChapterMapView KernelMap(){
   var source=Resources.Load<TextAsset>("ChapterCombatKernel.js");Assert.IsNotNull(source);
   using(var e=new Engine()){
    e.Execute(source.text);var boot=RpgSession.ChapterBoot(111,-1,new JObject{{"skills",new JArray()}}).ToString(Formatting.None);
    var first=JObject.Parse(e.Invoke(e.GetValue("stageInitialize"),JsValue.Undefined,new JsValue[]{boot}).ToString());
    var map=first["map"] as JObject;Assert.IsNotNull(map);return new ChapterMapView(map);
   }
  }

  [Test] public void Road_mask_covers_the_corridors_and_leaves_the_meadow(){
   var map=KernelMap();var mask=new ChapterPathMask(map);Assert.Greater(mask.SegmentCount,10);
   foreach(var c in map.Corridors){
    for(int i=1;i<c.points.Length;i++)for(int k=0;k<=4;k++){
     var p=Vector3.Lerp(c.points[i-1],c.points[i],k/4f);
     Assert.AreEqual(1,mask.Weight(p.x,p.z),1e-4f,c.region+" centre line is earth");Assert.IsTrue(mask.Hides(p),"no grass on the centre line");
    }
    // 1e2: the earth covers most of the walkable band, so a hero steered off the centre line still walks on it.
    for(int i=1;i<c.points.Length;i++){
     var s0=c.points[i-1];var s1=c.points[i];var mid=(s0+s1)*.5f;var across=new Vector3(-(s1.z-s0.z),0,s1.x-s0.x).normalized;
     foreach(float sign in new[]{-1f,1f}){
      var core=mid+across*sign*(c.halfWidth*ChapterPathMask.CoreFraction-ChapterPathMask.EdgeNoise);
      Assert.AreEqual(1,mask.Weight(core.x,core.z),1e-4f,c.region+" full earth to CoreFraction of the half width");Assert.IsTrue(mask.Hides(core));
      if(c.halfWidth*(ChapterPathMask.EdgeFraction-1)>ChapterPathMask.EdgeNoise){var rim=mid+across*sign*c.halfWidth;Assert.Greater(mask.Weight(rim.x,rim.z),0f,c.region+" earth reaches the walkable edge");}
     }
    }
   }
   int checkedPoints=0;
   for(float x=mask.Bounds.xMin;x<=mask.Bounds.xMax;x+=.7f)for(float z=mask.Bounds.yMin;z<=mask.Bounds.yMax;z+=.7f){
    float nearest=float.MaxValue;var p=new Vector2(x,z);
    foreach(var c in map.Corridors){
     for(int i=1;i<c.points.Length;i++){
      var s0=new Vector2(c.points[i-1].x,c.points[i-1].z);var s1=new Vector2(c.points[i].x,c.points[i].z);
      nearest=Mathf.Min(nearest,ChapterPathMask.SegmentDistance(p,s0,s1)-c.halfWidth*ChapterPathMask.EdgeFraction);
     }
     for(int i=0;i<c.clearings.Length;i++)nearest=Mathf.Min(nearest,Vector2.Distance(p,new Vector2(c.clearings[i].x,c.clearings[i].z))-c.clearingHalfWidths[i]*ChapterPathMask.ClearingEdge);
    }
    if(nearest<ChapterPathMask.EdgeNoise+.01f)continue;checkedPoints++;
    Assert.AreEqual(0,mask.Weight(x,z),"meadow beyond every earth edge (+ wobble) keeps no earth at "+x+","+z);
    Assert.IsFalse(mask.Hides(new Vector3(x,0,z)),"meadow grass stays");
   }
   Assert.Greater(checkedPoints,100);
   var edge=map.Corridors[0];var a=edge.points[0];var b=edge.points[1];var n=new Vector3(-(b.z-a.z),0,b.x-a.x).normalized;
   var side=(a+b)*.5f+n*edge.halfWidth*.75f;Assert.AreEqual(mask.Hides(side),mask.Hides(side),"thinning is deterministic");
  }
 }
}
