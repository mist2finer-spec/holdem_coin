using UnityEngine;
namespace IslandGame {
 // BOSS-HIDE (user 2026-11-30: "보스가 원거리 공격할때마다 오브젝트가 안보이는 현상"): the side view hid a prop whole when it stood
 // between the camera and the boss, the boss's hands or a ranged-attack warning, with wide paddings (.6 / .9 m a side). In QuarterView
 // those props now take the approved translucent fade instead, and only when the prop's bounds really meet the line to the target.
 // Pure (tests).
 public static class OccluderTargetRules {
  // Extra margin a side around a prop's bounds in QuarterView (the hero ray uses the same .15 m).
  public const float QuarterPadding=.15f;
  // The line must meet the prop this far before the target, so a prop at the target's own feet does not count.
  public const float TargetMargin=.3f,BossMargin=1f;
  // Side view (unchanged): paddings a side and margins of the hide rules.
  public const float SideBossPadding=.25f,SideHandPadding=.6f,SideWarningPadding=.9f;
  public static bool Covers(Bounds bounds,Vector3 from,Vector3 to,float padding,float margin){
   bounds.Expand(padding*2);
   var delta=to-from;float length=delta.magnitude;if(length<1e-4f)return false;
   return bounds.IntersectRay(new Ray(from,delta/length),out float distance)&&distance<length-margin;
  }
 }
}
