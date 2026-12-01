using System.Collections.Generic;
using Jint;
using Jint.Native;
using NUnit.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // Map collision plan 2 (maintenance/chapter1-map-collision-20261130): the tile map's walk margins, obstacles and scenery edits, and
 // ChapterSceneryEdits (hide / move / ground decor with Restore, streamed chunks).
 public sealed class ChapterSceneryEditsTests {
  static JObject KernelMap(){
   var source=Resources.Load<TextAsset>("TrainingCombatKernel.js");Assert.IsNotNull(source);
   using(var e=new Engine()){
    e.Execute(source.text);var boot=RpgSession.ChapterBoot(111,-1,new JObject{{"skills",new JArray()}});
    var first=JObject.Parse(e.Invoke(e.GetValue("stageInitialize"),JsValue.Undefined,new JsValue[]{boot.ToString(Formatting.None)}).ToString());
    return (JObject)first["map"];
   }
  }

  [Test] public void Kernel_map_carries_margins_obstacles_cut_and_edits(){
   var map=new ChapterMapView(KernelMap());
   var ridge=map.Corridors.Find(c=>c.region=="ridge");var a2=map.Corridors.Find(c=>c.region=="a2");
   Assert.AreEqual(1.9f,ridge.halfWidth,1e-4f);Assert.AreEqual(1.5f,ridge.margin,1e-4f);Assert.AreEqual(1.85f,a2.halfWidth,1e-4f);
   // ridge margin only at tile X >= 37 (world x = 37 - 10.07671); no z clip
   Assert.AreEqual(37-10.07671f,ridge.minX,1e-3f);Assert.IsTrue(float.IsNegativeInfinity(ridge.minZ));Assert.IsTrue(float.IsNegativeInfinity(a2.minX));
   Assert.AreEqual(1,map.MarginCuts.Count);Assert.AreEqual(6.5f,map.MarginCuts[0].radius,1e-4f);
   Assert.IsTrue(map.TryMarker("F",out var f));Assert.AreEqual(0,Vector2.Distance(new Vector2(f.x,f.z),new Vector2(map.MarginCuts[0].position.x,map.MarginCuts[0].position.z)),1e-4f);
   int props=map.Obstacles.FindAll(o=>o.height>=0).Count;Assert.AreEqual(126+32+142,props,"8 circles + 5 fence rails as chains + 32 boundary circles (U3) + 142 boundary fill circles (combo6-boundary)");
   Assert.AreEqual(139+126+32+142,map.Obstacles.Count);Assert.AreEqual(246+142,map.Edits.Boundary.Count,"U3 boundary placements + the fill");
   Assert.IsNotNull(map.Edits);Assert.AreEqual(28,map.Edits.Hide.Count);Assert.AreEqual(7,map.Edits.Moves.Count);
   Assert.AreEqual(5,map.Edits.GroundDecor.Count);Assert.AreEqual(4,map.Edits.Gates.Count);
   // csv-16 (tile 54.40, 31.14) -> (54.35, 34.66), yaw 180
   var m=map.Edits.Moves.Find(x=>x.piece.id=="csv-16");Assert.AreEqual("PT_Medieval_Village_Fence_02",m.piece.name);Assert.AreEqual(180,m.yaw,1e-4f);
   Assert.AreEqual(54.35f-10.07671f,m.to.x,1e-3f);Assert.AreEqual(34.66f-42.186172f,m.to.z,1e-3f);
  }

  static Transform Prop(Transform parent,string name,float x,float z,float yaw=0){
   var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.SetPositionAndRotation(new Vector3(x,0,z),Quaternion.Euler(0,yaw,0));return go.transform;
  }
  static ChapterSceneryEditData Data(){
   var d=new ChapterSceneryEditData();
   d.Hide.Add(new ChapterSceneryEditData.Piece{id="h",name="Fence_02",at=new Vector3(1,5,1)});
   d.Hide.Add(new ChapterSceneryEditData.Piece{id="c",name="Shrub",at=new Vector3(20,0,20)});
   d.Moves.Add(new ChapterSceneryEditData.Move{piece=new ChapterSceneryEditData.Piece{id="m",name="Rock",at=new Vector3(5,0,5)},to=new Vector3(6,0,8),yaw=90});
   d.GroundDecor.Add(new ChapterSceneryEditData.Decor{kind="mushroom",at=new Vector3(9,0,9),tolerance=.02f});
   return d;
  }

  [Test] public void Edits_hide_and_move_by_name_and_pivot_then_restore(){
   var root=new GameObject("map").transform;
   try{
    var group=new GameObject("Fence").transform;group.SetParent(root,false);
    var hit=Prop(group,"Fence_02",1.03f,.98f);var child=Prop(hit,"Fence_02",1.03f,.98f);var other=Prop(group,"Fence_02 (4)",1.01f,1.01f);
    var far=Prop(group,"Fence_02",3,3);var rock=Prop(root,"Rock",5,5,30);var mush=Prop(root,"PT_Caesars_Mushroom_01 (2)",9.01f,9);
    var mushFar=Prop(root,"PT_Caesars_Mushroom_01 (3)",9.05f,9);
    var edits=new ChapterSceneryEdits(Data(),p=>p.x*.1f);edits.AddRoot(root);
    Assert.IsTrue(hit.gameObject.activeSelf,"nothing changes before SetShown(true)");
    edits.SetShown(true);
    Assert.IsFalse(hit.gameObject.activeSelf,"name + pivot (planar, 5 cm)");Assert.IsTrue(child.gameObject.activeSelf,"a matched prop's children are not matched again");
    Assert.IsTrue(other.gameObject.activeSelf,"another name at the same pivot is kept");Assert.IsTrue(far.gameObject.activeSelf,"same name elsewhere is kept");
    Assert.AreEqual(new Vector3(6,.6f-.5f,8).ToString("F3"),rock.position.ToString("F3"),"moved, same height above the ground");
    Assert.AreEqual(90,rock.eulerAngles.y,1e-3f);
    Assert.IsFalse(mush.gameObject.activeSelf,"ground decor by kind + 2 cm");Assert.IsTrue(mushFar.gameObject.activeSelf,"5 cm off is kept");
    Assert.AreEqual(1,edits.HiddenCount);Assert.AreEqual(1,edits.MovedCount);Assert.AreEqual(1,edits.DecorCount);
    edits.SetShown(false);
    Assert.IsTrue(hit.gameObject.activeSelf&&mush.gameObject.activeSelf);Assert.AreEqual(new Vector3(5,0,5),rock.position);Assert.AreEqual(30,rock.eulerAngles.y,1e-3f);
    edits.SetShown(true);Assert.IsFalse(hit.gameObject.activeSelf,"on again");Assert.AreEqual(1,edits.MovedCount);
   }finally{Object.DestroyImmediate(root.gameObject);}
  }

  [Test] public void Streamed_chunks_are_edited_when_they_load_and_forgotten_when_they_unload(){
   var env=new GameObject("env").transform;
   try{
    var edits=new ChapterSceneryEdits(Data(),null);edits.SetShown(true);
    var chunk=new GameObject("chunk").transform;chunk.SetParent(env,false);var shrub=Prop(chunk,"Shrub(Clone)",20,20.01f);var keep=Prop(chunk,"Shrub (2)(Clone)",20,20);
    edits.AddRoot(chunk);Assert.IsFalse(shrub.gameObject.activeSelf,"a chunk loaded while shown is edited at once ((Clone) suffix)");
    Assert.IsTrue(keep.gameObject.activeSelf);
    edits.RemoveRoot(chunk);Object.DestroyImmediate(chunk.gameObject);
    edits.SetShown(false);edits.SetShown(true);Assert.AreEqual(0,edits.HiddenCount,"the unloaded chunk is gone from the edits");
    var again=new GameObject("chunk again").transform;again.SetParent(env,false);var shrub2=Prop(again,"Shrub(Clone)",20,20);edits.AddRoot(again);
    Assert.IsFalse(shrub2.gameObject.activeSelf,"a reloaded chunk is edited again");
    edits.Dispose();Assert.IsTrue(shrub2.gameObject.activeSelf,"Dispose restores");
   }finally{Object.DestroyImmediate(env.gameObject);}
  }

  // Every edit of A finds exactly one prop in the real scenery (the central map prefab and all its streamed chunks).
  [Test] public void Every_A_edit_finds_one_prop_in_the_nature_map_and_chunks(){
   var map=new ChapterMapView(KernelMap());var root=new GameObject("nature edits test").transform;
   try{
    var prefab=Resources.Load<GameObject>("NatureAuthoredMap");Assert.IsNotNull(prefab);var roots=new List<Transform>{Object.Instantiate(prefab,root,false).transform};
    var layout=Resources.Load<TextAsset>("NatureAuthoredLayout");Assert.IsNotNull(layout);
    foreach(var row in JArray.Parse(layout.text)){var chunk=Resources.Load<GameObject>((string)row["path"]);if(chunk)roots.Add(Object.Instantiate(chunk,root,false).transform);}
    var edits=new ChapterSceneryEdits(map.Edits,null);foreach(var r in roots)edits.AddRoot(r);edits.SetShown(true);
    Assert.AreEqual(28,edits.HiddenCount,"hide: 28 props, one each");Assert.AreEqual(7,edits.MovedCount,"move: 7");Assert.AreEqual(5,edits.DecorCount,"mushrooms: 5");
    edits.Dispose();
   }finally{Object.DestroyImmediate(root.gameObject);}
  }
 }
}
