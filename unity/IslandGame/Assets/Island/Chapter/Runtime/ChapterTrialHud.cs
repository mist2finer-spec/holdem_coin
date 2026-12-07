using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // Chapter trial development tools (1c, development builds only). 1d: the region / objective box and the fork buttons moved to the
 // real chapter HUD (ChapterBattleHud in IslandBattleHud).
 // 2026-12-07: the "선 / 기본(shot) / 길" buttons and their keys F9 / F8 / F7 left the screen (user decision). The field keeps its
 // defaults (road, prop edits and boundary props shown, default shot, debug lines off); SetDebugLines / SetShot / CycleShot / SetRoad
 // stay as code entry points.
 // 2026-12-07 cleanup 2: the attack hitbox comparison row (A 회전선 / B 부채꼴 / C +20% / D 넓게) and the kernel hitboxReview mode
 // are gone; the field cut is D (wide). The debug lines still draw the field's own cut (motion.shape).
 public sealed class ChapterTrialHud : MonoBehaviour {
  RpgSession session;NativeBattle battle;Battle3DView view;
  ChapterHitboxDisplay hitboxDisplay;
  public string LastSwing => hitboxDisplay?.LastSwing ?? "";
  void LateUpdate(){
   if(!Active||!DebugLinesOn){hitboxDisplay?.Hide();return;}
   if(hitboxDisplay==null)hitboxDisplay=new ChapterHitboxDisplay(transform);
   hitboxDisplay.Draw(State,NativeCombatPresentation.N(session.Map?["laneY"],5000),true);
  }
  void OnDestroy(){hitboxDisplay?.Dispose();}
  public bool DebugLinesOn{get;private set;}
  public static ChapterTrialHud Attach(GameObject host,RpgSession session,NativeBattle battle){
   var hud=host.GetComponent<ChapterTrialHud>();if(!hud)hud=host.AddComponent<ChapterTrialHud>();hud.hitboxDisplay?.Dispose();hud.hitboxDisplay=null;hud.session=session;hud.battle=battle;return hud;
  }
  JObject State=>session!=null?session.State:null;
  bool Active=>Battle3DAssets.DevControls&&session!=null&&session.Active&&ChapterSnapshotView.IsChapter(State);
  void Update(){
   if(!Active)return;
   if(DebugLinesOn)ApplyDebugLines();
  }
  public void SetDebugLines(bool on){DebugLinesOn=on;ApplyDebugLines();}
  void ApplyDebugLines(){
   if(!view&&battle)view=battle.GetComponent<Battle3DView>();var field=view?view.Chapter:null;if(field==null)return;
   if(DebugLinesOn)field.EnsureDebugLines(State).Visible=true;else if(field.DebugLines!=null)field.DebugLines.Visible=false;
  }
  ChapterFieldView Field{get{if(!view&&battle)view=battle.GetComponent<Battle3DView>();return view?view.Chapter:null;}}
  public ChapterShot Shot=>Field!=null?Field.Shot:ChapterCameraShots.Default;
  public bool RoadOn=>Field!=null&&Field.RoadShown;
  public void SetShot(ChapterShot shot){Field?.SetShot(shot);}
  public void CycleShot(){SetShot(ChapterCameraShots.Next(Shot));}
  public void SetRoad(bool on){Field?.SetRoad(on);}
  // Review tools only (the player picks with the fork buttons of ChapterBattleHud).
  public void SendFork(int choice){if(session!=null&&ChapterSnapshotView.ForkWaiting(State))session.Command("tick",new JObject{{"fork",choice}});}
 }
}
