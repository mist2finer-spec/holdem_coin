using System;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json.Linq;
namespace IslandGame {
 [DefaultExecutionOrder(-100)]
 public sealed class NativeBattle : MonoBehaviour {
  readonly NativeHeroWalkFilter walkFilter=new NativeHeroWalkFilter();
  readonly NativeHeroRollPresentation rollPresentation=new NativeHeroRollPresentation();
  readonly HashSet<string> shownActors=new HashSet<string>();
  public RpgSession session;public RenderTexture Output{get;private set;}
  Battle3DView threeD; public bool Uses3D=>threeD && threeD.assets;
  Camera view;GameObject world;JObject index;string sessionId;string environmentKey;readonly CombatSnapshotBuffer combatBuffer=new CombatSnapshotBuffer();public JObject PresentationState{get;private set;}
  readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
  NativeCombatClock clock=new NativeCombatClock();JObject lastSnapshot;double lastVisual;bool lastPlaying;float frameAdvance;float viewportAspect=1;
  public float VisualTime{get;private set;} public float AuthorityTime{get;private set;} public float HeroTrackTime{get;private set;} public float HeroGroundError{get;private set;} public float HeroBodyHeight{get;private set;} public float HeroWorldX{get;private set;} public float HeroAirHeight{get;private set;}public string HeroAction{get;private set;}
  public BattleCameraController CameraRig{get;private set;}
  int mountRoom=-1;bool cameraPoseReady;float previousCameraHeroX;
  CameraHorizontalWidthLock widthLock;
  public bool DirectPresentationActive {get;private set;}
  public Camera BattleCamera=>view;
  public bool OverridePresentationView;public ViewMode PresentationView=ViewMode.Side25D;
  // Encounter policy is fixed: normal areas are side-on, only the boss arena is quarter view.
  // REV2-PORT-HOOK(CAM-VIEW): the test scene's Side/Quarter/Orbit switch (A3dCameraRig, F1-F3) would pick the view here; the game picks it by zone only.
  public static ViewMode EncounterView(JObject state)=>ChapterSnapshotView.IsChapter(state)?ChapterSnapshotView.View(state):(bool?)state?["zoneTenArena"]==true?((string)state["bossIntroStage"]=="approach"?ViewMode.Side25D:ViewMode.QuarterView):(bool?)state?["unityBossMode"]==true&&(bool?)state?["mountSunday"]!=true&&(int?)state?["room"]==1&&(bool?)state?["bossVisible"]==true?ViewMode.QuarterView:ViewMode.Side25D;
  public void SetPresentationView(ViewMode? mode){OverridePresentationView=false;PresentationView=EncounterView(session?.State);}
  public ViewPresentationCoordinator ViewPresentation=>threeD?threeD.Presentation:null;
  public void ConfigureViewport(float aspect){
   if(!view||!Output||aspect<=0)return;RestoreTexturePresentation();
   if(Mathf.Abs(aspect-viewportAspect)>.001f || Output.width!=PixelArtSettings.Width(aspect)){
    viewportAspect=aspect;int width=PixelArtSettings.Width(aspect),height=Mathf.RoundToInt(width/aspect);
    if(height>2048){width=Mathf.Max(1,Mathf.RoundToInt(width*2048f/height));height=2048;}
    if(Output.width!=width||Output.height!=height){Output.Release();Output.width=width;Output.height=Mathf.Max(1,height);Output.Create();}
   }
   view.aspect=aspect;if(CameraRig&&Uses3D)CameraRig.ApplyProjection();else if(widthLock)widthLock.Apply();else view.orthographicSize=3.2f/aspect;
  }
  public void ConfigureScreenViewport(Rect rect){
   if(!view||rect.width<=0||rect.height<=0)return;if(DirectPresentationActive&&view.rect==rect)return;
   DirectPresentationActive=true;view.targetTexture=null;view.rect=rect;view.ResetAspect();if(CameraRig&&Uses3D)CameraRig.ApplyProjection();else if(widthLock)widthLock.Apply();
  }
  public void RestoreTexturePresentation(){
   if(!view||!DirectPresentationActive)return;DirectPresentationActive=false;view.targetTexture=Output;view.rect=new Rect(0,0,1,1);view.aspect=viewportAspect;if(CameraRig&&Uses3D)CameraRig.ApplyProjection();else if(widthLock)widthLock.Apply();
  }
  void Awake(){var data=Resources.Load<TextAsset>("AssetIndex");if(data)index=JObject.Parse(data.text);Output=new RenderTexture(720,720,24){name="Island pixel world",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,antiAliasing=1,useMipMap=false};owned.Add(Output);
   var pivotObject=new GameObject("CameraPivot");pivotObject.transform.SetParent(transform,false);var cameraObject=new GameObject("Main Camera");cameraObject.transform.SetParent(pivotObject.transform,false);view=cameraObject.AddComponent<Camera>();cameraObject.AddComponent<PixelArtCamera>();view.allowMSAA=false;view.allowHDR=false;view.orthographic=true;view.orthographicSize=3.2f;view.backgroundColor=new Color(.025f,.035f,.03f);view.clearFlags=CameraClearFlags.SolidColor;view.targetTexture=Output;view.cullingMask=1<<30;
   // The local hero kit asset (Resources path string only) wins when present and complete; otherwise the original hero.
   var models=Battle3DAssets.LoadForBattle();if(models&&models.hero&&models.slime){threeD=gameObject.AddComponent<Battle3DView>();threeD.assets=models;threeD.legacyAssets=models.IsKit?Battle3DAssets.LoadDefault():null;widthLock=cameraObject.AddComponent<CameraHorizontalWidthLock>();widthLock.enabled=false;CameraRig=pivotObject.AddComponent<BattleCameraController>();CameraRig.externallyDriven=true;CameraRig.maxBossDistance=40;CameraRig.Bind(view);}
  }
  public void Clear(){combatBuffer.Reset();PresentationState=null;if(MountZoneStream.Current)MountZoneStream.Current.BossLoading=false;mountRoom=-1;OverridePresentationView=false;heroProjection.Reset();bossMovement.Reset();cameraPoseReady=false;if(CameraRig){CameraRig.SetViewMode(ViewMode.Side25D);CameraRig.ResetPose();}rollPresentation.Reset();walkFilter.Reset();if(threeD)threeD.Clear();if(world)Destroy(world);clock=new NativeCombatClock();lastSnapshot=null;lastVisual=0;foreach(var item in owned)if(item&&item!=Output)Destroy(item);owned.RemoveAll(item=>item!=Output);sessionId=null;}
  void NewWorld(){
   var map=session.Map;
   // A tile change reconstructs the world. Keep the shot the player selected for this chapter run.
   var shot=threeD&&threeD.Chapter!=null&&ChapterSnapshotView.IsChapterMap(map)&&sessionId==(string)session.State["id"]
    ?threeD.Chapter.Shot:ChapterCameraShots.Default;
   Clear();world=new GameObject("Authoritative battle view");world.transform.SetParent(transform);sessionId=(string)session.State["id"];
   environmentKey=(string)map?["environment"];
   // 3D only: the 2D Spine corridor (candle-dungeon backdrop, climb ledges) left with the old hunt (cleanup 2, 2026-12-07).
   if(Uses3D){
    threeD.Build(world.transform,map,view);
    if(threeD.Chapter!=null&&threeD.Chapter.Shot!=shot)threeD.Chapter.SetShot(shot);
   }
  }
  void DrawActor(string id,string path,string action,float x,float elevation,float height,float facing,string serial,float age=-1,float duration=0,float hitAt=0,string kind=null){
   // Only the 3D hero and the 3D slime are drawn here (2D Spine actors left with the old hunt, cleanup 2). Chapter creatures draw in DrawChapterCreature.
   if(!Uses3D||!(id=="hero"||path.Contains("Slime")))return;
   float t=threeD.Draw(id,action,x,elevation,facing,serial,age,duration,hitAt,kind,frameAdvance,VisualTime);if(id=="hero"){HeroTrackTime=t;HeroGroundError=threeD.HeroGroundError;HeroBodyHeight=threeD.HeroHeight;HeroWorldX=x;HeroAction=action;}
  }
  readonly NativeHeroProjection heroProjection=new NativeHeroProjection();
  readonly BossMovementPresentation bossMovement=new BossMovementPresentation();
  readonly NativeBattleText labels=new NativeBattleText();
  string HeroSerialText(JObject hero)=>labels.HeroSerial(hero);string MobIdText(JToken id)=>labels.MobId(id);string SpeciesText(int species)=>labels.Species(species);string ModeText(string id,string mode,JToken until)=>labels.Mode(id,mode,until);
  void LateUpdate(){
   if(session==null||session.State==null){if(world)world.SetActive(false);return;}if(index==null)return;if(sessionId!=(string)session.State["id"]||environmentKey!=(string)session.Map?["environment"])NewWorld();world.SetActive(true);
   var raw=session.State;var state=raw;bool playing=session.Active&&!session.Paused&&(bool?)state["paused"]!=true&&(string)state["status"]!="dead"&&(string)state["status"]!="won";
   double now=Time.unscaledTimeAsDouble;float elapsed=NativeCombatPresentation.N(state["elapsed"]);if(!ReferenceEquals(lastSnapshot,state)||lastPlaying!=playing){clock.Receive(elapsed,now,playing);lastSnapshot=state;lastPlaying=playing;}
   // Keep boss poses advancing across the measured serial response interval. The bound
   // prevents unlimited animation extrapolation during a disconnect; pause resets the clock.
   double leadLimit=.15;
   double visual=clock.Sample(now,leadLimit);if((bool?)raw["unityBossMode"]==true){state=combatBuffer.Sample(raw,now,playing,session.UsesLocalTraining?.04f:.16f);visual=combatBuffer.Time;elapsed=NativeCombatPresentation.N(state["elapsed"]);}PresentationState=state;if(MountZoneStream.Current)MountZoneStream.Current.BossLoading=(string)raw["phase"]=="boss-loading";frameAdvance=Mathf.Clamp((float)(visual-lastVisual),0,.05f);lastVisual=visual;AuthorityTime=elapsed;VisualTime=(float)visual;
   float previewMove=session.Paused?0:session.Move,previewDepth=session.Paused?0:session.MoveY;
   if((bool?)state["unityBossMode"]==true&&session.Auto&&new Vector2(previewMove,previewDepth).magnitude<.1f&&(bool?)state["auto"]==true&&(string)state["hero"]?["action"]=="run1"){previewMove=NativeCombatPresentation.N(state["hero"]?["direction"]?["x"],1);previewDepth=NativeCombatPresentation.N(state["hero"]?["direction"]?["y"]);}
   var hero=heroProjection.Project(state,session.Map,VisualTime,previewMove,session.Auto,previewDepth);
   if((bool?)state["unityBossMode"]!=true)walkFilter.Apply(hero,state,session.Map,previewMove,session.Auto,frameAdvance,session.Paused);
   if(Uses3D&&(bool?)state["unityBossMode"]!=true)rollPresentation.Apply(hero,state,VisualTime);
   if((bool?)state["mountSunday"]==true&&!(hero["motion"] is JObject)){var p=MountRoute.Constrain(session.Map,state,new Vector2(NativeCombatPresentation.N(hero["x"]),NativeCombatPresentation.N(hero["y"])),session.PlanarMovement);NativeCombatPresentation.SetNumber(hero,"x",p.x);NativeCombatPresentation.SetNumber(hero,"y",p.y);}
   if((bool?)state["mountSunday"]!=true&&(bool?)state["unityBossMode"]==true&&!ChapterSnapshotView.IsChapter(state)&&(string)(hero["motion"] as JObject)?["kind"]!="dodge"){BossContactProfile.ConstrainProjectedMotion(hero,state,session.Map);BossContactProfile.ClampBody(hero,state,session.Map);}
   float x=NativeCombatPresentation.N(hero["x"]),e=NativeCombatPresentation.N(hero["elevation"]),air=NativeCombatPresentation.N(hero["airHeight"]);
   string weapon=state["progress"]?.Value<string>("weaponType")??"axe",path=index["heroes"]?[weapon]?.Value<string>()??"characters/hong/native-axe/hong";
   var motion=hero["motion"] as JObject;float start=(float?)motion?["start"]??elapsed,duration=(float?)motion?["duration"]??0;
   if(Uses3D){
    if((bool?)state["mountSunday"]==true||(bool?)state["zoneTenArena"]==true){int room=(bool?)state["zoneTenArena"]==true?9:(int)state["room"];if(!TutorialStageMap.IsActive(session.Map))MountZoneStream.Ensure().Bind(view,threeD.HeroTarget,room);if(room==9)MountZoneStream.Current.PresentArena(state,session.Map);if(mountRoom!=room){mountRoom=room;cameraPoseReady=false;CameraRig.ResetPose();}view.farClipPlane=650;}
    float depth=NativeCombatPresentation.N(hero["y"])-NativeCombatPresentation.N(session.Map?["laneY"],192);
    bool unity=(bool?)state["unityBossMode"]==true;
    if(unity)e=NativeCombatPresentation.UnityGroundHeight(session.Map,x,depth/100);
    threeD.HeroDepth=unity?depth/100:0;threeD.HeroAir=Mathf.Max(0,air)/100;threeD.HeroShadowOnGround=!CameraRig||CameraRig.Mode==ViewMode.Side25D;threeD.Planar=session.PlanarMovement;
    threeD.HeroRequestedSpeed=playing?Mathf.Clamp01(new Vector2(previewMove,session.PlanarMovement?previewDepth:0).magnitude)*NativeCombatPresentation.N(state["movementSpeed"],210)/100:0;
    threeD.HeroHeading=Mathf.Atan2(NativeCombatPresentation.N(hero["direction"]?["x"],1),NativeCombatPresentation.N(hero["direction"]?["y"]))*Mathf.Rad2Deg;
    // Kit display follows the snapshot: no heroKit (server path without the kit, or the boss with bossHero legacy) = the original hero.
    threeD.HeroKit=(string)state["heroKit"];threeD.HeroMotion=motion;threeD.SnapshotElapsed=elapsed;
    
    if(CameraRig){
     CameraRig.SetViewMode(EncounterView(state),(bool?)state["bossVisible"]==true?threeD.BossTarget:null);
     // Kit in a normal zone: solve the side distance so the hero is 28 % of the visible battle area (below the header).
     CameraRig.heroScreenFraction=threeD.KitHeroActive&&(bool?)state["mountSunday"]==true&&(bool?)state["zoneTenArena"]!=true?.28f:0;CameraRig.heroScreenHeight=threeD.HeroHeight;
     CameraRig.FacingWorld=new Vector2(NativeCombatPresentation.N(hero["direction"]?["x"],1),NativeCombatPresentation.N(hero["direction"]?["y"]));
     CameraRig.PrepareTransition(frameAdvance);threeD.PreparePresentation(state,hero,VisualTime,CameraRig);
     var warning=state["warning"] as JObject;CameraRig.WarningActive=warning!=null;
     if(warning!=null){float wx=NativeCombatPresentation.N(warning["x"]),wz=NativeCombatPresentation.N(warning["z"])/100,wr=NativeCombatPresentation.N(warning["radius"])/100;CameraRig.WarningBounds=new Bounds(new Vector3(wx/100,NativeCombatPresentation.UnityGroundHeight(session.Map,wx,wz)/100+.1f,wz),new Vector3(wr*2,.5f,wr*2));}
     int chamber=(int)NativeCombatPresentation.N(state["room"]);var chambers=session.Map?["rooms"] as JArray;var chamberData=chambers!=null&&chamber>=0&&chamber<chambers.Count?chambers[chamber]:null;bool combat=(string)state["phase"]=="combat"||(string)state["phase"]=="boss";
     var arena=session.Map?["arena"];float center=NativeCombatPresentation.N(arena?["center"]?["x"])/100,radius=NativeCombatPresentation.N(arena?["radius"])/100;
     CameraRig.SetChamberBounds(arena!=null?center-radius:NativeCombatPresentation.N(chamberData?["x1"])*.48f,arena!=null?center+radius:(NativeCombatPresentation.N(chamberData?["x2"])+1)*.48f,combat&&(arena!=null||chamberData!=null));
     float speed=cameraPoseReady?(x-previousCameraHeroX)/100/Mathf.Max(.001f,Time.unscaledDeltaTime):0;previousCameraHeroX=x;cameraPoseReady=true;
     CameraRig.SetPose(new Vector3(x/100,(e+air)/100,threeD.HeroDepth),NativeCombatPresentation.N(hero["facing"],1),e/100,Mathf.Clamp(speed,-20,20));
    }
    threeD.UpdateEncounter(state,VisualTime);threeD.BeginFrame(x);
   }
   DrawActor("hero",path,hero.Value<string>("action")??"stay1",x,e+air,88,(float?)hero["facing"]??1,HeroSerialText(hero),VisualTime-start,duration,(float?)motion?["hitAt"]??0,(string)motion?["kind"]);HeroAirHeight=air;
   var shown=shownActors;shown.Clear();shown.Add("hero");foreach(var m in state["mobs"] as JArray??NativeCombatPresentation.EmptyArray){
    if((bool?)m["unityBoss"]==true)continue;
    if((int)NativeCombatPresentation.N(m["room"])!=(int)NativeCombatPresentation.N(state["room"]))continue;
    int species=(int?)m["species"]??0;
    bool dead=NativeCombatPresentation.N(m["hp"])<=0;
    bool chapterCreature=Uses3D&&threeD.Chapter!=null&&ChapterCreature.Supports(species);
    if(dead&&elapsed-NativeCombatPresentation.N(m["until"])>(chapterCreature&&species==ChapterCreature.Hillock?3.85f:.5f))continue;
    if(chapterCreature){
     string creatureId=MobIdText(m["id"]??m["slot"]);shown.Add(creatureId);
     var position=threeD.Chapter.Map.World(m);
     threeD.DrawChapterCreature(creatureId,species,m,position,elapsed,frameAdvance,VisualTime);
     continue;
    }
    var profile=index["monsters"]?[SpeciesText(species)];if(profile==null)continue;
    float mx=NativeCombatPresentation.N(m["x"]),height=NativeCombatPresentation.N(m["elevation"]);if((bool?)state["unityBossMode"]!=true)height=NativeCombatPresentation.N(session.Map?["rooms"]?[(int)NativeCombatPresentation.N(m["room"])]?["elevation"]);
    string id=MobIdText(m["id"]??m["slot"]),mode=m.Value<string>("state")??"idle",clip=dead?(string)profile["clips"]?["death"]:m.Value<string>("castClip")??profile["clips"]?[mode=="windup"?"attack":mode=="walk"?"move":"idle"]?.Value<string>()??"stay1";
    if(Uses3D&&!threeD.ShouldPresent(mx))continue;
    if(Uses3D){threeD.MobDepth=(bool?)state["mountSunday"]==true||ChapterSnapshotView.IsChapter(state)?(NativeCombatPresentation.N(m["y"])-NativeCombatPresentation.N(session.Map?["laneY"],5000))/100:0;threeD.MobBurn=dead&&(string)m["killElement"]==ElectricErtelVfx.Electric;}DrawActor(id,profile.Value<string>("skeleton"),clip??"stay1",mx,height,(bool?)m["boss"]==true?94:species==1102?68:40,mx>x?-1:1,ModeText(id,mode,m["until"]));shown.Add(id);
   }
   if(Uses3D){threeD.ShowOnly(shown);threeD.UpdateContact(state,VisualTime);threeD.Follow(view,x,e,frameAdvance);threeD.PresentLightning(session.Map,VisualTime);}
  }
  public Vector2 ViewPoint(float x,float elevation,float depth=0){var p=view.WorldToViewportPoint(new Vector3(x/100,elevation/100,depth/100));return new Vector2(p.x,1-p.y);}
  void OnDestroy(){foreach(var o in owned)if(o)Destroy(o);}
 }
 // O1: the per-frame label strings of NativeBattle.LateUpdate, built with the same expressions as before but only when the value changes.
 // They are clip/restart keys: the text must stay exactly what the old expression gave.
 public sealed class NativeBattleText {
  object serialValue;string serialText;
  readonly Dictionary<object,string> mobIds=new Dictionary<object,string>();readonly Dictionary<int,string> species=new Dictionary<int,string>();
  readonly Dictionary<string,KeyValuePair<object,string>> windups=new Dictionary<string,KeyValuePair<object,string>>();
  // (hero["serial"]??hero["actionSerial"]??0).ToString()
  public string HeroSerial(JObject hero){
   var token=hero["serial"]??hero["actionSerial"];if(token==null)return "0";
   var value=(token as JValue)?.Value;if(value==null||value is double||value is float)return token.ToString();
   if(serialText!=null&&Equals(serialValue,value))return serialText;
   serialValue=value;return serialText=token.ToString();
  }
  // "mob"+(m["id"]??m["slot"]??0)
  public string MobId(JToken token){
   if(token==null)return "mob0";
   var value=(token as JValue)?.Value;if(value==null||value is double||value is float)return "mob"+token;
   if(!mobIds.TryGetValue(value,out var text)){text="mob"+token;mobIds[value]=text;}return text;
  }
  // species.ToString()
  public string Species(int value){if(!species.TryGetValue(value,out var text)){text=value.ToString();species[value]=text;}return text;}
  // mode+(mode=="windup"?m["until"]?.ToString():"")
  public string Mode(string id,string mode,JToken until){
   if(mode!="windup")return mode+"";
   var value=(until as JValue)?.Value;if(value==null||id==null)return mode+until?.ToString();
   if(windups.TryGetValue(id,out var last)&&JsonSync.SameValue(last.Key,value))return last.Value;
   var text=mode+until.ToString();windups[id]=new KeyValuePair<object,string>(value,text);return text;
  }
 }
}

