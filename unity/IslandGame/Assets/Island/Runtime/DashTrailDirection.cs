using UnityEngine;
namespace IslandGame {
 // hitfeel-death-20261130 (dash-button-20261129 follow-up): direction of the rush trail (ReferenceCombatVfx kind 3). The trail is drawn
 // along local -x * side behind the dash start. A dash with a depth component (QuarterView boss fight: hero.direction from the stick)
 // turns the root by yaw so local +x is the travel direction (world (x, 0, y) of the kernel direction); a side-view dash (direction
 // y = 0, or none) keeps the old mirrored trail (yaw 0, side = facing), so the normal zones look exactly as before.
 public static class DashTrailDirection {
  public const float DepthThreshold=1e-3f;
  public static void Resolve(bool hasDirection,float x,float y,int facing,out float yaw,out int side){
   if(!hasDirection||Mathf.Abs(y)<DepthThreshold||x*x+y*y<1e-6f){yaw=0;side=facing<0?-1:1;return;}
   yaw=Mathf.Atan2(-y,x)*Mathf.Rad2Deg;side=1;
  }
 }
}
