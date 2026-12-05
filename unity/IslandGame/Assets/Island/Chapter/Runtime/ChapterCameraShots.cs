using UnityEngine;

namespace IslandGame {
 public enum ChapterShot{Near,Mid,Far}

 // One field shot: pitch, authored vertical FOV, fixed distance (m), lead toward the hero's facing (m), pivot lift above the feet (m) and
 // screen-up shift (m along the camera's ground forward) that seats the hero below the top HUD band, which covers more than the bottom.
 public readonly struct ChapterShotValues {
  public readonly float pitch,verticalFov,distance,lead,lift,screenUp;
  public ChapterShotValues(float pitch,float verticalFov,float distance,float lead,float lift,float screenUp){
   this.pitch=pitch;this.verticalFov=verticalFov;this.distance=distance;this.lead=lead;this.lift=lift;this.screenUp=screenUp;
  }
 }

 // What a shot shows on a viewport (hero standing at the pivot foot, ground plane): the hero's share of the viewport height and the ground
 // reach toward the top of the screen (ahead), the bottom (behind) and to each side at the hero (half width), in metres.
 public struct ChapterShotFraming{public float verticalFov,heroFraction,ahead,behind,halfWidth;}

 // Field QuarterView shots of a chapter tile (1e, technical-artist). User decision 2026-11-30: QuarterView plane movement, the camera's
 // rotation fixed per tile. The camera follows the hero's position and leans `lead` m toward the way she faces (BattleCameraController
 // quarterLead); yaw and pitch never move inside a tile. Three shots for the user's side-by-side judgement, Mid is the default.
 // Hero share of the portrait battle area (574 of 844 on a 9:19.5 phone): Near ~12.5 %, Mid ~10 %, Far ~7 %; the old boss preset ~5 %.
 public static class ChapterCameraShots {
  public const ChapterShot Default=ChapterShot.Mid;
  public static readonly ChapterShotValues Near=new ChapterShotValues(45,14,12,1f,.8f,.8f);
  public static readonly ChapterShotValues Mid=new ChapterShotValues(45,14,15,1.2f,.8f,1f);
  public static readonly ChapterShotValues Far=new ChapterShotValues(50,14,19,1.2f,.8f,1.2f);
  // Tile yaw. A's road runs from S (north-west) to X (south-east); yaw 90 (looking east) lays it on the portrait diagonal, so the next
  // pack sits up the screen instead of across the narrow width. Tiles without an entry keep the boss QuarterView yaw.
  public const float TileAYaw=90,FallbackYaw=55;
  // The battle key/fill lights are authored for camera yaw 55; a tile turns them with its yaw so shadows keep their screen direction.
  public const float LightAuthoredYaw=55;
  public const float HeroHeight=1.3f;

  public static ChapterShotValues Values(ChapterShot shot)=>shot==ChapterShot.Near?Near:shot==ChapterShot.Far?Far:Mid;
  public static ChapterShot Next(ChapterShot shot)=>(ChapterShot)(((int)shot+1)%3);
  public static string Label(ChapterShot shot)=>shot==ChapterShot.Near?"가까이":shot==ChapterShot.Far?"멀리":"기본";
  public static float TileYaw(string tile)=>tile=="A"||tile=="hub"||tile=="C"?TileAYaw:FallbackYaw;
  public static Vector3 GroundForward(float yaw)=>new Vector3(Mathf.Sin(yaw*Mathf.Deg2Rad),0,Mathf.Cos(yaw*Mathf.Deg2Rad));
  public static float LightYawDelta(string tile)=>TileYaw(tile)-LightAuthoredYaw;
  public static BattleCameraController.Preset Preset(ChapterShot shot,string tile){
   var v=Values(shot);float yaw=TileYaw(tile);
   return new BattleCameraController.Preset(v.pitch,yaw,v.verticalFov,v.distance,GroundForward(yaw)*v.screenUp+Vector3.up*v.lift);
  }

  // Framing of a preset (pivot = feet + lift + lead along the camera's ground forward) on a viewport of `aspect`, with the rig's width lock
  // (BattleCameraController.LockedVerticalFov against referenceViewportAspect). Pure; tests and tuning use it.
  public static ChapterShotFraming Measure(float pitch,float verticalFov,float distance,float lift,float lead,float aspect,float referenceViewportAspect){
   float v=BattleCameraController.LockedVerticalFov(verticalFov,referenceViewportAspect,aspect),t=Mathf.Tan(v*Mathf.Deg2Rad*.5f);
   float p=pitch*Mathf.Deg2Rad,half=v*Mathf.Deg2Rad*.5f,camUp=lift+distance*Mathf.Sin(p),camBack=lead-distance*Mathf.Cos(p);
   var f=new ChapterShotFraming{verticalFov=v};
   f.ahead=p-half>0?camBack+camUp/Mathf.Tan(p-half):float.PositiveInfinity;f.behind=-(camBack+camUp/Mathf.Tan(p+half));
   f.heroFraction=ScreenY(0,HeroHeight,camBack,camUp,p,t)-ScreenY(0,0,camBack,camUp,p,t);
   f.halfWidth=Mathf.Sqrt(camBack*camBack+camUp*camUp)*t*aspect;return f;
  }
  public static ChapterShotFraming Measure(ChapterShotValues v,float aspect,float referenceViewportAspect)=>
   Measure(v.pitch,v.verticalFov,v.distance,v.lift,v.lead+v.screenUp,aspect,referenceViewportAspect);
  // Viewport y (0 bottom, 1 top) of a point `forward` m ahead of the hero on the ground and `up` m high, for a camera at camBack/camUp.
  static float ScreenY(float forward,float up,float camBack,float camUp,float pitch,float tanHalf){
   float dx=forward-camBack,dy=up-camUp,depth=dx*Mathf.Cos(pitch)-dy*Mathf.Sin(pitch),y=dy*Mathf.Cos(pitch)+dx*Mathf.Sin(pitch);
   return y/Mathf.Max(1e-4f,depth)/tanHalf*.5f+.5f;
  }
 }
}
