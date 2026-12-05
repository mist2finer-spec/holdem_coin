using System;
using System.Collections.Generic;
using UnityEngine;
namespace IslandGame {
 // U1 (phone feedback #8, 2026-11-30): materials and per-renderer fade value of a prop faded in front of the hero.
 // FIX (user 2026-11-30): every material of a faded prop is swapped for a cached translucent copy (smooth alpha, no dither):
 // a source-tree leaf gets its twin shader with all its values (Island/Source/Leaf Occluder), anything else (the diorama URP/Lit
 // copies) an "Island/Occluder Fade" copy of its base map / colour / cutoff. The fade value goes through a property block.
 // Owned by BattleForegroundOcclusion; materials are made once per source material, nothing is allocated per frame.
 public sealed class OccluderFadeMaterials:IDisposable {
  public static readonly int FadeId=Shader.PropertyToID("_OccluderFade"),AlphaId=Shader.PropertyToID("_OccluderAlpha");
  static readonly int BaseMap=Shader.PropertyToID("_BaseMap"),BaseColor=Shader.PropertyToID("_BaseColor"),Cutoff=Shader.PropertyToID("_Cutoff"),
   AlphaClip=Shader.PropertyToID("_AlphaClip"),Cull=Shader.PropertyToID("_Cull");
  readonly Shader shader,leaf,leafTwin;readonly Dictionary<Material,Material> copies=new Dictionary<Material,Material>();
  readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
  public bool Ready=>shader;
  public int Copies=>copies.Count;
  public OccluderFadeMaterials(Shader shader,Shader leaf=null,Shader leafTwin=null){this.shader=shader;this.leaf=leaf;this.leafTwin=leafTwin;}
  public static OccluderFadeMaterials Create(){
   var a=FieldFeelAssets.Load();
   return a?new OccluderFadeMaterials(a.occluderFade,a.leaf,a.occluderLeaf):new OccluderFadeMaterials(null);
  }
  // The material drawn while faded.
  public Material Faded(Material source){
   if(!source||!shader)return source;
   if(copies.TryGetValue(source,out var known))return known;
   Shader twin=leaf&&source.shader==leaf?leafTwin:null;
   if(!twin){
    string authored=source.GetTag("IslandOccluderTwin",false);
    if(authored.Length>0)twin=Shader.Find(authored);
   }
   var m=twin?ShaderTwin(source,twin):LitCopy(source);
   m.SetFloat(AlphaId,OccluderFadeTiming.Alpha);
   copies.Add(source,m);return m;
  }
  Material ShaderTwin(Material source,Shader twin){
   var m=new Material(source){name=source.name+" · occluder fade",enableInstancing=true};
   m.shader=twin;m.renderQueue=-1;
   // The town twin reuses its solid forward pass with transparent render states.
   if(twin!=leafTwin&&m.HasProperty("_WriteDepth")&&m.HasProperty("_SrcBlend")&&m.HasProperty("_DstBlend")){
    m.SetFloat("_WriteDepth",0);
    m.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
    m.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
   }
   return m;
  }
  Material LitCopy(Material source){
   var m=new Material(shader){name=source.name+" · occluder fade",enableInstancing=true};
   Texture tex=source.HasProperty(BaseMap)?source.GetTexture(BaseMap):source.HasProperty("_MainTex")?source.GetTexture("_MainTex"):null;
   m.SetTexture(BaseMap,tex);
   if(source.HasProperty(BaseMap)){m.SetTextureScale(BaseMap,source.GetTextureScale(BaseMap));m.SetTextureOffset(BaseMap,source.GetTextureOffset(BaseMap));}
   m.SetColor(BaseColor,source.HasProperty(BaseColor)?source.GetColor(BaseColor):source.HasProperty("_Color")?source.GetColor("_Color"):Color.white);
   bool cutout=source.IsKeywordEnabled("_ALPHATEST_ON")||source.GetTag("RenderType",false)=="TransparentCutout";
   m.SetFloat(AlphaClip,cutout?1:0);m.SetFloat(Cutoff,source.HasProperty(Cutoff)?source.GetFloat(Cutoff):.5f);
   m.SetFloat(Cull,source.HasProperty(Cull)?source.GetFloat(Cull):2);
   return m;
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
 // Fade timing (pure): seconds from solid to fully faded and back, and the faded opacity.
 public static class OccluderFadeTiming {
  public const float InSeconds=.18f,OutSeconds=.3f;
  // Opacity of a fully faded prop (smooth translucency, FIX 2026-11-30); the user judges it on screen.
  public const float Alpha=.35f;
  public static float Step(float current,bool faded,float dt)=>Mathf.MoveTowards(current,faded?1:0,Mathf.Max(0,dt)/(faded?InSeconds:OutSeconds));
  // QuarterView test of one prop (pure, tests): the camera->hero ray enters its bounds before the hero (hitDistance < rayLength - margin)
  // and the prop centre is not more than BehindAllowance m beyond the hero along the camera's ground forward.
  public const float RayMargin=.4f,BehindAllowance=1f;
  public static bool InFront(bool rayHits,float hitDistance,float rayLength,float centreAlong)=>
   rayHits&&hitDistance<rayLength-RayMargin&&centreAlong<BehindAllowance;
 }
}
