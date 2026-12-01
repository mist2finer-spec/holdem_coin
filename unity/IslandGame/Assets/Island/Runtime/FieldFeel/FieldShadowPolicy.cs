using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace IslandGame {
 // U1 (phone feedback #3, 2026-11-30). Pure rules of the field shadows; FieldShadowRange and Battle3DView apply them.
 //  - Real shadows: the hero (LocalRev2/Cel now has a ShadowCaster pass), mobs and props cast with the battle key light.
 //  - Contact disc: hidden where real shadows show (QuarterView); kept on the ground under a jumping actor otherwise (side view or no
 //    shadow map), shrinking with height. It never rides up with the body any more.
 //  - Frame budget: level 2 keeps only tall props casting (trees, menhirs), level 3 none; actors always cast.
 public static class FieldShadowPolicy {
  // Chapter field camera reach: Far shot (distance 19, pitch 50) sees ~28 m from the camera; one cascade over 35 m is sharper than
  // the pipeline's 2 cascades over 55 m and draws the casters once instead of twice.
  public const float FieldShadowDistance=35;public const int FieldCascades=1;
  // Props at least this tall (renderer bounds, m) still cast at budget level 2.
  public const float TallPropHeight=2f;
  // Disc size at the top of a jump (fraction) and the height where it gets there (m).
  public const float DiscApexScale=.55f,DiscApexHeight=1.2f;
  public struct Disc{public bool visible;public Vector3 localPosition,localScale;}
  // air: height of the actor root above its ground (m). realShadows: the shadow map is on and the actor casts.
  public static Disc ContactDisc(Vector3 baseScale,float air,bool realShadows,bool sideView){
   air=Mathf.Max(0,air);float k=Mathf.Lerp(1,DiscApexScale,Mathf.Clamp01(air/DiscApexHeight));
   return new Disc{visible=!realShadows||sideView,localPosition=new Vector3(0,.005f-air,0),localScale=new Vector3(baseScale.x*k,baseScale.y,baseScale.z*k)};
  }
  // Places an actor's disc (Battle3DView.Draw, every actor every frame; no allocation).
  public static void PlaceDisc(Transform disc,Vector3 baseScale,float air,bool realShadows,bool sideView){
   var d=ContactDisc(baseScale,air,realShadows,sideView);disc.localPosition=d.localPosition;disc.localScale=d.localScale;
   if(disc.gameObject.activeSelf!=d.visible)disc.gameObject.SetActive(d.visible);
  }
  public static ShadowCastingMode SceneryCasting(int level,ShadowCastingMode authored,float height)=>
   level<2?authored:level==2&&height>=TallPropHeight?authored:ShadowCastingMode.Off;
  // Main light shadows are drawn this frame (pipeline + key light).
  public static bool MainLightShadowsOn(Light key)=>key&&key.shadows!=LightShadows.None&&key.isActiveAndEnabled&&
   GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp&&rp.supportsMainLightShadows;
 }

 // Chapter field shadow range (FieldShadowPolicy.FieldShadowDistance / FieldCascades) on the active URP asset while a chapter tile is
 // shown; the asset's own values come back on Dispose (ChapterFieldView.Dispose, also on leaving Play). Runtime only: the asset file
 // is not marked dirty, so nothing is saved.
 public sealed class FieldShadowRange:IDisposable {
  readonly UniversalRenderPipelineAsset asset;readonly float distance;readonly int cascades;
  public FieldShadowRange(){
   asset=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;if(!asset)return;
   distance=asset.shadowDistance;cascades=asset.shadowCascadeCount;
   asset.shadowDistance=FieldShadowPolicy.FieldShadowDistance;asset.shadowCascadeCount=FieldShadowPolicy.FieldCascades;
  }
  public void Dispose(){if(!asset)return;asset.shadowDistance=distance;asset.shadowCascadeCount=cascades;}
 }
}
