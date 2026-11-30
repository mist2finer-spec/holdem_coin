using UnityEngine;
namespace IslandGame {
 // skill-vfx-hitfeel-20261129: the pure timing of the display hit feel (no Unity objects; EditMode tests in HitFeelTimingTests).
 // age = presentation time since the hit contact (kernel contactAt). Nothing here feeds back into the kernel or the input.
 public static class HitFeelTiming {
  // Added white of the overlay: full for whiteShare of the time, then a quadratic fade to 0 at seconds.
  public static float Flash(float age,float seconds,float whiteShare){
   if(age<0||seconds<=0||age>=seconds)return 0;
   float full=seconds*Mathf.Clamp01(whiteShare);if(age<full)return 1;
   float u=(age-full)/Mathf.Max(1e-4f,seconds-full);return (1-u)*(1-u);
  }
  // The hit mob's pose is held (not sampled) from the contact for holdSeconds.
  public static bool Holding(float age,float holdSeconds)=>age>=0&&age<holdSeconds;
  // A killed mob also keeps its live pose from Lead before the contact (the snapshot may show it dead a frame or two before the shown
  // time reaches the contact), so the death squash / burn starts when the white hold ends, not under it.
  public const float Lead=.15f;
  public static bool HoldsDeath(float age,float holdSeconds)=>age>=-Lead&&age<holdSeconds;
  // A new hit restarts the hold only once the previous hold is over (a fast multi-hit or a damage tick never freezes a mob for good).
  public static bool RestartsHold(float contact,float holdStart,float holdSeconds)=>contact-holdStart>=holdSeconds+.05f;
  public const float PushOutSeconds=.06f;
  // Signed display offset along the hit direction (metres). During the hold: a shake around the place (sign flips at jitterHz, fading
  // to half). After it: out to push in PushOutSeconds; a live mob then eases back over returnSeconds, a killed one stays out.
  public static float Offset(float age,in HitFeelTuning t,bool killed){
   if(age<0)return 0;
   if(age<t.holdSeconds){
    float s=Mathf.Sin(age*t.jitterHz*2*Mathf.PI)>=0?1:-1;
    return t.jitterMeters*s*(1-.5f*age/Mathf.Max(1e-4f,t.holdSeconds));
   }
   float p=age-t.holdSeconds;
   if(p<PushOutSeconds){float u=p/PushOutSeconds;return t.pushMeters*(1-(1-u)*(1-u));}
   if(killed)return t.pushMeters;
   float back=(p-PushOutSeconds)/Mathf.Max(1e-4f,t.returnSeconds);if(back>=1)return 0;
   return t.pushMeters*(1-back*back*(3-2*back));
  }
  // Kill burst moment: when the killing hit's hold ends (the light and shards come out of the white freeze).
  public static float BurstAt(float killContact,float holdSeconds)=>killContact+holdSeconds;
  // Multi kill: true when `count` kill times (ring, unordered, NaN = empty) fall within `window` ending at `now`.
  public static bool MultiKill(float[] kills,float now,float window,int count){
   if(kills==null||count<=0)return false;int n=0;
   foreach(var k in kills)if(!float.IsNaN(k)&&k<=now+1e-4f&&now-k<=window)n++;
   return n>=count;
  }
  // Camera offset amplitude (0..1) of a shake started at `at`, quadratic fade.
  public static float Shake(float age,float seconds)=>age<0||seconds<=0||age>=seconds?0:(1-age/seconds)*(1-age/seconds);
 }
}
