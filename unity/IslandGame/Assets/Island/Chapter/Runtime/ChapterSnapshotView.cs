using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // Chapter run snapshot (kernel protocol island-chapter-v1, maintenance/chapter1-design-20261129 TECH_PLAN 3-3): the only place
 // the Unity side reads the chapter keys of a snapshot (OOP patch rule 3). Read-only; no allocation except the strings it returns
 // from the snapshot itself.
 public static class ChapterSnapshotView {
  public const string Protocol="island-chapter-v1";
  public static bool IsChapter(JObject state)=>state!=null&&(bool?)state["chapterRun"]==true;
  // The tile map of a chapter run (sent once per tile): it carries chapterTile instead of the zone keys.
  public static bool IsChapterMap(JObject map)=>map!=null&&map["chapterTile"]!=null;
  // Tile camera hint (TECH_PLAN 6: fixed per tile). Anything but an explicit Side25D is the field QuarterView.
  public static ViewMode View(JObject state)=>(string)state?["cameraMode"]=="Side25D"?ViewMode.Side25D:ViewMode.QuarterView;
  public static string Tile(JObject state)=>(string)state?["tile"];
  public static string Phase(JObject state)=>(string)state?["phase"];
  public static string Status(JObject state)=>(string)state?["status"];
  public static string Terminal(JObject state)=>(string)state?["terminal"];
  public static string RegionId(JObject state)=>(string)state?["region"]?["id"];
  public static string RegionName(JObject state)=>(string)state?["region"]?["name"];
  public static bool Auto(JObject state)=>(bool?)state?["auto"]==true;
  public static float Elapsed(JObject state)=>NativeCombatPresentation.N(state?["elapsed"]);
  public static int Kills(JObject state)=>(int)NativeCombatPresentation.N(state?["kills"]);
  // A fork waits for {fork:1|2|3} (phase fork with its choices). AUTO picks in the same tick, so this is the manual wait.
  public static bool ForkWaiting(JObject state)=>Phase(state)=="fork"&&state["fork"] is JObject;
  public static int ForkChoiceCount(JObject state)=>ForkWaiting(state)&&state["fork"]["choices"] is JArray a?a.Count:0;
  // Choice i (0-based) of the waiting fork: its button value (1..3), icon key and region name.
  public static bool ForkChoice(JObject state,int i,out int choice,out string icon,out string name){
   choice=0;icon=name=null;if(!ForkWaiting(state)||!(state["fork"]["choices"] is JArray a)||i<0||i>=a.Count)return false;
   var c=a[i];choice=(int)NativeCombatPresentation.N(c["choice"]);icon=(string)c["icon"];name=(string)c["name"];return choice>0;
  }
  // Objective (TECH_PLAN 3-3): pack {left,total,mobsLeft,mobsTotal} | event {state,remaining} | fork | exit | complete.
  public static string ObjectiveKind(JObject state)=>(string)state?["objective"]?["kind"];
  public static int ObjectiveInt(JObject state,string key)=>(int)NativeCombatPresentation.N(state?["objective"]?[key]);
  public static float ObjectiveRemaining(JObject state)=>NativeCombatPresentation.N(state?["objective"]?["remaining"]);
  // Event objective state: "running" while the clock counts, otherwise the hero still has to reach the mark.
  public static string ObjectiveState(JObject state)=>(string)state?["objective"]?["state"];
  // Pack ids of the chapter (route.packs keys, data order). Used by the debug lines to find the pack centre markers.
  public static JObject RoutePacks(JObject state)=>state?["route"]?["packs"] as JObject;
  public static JArray RouteTaken(JObject state)=>state?["route"]?["taken"] as JArray;
  public static JArray RouteSettled(JObject state)=>state?["route"]?["settled"] as JArray;
 }

 // Objective / region strings for the temporary chapter HUD, rebuilt only when a shown value changes (no per-frame allocation).
 public sealed class ChapterHudText {
  public string Region{get;private set;}="";public string Objective{get;private set;}="";
  string regionId,kind;int a,b,c,d;int tenths=-1;
  public bool Update(JObject state){
   if(!ChapterSnapshotView.IsChapter(state))return false;
   var id=ChapterSnapshotView.RegionId(state);var k=ChapterSnapshotView.ObjectiveKind(state);
   int na=ChapterSnapshotView.ObjectiveInt(state,"left"),nb=ChapterSnapshotView.ObjectiveInt(state,"total");
   int nc=ChapterSnapshotView.ObjectiveInt(state,"mobsLeft"),nd=ChapterSnapshotView.ObjectiveInt(state,"mobsTotal");
   int nt=k=="event"?Mathf.CeilToInt(ChapterSnapshotView.ObjectiveRemaining(state)*10):-1;
   bool changed=id!=regionId||k!=kind||na!=a||nb!=b||nc!=c||nd!=d||nt!=tenths;
   if(!changed)return false;
   regionId=id;kind=k;a=na;b=nb;c=nc;d=nd;tenths=nt;
   Region=ChapterSnapshotView.RegionName(state)??id??"";Objective=Format(state,k);return true;
  }
  string Format(JObject state,string k){
   switch(k){
    case "pack":return "무리 "+(b-a)+"/"+b+" 정리 · 남은 몹 "+c+"/"+d;
    case "event":
     var head=ChapterSnapshotView.ObjectiveState(state)=="running"?"버티기 ":"표식으로 · ";
     return head+(tenths/10f).ToString("0.0")+"초";
    case "fork":return "갈림 · 1 / 2 / 3 선택";
    case "exit":return "출구로";
    case "complete":return "완료 · "+(ChapterSnapshotView.Terminal(state)??"");
    default:return k??"";
   }
  }
 }
}
