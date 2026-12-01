using Jint;
using Jint.Native;
using NUnit.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // Zone-10 arena inner rocks (BRIEF_STORM_BOSSROCKS_KO.md B): the rocks Unity shows stand on the kernel circles of the bundled kernel's
 // map (rpg-zone-ten-rocks.ts), one per circle, as wide as the circle says (radius = 0.42 x diameter).
 public sealed class ZoneTenInnerRocksTests {
  static string Call(Engine e,JsValue f,string v)=>e.Invoke(f,JsValue.Undefined,new JsValue[]{v}).ToString();
  static bool IsArena(JToken m)=>m is JObject o&&(bool?)o["zoneTenArena"]==true;
  static JObject ArenaMap(){
   var source=Resources.Load<TextAsset>("TrainingCombatKernel.js");Assert.IsNotNull(source);
   var boot=new JObject{{"mode","mount"},{"seed",111},{"referencePreview",true},{"previewZone",9},{"traversalProfile","source-run-v2"},
    {"heroKit","pink-iai"},{"build",new JObject{{"skills",new JArray()}}}};
   var input=new JObject{{"x",0},{"y",0},{"auto",false},{"paused",false},{"readyZone",9},{"readyBoss",true}};
   var step=new JObject{{"steps",5},{"input",input},{"commands",new JArray()},{"snapshot",true}}.ToString(Formatting.None);
   var e=new Engine();e.Execute(source.text);
   try{
    var s=JObject.Parse(Call(e,e.GetValue("stageInitialize"),boot.ToString(Formatting.None)));
    for(int i=0;i<200&&!IsArena(s["map"]);i++)s=JObject.Parse(Call(e,e.GetValue("stageAdvance"),step));
    return IsArena(s["map"])?(JObject)s["map"]:null;
   }finally{e.Dispose();}
  }
  static bool Inner(JToken o)=>((string)o["source"]??"").StartsWith(ZoneTenInnerRocks.Prefix);
  [Test] public void Inner_rocks_stand_on_the_kernel_circles(){
   var map=ArenaMap();Assert.IsNotNull(map,"zone-10 arena map from the kernel bundle");
   int circles=0;foreach(var o in (JArray)map["obstacles"])if(Inner(o))circles++;
   Assert.AreEqual(9,circles,"kernel inner rock circles");
   var root=new GameObject("inner rocks test root");
   try{
    Assert.AreEqual(9,ZoneTenInnerRocks.Ensure(root.transform,map));Assert.AreEqual(9,ZoneTenInnerRocks.Ensure(root.transform,map),"built once");
    var holder=root.transform.Find(ZoneTenInnerRocks.Holder);Assert.IsNotNull(holder);
    foreach(var o in (JArray)map["obstacles"])if(Inner(o))Check(holder,o);
    // Re-enabling the zone runs SourceEnvironmentProps over it: the rocks stay as placed, nothing is swapped or hidden.
    SourceEnvironmentProps.Apply(root.transform);Assert.AreEqual(9,holder.childCount,"no source visual added");
    foreach(var r in holder.GetComponentsInChildren<Renderer>(true))Assert.IsFalse(r.forceRenderingOff,r.name+" still drawn");
   }finally{Object.DestroyImmediate(root);}
   var empty=new GameObject("no inner rocks");
   try{
    Assert.AreEqual(0,ZoneTenInnerRocks.Ensure(null,map));
    Assert.AreEqual(0,ZoneTenInnerRocks.Ensure(empty.transform,new JObject{{"obstacles",new JArray()}}));
    Assert.IsNull(empty.transform.Find(ZoneTenInnerRocks.Holder));
   }finally{Object.DestroyImmediate(empty);}
  }
  static void Check(Transform holder,JToken o){
   var name=(string)o["source"];var g=holder.Find(name);Assert.IsNotNull(g,name);
   var rr=g.GetComponentsInChildren<Renderer>(true);Assert.Greater(rr.Length,0);
   var b=rr[0].bounds;foreach(var r in rr)b.Encapsulate(r.bounds);
   float x=(float)o["x"]/100,z=((float)o["y"]-5000)/100,diameter=(float)o["radius"]/42,height=(float)o["height"]/100,bottom=(float)o["baseElevation"]/100;
   Assert.AreEqual(x,b.center.x,.01f,name+" x");Assert.AreEqual(z,b.center.z,.01f,name+" z");Assert.AreEqual(bottom,b.min.y,.01f,name+" bottom");
   Assert.AreEqual(height,b.size.y,.02f,name+" height");Assert.AreEqual((float)o["yaw"],g.eulerAngles.y,.01f,name+" yaw");
   // Footprint, measured unturned: diameter = radius / 0.42 on both ground axes.
   var turn=g.rotation;g.rotation=Quaternion.identity;var u=rr[0].bounds;foreach(var r in rr)u.Encapsulate(r.bounds);g.rotation=turn;
   Assert.AreEqual(diameter,u.size.x,.01f,name+" width x");Assert.AreEqual(diameter,u.size.z,.01f,name+" width z");
   Assert.IsNotNull(g.GetComponent<BattleOccluder>(),name+" fades like the boulders");Assert.AreEqual(30,g.gameObject.layer);
   foreach(var c in g.GetComponentsInChildren<Collider>(true))Assert.IsFalse(c.enabled,name+" no physics collider (the kernel circle blocks)");
  }
 }
}
