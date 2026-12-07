using System;
using UnityEngine;
using Newtonsoft.Json.Linq;
namespace IslandGame {
 // 2026-12-07 cleanup 2: the old server hunt (campaign polling), the Rogue stage kernel and the server-started training are gone.
 // Every run is a bundled kernel started locally: OpenChapterTrial (ChapterCombatKernel) and OpenTutorial (TrainingCombatKernel).
 // 2026-12-07 cleanup 4: the 1-10 zone practice (OpenReferenceTraining) left with the MountZone scenes.
 public sealed partial class RpgSession : MonoBehaviour {
  public bool mountSundayPreview;
  public JObject State,Map;public bool Active,Auto=true,Paused;public float Move,MoveY;public bool PlanarMovement=>(bool?)State?["unityBossMode"]==true&&((string)State?["movementMode"]=="plane"||(bool?)State?["mountSunday"]!=true&&(int?)State?["room"]==1);public event Action<string> Failed;
  string id;int epoch;
  public void Command(string action,JObject input=null){if(!Active){Failed?.Invoke("다시 입장한 후 명령을 실행하세요.");return;}if(localTraining)TrainingCommand(action,input);}
  public void ClearInput(){Move=MoveY=0;}
  public void Close(){CloseLocalStage();epoch++;Active=false;StopAllCoroutines();State=null;Map=null;Move=MoveY=0;Paused=false;}
  void OnDestroy(){Close();}
 }
}
