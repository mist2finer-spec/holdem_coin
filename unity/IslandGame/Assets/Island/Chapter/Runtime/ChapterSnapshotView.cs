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
  // 1d HUD: the chapter id (data key), the region's mob level (-1 when the region has none) and the fork choice's alignment slot
  // (성향: always null for now; the HUD keeps an empty place for it).
  public static string ChapterId(JObject state)=>(string)state?["chapter"]?["id"];
  public static int RegionMobLevel(JObject state)=>state?["region"]?["mobLevel"] is JValue v&&v.Type!=JTokenType.Null?(int)v:-1;
  public static string ForkRegion(JObject state,int i)=>
   ForkWaiting(state)&&state["fork"]["choices"] is JArray a&&i>=0&&i<a.Count?(string)a[i]["region"]:null;
  public static string ForkAlignment(JObject state,int i)=>
   ForkWaiting(state)&&state["fork"]["choices"] is JArray a&&i>=0&&i<a.Count&&a[i]["alignmentSlot"] is JValue v&&v.Type!=JTokenType.Null?(string)v:null;
  // route.taken[i] = {fork, choice, region}; route.settled[i] = the region's reward ticket {region, xp, gold, rolls, itemP, rareP}.
  public static int TakenCount(JObject state)=>RouteTaken(state)?.Count??0;
  public static bool Taken(JObject state,int i,out int choice,out string region){
   choice=0;region=null;var a=RouteTaken(state);if(a==null||i<0||i>=a.Count)return false;
   choice=(int)NativeCombatPresentation.N(a[i]["choice"]);region=(string)a[i]["region"];return true;
  }
  public static int SettledCount(JObject state)=>RouteSettled(state)?.Count??0;
  public static bool Settled(JObject state,int i,out ChapterTicket ticket){
   ticket=default;var a=RouteSettled(state);if(a==null||i<0||i>=a.Count)return false;var t=a[i];
   ticket=new ChapterTicket{region=(string)t["region"],xp=(int)NativeCombatPresentation.N(t["xp"]),gold=(int)NativeCombatPresentation.N(t["gold"]),
    rolls=(int)NativeCombatPresentation.N(t["rolls"]),itemP=NativeCombatPresentation.N(t["itemP"]),rareP=NativeCombatPresentation.N(t["rareP"])};
   return true;
  }
 }
 // A region reward ticket (kernel chapter-rewards.ts RewardTicket): chances, not drops. Practice runs pay nothing.
 public struct ChapterTicket{public string region;public int xp,gold,rolls;public float itemP,rareP;}

 // Region / objective strings of the chapter HUD top bar (1d), rebuilt only when a shown value changes (no per-frame allocation).
 public sealed class ChapterHudText {
  public string Region{get;private set;}="";public string Objective{get;private set;}="";
  string regionId,kind,status;int a,b,c,d;int tenths=-1;bool auto,running;
  public bool Update(JObject state){
   if(!ChapterSnapshotView.IsChapter(state))return false;
   var id=ChapterSnapshotView.RegionId(state);var k=ChapterSnapshotView.ObjectiveKind(state);var st=ChapterSnapshotView.Status(state);
   int na=ChapterSnapshotView.ObjectiveInt(state,"left"),nb=ChapterSnapshotView.ObjectiveInt(state,"total");
   int nc=ChapterSnapshotView.ObjectiveInt(state,"mobsLeft"),nd=ChapterSnapshotView.ObjectiveInt(state,"mobsTotal");
   int nt=k=="event"?Mathf.CeilToInt(ChapterSnapshotView.ObjectiveRemaining(state)*10):-1;
   bool na2=ChapterSnapshotView.Auto(state),nr=ChapterSnapshotView.ObjectiveState(state)=="running";
   bool changed=id!=regionId||k!=kind||st!=status||na!=a||nb!=b||nc!=c||nd!=d||nt!=tenths||na2!=auto||nr!=running;
   if(!changed)return false;
   regionId=id;kind=k;status=st;a=na;b=nb;c=nc;d=nd;tenths=nt;auto=na2;running=nr;
   Region=ChapterSnapshotView.RegionName(state)??id??"";Objective=Format(state,k);return true;
  }
  string Format(JObject state,string k){
   switch(k){
    case "pack":return "무리 정리 "+(b-a)+"/"+b+" · 남은 몹 "+c;
    case "event":
     var seconds=(tenths/10f).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture);
     return running?"사건 버티기 · 남은 "+seconds+"초":"표식으로 가서 버티기 · "+seconds+"초";
    case "fork":return auto?"갈림 · AUTO가 길을 고릅니다":"갈림 · 갈 길을 고르세요";
    case "exit":return "출구로";
    case "shelter":return "1장 완주 · 버드나루 마을";
    case "complete":return status=="dead"?"전투 불능":ChapterSnapshotView.Tile(state)+" 시험 완주";
    default:return k??"";
   }
  }
 }
}
