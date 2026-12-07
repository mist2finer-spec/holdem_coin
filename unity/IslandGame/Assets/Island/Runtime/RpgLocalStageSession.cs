using UnityEngine;
using Newtonsoft.Json.Linq;
namespace IslandGame {
 // Local combat worker plumbing shared by every run (chapter, practice, tutorial). The Rogue stage kernel, its HTTP settlement
 // and the server-started training were removed in cleanup 2 (2026-12-07); the file name is kept for the asset GUID.
 public sealed partial class RpgSession {
  public int LocalSnapshotIntervalMilliseconds=>localCombat?.SnapshotIntervalMilliseconds??50;
  StageCombatWorker localCombat;bool localMode,systemPaused;string localSource,runId;JObject localMetadata;
  public long LocalSteps=>localCombat?.Steps??0;
  public double LocalDroppedSeconds=>localCombat?.DroppedSeconds??0;
  public double LocalMaxBatchMilliseconds=>localCombat?.MaxBatchMilliseconds??0;
  void Update(){
   if(!localMode||!Active||localCombat==null)return;
   if(localTraining)UpdateLocalTraining();
  }
  void OnApplicationPause(bool paused){systemPaused=paused;}
  void CloseLocalStage(){ReferencePreview=false;localTraining=false;trainingView=null;localCombat?.Dispose();localCombat=null;localMode=false;localMetadata=null;localSource=null;}
 }
}
