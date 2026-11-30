using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // Chapter trial development buttons (1c, development builds only). 1d: the region / objective box and the fork buttons moved to the
 // real chapter HUD (ChapterBattleHud in IslandBattleHud); what stays here is review tooling:
 // - "선" button / F9: the chapter debug lines,
 // - 1e review: camera shot button / F8 (가까이 / 기본 / 멀리) and road button / F7 (the tile road on / off, same frame before / after).
 public sealed class ChapterTrialHud : MonoBehaviour {
  public const KeyCode DebugKey=KeyCode.F9,ShotKey=KeyCode.F8,RoadKey=KeyCode.F7;
  RpgSession session;NativeBattle battle;Battle3DView view;
  GUIStyle button;Font font;
  public bool DebugLinesOn{get;private set;}
  public static ChapterTrialHud Attach(GameObject host,RpgSession session,NativeBattle battle){
   var hud=host.GetComponent<ChapterTrialHud>();if(!hud)hud=host.AddComponent<ChapterTrialHud>();hud.session=session;hud.battle=battle;return hud;
  }
  JObject State=>session!=null?session.State:null;
  bool Active=>Battle3DAssets.DevControls&&session!=null&&session.Active&&ChapterSnapshotView.IsChapter(State);
  void Update(){
   if(!Active)return;
   if(Input.GetKeyDown(DebugKey))SetDebugLines(!DebugLinesOn);
   if(DebugLinesOn)ApplyDebugLines();
   if(Input.GetKeyDown(ShotKey))CycleShot();if(Input.GetKeyDown(RoadKey))SetRoad(!RoadOn);
  }
  public void SetDebugLines(bool on){DebugLinesOn=on;ApplyDebugLines();}
  void ApplyDebugLines(){
   if(!view&&battle)view=battle.GetComponent<Battle3DView>();var field=view?view.Chapter:null;if(field==null)return;
   if(DebugLinesOn)field.EnsureDebugLines(State).Visible=true;else if(field.DebugLines!=null)field.DebugLines.Visible=false;
  }
  ChapterFieldView Field{get{if(!view&&battle)view=battle.GetComponent<Battle3DView>();return view?view.Chapter:null;}}
  public ChapterShot Shot=>Field!=null?Field.Shot:ChapterCameraShots.Default;
  public bool RoadOn=>Field?.Ground!=null&&Field.Ground.Shown;
  public void SetShot(ChapterShot shot){Field?.SetShot(shot);}
  public void CycleShot(){SetShot(ChapterCameraShots.Next(Shot));}
  public void SetRoad(bool on){Field?.Ground?.SetShown(on);}
  // Review tools only (the player picks with the fork buttons of ChapterBattleHud).
  public void SendFork(int choice){if(session!=null&&ChapterSnapshotView.ForkWaiting(State))session.Command("tick",new JObject{{"fork",choice}});}
  void OnGUI(){
   // The fork picture buttons of ChapterBattleHud take this corner while a fork waits: the review buttons step aside.
   if(!Active||ChapterHudRules.ShowForkButtons(State,session.Auto))return;Styles();float s=Mathf.Min(Screen.width/390f,Screen.height/844f),w=Screen.width;
   if(GUI.Button(new Rect(w-58*s,150*s,50*s,30*s),DebugLinesOn?"선 끔":"선",button))SetDebugLines(!DebugLinesOn);
   if(GUI.Button(new Rect(w-58*s,184*s,50*s,30*s),ChapterCameraShots.Label(Shot),button))CycleShot();
   if(GUI.Button(new Rect(w-58*s,218*s,50*s,30*s),RoadOn?"길 끔":"길",button))SetRoad(!RoadOn);
  }
  void Styles(){
   if(button!=null)return;font=IslandFonts.CreateGuiFont();
   button=new GUIStyle(GUI.skin.button){font=font,fontSize=Mathf.RoundToInt(12*Mathf.Min(Screen.width/390f,Screen.height/844f))};
  }
 }
}
