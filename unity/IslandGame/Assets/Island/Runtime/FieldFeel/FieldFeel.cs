using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace IslandGame {
 // U1 (phone feedback 2026-11-30, technical-artist): hero field feel after the pose is sampled - foot / landing / dash dust (#2), the
 // sheathed katana's run bob (#6), the hero's real shadow switch (#3). Owned by Battle3DView (one per world). Display only.
 // Options are runtime switches for side-by-side review (nothing is saved).
 public sealed class FieldFeel:IDisposable {
  public bool Dust=true,Sheath=true,HeroShadow=true;
  // Landing: airborne above LandAir m, then back under GroundAir m. Dash puffs at a rush's start and end.
  public const float LandAir=.15f,GroundAir=.02f;
  public readonly struct Frame {
   // kind: hero motion kind ("" when none). locomotion: no motion kind (run / walk / idle clip). run: a run clip.
   // budgetLevel: IslandFrameBudget level, kept for QA logs only. The dust does not follow it (phone ch1d 2026-12-01: the level flips
   // 2 <-> 3 every few seconds on the device, and level 3 = no foot dust / level 2 = half read as dust that comes and goes on the road).
   public readonly string kind;public readonly bool run,locomotion;public readonly float air,dt,earth;public readonly int budgetLevel;
   public Frame(string kind,bool run,float air,float dt,float earth,int budgetLevel){
    this.kind=kind??"";this.run=run;locomotion=string.IsNullOrEmpty(kind);this.air=air;this.dt=Mathf.Max(0,dt);this.earth=earth;this.budgetLevel=budgetLevel;}
  }
  readonly FootDustVfx dust;FootPlantDetector left,right;SheathBob bob;Transform boundModel;Renderer[] heroRenderers=Array.Empty<Renderer>();
  bool airborne;string lastKind="";bool heroShadowApplied=true;Vector3 lastRoot,velocity;bool hasRoot;int walkPlants;
  public FootDustVfx DustVfx=>dust;public SheathBob Bob=>bob;
  public int FootPuffs{get;private set;}public int LandPuffs{get;private set;}public int DashPuffs{get;private set;}
  // Earth share of the dust colour: 1 on the chapter road, 0 on grass (ChapterPathMask); a mid value off the chapter field.
  public const float DefaultEarth=.6f;
  public static float Earth(ChapterGroundDressing ground,Vector3 at)=>ground!=null&&ground.Shown?ground.Mask.Weight(at.x,at.z):DefaultEarth;
  public FieldFeel(Transform world){dust=new FootDustVfx(world,FieldFeelAssets.Load());}
  public void Bind(Transform model,Transform hips){
   if(model==boundModel)return;boundModel=model;bob=SheathBob.For(model,hips);
   heroRenderers=model?model.GetComponentsInChildren<Renderer>(true):Array.Empty<Renderer>();
   left.Reset();right.Reset();foreach(var r in heroRenderers)if(r)SkipOutlineShadow(r);heroShadowApplied=!HeroShadow;ApplyHeroShadow();
  }
  // The outline shell is a second material on the same mesh (LocalRev2/Cel _Outline 1). Its shadow pass would draw every hero triangle a
  // second time (measured +83k tris), so the hero gets a copy of each outline material with the ShadowCaster pass off. Made once per
  // source material at bind, never per frame; the source assets are not touched.
  static readonly int OutlineId=Shader.PropertyToID("_Outline");readonly Dictionary<Material,Material> outlineCopies=new Dictionary<Material,Material>();
  void SkipOutlineShadow(Renderer r){
   var mats=r.sharedMaterials;bool changed=false;
   for(int i=0;i<mats.Length;i++){var m=mats[i];if(!m||!m.HasProperty(OutlineId)||m.GetFloat(OutlineId)<=.5f||outlineCopies.ContainsValue(m))continue;
    if(!outlineCopies.TryGetValue(m,out var copy)){
     copy=new Material(m){name=m.name+" - no shadow"};copy.SetShaderPassEnabled("ShadowCaster",false);outlineCopies.Add(m,copy);}
    mats[i]=copy;changed=true;}
   if(changed)r.sharedMaterials=mats;
  }
  // Right after a successful hero pose sample. root = actor root (ground + air), feet = foot bones (may be null).
  public void AfterHeroPose(Transform model,Transform hips,Transform root,Transform leftFoot,Transform rightFoot,in Frame f){
   Bind(model,hips);ApplyHeroShadow();
   bob?.Apply(f.locomotion,f.dt,Sheath);
   var ground=root.position-Vector3.up*f.air;
   if(hasRoot&&f.dt>1e-4f){var v=(root.position-lastRoot)/f.dt;v.y=0;velocity=Vector3.Lerp(velocity,v,.5f);}lastRoot=root.position;hasRoot=true;
   if(Dust&&root){
    // One emitter, at most MaxParticles (256) shreds, one draw: kept at every budget level.
    if((f.locomotion||f.kind=="rush")&&f.air<GroundAir){
     var gait=f.kind=="rush"?DustGait.Dash:f.run?DustGait.Run:DustGait.Walk;
     if(leftFoot&&left.Step(leftFoot.position.y-ground.y,f.dt))Foot(leftFoot.position,ground.y,gait,f);
     if(rightFoot&&right.Step(rightFoot.position.y-ground.y,f.dt))Foot(rightFoot.position,ground.y,gait,f);
    }
    if(airborne&&f.air<GroundAir){dust.Play(ground,FootDustVfx.Land,f.earth,Vector3.zero,true);LandPuffs++;}
    if(f.kind=="rush"&&lastKind!="rush"){dust.Play(ground,FootDustVfx.DashEdge,f.earth,velocity,false);DashPuffs++;}
    else if(lastKind=="rush"&&f.kind!="rush"&&f.air<GroundAir){dust.Play(ground,FootDustVfx.DashEdge,f.earth,velocity,true,.7f);DashPuffs++;}
   }
   if(f.air>LandAir)airborne=true;else if(f.air<GroundAir)airborne=false;lastKind=f.kind;
  }
  void Foot(Vector3 foot,float groundY,DustGait gait,in Frame f){
   // DUST2: walking puffs every DustRules.WalkEvery plants only; no dust on grass (DustRules.EarthAmount inside Play).
   if(gait==DustGait.Walk&&!DustRules.WalkPuff(walkPlants++))return;
   foot.y=groundY;dust.Play(foot,FootDustVfx.Foot(gait),f.earth,velocity,false);FootPuffs++;
  }
  void ApplyHeroShadow(){
   if(heroShadowApplied==HeroShadow)return;heroShadowApplied=HeroShadow;
   foreach(var r in heroRenderers)if(r)r.shadowCastingMode=HeroShadow?ShadowCastingMode.On:ShadowCastingMode.Off;
  }
  public void Dispose(){dust?.Dispose();foreach(var m in outlineCopies.Values)if(m)UnityEngine.Object.Destroy(m);outlineCopies.Clear();}
 }
}
