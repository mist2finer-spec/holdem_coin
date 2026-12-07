using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // Chapter 1 A trial (maintenance/chapter1-design-20261129, 1c): the bundled kernel in boot mode "chapter", no server, no reward.
 // User decisions 2026-11-30: QuarterView plane field, camera fixed per tile, fork by button only, the trial ends at A's exit X,
 // no chapter XP paid (the run's tickets are shown only).
 public sealed partial class RpgSession {
  public const string ChapterTrialId="chapter-trial";
  // Lobby entries (2026-12-06): "보스" starts in the chapter's boss region, "마을" in its hub (kernel boot startRegion). Null = the entry.
  public const string StartBoss="boss",StartTown="hub";
  public void OpenChapterTrial(int forkSeed=-1,string hitboxReview=null,string startRegion=null){
   if(!Battle3DAssets.DevControls)return;
   Close();ReferencePreview=true;mountSundayPreview=false;unityBossPreview=true;Auto=hitboxReview==null;Paused=false;Active=true;
   localTraining=localMode=true;localSource=Resources.Load<TextAsset>("TrainingCombatKernel.js").text;
   runId=id=ChapterTrialId;var build=PracticeLoadout();
   var boot=ChapterBoot(111,forkSeed,build,startRegion);
   if(hitboxReview!=null){boot["hitboxReview"]=hitboxReview;boot["autoSkills"]=false;}
   localCombat=new StageCombatWorker(localSource,boot.ToString(Newtonsoft.Json.Formatting.None),20);
  }
  // Kernel boot {mode:'chapter', seed, forkSeed?, startRegion?, traversalProfile, autoSkills, kitTempo?, build} (training-client-kernel chapterBoot).
  // The chapter hero is always the Pink Glass kit, so no heroKit key.
  public static JObject ChapterBoot(int seed,int forkSeed,JObject build,string startRegion=null){
   var boot=new JObject{{"mode","chapter"},{"seed",seed},{"traversalProfile","source-run-v2"},{"autoSkills",true},{"build",build?.DeepClone()??new JObject()}};
   if(forkSeed>=0)boot["forkSeed"]=forkSeed;
   if(startRegion!=null)boot["startRegion"]=startRegion;
   int tempo=Battle3DAssets.DevKitTempo;if(tempo>=0)boot["kitTempo"]=tempo;
   return boot;
  }
  // S1 perf (1c): totals of the local worker since the run started (average batch ms = total / batches; snapshot chars / produced).
  public double LocalTotalBatchMilliseconds=>localCombat?.TotalBatchMilliseconds??0;public long LocalBatches=>localCombat?.Batches??0;
  public long LocalSnapshotChars=>localCombat?.SnapshotChars??0;public long LocalSnapshots=>localCombat?.SnapshotsProduced??0;
  // readyTile hint (TECH_PLAN 3-3, replaces readyZone in a chapter run): sent once the tile scenery around the hero is in.
  void ChapterHints(JObject input){
   var state=State;if(!ChapterSnapshotView.IsChapter(state))return;var tile=ChapterSnapshotView.Tile(state);if(tile==null)return;
   if(!trainingView)trainingView=FindFirstObjectByType<Battle3DView>();
   if(trainingView&&trainingView.ChapterTileReady(tile))input["readyTile"]=tile;
  }
 }
}
