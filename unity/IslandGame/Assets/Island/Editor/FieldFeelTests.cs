using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandGame.Tests {
 // U1 (phone feedback 2026-11-30, technical-artist): pure rules of the field shadows, occluder fade, foot dust and sheath bob.
 public sealed class FieldFeelTests {
  [Test] public void Contact_disc_hides_under_real_shadows_and_stays_on_the_ground(){
   var s=new Vector3(.48f,.004f,.2f);
   var quarter=FieldShadowPolicy.ContactDisc(s,0,true,false);Assert.IsFalse(quarter.visible);
   var side=FieldShadowPolicy.ContactDisc(s,0,true,true);Assert.IsTrue(side.visible);
   var noMap=FieldShadowPolicy.ContactDisc(s,1.2f,false,false);Assert.IsTrue(noMap.visible);
   Assert.AreEqual(.005f-1.2f,noMap.localPosition.y,1e-5f,"the disc stays on the ground under a jump");
   Assert.AreEqual(s.x*FieldShadowPolicy.DiscApexScale,noMap.localScale.x,1e-5f);Assert.AreEqual(s.y,noMap.localScale.y,1e-6f);
   var standing=FieldShadowPolicy.ContactDisc(s,0,false,false);Assert.AreEqual(s,standing.localScale);
  }
  [Test] public void Scenery_shadows_drop_small_props_at_level_2_and_all_at_level_3(){
   Assert.AreEqual(ShadowCastingMode.On,FieldShadowPolicy.SceneryCasting(1,ShadowCastingMode.On,.3f));
   Assert.AreEqual(ShadowCastingMode.On,FieldShadowPolicy.SceneryCasting(2,ShadowCastingMode.On,6));
   Assert.AreEqual(ShadowCastingMode.Off,FieldShadowPolicy.SceneryCasting(2,ShadowCastingMode.On,.5f));
   Assert.AreEqual(ShadowCastingMode.Off,FieldShadowPolicy.SceneryCasting(3,ShadowCastingMode.On,6));
   Assert.AreEqual(ShadowCastingMode.Off,FieldShadowPolicy.SceneryCasting(0,ShadowCastingMode.Off,6),"an authored non-caster stays off");
  }
  [Test] public void Occluder_fade_times_and_front_test(){
   float f=0;for(int i=0;i<11;i++)f=OccluderFadeTiming.Step(f,true,1/60f);Assert.AreEqual(1,f,1e-4f,"faded within ~.18 s");
   for(int i=0;i<10;i++)f=OccluderFadeTiming.Step(f,false,1/60f);Assert.Greater(f,0,"fades back slower");
   for(int i=0;i<10;i++)f=OccluderFadeTiming.Step(f,false,1/60f);Assert.AreEqual(0,f,1e-4f);
   Assert.IsTrue(OccluderFadeTiming.InFront(true,8,15,-3));
   Assert.IsFalse(OccluderFadeTiming.InFront(true,8,15,3),"a tree whose centre is behind the hero is not faded");
   Assert.IsFalse(OccluderFadeTiming.InFront(true,14.8f,15,0),"the ray reaches the hero first");
   Assert.IsFalse(OccluderFadeTiming.InFront(false,0,15,-3));
  }
  // A foot that lifts 12 cm every .7 s at 60 fps plants once per cycle; a still foot never does.
  [Test] public void Foot_plants_once_per_step(){
   var d=new FootPlantDetector();int plants=0;const float dt=1/60f;
   for(int i=0;i<210;i++){float t=i*dt;float h=.09f+.12f*Mathf.Max(0,Mathf.Sin(2*Mathf.PI*t/.7f));if(d.Step(h,dt))plants++;}
   Assert.AreEqual(5,plants,1);
   var still=new FootPlantDetector();int none=0;for(int i=0;i<200;i++)if(still.Step(.09f,dt))none++;Assert.AreEqual(0,none);
  }
  // DUST2 (user 2026-11-30): no dirt dust on grass, a soft edge at the road border; walking puffs on every second plant.
  [Test] public void Dust_follows_the_road_mask_and_walk_puffs_every_second_step(){
   Assert.AreEqual(0,DustRules.EarthAmount(0),1e-6f);Assert.AreEqual(0,DustRules.EarthAmount(DustRules.EarthStart),1e-6f);
   Assert.AreEqual(1,DustRules.EarthAmount(1),1e-6f);float mid=DustRules.EarthAmount(.55f);Assert.Greater(mid,0);Assert.Less(mid,1);
   int puffs=0;for(int i=0;i<10;i++)if(DustRules.WalkPuff(i))puffs++;Assert.AreEqual(5,puffs);Assert.IsFalse(DustRules.WalkPuff(0));
  }
  // DUST2: the shred noise texture tiles (wraps at Size) and stays in 0..1.
  [Test] public void Dust_noise_tiles_and_stays_in_range(){
   for(int y=0;y<DustNoiseTexture.Size;y+=5){
    Assert.AreEqual(DustNoiseTexture.Octave(0,y,8,7),DustNoiseTexture.Octave(DustNoiseTexture.Size,y,8,7),1e-5f);
    Assert.AreEqual(DustNoiseTexture.Octave(y,0,16,7),DustNoiseTexture.Octave(y,DustNoiseTexture.Size,16,7),1e-5f);
    for(int x=0;x<DustNoiseTexture.Size;x+=7){float v=DustNoiseTexture.Octave(x,y,8,3);Assert.GreaterOrEqual(v,0);Assert.LessOrEqual(v,1);}
   }
  }
  [Test] public void Sheath_spring_lags_overshoots_and_settles(){
   var s=new SheathSpring();float peak=0;for(int i=0;i<60;i++){s.Step(.05f,1/60f,SheathBob.Frequency,SheathBob.DampingRatio);peak=Mathf.Max(peak,s.x);}
   Assert.Greater(peak,.05f,"overshoot");Assert.AreEqual(.05f,s.x,.001f,"settled after 1 s");
   var first=new SheathSpring();first.Step(.05f,1/60f,SheathBob.Frequency,SheathBob.DampingRatio);Assert.Less(first.x,.025f,"lags the body");
   Assert.AreEqual(1,SheathBob.Ramp(.5f,true,1),1e-5f);Assert.AreEqual(0,SheathBob.Ramp(1,false,SheathBob.FadeOutSeconds),1e-4f);
  }
  [Test] public void Field_feel_assets_and_shaders_are_there(){
   var a=FieldFeelAssets.Load();Assert.IsNotNull(a);Assert.IsNotNull(a.occluderFade);Assert.IsNotNull(a.dust);
   Assert.IsTrue(a.occluderFade.isSupported);Assert.IsTrue(a.dust.isSupported);
   var cel=Shader.Find("LocalRev2/Cel");Assert.IsNotNull(cel);var m=new Material(cel);
   try{Assert.GreaterOrEqual(m.FindPass("ShadowCaster"),0,"the hero casts a shadow");}finally{Object.DestroyImmediate(m);}
   foreach(var twin in new[]{a.occluderFade,a.occluderLeaf}){
    Assert.IsNotNull(twin);Assert.IsTrue(twin.isSupported,twin.name);var t=new Material(twin);
    try{
     Assert.AreEqual((int)RenderQueue.Transparent,t.renderQueue,"translucent while faded");
     Assert.GreaterOrEqual(t.FindPass("OccluderDepth"),0,"depth pre-pass keeps inner leaves from stacking");
     Assert.GreaterOrEqual(t.FindPass("ShadowCaster"),0,"the faded prop keeps its shadow");
     Assert.IsTrue(t.HasProperty(OccluderFadeMaterials.FadeId)&&t.HasProperty(OccluderFadeMaterials.AlphaId));
    }finally{Object.DestroyImmediate(t);}
   }
   Assert.AreEqual(Shader.Find("Island/Source/Leaf"),a.leaf);
  }
  // FIX (user 2026-11-30): faded props swap to translucent copies (no dither); a leaf keeps all its values on the twin shader.
  [Test] public void Faded_props_get_cached_translucent_copies(){
   var a=FieldFeelAssets.Load();var fade=new OccluderFadeMaterials(a.occluderFade,a.leaf,a.occluderLeaf);
   var lit=new Material(Shader.Find("Universal Render Pipeline/Lit"));lit.EnableKeyword("_ALPHATEST_ON");lit.SetFloat("_Cutoff",.4f);
   var leaf=new Material(a.leaf);var green=new Color(.2f,.5f,.1f,1);leaf.SetColor("_LeafColor",green);leaf.SetFloat("_CutOff",.27f);
   try{
    var copy=fade.Faded(lit);Assert.AreNotSame(lit,copy);Assert.AreSame(copy,fade.Faded(lit));
    Assert.AreEqual(1,copy.GetFloat("_AlphaClip"));Assert.AreEqual(.4f,copy.GetFloat("_Cutoff"),1e-5f);
    Assert.AreEqual(OccluderFadeTiming.Alpha,copy.GetFloat(OccluderFadeMaterials.AlphaId),1e-5f);
    var twin=fade.Faded(leaf);Assert.AreSame(a.occluderLeaf,twin.shader);Assert.AreEqual((int)RenderQueue.Transparent,twin.renderQueue);
    Assert.AreEqual(green,twin.GetColor("_LeafColor"));Assert.AreEqual(.27f,twin.GetFloat("_CutOff"),1e-5f);
    Assert.AreEqual(OccluderFadeTiming.Alpha,twin.GetFloat(OccluderFadeMaterials.AlphaId),1e-5f);
    Assert.AreSame(a.leaf,leaf.shader,"the source leaf stays solid");Assert.AreEqual(2,fade.Copies);
   }finally{foreach(var m in new[]{lit,leaf})Object.DestroyImmediate(m);fade.Dispose();}
  }
  // BOSS-HIDE (user 2026-11-30): a rock beside the line to a ranged-attack warning is no longer caught in QuarterView; one on the line is.
  [Test] public void Boss_target_rules_catch_only_props_on_the_line(){
   var eye=new Vector3(0,10,-10);var warning=Vector3.zero;var size=Vector3.one;
   const float pad=OccluderTargetRules.QuarterPadding,side=OccluderTargetRules.SideWarningPadding,m=OccluderTargetRules.TargetMargin;
   var onLine=new Bounds(new Vector3(0,1,-1),size);
   Assert.IsTrue(OccluderTargetRules.Covers(onLine,eye,warning,pad,m));
   var beside=new Bounds(new Vector3(1.1f,1,-1),size);
   Assert.IsFalse(OccluderTargetRules.Covers(beside,eye,warning,pad,m),"1.1 m to the side: the QuarterView padding misses it");
   Assert.IsTrue(OccluderTargetRules.Covers(beside,eye,warning,side,m),"the side view padding still catches it (unchanged)");
   var behind=new Bounds(new Vector3(0,.5f,1.5f),size);
   Assert.IsFalse(OccluderTargetRules.Covers(behind,eye,warning,side,m),"a prop beyond the target never counts");
   Assert.IsFalse(OccluderTargetRules.Covers(onLine,eye,eye,pad,m));
  }
  // FIX (TD review 2026-11-30): the fade keeps another system's block and only clears a block it started.
  [Test] public void Fade_keeps_another_systems_property_block(){
   var go=GameObject.CreatePrimitive(PrimitiveType.Cube);var r=go.GetComponent<Renderer>();var fade=new OccluderFadeMaterials(null);
   var probe=new MaterialPropertyBlock();int tint=Shader.PropertyToID("_BaseColor");
   try{
    fade.Apply(r,.6f,false);Assert.IsTrue(r.HasPropertyBlock());fade.Apply(r,0,false);
    Assert.IsFalse(r.HasPropertyBlock(),"a block the fade started is cleared (SRP batching back)");
    probe.SetColor(tint,Color.red);r.SetPropertyBlock(probe);
    fade.Apply(r,.6f,true);r.GetPropertyBlock(probe);
    Assert.AreEqual(Color.red,probe.GetColor(tint));Assert.AreEqual(.6f,probe.GetFloat(OccluderFadeMaterials.FadeId),1e-5f);
    fade.Apply(r,0,true);r.GetPropertyBlock(probe);Assert.IsTrue(r.HasPropertyBlock(),"the other block stays");
    Assert.AreEqual(Color.red,probe.GetColor(tint));Assert.AreEqual(0,probe.GetFloat(OccluderFadeMaterials.FadeId),1e-6f);
   }finally{Object.DestroyImmediate(go);}
  }
  // FIX (TD review 2026-11-30): the rig outlives battles; clearing the battle view must destroy the fade copies, not keep them.
  [Test] public void Shade_ambient_is_cool_gray_not_navy(){
   var s=Resources.Load<BattleDioramaSettings>("BattleDioramaSettings");Assert.IsNotNull(s);
   foreach(var c in new[]{s.sky,s.equator}){
    Assert.LessOrEqual(c.b/c.r,BattleDioramaSettings.MaxShadeBlueRatio,c.ToString());Assert.GreaterOrEqual(c.b,c.r,c.ToString());
   }
  }
  [Test] public void Releasing_fade_materials_destroys_the_copies(){
   var rig=new GameObject("rig");var occlusion=rig.AddComponent<BattleForegroundOcclusion>();var cam=new GameObject("cam").AddComponent<Camera>();
   var lit=new Material(Shader.Find("Universal Render Pipeline/Lit"));
   try{
    occlusion.Apply(cam,Vector3.zero,55);Assert.IsNotNull(occlusion.FadeMaterials,"QuarterView makes the fade cache");
    var copy=occlusion.FadeMaterials.Faded(lit);Assert.AreNotSame(lit,copy);Assert.AreEqual(1,occlusion.FadeMaterials.Copies);
    occlusion.ReleaseFadeMaterials();
    Assert.IsNull(occlusion.FadeMaterials);Assert.IsTrue(copy==null,"the copy is destroyed");Assert.IsTrue(lit!=null,"the source is not");
    occlusion.Apply(cam,Vector3.zero,55);Assert.AreEqual(0,occlusion.FadeMaterials.Copies,"the next battle starts empty");
   }finally{
    occlusion.ReleaseFadeMaterials();Object.DestroyImmediate(lit);Object.DestroyImmediate(cam.gameObject);Object.DestroyImmediate(rig);
    Shader.SetGlobalVector("_MountOcclusionHero",Vector4.zero);
   }
  }
   // Phone ch1d (2026-12-01, "the dust on the dirt road comes and goes"): the frame budget level flips 2 <-> 3 on the device every few
  // seconds (logcat IslandPerf budget=2/3), and level 3 turned the foot dust off, level 2 halved it. The dust no longer follows the level.
  [Test] public void Foot_dust_does_not_follow_the_budget_level(){
   var a=RunPuffs(0);var b=RunPuffs(2);var c=RunPuffs(3);
   Assert.Greater(a.puffs,3,"a run on the road puffs at the plants");Assert.Greater(a.shreds,a.puffs,"several shreds per plant");
   Assert.AreEqual(a,b,"level 2: same plants, same shreds");Assert.AreEqual(a,c,"level 3: same plants, same shreds");
  }
  // 3.5 s of a run on full earth: two feet in opposite phase (.7 s cycle) at budget level `level`. Foot puffs and emitted shreds.
  static (int puffs,int shreds) RunPuffs(int level){
   var world=new GameObject("feel test world");
   try{
    var feel=new FieldFeel(world.transform);var model=new GameObject("model").transform;model.SetParent(world.transform);
    var root=new GameObject("root").transform;root.SetParent(world.transform);
    var l=new GameObject("l").transform;l.SetParent(world.transform);var r=new GameObject("r").transform;r.SetParent(world.transform);
    const float dt=1/60f;
    for(int i=0;i<210;i++){float t=i*dt;
     l.position=new Vector3(0,.09f+.12f*Mathf.Max(0,Mathf.Sin(2*Mathf.PI*t/.7f)),0);r.position=new Vector3(0,.09f+.12f*Mathf.Max(0,-Mathf.Sin(2*Mathf.PI*t/.7f)),0);
     feel.AfterHeroPose(model,null,root,l,r,new FieldFeel.Frame("",true,0,dt,1,level));}
    return (feel.FootPuffs,feel.DustVfx.LiveParticles);
   }finally{Object.DestroyImmediate(world);}
  }
 }
}
