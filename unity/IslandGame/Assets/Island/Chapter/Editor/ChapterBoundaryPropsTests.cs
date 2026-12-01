using System.Collections.Generic;
using Jint;
using Jint.Native;
using NUnit.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // U3 (phone feedback #4): the visible walk boundary. Kernel map -> placements, the template bundle, and ChapterBoundaryProps
 // (nearest-chunk streaming, pivot on the ground, yaw, uniform scale, show / hide, chunk unload).
 public sealed class ChapterBoundaryPropsTests {
  static JObject KernelMap(){
   var source=Resources.Load<TextAsset>("TrainingCombatKernel.js");Assert.IsNotNull(source);
   using(var e=new Engine()){
    e.Execute(source.text);var boot=RpgSession.ChapterBoot(111,-1,new JObject{{"skills",new JArray()}});
    var first=JObject.Parse(e.Invoke(e.GetValue("stageInitialize"),JsValue.Undefined,new JsValue[]{boot.ToString(Formatting.None)}).ToString());
    return (JObject)first["map"];
   }
  }

  // Boundary fill (combo6-boundary 2026-11-30, level_A_v2/boundary_fill_A.json): 142 more placements bf-001..142 of the same plain
  // sources, every one a kernel circle, appended after the design's 246.
  [Test] public void Kernel_map_carries_246_design_and_142_fill_placements_with_their_circles(){
   var map=new ChapterMapView(KernelMap());var b=map.Edits.Boundary;Assert.AreEqual(246+142,b.Count);
   Assert.AreEqual(246,b.FindAll(x=>x.id.StartsWith("bd-")).Count);Assert.AreEqual(142,b.FindAll(x=>x.id.StartsWith("bf-")).Count);
   foreach(var f in b.FindAll(x=>x.id.StartsWith("bf-")))Assert.IsTrue(map.Obstacles.Exists(x=>Mathf.Abs(x.position.x-f.at.x)<1e-3f&&Mathf.Abs(x.position.z-f.at.z)<1e-3f),f.id+" has its circle");
   // bd-001 PT_Pine_Tree_03_green at tile (44.837, 54.203), yaw 72, scale 0.619 (tile origin -10.07671, -42.186172)
   var p=b.Find(x=>x.id=="bd-001");Assert.AreEqual("PT_Pine_Tree_03_green",p.source);Assert.AreEqual(72,p.yaw,1e-4f);Assert.AreEqual(.619f,p.scale,1e-5f);
   Assert.AreEqual(44.837f-10.07671f,p.at.x,1e-3f);Assert.AreEqual(54.203f-42.186172f,p.at.z,1e-3f);
   // bd-010 (kernel=true): a circle r 0.429 m at its pivot, height 0.515 m
   var q=b.Find(x=>x.id=="bd-010");var o=map.Obstacles.Find(x=>Mathf.Abs(x.position.x-q.at.x)<1e-3f&&Mathf.Abs(x.position.z-q.at.z)<1e-3f);
   Assert.AreEqual(.429f,o.radius,1e-4f);Assert.AreEqual(.515f,o.height,1e-4f);
  }

  [Test] public void Template_bundle_has_every_source_upright_from_the_plain_chunks(){
   var a=ChapterBoundaryAssets.Load();Assert.IsNotNull(a,"Resources/"+ChapterBoundaryAssets.ResourcePath);
   var map=new ChapterMapView(KernelMap());var sources=new HashSet<string>();foreach(var p in map.Edits.Boundary)sources.Add(p.source);
   Assert.AreEqual(10,sources.Count);
   foreach(var s in sources){var t=a.Find(s);Assert.IsNotNull(t,s);Assert.AreEqual(s,ChapterBoundaryAssetsSetup.SourceName(t.name),s+" template name");
    Assert.IsNotNull(t.GetComponentInChildren<Renderer>(true),s+" renders");var e=t.transform.localEulerAngles;
    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0,e.x))+Mathf.Abs(Mathf.DeltaAngle(0,e.z)),.5f,s+" upright");}
  }

  static ChapterSceneryEditData.Placement P(string id,string source,float x,float z,float yaw,float scale)=>
   new ChapterSceneryEditData.Placement{id=id,source=source,at=new Vector3(x,7,z),yaw=yaw,scale=scale};

  [Test] public void Placements_stream_with_the_nearest_chunk_on_the_ground(){
   var template=new GameObject("PT_Ore_Rock_01(Clone)");template.transform.localScale=Vector3.one*1.08f;template.transform.rotation=Quaternion.Euler(0,33,0);
   var mesh=GameObject.CreatePrimitive(PrimitiveType.Cube);mesh.name="PT_Ore_Rock_01_LOD0";mesh.transform.SetParent(template.transform,false);
   var chunkA=new GameObject("0_0(Clone)").transform;var chunkB=new GameObject("1_0(Clone)").transform;var other=new GameObject("map").transform;
   try{
    var centers=new List<Vector3>{new Vector3(6,0,6),new Vector3(18,0,6)};
    var list=new List<ChapterSceneryEditData.Placement>{P("a","PT_Ore_Rock_01",5,5,90,.5f),P("b","PT_Ore_Rock_01",13,6,0,2f),P("c","Missing",17,6,0,1)};
    Vector3? Center(Transform t)=>t==chunkA?centers[0]:t==chunkB?centers[1]:(Vector3?)null;
    var props=new ChapterBoundaryProps(list,s=>s=="PT_Ore_Rock_01"?template:null,centers,Center,p=>p.x*.1f);
    Assert.AreEqual(1,props.MissingTemplates);
    props.AddRoot(other);Assert.AreEqual(0,props.Live,"not a chunk");
    props.AddRoot(chunkA);Assert.AreEqual(1,props.Live);var boxA=chunkA.Find(ChapterBoundaryProps.ContainerName);Assert.IsNotNull(boxA);
    var a=boxA.GetChild(0);Assert.AreEqual("PT_Ore_Rock_01(Clone)",a.name);
    Assert.Less(Vector3.Distance(new Vector3(5,.5f,5),a.position),1e-4f,"pivot on the ground (ground(p) = 0.1 x)");
    Assert.AreEqual(90,a.eulerAngles.y,1e-3f);Assert.AreEqual(0,Quaternion.Angle(a.rotation,Quaternion.Euler(0,90,0)),1e-3f,"yaw only");
    Assert.Less(Vector3.Distance(Vector3.one*.5f,a.lossyScale),1e-4f,"uniform scale of the source (the template's own 1.08 is not kept)");
    Assert.AreEqual(ChapterBoundaryProps.SceneryLayer,a.GetChild(0).gameObject.layer);Assert.IsNotNull(a.GetComponent<BattleOccluder>());
    props.AddRoot(chunkB);Assert.AreEqual(2,props.Live,"b (13, 6) is nearer chunk B (18, 6) than A (6, 6); c has no template");
    Assert.AreEqual(1.3f,chunkB.Find(ChapterBoundaryProps.ContainerName).GetChild(0).position.y,1e-4f);
    props.SetShown(false);Assert.IsFalse(boxA.gameObject.activeSelf);props.SetShown(true);Assert.IsTrue(boxA.gameObject.activeSelf);
    props.RemoveRoot(chunkA);Assert.AreEqual(1,props.Live,"unloaded with chunk A");
   }finally{Object.DestroyImmediate(template);Object.DestroyImmediate(chunkA.gameObject);Object.DestroyImmediate(chunkB.gameObject);Object.DestroyImmediate(other.gameObject);}
  }
 }
}
