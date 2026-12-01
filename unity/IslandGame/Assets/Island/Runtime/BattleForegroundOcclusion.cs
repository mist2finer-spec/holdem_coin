using System.Collections.Generic;
using UnityEngine;
namespace IslandGame {
 public sealed class BattleForegroundOcclusion:MonoBehaviour {
  internal static readonly HashSet<BattleOccluder> Targets=new HashSet<BattleOccluder>();
  public bool protectSideView;public Transform additionalTarget;
  public bool protectAttack;public Vector3 rightHand,leftHand;public Transform warningTarget;
  public LayerMask occluderLayers=1<<30;public float foregroundSeparation=1;
  // U1 (phone feedback #8, 2026-11-30): "in front of the hero" was `bounds.center.z < hero.z - 1`, i.e. a camera looking along +z (side
  // view). The chapter field camera looks along its tile yaw (tile A: +x), so a tree between it and the hero was never picked and covered
  // her. QuarterView (pitch >= QuarterPitch) now measures along the camera's ground forward and fades the prop (screen door, hole around
  // the hero) instead of hiding it; the side view keeps its rule and its hide. Same one ray per prop as before (bounds test, no physics).
  public const float QuarterPitch=25;
  OccluderFadeMaterials fadeMaterials;
  public OccluderFadeMaterials FadeMaterials=>fadeMaterials;
  public int FadedProps{get;private set;}
  public void Apply(Camera camera,Vector3 player,float pitch){
   Shader.SetGlobalVector("_MountOcclusionHero",new Vector4(player.x,player.y+.65f,player.z,protectSideView?1:0));
   var eye=camera.transform.position;var heroPoint=player+Vector3.up*.7f;
   bool enabledView=pitch>=25||protectSideView;var ray=new Ray(eye,(heroPoint-eye).normalized);float length=Vector3.Distance(eye,heroPoint);
   bool quarter=pitch>=QuarterPitch;if(quarter&&fadeMaterials==null)fadeMaterials=OccluderFadeMaterials.Create();
   var forward=camera.transform.forward;forward.y=0;forward=forward.sqrMagnitude>1e-4f?forward.normalized:Vector3.forward;
   float dt=Time.unscaledDeltaTime;int faded=0;
   foreach(var target in Targets){
    if(!target)continue;bool hide=false,front=false;
    if(enabledView&&((1<<target.gameObject.layer)&occluderLayers.value)!=0){
     var bounds=target.Bounds;float distance;bounds.Expand(.3f);bool hit=bounds.IntersectRay(ray,out distance);
     if(quarter)front=OccluderFadeTiming.InFront(hit,distance,length,Vector3.Dot(bounds.center-player,forward));
     else hide=bounds.center.z<player.z-foregroundSeparation&&hit&&distance<length-.4f;
    }
    // BOSS-HIDE: the boss / hands / warning rules fade in QuarterView (tight padding) and keep hiding only in the side view.
    if(enabledView&&!front&&!hide){
     bool covered=CoversBossTargets(target.Bounds,eye,quarter);
     if(quarter)front=covered;else hide=covered;
    }
    target.SetHidden(hide);target.StepFade(front&&!hide,dt,fadeMaterials);if(target.Fade>0)faded++;
   }
   FadedProps=faded;
  }
  bool CoversBossTargets(Bounds bounds,Vector3 eye,bool quarter){
   float bossPad=quarter?OccluderTargetRules.QuarterPadding:OccluderTargetRules.SideBossPadding;
   float handPad=quarter?OccluderTargetRules.QuarterPadding:OccluderTargetRules.SideHandPadding;
   float warnPad=quarter?OccluderTargetRules.QuarterPadding:OccluderTargetRules.SideWarningPadding;
   const float margin=OccluderTargetRules.TargetMargin;
   var bossTop=additionalTarget?additionalTarget.position+Vector3.up*3:Vector3.zero;
   if(additionalTarget&&OccluderTargetRules.Covers(bounds,eye,bossTop,bossPad,OccluderTargetRules.BossMargin))return true;
   if(protectAttack&&OccluderTargetRules.Covers(bounds,eye,rightHand,handPad,margin))return true;
   if(protectAttack&&OccluderTargetRules.Covers(bounds,eye,leftHand,handPad,margin))return true;
   return warningTarget&&warningTarget.gameObject.activeInHierarchy&&OccluderTargetRules.Covers(bounds,eye,warningTarget.position,warnPad,margin);
  }
  void OnDisable(){
   Shader.SetGlobalVector("_MountOcclusionHero",Vector4.zero);foreach(var target in Targets)if(target){target.SetHidden(false);target.ClearFade();}}
  // The camera rig (and this component) outlives battles while the fade copies are keyed by one battle's materials. The battle
  // view calls this on Clear: props go back to their own materials first, then the copies are destroyed (made again on demand).
  public void ReleaseFadeMaterials(){
   foreach(var target in Targets)if(target)target.ClearFade();
   fadeMaterials?.Dispose();fadeMaterials=null;FadedProps=0;
  }
  void OnDestroy(){fadeMaterials?.Dispose();fadeMaterials=null;}
 }
}
