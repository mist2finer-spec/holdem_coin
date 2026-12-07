using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // Chapter trial development buttons (1c, development builds only). 1d: the region / objective box and the fork buttons moved to the
 // real chapter HUD (ChapterBattleHud in IslandBattleHud); what stays here is review tooling: the attack hitbox review buttons.
 // 2026-12-07: the "선 / 기본(shot) / 길" buttons and their keys F9 / F8 / F7 left the screen (user decision). The field keeps its
 // defaults (road, prop edits and boundary props shown, default shot, debug lines off); SetDebugLines / SetShot / CycleShot / SetRoad
 // stay as code entry points.
 public sealed class ChapterTrialHud : MonoBehaviour {
  RpgSession session;NativeBattle battle;Battle3DView view;
  GUIStyle button,reviewButton,summaryStyle;Font font;
  ChapterHitboxDisplay hitboxDisplay;
  public bool HitboxVisible {get; private set;} = true;
  public string ReviewMode => (string)State?["hitboxReview"];
  public string LastSwing => hitboxDisplay?.LastSwing ?? "";
  public void SelectHitbox(string mode){
   if(ReviewMode==null||!ChapterHitboxModes.IsValid(mode))return;
   session.Command("tick",new JObject{{"hitboxReview",mode}});
  }
  public void ToggleHitbox(){HitboxVisible=!HitboxVisible;}
  public void RestartReview(){
   var mode=ReviewMode;if(mode==null)return;
   GetComponent<IslandApp>().StartChapterTrial(27,mode);
  }
  void LateUpdate(){
   // Outside the review the field's own cut is drawn with the debug lines (SetDebugLines, off by default).
   bool review=ReviewMode!=null;
   if(!Active||!review&&!DebugLinesOn){hitboxDisplay?.Hide();return;}
   if(hitboxDisplay==null)hitboxDisplay=new ChapterHitboxDisplay(transform);
   hitboxDisplay.Draw(State,NativeCombatPresentation.N(session.Map?["laneY"],5000),review?HitboxVisible:DebugLinesOn);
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
  void OnGUI(){
   // The fork picture buttons of ChapterBattleHud take this corner while a fork waits: the review buttons step aside.
   if(!Active||ReviewMode==null||ChapterHudRules.ShowForkButtons(State,session.Auto))return;Styles();
   DrawHitboxControls(Mathf.Min(Screen.width/390f,Screen.height/844f));
  }
  const float ReviewWidth=242;
  static Vector2 ReviewOrigin(float s){
   var safe=Screen.safeArea;
   return new Vector2(safe.xMax-(ReviewWidth+4)*s,Screen.height-safe.y-(IslandHudV5.PanelH-3)*s);
  }
  public bool CoversReviewControl(Vector2 screen){
   if(!Active||ReviewMode==null||ChapterHudRules.ShowForkButtons(State,session.Auto))return false;
   float s=Mathf.Min(Screen.width/390f,Screen.height/844f);
   var p=new Vector2(screen.x,Screen.height-screen.y);
   var origin=ReviewOrigin(s);var controls=new Rect(origin.x,origin.y,ReviewWidth*s,30*s);
   return controls.Contains(p);
  }
  void DrawHitboxControls(float s){
   var p=ReviewOrigin(s);
   var mode=ReviewMode;
   Rect Slot(float x,float width)=>new Rect(p.x+x*s,p.y,width*s,30*s);
   ModeButton(Slot(0,42),s,"A 회전선",ChapterHitboxModes.Line,mode);
   ModeButton(Slot(44,42),s,"B 부채꼴",ChapterHitboxModes.Sector,mode);
   ModeButton(Slot(88,36),s,"C +20%",ChapterHitboxModes.LongSector,mode);
   ModeButton(Slot(126,36),s,"D 넓게",ChapterHitboxModes.Wide,mode);
   if(GUI.Button(Slot(164,36),HitboxVisible?"표시 켬":"표시 끔",reviewButton))ToggleHitbox();
   if(GUI.Button(Slot(202,40),"처음부터",reviewButton))RestartReview();
   if(LastSwing.Length>0)GUI.Box(new Rect(p.x,p.y+32*s,143*s,21*s),LastSwing,summaryStyle);
  }
  void ModeButton(Rect rect,float s,string label,string mode,string selected){
   if(GUI.Button(rect,label,reviewButton))SelectHitbox(mode);
   if(mode==selected){
    var tint=GUI.color;GUI.color=new Color(.4f,1f,.8f);
    GUI.DrawTexture(new Rect(rect.x+3*s,rect.yMax-3*s,rect.width-6*s,2*s),Texture2D.whiteTexture);GUI.color=tint;
   }
  }
  void Styles(){
   if(button!=null)return;font=IslandFonts.CreateGuiFont();
   button=new GUIStyle(GUI.skin.button){font=font,fontSize=Mathf.RoundToInt(12*Mathf.Min(Screen.width/390f,Screen.height/844f))};
   reviewButton=new GUIStyle(button){fontSize=Mathf.RoundToInt(11*Mathf.Min(Screen.width/390f,Screen.height/844f)),padding=new RectOffset(0,0,0,0)};
   summaryStyle=new GUIStyle(GUI.skin.box){font=font,fontSize=reviewButton.fontSize,alignment=TextAnchor.MiddleCenter};
  }
 }
}
