using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // Chapter HUD rules (1d, pure C#, EditMode-tested): when the fork buttons and the result screen show, and the strings they draw.
 // Decisions (2026-11-30): forks are picked by picture button only; AUTO on = the kernel picks at random and the HUD only announces it.
 public static class ChapterHudRules {
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  // Buttons: a chapter run still playing, a fork waiting, AUTO off both in the snapshot and in the session (the AUTO switch hides
  // them at once; the kernel picks on its next tick).
  public static bool ShowForkButtons(JObject state,bool sessionAuto)=>
   ChapterSnapshotView.IsChapter(state)&&ChapterSnapshotView.Status(state)=="playing"&&ChapterSnapshotView.ForkWaiting(state)
   &&!ChapterSnapshotView.Auto(state)&&!sessionAuto;
  // Result: the chapter run has ended (won at the trial exit, or dead). It replaces the old "미궁 탈출 성공 / 다시 입장" overlay.
  public static bool ShowResult(JObject state)=>
   ChapterSnapshotView.IsChapter(state)&&ChapterSnapshotView.Status(state)!=null&&ChapterSnapshotView.Status(state)!="playing";
  // Top gauge: cleared share of the region's mobs, the hold time of an event, full at the exit / fork / end.
  public static float Gauge(JObject state,ChapterHudData data){
   switch(ChapterSnapshotView.ObjectiveKind(state)){
    case "pack":{int total=ChapterSnapshotView.ObjectiveInt(state,"mobsTotal");
     return total>0?1-Mathf.Clamp01(ChapterSnapshotView.ObjectiveInt(state,"mobsLeft")/(float)total):0;}
    case "event":{float s=data!=null?data.EventSeconds(ChapterSnapshotView.RegionId(state)):0;
     return s>0?1-Mathf.Clamp01(ChapterSnapshotView.ObjectiveRemaining(state)/s):0;}
    default:return 1;
   }
  }
  public static string Circled(int choice)=>choice>=1&&choice<=3?"①②③".Substring(choice-1,1):choice.ToString(Inv);
  public static string Clock(float seconds){
   seconds=Mathf.Max(0,seconds);int m=Mathf.FloorToInt(seconds/60);return m+":"+(seconds-m*60).ToString("00.0",Inv);
  }
 }

 // Top bar strings (title, left plate, objective), rebuilt only when ChapterHudText sees a change.
 public sealed class ChapterTopBar {
  readonly ChapterHudText text=new ChapterHudText();int level=-2;
  public string Title{get;private set;}="";public string Plate{get;private set;}="";public string Objective=>text.Objective;
  public bool Update(JObject state,ChapterHudData data){
   if(!ChapterSnapshotView.IsChapter(state))return false;
   int lv=ChapterSnapshotView.RegionMobLevel(state);bool changed=text.Update(state);if(!changed&&lv==level)return true;
   level=lv;
   // Plate "1장 / Lv.n" + title "「바람이 누운 들」 · 새풀고개": together they read 1장 「바람이 누운 들」, then the region.
   Title=(data!=null?data.QuotedName+" · ":"")+"<color=#E8C98A>"+text.Region+"</color>";
   Plate=(data!=null?data.Number:1)+"장\n"+(lv>=0?"Lv."+lv:"");return true;
  }
 }

 // A fork pick seen in route.taken (button or AUTO): announced once. The first snapshot of a run (or a run with fewer picks than
 // the last one seen, i.e. a new run) only sets the count.
 public sealed class ChapterPickWatch {
  int seen=-1;
  public bool Update(JObject state,out int choice,out string region,out bool auto){
   choice=0;region=null;auto=false;if(!ChapterSnapshotView.IsChapter(state)){seen=-1;return false;}
   int n=ChapterSnapshotView.TakenCount(state);if(seen<0||n<seen){seen=n;return false;}if(n==seen)return false;seen=n;
   auto=ChapterSnapshotView.Auto(state);return ChapterSnapshotView.Taken(state,n-1,out choice,out region);
  }
 }

 // Result screen strings of an ended chapter run: time, kills, the branches taken, the settled tickets (practice: nothing paid).
 public sealed class ChapterResultText {
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  public string Title,Subtitle,Time,Kills,Branches,TicketTotal,TicketOdds;public bool Won;
  public readonly List<string> TicketRows=new List<string>();
  public static ChapterResultText From(JObject state,ChapterHudData data,bool lastPickAuto){
   var r=new ChapterResultText();r.Won=ChapterSnapshotView.Status(state)=="won";
   r.Title=r.Won?ChapterSnapshotView.Tile(state)+" 시험 완주":"전투 불능";
   r.Subtitle=(data!=null?data.Title+" · ":"")+"연습판";
   r.Time=ChapterHudRules.Clock(ChapterSnapshotView.Elapsed(state));r.Kills=ChapterSnapshotView.Kills(state).ToString(Inv);
   int n=ChapterSnapshotView.TakenCount(state);var branches="";
   for(int i=0;i<n;i++){if(!ChapterSnapshotView.Taken(state,i,out var c,out var region))continue;
    branches+=(branches.Length>0?" / ":"")+ChapterHudRules.Circled(c)+" "+(data!=null?data.RegionName(region):region);}
   r.Branches=n==0?"없음":branches+(lastPickAuto?" (AUTO)":"");
   int xp=0,gold=0;float items=0,noRare=1;
   for(int i=0;i<ChapterSnapshotView.SettledCount(state);i++){if(!ChapterSnapshotView.Settled(state,i,out var t))continue;
    xp+=t.xp;gold+=t.gold;items+=t.rolls*t.itemP;noRare*=Mathf.Pow(1-t.itemP*t.rareP,t.rolls);
    r.TicketRows.Add((data!=null?data.RegionName(t.region):t.region)+"  경험치 "+t.xp.ToString("N0",Inv)+" · 골드 "+t.gold.ToString("N0",Inv));}
   r.TicketTotal="합계  경험치 "+xp.ToString("N0",Inv)+" · 골드 "+gold.ToString("N0",Inv);
   r.TicketOdds="장비 기대 "+items.ToString("0.0#",Inv)+"개 · 레어 1개 이상 "+((1-noRare)*100).ToString("0.0",Inv)+"%";
   return r;
  }
 }
}
