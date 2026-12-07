using System.Linq;
using Jint;
using Jint.Native;
using NUnit.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // Chapter 1 A trial (1c, maintenance/chapter1-design-20261129): the Unity side reads the chapter snapshot / tile map only through
 // ChapterSnapshotView / ChapterMapView. These run the Assets kernel bundle (Jint, as StageCombatWorker) in boot mode "chapter".
 public sealed class ChapterSnapshotViewTests {
  sealed class Kernel : System.IDisposable {
   readonly Engine e=new Engine();public JObject Map;
   public Kernel(int forkSeed=-1,JObject build=null,string startRegion=null){
    var source=Resources.Load<TextAsset>("TrainingCombatKernel.js");Assert.IsNotNull(source);e.Execute(source.text);
    var boot=RpgSession.ChapterBoot(111,forkSeed,build??new JObject{{"skills",new JArray()}},startRegion);
    First=Parse(Call("stageInitialize",boot.ToString(Formatting.None)));}
   public JObject First;
   string Call(string f,string v)=>e.Invoke(e.GetValue(f),JsValue.Undefined,new JsValue[]{v}).ToString();
   JObject Parse(string json){if(string.IsNullOrEmpty(json))return null;var s=JObject.Parse(json);if(s["map"] is JObject m){Map=m;s.Remove("map");}return s;}
   public JObject Step(JObject input,JArray commands=null,int steps=5,bool snapshot=true)=>
    Parse(Call("stageAdvance",
     new JObject{{"steps",steps},{"input",input},{"commands",commands??new JArray()},{"snapshot",snapshot}}.ToString(Formatting.None)));
   public void Dispose(){e.Dispose();}
  }
  static JObject Input(bool auto,string readyTile="A",float x=0,float y=0){
   var i=new JObject{{"x",x},{"y",y},{"auto",auto},{"paused",false}};if(readyTile!=null)i["readyTile"]=readyTile;return i;
  }

  [Test] public void First_snapshot_and_tile_map_read_as_a_chapter_run(){
   using(var k=new Kernel()){
    var s=k.First;Assert.IsTrue(ChapterSnapshotView.IsChapter(s));Assert.AreEqual(ChapterSnapshotView.Protocol,(string)s["protocol"]);
    Assert.AreEqual("A",ChapterSnapshotView.Tile(s));Assert.AreEqual("loading",ChapterSnapshotView.Phase(s));
    Assert.AreEqual(ViewMode.QuarterView,NativeBattle.EncounterView(s),"chapter field = tile camera hint, not the zone rule");
    Assert.IsNull(s["routeZone"]);Assert.IsFalse(ChapterSnapshotView.IsChapter(new JObject{{"mountSunday",true}}));
    Assert.IsTrue(ChapterSnapshotView.IsChapterMap(k.Map));
    var map=new ChapterMapView(k.Map);Assert.AreEqual("A",map.Tile);Assert.AreEqual(ChapterTileEnvironment.NatureCentral,map.TileSource);
    Assert.IsTrue(ChapterTileEnvironment.Supports(map.TileSource));
    Assert.AreEqual(5,map.Corridors.Count);Assert.AreEqual(5,map.Gates.Count);Assert.Greater(map.Markers.Count,10);
    // F = tile-local (62, 32) m on the east bank (design 2026-11-30) + tile origin (-10.07671, -42.186172): world x 51.92, z -10.19
    // (kernel cm (5192.329, 3981.3828), z = (y - laneY) / 100); the elevation comes from the terrain table.
    Assert.IsTrue(map.TryMarker("F",out var f));Assert.AreEqual(51.92329f,f.x,1e-3f);Assert.AreEqual(-10.186172f,f.z,1e-3f);
    Assert.AreEqual(map.Ground(f.x,f.z),f.y,.02f,"marker elevation = the terrain table the kernel walks on");
    var fork=map.Gates.Find(g=>g.kind=="fork");Assert.AreEqual("F",fork.marker);
    Assert.AreEqual(1.4f,fork.radius,1e-4f);Assert.AreEqual(f.x,fork.position.x,1e-4f);
    var ridge=map.Corridors.Find(c=>c.region=="ridge");Assert.AreEqual(1.9f,ridge.halfWidth,1e-4f);Assert.AreEqual(4,ridge.points.Length);
   }
  }

  [Test] public void Loading_waits_for_readyTile_then_the_objective_text_follows_the_snapshot(){
   using(var k=new Kernel()){
    var s=k.Step(Input(true,null));Assert.AreEqual("loading",ChapterSnapshotView.Phase(s),"no readyTile: the kernel waits");
    s=k.Step(Input(true,"B"));Assert.AreEqual("loading",ChapterSnapshotView.Phase(s),"another tile id is ignored");
    s=k.Step(Input(true));Assert.AreEqual("combat",ChapterSnapshotView.Phase(s));
    var text=new ChapterHudText();Assert.IsTrue(text.Update(s));Assert.AreEqual("새풀고개",text.Region);
    Assert.AreEqual("pack",ChapterSnapshotView.ObjectiveKind(s));Assert.AreEqual("무리 정리 0/2 · 남은 몹 19",text.Objective);
    Assert.IsFalse(text.Update(s),"same values: no new strings");
    var packs=ChapterSnapshotView.RoutePacks(s).Properties().Select(p=>p.Name);
    CollectionAssert.AreEqual(new[]{"P1","P2","P4","P3","P3b","P5","P6","hollow-P0","b1-Q2","b2-Q3","b2-Q4",
     "b3-Q5","joinB-X","joinB-OUT","terrace-P6","terrace-P7","terrace-P9","boss-B"},packs);
   }
  }

  // TD 1c U1: the event objective state is read through ChapterSnapshotView (OOP rule 3), the HUD text only formats it.
  [Test] public void Event_objective_text_reads_the_state_through_the_view(){
   JObject Event(string state,float remaining)=>new JObject{{"chapterRun",true},{"region",new JObject{{"id","a2"},{"name","a2"}}},
    {"objective",new JObject{{"kind","event"},{"state",state},{"remaining",remaining}}}};
   var running=Event("running",11.94f);Assert.AreEqual("running",ChapterSnapshotView.ObjectiveState(running));
   Assert.IsNull(ChapterSnapshotView.ObjectiveState(new JObject{{"chapterRun",true}}));Assert.IsNull(ChapterSnapshotView.ObjectiveState(null));
   var text=new ChapterHudText();Assert.IsTrue(text.Update(running));Assert.AreEqual("사건 버티기 · 남은 12.0초",text.Objective);
   Assert.IsTrue(text.Update(Event("idle",4.25f)));Assert.AreEqual("표식으로 가서 버티기 · 4.3초",text.Objective);
  }

  // AUTO with the practice skills, as in the game (the trial hero HP, 500, is set for that run; with no skills AUTO loses about
  // 1,000 over the trial and dies on the way).
  static JObject PracticeSkills(){var skills=new JArray();foreach(var id in new[]{"spark","frostshot","lightningball","arcdischarge","",""})
   skills.Add(new JObject{{"activeId",id},{"enabled",id.Length>0},{"supportIds",new JArray()}});return new JObject{{"skills",skills}};}
  [Test] public void Auto_run_passes_both_forks_and_enters_the_playable_shelter(){
   using(var k=new Kernel(7,PracticeSkills())){
    var s=k.First;
    for(int i=0;i<3600&&ChapterSnapshotView.Phase(s)!="hub"&&ChapterSnapshotView.Status(s)=="playing";i++){
     string tile=(string)k.Map["chapterTile"];
     s=k.Step(Input(true,tile),null,5,i%5==4)??s;
    }
    Assert.AreEqual("playing",ChapterSnapshotView.Status(s));
    Assert.AreEqual("shelter",ChapterSnapshotView.Terminal(s));
    Assert.AreEqual("hub",ChapterSnapshotView.Phase(s));
    Assert.AreEqual(ChapterTileEnvironment.Willowford,(string)k.Map["tileSource"]);
    Assert.AreEqual(2,ChapterSnapshotView.RouteTaken(s).Count);
    Assert.AreEqual(9,ChapterSnapshotView.RouteSettled(s).Count);
    Assert.Greater(ChapterSnapshotView.Kills(s),80);
   }
  }

  // Lobby "보스" / "마을" (2026-12-06): the boot key startRegion puts a fresh run in the boss region (tile C) or the village hub.
  [Test] public void Lobby_boss_and_town_entries_start_the_run_in_the_boss_region_and_the_village(){
   Assert.IsNull(RpgSession.ChapterBoot(111,-1,null)["startRegion"],"시작 = the field entry");
   using(var k=new Kernel(-1,PracticeSkills(),RpgSession.StartBoss)){
    Assert.AreEqual("C",ChapterSnapshotView.Tile(k.First));Assert.AreEqual("boss",ChapterSnapshotView.RegionId(k.First));
    Assert.AreEqual("C",(string)k.Map["chapterTile"]);
   }
   using(var k=new Kernel(-1,PracticeSkills(),RpgSession.StartTown)){
    Assert.AreEqual(ChapterTileEnvironment.Willowford,(string)k.Map["tileSource"]);
    var s=k.Step(Input(true,"hub"));
    Assert.AreEqual("hub",ChapterSnapshotView.Phase(s));Assert.AreEqual("shelter",ChapterSnapshotView.Terminal(s));
    Assert.AreEqual("playing",ChapterSnapshotView.Status(s));
   }
  }

  [Test] public void Manual_fork_waits_and_takes_the_button_value(){
   using(var k=new Kernel()){
    JObject s=null;
    for(int i=0;i<1500;i++){s=k.Step(Input(true));if(ChapterSnapshotView.ObjectiveKind(s)=="exit"&&ChapterSnapshotView.RegionId(s)=="ridge")break;}
    Assert.AreEqual("exit",ChapterSnapshotView.ObjectiveKind(s),"ridge cleared under AUTO");
    var map=new ChapterMapView(k.Map);map.TryMarker("F",out var f);
    for(int i=0;i<600&&!ChapterSnapshotView.ForkWaiting(s);i++){
     var h=s["hero"];var d=new Vector2(f.x*100-(float)h["x"],(f.z*100+map.LaneY)-(float)h["y"]).normalized;
     s=k.Step(Input(false,"A",d.x,d.y),null,1);
    }
    Assert.IsTrue(ChapterSnapshotView.ForkWaiting(s),"AUTO off: the fork waits at F");Assert.AreEqual(3,ChapterSnapshotView.ForkChoiceCount(s));
    Assert.IsTrue(ChapterSnapshotView.ForkChoice(s,1,out var choice,out var icon,out var name));Assert.AreEqual(2,choice);
    Assert.IsFalse(string.IsNullOrEmpty(icon));Assert.IsFalse(string.IsNullOrEmpty(name));
    var text=new ChapterHudText();text.Update(s);Assert.AreEqual("갈림 · 갈 길을 고르세요",text.Objective);
    Assert.IsTrue(ChapterHudRules.ShowForkButtons(s,false),"1d: AUTO off -> picture buttons");
    Assert.IsFalse(ChapterHudRules.ShowForkButtons(s,true),"1d: the AUTO switch hides them at once");
    Assert.AreEqual(ChapterSnapshotView.ForkRegion(s,1),"a2");
    s=k.Step(Input(false),new JArray(new JObject{{"skill",0}}),1);Assert.IsTrue(ChapterSnapshotView.ForkWaiting(s),"other commands do not pass the fork");
    s=k.Step(Input(false),new JArray(new JObject{{"fork",choice}}),1);
    Assert.IsFalse(ChapterSnapshotView.ForkWaiting(s));Assert.AreEqual("a2",ChapterSnapshotView.RegionId(s));
    var taken=ChapterSnapshotView.RouteTaken(s)[0];Assert.AreEqual("a2",(string)taken["region"]);Assert.AreEqual(2,(int)taken["choice"]);
   }
  }

  [Test] public void Chapter_boot_and_field_camera(){
   var boot=RpgSession.ChapterBoot(111,5,new JObject{{"skills",new JArray()}});
   Assert.AreEqual("chapter",(string)boot["mode"]);Assert.AreEqual(5,(int)boot["forkSeed"]);
   Assert.IsNull(boot["heroKit"]);Assert.IsTrue((bool)boot["autoSkills"]);
   Assert.IsNull(RpgSession.ChapterBoot(111,-1,null)["forkSeed"],"no forkSeed = the run seed");
   var go=new GameObject("chapter rig");
   try{var rig=go.AddComponent<BattleCameraController>();ChapterCamera.Configure(rig,"A",ChapterCameraShots.Default);var mid=ChapterCameraShots.Mid;
    Assert.AreEqual(ViewMode.QuarterView,rig.Mode);Assert.AreEqual(ChapterCameraShots.TileAYaw,rig.quarter.yaw);Assert.AreEqual(mid.pitch,rig.quarter.pitch);
    Assert.AreEqual(mid.distance,rig.fixedQuarterDistance,"fixed tile zoom");Assert.IsFalse(rig.heroCentricBoss);
   }finally{Object.DestroyImmediate(go);}
  }
 }
}
