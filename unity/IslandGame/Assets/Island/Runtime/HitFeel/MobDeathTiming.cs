using UnityEngine;
namespace IslandGame {
 // hitfeel-death-20261130: one frame of a styled mob death (display only, the presentation root of the mob).
 // along / lift: m along the hit direction / up; wide / tall: horizontal / vertical scale; tilt: deg away from the hero;
 // white: added white of the overlay; shadow: contact shadow scale share; gone: the body is hidden; released: an electric kill hands
 // the body to its burn (the pose is no longer held, the offset and tilt stay).
 public struct MobDeathPose {
  public float along,lift,wide,tall,tilt,white,shadow;public bool gone,released;
  public static MobDeathPose Rest=>new MobDeathPose{wide=1,tall=1,shadow=1};
 }
 // Pure timing (no Unity objects; EditMode tests in MobDeathTests). age = presentation time since the killing hit's contact; hold = the
 // hit hold of the hit feel preset (the white freeze), so the death starts where the hold ends:
 //  hold: impact squash (the white flash and the shake come from the hit feel) -> launch: pushed off along the hit with a small hop,
 //  tipping away, the squash easing out -> swell: lands squashed, swells round and turns white -> pop: spreads flat and is gone
 //  (goo, essence and glow burst at PopAt). An electric kill stops after the launch and burns there (BurnDissolve, as before).
 public static class MobDeathTiming {
  public static float PopAt(float hold,in MobDeathTuning d)=>hold+d.launchSeconds+d.swellSeconds;
  public static float End(float hold,in MobDeathTuning d,bool burns)=>burns?hold+d.launchSeconds:PopAt(hold,d)+d.popSeconds;
  public static MobDeathPose Pose(float age,float hold,in MobDeathTuning d,bool burns){
   var pose=MobDeathPose.Rest;
   if(age<0)return pose;
   if(age<hold){pose.wide=1+d.stretch;pose.tall=1-.6f*d.stretch;return pose;}
   float p=age-hold,launch=Mathf.Max(1e-4f,d.launchSeconds);
   if(p<launch||burns){
    float u=Mathf.Clamp01(p/launch),e=1-(1-u)*(1-u);
    pose.along=d.launchMeters*e;pose.lift=d.hopMeters*4*u*(1-u);pose.tilt=d.tiltDegrees*e;
    pose.wide=1+d.stretch*(1-u);pose.tall=1-.6f*d.stretch*(1-u);pose.released=burns&&p>=launch;
    return pose;
   }
   pose.along=d.launchMeters;
   float s=p-launch,swell=Mathf.Max(1e-4f,d.swellSeconds);
   if(s<swell){
    float v=s/swell,k=v*v*(3-2*v);
    pose.tall=Mathf.Lerp(1-d.landSquash,d.swellScale,k);pose.wide=Mathf.Lerp(1+d.landSquash*.8f,d.swellScale,k);
    pose.tilt=d.tiltDegrees*(1-k);pose.white=d.whitePeak*v*v;return pose;
   }
   float q=s-swell,pop=Mathf.Max(1e-4f,d.popSeconds);
   if(q<pop){
    float w=q/pop;pose.wide=d.swellScale*(1+.4f*w);pose.tall=d.swellScale*(1-w)*(1-w);pose.white=d.whitePeak;pose.shadow=1-w;
    return pose;
   }
   pose.wide=pose.tall=pose.shadow=0;pose.gone=true;return pose;
  }
 }
}
