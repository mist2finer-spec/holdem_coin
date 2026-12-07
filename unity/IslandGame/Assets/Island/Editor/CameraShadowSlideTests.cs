using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace IslandGame.Tests {
 // camera-shadow-slide brief (2026-11-23, user): (1) the quarter-view zoom stays at the "hero next to the boss" level whatever the
 // hero-boss gap; (2) the contact shadow stays on the ground under a jumping hero (it rode up with the actor root); (3) the kit hair mesh
 // carried three stray head-weighted chips ~15-20 cm below the hair that popped out behind the back in the slide pose; #33 removed
 // them from the glb, and the display-side drop stays as a safety net.
 public sealed class CameraShadowSlideTests {
  // The zone-10 kit boss quarter preset (pitch 55, yaw 55, fov 12, distance 28) these zoom checks were tuned on; the preset left
  // Battle3DView with the zone-10 boss (cleanup 5, 2026-12-07). The rig's fixed quarter zoom is still what the chapter tile shots use.
  static readonly BattleCameraController.Preset Q=new BattleCameraController.Preset(55,55,12,28,new Vector3(-.8f,.8f,0));
  static (float dist,float fov,bool heroIn) Quarter(float bossGap,float fixedDistance,bool warning){
   var rigGo=new GameObject("rig fixed zoom test");var camGo=new GameObject("cam");camGo.transform.SetParent(rigGo.transform,false);var cam=camGo.AddComponent<Camera>();
   var q=Q;var right=Quaternion.Euler(0,q.yaw,0)*Vector3.right;
   var bossGo=GameObject.CreatePrimitive(PrimitiveType.Cube);var bossRoot=new GameObject("boss root").transform;bossRoot.position=right*bossGap;bossGo.transform.position=bossRoot.position+Vector3.up*1.6f;bossGo.transform.localScale=new Vector3(2.4f,3.2f,2.4f);bossGo.transform.SetParent(bossRoot,true);
   try{
    cam.aspect=1080f/2340f;var rig=rigGo.AddComponent<BattleCameraController>();rig.Bind(cam);rig.externallyDriven=true;rig.maxBossDistance=40;rig.quarter=q;rig.heroCentricBoss=true;rig.fixedQuarterDistance=fixedDistance;
    rig.SetPose(Vector3.zero,1,0,0);rig.SetViewMode(ViewMode.QuarterView,bossRoot);rig.ResetPose();
    // a warning disc 6 m away from the hero (would push an auto-framed camera out)
    if(warning){rig.WarningActive=true;rig.WarningBounds=new Bounds(-right*6+Vector3.up*.05f,new Vector3(3f,.1f,3f));}
    for(int i=0;i<240;i++)rig.Tick(1/60f);
    bool In(Vector3 p){var v=cam.WorldToViewportPoint(p);return v.z>0&&v.x>=0&&v.x<=1&&v.y>=0&&v.y<=1;}
    return (rig.CurrentDistance,cam.fieldOfView,In(Vector3.zero)&&In(Vector3.up*1.2f));
   }finally{Object.DestroyImmediate(rigGo);Object.DestroyImmediate(bossRoot.gameObject);}
  }
  [Test] public void Fixed_quarter_zoom_keeps_the_close_distance_at_any_boss_gap(){
   float close=Quarter(1,0,false).dist;var lines=new List<string>{$"auto close {close:F2}"};
   foreach(float gap in new[]{1f,4f,7f,10f})foreach(bool warn in new[]{false,true}){
    var auto=Quarter(gap,0,warn);var fix=Quarter(gap,Q.distance,warn);lines.Add($"gap {gap} warn {warn}: auto {auto.dist:F2} fixed {fix.dist:F2} fov {fix.fov:F2}/{auto.fov:F2}");
    Assert.AreEqual(Q.distance,fix.dist,.02f,$"fixed zoom at gap {gap} warning {warn}");Assert.AreEqual(auto.fov,fix.fov,.001f,"same lens");Assert.IsTrue(fix.heroIn,"hero in view");
   }
   TestContext.WriteLine(string.Join("\n",lines));
   Assert.AreEqual(close,Q.distance,.05f,"the fixed value is the auto distance with the hero next to the boss");
   Assert.Greater(Quarter(10,0,false).dist,close+2,"control: auto framing zooms out for a far boss (what the user saw)");
  }
  [Test] public void Fixed_quarter_zoom_does_not_touch_the_side_view(){
   float Side(float fixedDistance){var rigGo=new GameObject("rig side test");var camGo=new GameObject("cam");camGo.transform.SetParent(rigGo.transform,false);var cam=camGo.AddComponent<Camera>();
    try{cam.aspect=1080f/2340f;var rig=rigGo.AddComponent<BattleCameraController>();rig.Bind(cam);rig.externallyDriven=true;rig.quarter=Q;rig.fixedQuarterDistance=fixedDistance;
     rig.SetPose(Vector3.zero,1,0,0);rig.SetViewMode(ViewMode.Side25D);rig.ResetPose();for(int i=0;i<120;i++){rig.SetPose(new Vector3(i*.05f,0,0),1,0,3);rig.Tick(1/60f);}return rig.CurrentDistance*1000+cam.transform.position.x;}
    finally{Object.DestroyImmediate(rigGo);}}
   Assert.AreEqual(Side(0),Side(Q.distance),1e-4f);
  }
  [Test] public void Contact_shadow_stays_on_the_ground_and_shrinks_with_height(){
   var root=new GameObject("actor root");var shadow=new GameObject("Contact shadow").transform;shadow.SetParent(root.transform,false);var baseScale=new Vector3(.48f,.004f,.20f);
   try{
    foreach(float air in new[]{0f,.4f,1.03f}){
     root.transform.position=new Vector3(3,.25f+air,1); // ground .25 + jump height
     Battle3DView.PlaceContactShadow(shadow,baseScale,air);
     Assert.AreEqual(.25f+.005f,shadow.position.y,1e-4f,$"on the ground at air {air}");Assert.AreEqual(3f,shadow.position.x,1e-5f);Assert.AreEqual(1f,shadow.position.z,1e-5f);
     float k=shadow.localScale.x/baseScale.x;Assert.AreEqual(k,shadow.localScale.z/baseScale.z,1e-5f,"uniform in the ground plane");
     if(air==0)Assert.AreEqual(1f,k,1e-5f,"standing: unchanged");else Assert.Less(k,1f,"smaller in the air");
    }
   }finally{Object.DestroyImmediate(root);}
  }
  // #33 (art-lead, 2026-11-23): the glb itself dropped the three nape chips (SM_Hair 9833 -> 9819 vertices, 9874 -> 9866 triangles).
  // The source now has no stray island, so the display-side safety net drops nothing and every kit mesh is shown as imported.
  [Test] public void Kit_meshes_have_no_stray_islands_and_are_shown_as_imported(){
   var kit=Battle3DAssets.LoadKit();Assert.IsNotNull(kit,"kit asset");var lines=new List<string>();bool hair=false;
   foreach(var s in kit.hero.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
    var src=s.sharedMesh;Assert.IsNotNull(src,s.name+" mesh");Assert.IsTrue(src.isReadable,s.name+" readable (else the safety net cannot look)");
    var clean=Battle3DView.WithoutStrayIslands(src,out int removedVerts,out int removedTris);
    if(clean)Object.DestroyImmediate(clean);
    lines.Add($"{s.name}: {src.vertexCount} verts, stray {removedVerts} verts {removedTris} tris");
    Assert.IsNull(clean,$"{s.name}: no copy made, the imported mesh is used");Assert.AreEqual(0,removedVerts,s.name);Assert.AreEqual(0,removedTris,s.name);
    if(s.name=="SM_Hair")hair=true;
   }
   TestContext.WriteLine(string.Join("\n",lines));Assert.IsTrue(hair,"SM_Hair present");
  }
  // The safety net stays (brief #33): a small island far outside the main body is still dropped; near or bigger islands are kept.
  [Test] public void Stray_island_safety_net_still_drops_a_far_chip_only(){
   var v=new List<Vector3>();var t=new List<int>();
   void Grid(Vector3 o,int nx,int ny,float step){int b=v.Count;for(int y=0;y<ny;y++)for(int x=0;x<nx;x++)v.Add(o+new Vector3(x*step,y*step,0));
    for(int y=0;y+1<ny;y++)for(int x=0;x+1<nx;x++){int i=b+y*nx+x;t.AddRange(new[]{i,i+nx,i+1,i+1,i+nx,i+nx+1});}}
   Grid(Vector3.zero,10,10,.1f);            // main body 0.9 x 0.9 m
   Grid(new Vector3(.4f,-.3f,0),2,2,.02f);  // far chip: 4 vertices, 30 cm below -> dropped
   Grid(new Vector3(.4f,-.05f,0),2,2,.02f); // near chip: 4 vertices, 3-5 cm below -> kept
   Grid(new Vector3(.4f,-.6f,0),4,3,.02f);  // far but 12 vertices -> kept
   var m=new Mesh{name="stray test"};m.SetVertices(v);m.SetTriangles(t,0);
   try{
    var clean=Battle3DView.WithoutStrayIslands(m,out int rv,out int rt);Assert.IsNotNull(clean,"a copy is made");
    try{Assert.AreEqual(4,rv);Assert.AreEqual(2,rt);Assert.AreEqual(m.vertexCount,clean.vertexCount,"vertices kept");Assert.AreEqual(t.Count/3-2,clean.GetTriangles(0).Length/3);}
    finally{Object.DestroyImmediate(clean);}
   }finally{Object.DestroyImmediate(m);}
  }
 }
}
