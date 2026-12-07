using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace IslandGame {
 public sealed partial class RpgSession {
  bool localTraining;
  Battle3DView trainingView;
  public bool UsesLocalTraining=>localTraining;
  // Mount/boss training boot (kept for the boot tests; the server-started training that used it was removed in cleanup 2).
  // Same hero kit helper as the practice boot (ReferenceTrainingSession.ReferenceBoot).
  public static JObject TrainingBoot(bool mount,JToken build)=>Battle3DAssets.WithRunOptions(Battle3DAssets.WithHeroKit(new JObject{{"mode",mount?"mount":"boss"},{"seed",111},{"traversalProfile","source-run-v2"},{"build",build?.DeepClone()}}));
  // O1: snapshots are parsed every frame a new one arrives; nothing reads JSON line info (IJsonLineInfo/LineNumber/LinePosition), so skip storing it.
  static readonly Newtonsoft.Json.Linq.JsonLoadSettings SnapshotLoad=new Newtonsoft.Json.Linq.JsonLoadSettings{LineInfoHandling=Newtonsoft.Json.Linq.LineInfoHandling.Ignore};
  void UpdateLocalTraining(){
   var error=localCombat.TakeError();if(error!=null){Active=false;localCombat.Dispose();Failed?.Invoke("로컬 전투 오류: "+error);return;}
   var json=localCombat.TakeSnapshot();
   if(!string.IsNullOrEmpty(json)){
    var next=JObject.Parse(json,SnapshotLoad);if(next["map"] is JObject map){Map=map;next.Remove("map");}
    foreach(var key in new[]{"progress","development","growth","build","buildRevision","compiled"}){
     var value=State?[key];if(value!=null){State[key]=JValue.CreateNull();next[key]=value;}
     else if(localMetadata?[key]!=null)next[key]=localMetadata[key].DeepClone();
    }
    next["id"]=runId;State=next;
    if((string)next["status"]=="won"||(string)next["status"]=="dead"){Active=false;localCombat.Dispose();return;}
   }
   bool paused=Paused||systemPaused;
   var input=new JObject{{"x",paused?0:Move},{"y",paused||!PlanarMovement?0:MoveY},{"auto",Auto&&!paused},{"paused",paused}};
   if(mountSundayPreview){
    input["readyZone"]=MountZoneStream.Current?MountZoneStream.Current.ReadyZone:-1;
    if((string)State?["routeStage"]=="boss"){
     if(!trainingView)trainingView=FindFirstObjectByType<Battle3DView>();
     input["readyBoss"]=trainingView&&trainingView.BossEnvironmentReady;
    }
   }
   ChapterHints(input);
   // REV2-PORT-HOOK(SLOWMO): test-scene quarter speed would scale the seconds submitted here (kernel steps stay 20 ms).
   localCombat.Submit(systemPaused?0:Time.unscaledDeltaTime,input.ToString(Newtonsoft.Json.Formatting.None));
  }
  // Only combat input ("tick") remains. The server growth/equipment commands left with the old hunt (cleanup 2).
  void TrainingCommand(string action,JObject input){
   if(systemPaused||localCombat==null||action!="tick"||Paused)return;
   localCombat.Command((input??new JObject()).ToString(Newtonsoft.Json.Formatting.None));
  }
 }
}
