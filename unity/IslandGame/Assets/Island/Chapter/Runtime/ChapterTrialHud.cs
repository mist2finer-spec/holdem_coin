using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // Temporary chapter trial HUD (1c, development only; the real fork HUD and objective text are ui-ux-dev's 1d):
 // - region name + objective text at the top,
 // - while a fork waits (AUTO off): three buttons and keys 1/2/3 that send {fork:n} (skills are refused by the kernel then),
 // - "선" button / F9: the chapter debug lines.
 // - 1e review: camera shot button / F8 (가까이 / 기본 / 멀리) and road button / F7 (the tile road on / off, same frame before / after).
 public sealed class ChapterTrialHud : MonoBehaviour {
  public const KeyCode DebugKey=KeyCode.F9,ShotKey=KeyCode.F8,RoadKey=KeyCode.F7;
  RpgSession session;NativeBattle battle;Battle3DView view;
  readonly ChapterHudText text=new ChapterHudText();
  readonly string[] forkLabels=new string[3];readonly int[] forkValues=new int[3];int forkCount;JObject forkState;
  GUIStyle box,label,small,button;Font font;string title="";
  public bool DebugLinesOn{get;private set;}
  public static ChapterTrialHud Attach(GameObject host,RpgSession session,NativeBattle battle){
   var hud=host.GetComponent<ChapterTrialHud>();if(!hud)hud=host.AddComponent<ChapterTrialHud>();hud.session=session;hud.battle=battle;return hud;
  }
  JObject State=>session!=null?session.State:null;
  bool Active=>Battle3DAssets.DevControls&&session!=null&&session.Active&&ChapterSnapshotView.IsChapter(State);
  void Update(){
   if(!Active)return;var state=State;
   if(Input.GetKeyDown(DebugKey))SetDebugLines(!DebugLinesOn);
   if(DebugLinesOn)ApplyDebugLines();
   if(Input.GetKeyDown(ShotKey))CycleShot();if(Input.GetKeyDown(RoadKey))SetRoad(!RoadOn);
   ReadFork(state);if(forkCount==0)return;
   for(int i=0;i<forkCount;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i)||Input.GetKeyDown(KeyCode.Keypad1+i))SendFork(forkValues[i]);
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
  public void SendFork(int choice){if(session!=null&&ChapterSnapshotView.ForkWaiting(State))session.Command("tick",new JObject{{"fork",choice}});}
  void ReadFork(JObject state){
   if(ReferenceEquals(state,forkState))return;forkState=state;forkCount=0;
   if(ChapterSnapshotView.Auto(state))return;int n=Mathf.Min(3,ChapterSnapshotView.ForkChoiceCount(state));
   for(int i=0;i<n;i++){
    if(!ChapterSnapshotView.ForkChoice(state,i,out var choice,out var icon,out var name))continue;
    forkValues[forkCount]=choice;forkLabels[forkCount]=choice+" · "+name+"\n("+icon+")";forkCount++;
   }
  }
  void OnGUI(){
   if(!Active)return;var state=State;if(text.Update(state))title="1장 A 시험 · "+text.Region;Styles();
   float s=Mathf.Min(Screen.width/390f,Screen.height/844f),w=Screen.width;
   GUI.Box(new Rect(w*.5f-150*s,96*s,300*s,46*s),GUIContent.none,box);
   GUI.Label(new Rect(w*.5f-146*s,98*s,292*s,20*s),title,label);
   GUI.Label(new Rect(w*.5f-146*s,119*s,292*s,20*s),text.Objective,small);
   if(GUI.Button(new Rect(w-58*s,150*s,50*s,30*s),DebugLinesOn?"선 끔":"선",button))SetDebugLines(!DebugLinesOn);
   if(GUI.Button(new Rect(w-58*s,184*s,50*s,30*s),ChapterCameraShots.Label(Shot),button))CycleShot();
   if(GUI.Button(new Rect(w-58*s,218*s,50*s,30*s),RoadOn?"길 끔":"길",button))SetRoad(!RoadOn);
   for(int i=0;i<forkCount;i++)if(GUI.Button(new Rect(w*.5f-165*s+i*112*s,420*s,106*s,56*s),forkLabels[i],button))SendFork(forkValues[i]);
  }
  void Styles(){
   if(box!=null)return;box=new GUIStyle(GUI.skin.box);font=IslandFonts.CreateGuiFont();
   float s=Mathf.Min(Screen.width/390f,Screen.height/844f);
   label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=Mathf.RoundToInt(13*s),fontStyle=FontStyle.Bold,font=font};
   label.normal.textColor=Color.white;
   small=new GUIStyle(label){fontSize=Mathf.RoundToInt(12*s),fontStyle=FontStyle.Normal};
   button=new GUIStyle(GUI.skin.button){font=font,fontSize=Mathf.RoundToInt(12*s)};
  }
 }
}
