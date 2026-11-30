using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // Chapter data for the HUD (1d): the kernel's own chapter JSON (src/lib/chapter/data/chapter1.json, copied into
 // Assets/Island/Chapter/Data by Island > Chapter > Rebuild HUD Data; ChapterHudTests checks the copy matches). The fork buttons read
 // the branch rules (mob level delta, reward multipliers) and the branch regions (mob level, event, elite) from here, never from code.
 public sealed class ChapterHudData {
  public sealed class Branch{public int choice;public string icon;public int mobLevelDelta;public float xp,gold,item,rare;}
  public sealed class Region{public string id,name,shape,eventId;public int mobLevel=-1;public bool elite;}
  public readonly string Id,Name;public readonly int Number;
  readonly Dictionary<int,Branch> branches=new Dictionary<int,Branch>();
  readonly Dictionary<string,Region> regions=new Dictionary<string,Region>();
  readonly Dictionary<string,float> eventSeconds=new Dictionary<string,float>();
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;

  public ChapterHudData(JObject chapter){
   Id=(string)chapter?["id"];Name=(string)chapter?["name"]??"";Number=(int)NativeCombatPresentation.N(chapter?["number"]);
   foreach(var b in chapter?["branchRules"] as JArray??new JArray()){
    var x=new Branch{choice=(int)NativeCombatPresentation.N(b["choice"]),icon=(string)b["icon"],
     mobLevelDelta=(int)NativeCombatPresentation.N(b["mobLevelDelta"]),
     xp=NativeCombatPresentation.N(b["xpMult"],1),gold=NativeCombatPresentation.N(b["goldMult"],1),item=NativeCombatPresentation.N(b["itemMult"],1),
     rare=NativeCombatPresentation.N(b["rareMult"],1)};
    branches[x.choice]=x;
   }
   var elitePacks=new HashSet<string>();
   foreach(var p in chapter?["packs"] as JArray??new JArray())
    foreach(var m in p["members"] as JArray??new JArray())if((string)m["kind"]=="elite")elitePacks.Add((string)p["id"]);
   foreach(var r in chapter?["regions"] as JArray??new JArray()){
    var x=new Region{id=(string)r["id"],name=(string)r["name"],shape=(string)r["shape"],eventId=(string)r["event"],
     mobLevel=r["mobLevel"] is JValue v&&v.Type!=JTokenType.Null?(int)v:-1};
    foreach(var p in r["packs"] as JArray??new JArray())if(elitePacks.Contains((string)p))x.elite=true;
    if(x.id!=null)regions[x.id]=x;
   }
   foreach(var e in chapter?["events"] as JArray??new JArray())eventSeconds[(string)e["id"]??""]=NativeCombatPresentation.N(e["seconds"]);
  }
  public static ChapterHudData Parse(string json)=>string.IsNullOrEmpty(json)?null:new ChapterHudData(JObject.Parse(json));
  // null when the asset is missing (the HUD then shows the snapshot names only).
  public static ChapterHudData Load(){var a=ChapterHudAssets.Load();return a&&a.chapterData?Parse(a.chapterData.text):null;}

  public string QuotedName=>"「"+Name+"」";public string Title=>Number+"장 "+QuotedName;
  public Branch BranchOf(int choice)=>branches.TryGetValue(choice,out var b)?b:null;
  public Region RegionOf(string id)=>id!=null&&regions.TryGetValue(id,out var r)?r:null;
  public string RegionName(string id)=>RegionOf(id)?.name??id??"";
  // Seconds of the region's event (0 when it has none): the top gauge of a hold event.
  public float EventSeconds(string regionId){var r=RegionOf(regionId);return r?.eventId!=null&&eventSeconds.TryGetValue(r.eventId,out var s)?s:0;}

  // Branch character line: monster strength (rule delta) and level (region), then the region's event / elite.
  // e.g. "약한 몹 Lv.2" / "몹 Lv.3 · 사건 · 정예" / "강한 몹 Lv.5".
  public string TraitLine(int choice,string regionId){
   var b=BranchOf(choice);var r=RegionOf(regionId);if(b==null)return "";
   string line=b.mobLevelDelta<0?"약한 몹":b.mobLevelDelta>0?"강한 몹":"몹";
   if(r!=null&&r.mobLevel>=0)line+=" Lv."+r.mobLevel;
   if(r?.eventId!=null)line+=" · 사건";if(r!=null&&r.elite)line+=" · 정예";return line;
  }
  // Reward line from the multipliers: the rare chance first when it is the branch's point, then XP (the reward size).
  // e.g. "보상 ×0.75" / "보상 ×2.4" / "레어 ×6 · 보상 ×0.55".
  public string RewardLine(int choice){
   var b=BranchOf(choice);if(b==null)return "";var line="보상 ×"+Mult(b.xp);
   return b.rare>1&&b.rare>b.xp?"레어 ×"+Mult(b.rare)+" · "+line:line;
  }
  public static string Mult(float v)=>v.ToString("0.##",Inv);
 }
}
