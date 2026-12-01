using UnityEngine;
namespace IslandGame {
 // U1 (phone feedback #6, 2026-11-30): the sheathed katana bobs with the run.
 // The kit's scabbard (Model/Mirror/Scabbard/G_weapon_root/G_katana_saya_grip) and the sheathed blade (Katana/.../G_katana_ha_grip) are
 // keyed in model space by the baked clips, not parented to a bone, so in the run they hang still while the hips bob. After the pose is
 // sampled this adds the hips' bob (height over the model root, minus its slow average) through a spring (lag + a little overshoot),
 // and dips the tip a few degrees against the spring's velocity. Locomotion only (run / walk / idle, no motion kind); the weight fades
 // out in ~.08 s when an attack / skill / dash starts, so draw and sheathe keys are never touched. The blade moves only while it sits in
 // the scabbard (grips within SheathedDistance).

 // Damped spring toward a target (pure).
 public struct SheathSpring {
  public float x,v;
  public void Step(float target,float dt,float frequency,float dampingRatio){
   float w=2*Mathf.PI*frequency;dt=Mathf.Max(0,dt);int n=Mathf.Clamp(Mathf.CeilToInt(dt*240),1,16);float h=dt/n;
   for(int i=0;i<n;i++){v+=(w*w*(target-x)-2*dampingRatio*w*v)*h;x+=v*h;}
  }
 }
 public sealed class SheathBob {
  public const float Frequency=6.5f,DampingRatio=.38f,Gain=1.15f,TipDegreesPerMeterPerSecond=26,MaxTipDegrees=8;
  public const float RestSeconds=.6f,FadeInSeconds=.12f,FadeOutSeconds=.08f,SheathedDistance=.03f;
  public const string ScabbardGrip="G_katana_saya_grip",BladeGrip="G_katana_ha_grip",ScabbardRoot="Scabbard",BladeRoot="Katana";
  readonly Transform model,hips,scabbard,blade;float rest,weight;bool started;SheathSpring spring;
  // What a grip held before / after the last offset: a clip that does not key the grip leaves "after" in place, and it is undone first,
  // so the offset never adds up over frames.
  struct Left{public bool set;public Vector3 basePos,afterPos;public Quaternion baseRot,afterRot;}
  Left leftScabbard,leftBlade;
  public float Offset{get;private set;}public float TipDegrees{get;private set;}public float Weight=>weight;
  SheathBob(Transform model,Transform hips,Transform scabbard,Transform blade){this.model=model;this.hips=hips;this.scabbard=scabbard;this.blade=blade;}
  // null when the model has no keyed scabbard (old hero, mobs).
  public static SheathBob For(Transform model,Transform hips){
   if(!model||!hips)return null;Transform s=null,b=null;
   foreach(var t in model.GetComponentsInChildren<Transform>(true)){
    if(t.name==ScabbardGrip&&Under(t,ScabbardRoot))s=t;else if(t.name==BladeGrip&&Under(t,BladeRoot))b=t;
   }
   return s?new SheathBob(model,hips,s,b):null;
  }
  static bool Under(Transform t,string root){for(var p=t.parent;p;p=p.parent)if(p.name==root)return true;return false;}
  // Weight ramp (pure): toward 1 in locomotion, toward 0 otherwise.
  public static float Ramp(float weight,bool locomotion,float dt)=>
   Mathf.MoveTowards(weight,locomotion?1:0,Mathf.Max(0,dt)/(locomotion?FadeInSeconds:FadeOutSeconds));
  // Call right after the hero pose was sampled this frame (the grips hold the clip's keys).
  public void Apply(bool locomotion,float dt,bool enabled){
   Undo(scabbard,ref leftScabbard);if(blade)Undo(blade,ref leftBlade);
   float bob=hips.position.y-model.position.y;
   if(!started){started=true;rest=bob;}
   rest=Mathf.Lerp(rest,bob,1-Mathf.Exp(-Mathf.Max(0,dt)/RestSeconds));
   spring.Step(bob-rest,dt,Frequency,DampingRatio);weight=Ramp(weight,locomotion&&enabled,dt);
   Offset=spring.x*Gain*weight;TipDegrees=Mathf.Clamp(-spring.v*TipDegreesPerMeterPerSecond,-MaxTipDegrees,MaxTipDegrees)*weight;
   if(weight<=0)return;
   bool sheathed=blade&&(blade.position-scabbard.position).sqrMagnitude<SheathedDistance*SheathedDistance;
   Move(scabbard,ref leftScabbard);if(sheathed)Move(blade,ref leftBlade);
  }
  static void Undo(Transform grip,ref Left left){
   if(left.set&&grip.localPosition==left.afterPos&&grip.localRotation==left.afterRot)grip.SetLocalPositionAndRotation(left.basePos,left.baseRot);left.set=false;
  }
  void Move(Transform grip,ref Left left){
   left.basePos=grip.localPosition;left.baseRot=grip.localRotation;
   var tip=grip.TransformDirection(Vector3.down);var axis=Vector3.Cross(tip,Vector3.up);
   if(axis.sqrMagnitude>1e-4f)grip.RotateAround(grip.position,axis.normalized,TipDegrees);
   grip.position+=Vector3.up*Offset;
   left.afterPos=grip.localPosition;left.afterRot=grip.localRotation;left.set=true;
  }
 }
}
