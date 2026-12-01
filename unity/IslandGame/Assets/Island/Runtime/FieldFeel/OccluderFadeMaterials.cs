using System;
using System.Collections.Generic;
using UnityEngine;
namespace IslandGame {
 // U1 (phone feedback #8, 2026-11-30): materials and per-renderer fade value of a prop faded in front of the hero.
 // A material whose shader has _OccluderFade (Island/Source/Leaf, Island/Occluder Fade) is kept and only gets the value through a
 // property block; any other (the diorama URP/Lit copies) is swapped for a cached "Island/Occluder Fade" copy while faded.
 // Owned by BattleForegroundOcclusion; materials are made once per source material, nothing is allocated per frame.
 public sealed class OccluderFadeMaterials:IDisposable {
  public static readonly int FadeId=Shader.PropertyToID("_OccluderFade");
  static readonly int BaseMap=Shader.PropertyToID("_BaseMap"),BaseColor=Shader.PropertyToID("_BaseColor"),Cutoff=Shader.PropertyToID("_Cutoff"),
   AlphaClip=Shader.PropertyToID("_AlphaClip"),Cull=Shader.PropertyToID("_Cull");
  readonly Shader shader;readonly Dictionary<Material,Material> copies=new Dictionary<Material,Material>();
  readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
  public bool Ready=>shader;
  public int Copies=>copies.Count;
  public OccluderFadeMaterials(Shader shader){this.shader=shader;}
  public static OccluderFadeMaterials Create(){var assets=FieldFeelAssets.Load();return new OccluderFadeMaterials(assets?assets.occluderFade:null);}
  // The material drawn while faded.
  public Material Faded(Material source){
   if(!source||!shader||source.HasProperty(FadeId))return source;if(copies.TryGetValue(source,out var known))return known;
   var m=new Material(shader){name=source.name+" · occluder fade",enableInstancing=true};
   Texture tex=source.HasProperty(BaseMap)?source.GetTexture(BaseMap):source.HasProperty("_MainTex")?source.GetTexture("_MainTex"):null;
   m.SetTexture(BaseMap,tex);
   if(source.HasProperty(BaseMap)){m.SetTextureScale(BaseMap,source.GetTextureScale(BaseMap));m.SetTextureOffset(BaseMap,source.GetTextureOffset(BaseMap));}
   m.SetColor(BaseColor,source.HasProperty(BaseColor)?source.GetColor(BaseColor):source.HasProperty("_Color")?source.GetColor("_Color"):Color.white);
   bool cutout=source.IsKeywordEnabled("_ALPHATEST_ON")||source.GetTag("RenderType",false)=="TransparentCutout";
   m.SetFloat(AlphaClip,cutout?1:0);m.SetFloat(Cutoff,source.HasProperty(Cutoff)?source.GetFloat(Cutoff):.5f);
   m.SetFloat(Cull,source.HasProperty(Cull)?source.GetFloat(Cull):2);
   copies.Add(source,m);return m;
  }
  // The fade value is written into a copy of the renderer's current block, so values another system put there (tint, flash)
  // survive. At fade 0 a renderer that had no block when the fade began (hadBlock, read by the caller on the swap) gets it
  // cleared and goes back to SRP batching; one that had a block keeps it with the fade at 0.
  public void Apply(Renderer r,float fade,bool hadBlock){
   if(!r)return;
   if(fade<=0&&!hadBlock){r.SetPropertyBlock(null);return;}
   r.GetPropertyBlock(block);
   block.SetFloat(FadeId,Mathf.Max(0,fade));
   r.SetPropertyBlock(block);
  }
  // The copies are keyed by source materials that die with their battle (diorama copies), so the owner releases them when the
  // battle view is cleared; the cache then starts empty for the next battle.
  public void Dispose(){
   foreach(var m in copies.Values)if(m){if(Application.isPlaying)UnityEngine.Object.Destroy(m);else UnityEngine.Object.DestroyImmediate(m);}copies.Clear();}
 }
 // Fade timing (pure): seconds from solid to fully faded and back.
 public static class OccluderFadeTiming {
  public const float InSeconds=.18f,OutSeconds=.3f;
  public static float Step(float current,bool faded,float dt)=>Mathf.MoveTowards(current,faded?1:0,Mathf.Max(0,dt)/(faded?InSeconds:OutSeconds));
  // QuarterView test of one prop (pure, tests): the camera->hero ray enters its bounds before the hero (hitDistance < rayLength - margin)
  // and the prop centre is not more than BehindAllowance m beyond the hero along the camera's ground forward.
  public const float RayMargin=.4f,BehindAllowance=1f;
  public static bool InFront(bool rayHits,float hitDistance,float rayLength,float centreAlong)=>
   rayHits&&hitDistance<rayLength-RayMargin&&centreAlong<BehindAllowance;
 }
}
