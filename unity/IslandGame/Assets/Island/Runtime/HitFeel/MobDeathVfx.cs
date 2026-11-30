using System;
using UnityEngine;
using UnityEngine.Rendering;
namespace IslandGame {
 // hitfeel-death-20261130: the pop of a styled mob death (CombatHitFeel + MobDeathTiming.PopAt). Three pooled particle systems on the
 // battle layer: element glow with a white core, goo drops thrown up and along the hit (gravity), essence motes drifting up.
 // Every pop is a few Emit calls (no allocation, no new objects). Real-time display only.
 public sealed class MobDeathVfx:IDisposable {
  readonly GameObject root;readonly ParticleSystem glow,goo,essence;readonly Material glowMaterial,gooMaterial,essenceMaterial;
  public int Pops{get;private set;}
  public int LiveParticles=>(glow?glow.particleCount:0)+(goo?goo.particleCount:0)+(essence?essence.particleCount:0);
  public MobDeathVfx(Transform parent,Shader burstShader,Shader gooShader){
   root=new GameObject("Hit feel · mob deaths");root.layer=30;root.transform.SetParent(parent,false);
   if(!burstShader)burstShader=Shader.Find("Island/Hit Burst");if(!gooShader)gooShader=Shader.Find("Island/Death Goo");
   glowMaterial=new Material(burstShader){name="Mob death · glow"};glowMaterial.SetFloat("_Soft",1);glowMaterial.SetFloat("_Intensity",2.4f);
   essenceMaterial=new Material(burstShader){name="Mob death · essence"};essenceMaterial.SetFloat("_Soft",1);essenceMaterial.SetFloat("_Intensity",3f);
   gooMaterial=new Material(gooShader){name="Mob death · goo"};
   glow=System("Death glow",glowMaterial,48,0,Fade(.35f,.75f),Curve(.5f,1,1.25f));
   goo=System("Death goo",gooMaterial,256,2.4f,Fade(.7f,1),Curve(1,.9f,.45f));
   essence=System("Death essence",essenceMaterial,160,-.12f,Fade(.5f,.9f),Curve(.3f,1,0));
  }
  static Gradient Fade(float at,float alpha){
   var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
    new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(alpha,at),new GradientAlphaKey(0,1)});return g;
  }
  static AnimationCurve Curve(float start,float mid,float end)=>new AnimationCurve(new Keyframe(0,start),new Keyframe(.25f,mid),new Keyframe(1,end));
  ParticleSystem System(string name,Material material,int max,float gravity,Gradient fade,AnimationCurve size){
   var go=new GameObject(name);go.layer=30;go.transform.SetParent(root.transform,false);var ps=go.AddComponent<ParticleSystem>();
   ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
   var main=ps.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=max;
   main.startLifetime=.4f;main.startSpeed=0;main.gravityModifier=gravity;
   var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;
   var color=ps.colorOverLifetime;color.enabled=true;color.color=fade;
   var sizes=ps.sizeOverLifetime;sizes.enabled=true;sizes.size=new ParticleSystem.MinMaxCurve(1,size);
   var r=go.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
   r.renderMode=ParticleSystemRenderMode.Billboard;
   ps.Play();return ps;
  }
  // One pop at `at` (body centre). element: glow colour (HDR allowed); gooColor / essenceColor: the table entry. full = false (frame
  // budget level >= 1) keeps the glow and half the essence, no goo.
  public void Pop(Vector3 at,Vector3 direction,Color element,Color gooColor,Color essenceColor,in MobDeathTuning d,bool full){
   Pops++;var e=new ParticleSystem.EmitParams{position=at,velocity=Vector3.zero,applyShapeToPosition=false};
   e.startLifetime=d.glowSeconds;e.startSize=d.glowMeters;e.startColor=Clamp(element);glow.Emit(e,1);
   e.startLifetime=d.glowSeconds*.75f;e.startSize=d.glowMeters*.5f;e.startColor=new Color32(255,255,255,255);glow.Emit(e,1);
   var flat=new Vector3(direction.x,0,direction.z);if(flat.sqrMagnitude<1e-4f)flat=Vector3.right;flat.Normalize();
   if(full)for(int i=0;i<d.gooCount;i++){
    var v=flat*UnityEngine.Random.Range(.1f,.9f)+Vector3.up*UnityEngine.Random.Range(.6f,1.3f)+UnityEngine.Random.insideUnitSphere*.8f;
    e.position=at+UnityEngine.Random.insideUnitSphere*.1f;e.velocity=v.normalized*d.gooSpeed*UnityEngine.Random.Range(.5f,1.1f);
    e.startLifetime=UnityEngine.Random.Range(.35f,.6f);e.startSize=d.gooSize*UnityEngine.Random.Range(.6f,1.4f);
    e.startColor=Color.Lerp(gooColor,Color.white,UnityEngine.Random.Range(0,.3f));goo.Emit(e,1);
   }
   int motes=full?d.essenceCount:(d.essenceCount+1)/2;
   for(int i=0;i<motes;i++){
    var side=UnityEngine.Random.insideUnitCircle*.35f;
    e.position=at+new Vector3(side.x*.4f,.05f,side.y*.4f);e.velocity=new Vector3(side.x,d.essenceRise*UnityEngine.Random.Range(.6f,1.2f),side.y);
    e.startLifetime=d.essenceSeconds*UnityEngine.Random.Range(.7f,1.1f);e.startSize=d.essenceSize*UnityEngine.Random.Range(.7f,1.3f);
    e.startColor=essenceColor;essence.Emit(e,1);
   }
  }
  // Particle colours are 8 bit: an HDR colour is scaled down to its largest channel (the shader adds the brightness back).
  static Color32 Clamp(Color c){float m=Mathf.Max(1,Mathf.Max(c.r,Mathf.Max(c.g,c.b)));return new Color(c.r/m,c.g/m,c.b/m,1);}
  public void Clear(){if(glow)glow.Clear();if(goo)goo.Clear();if(essence)essence.Clear();}
  public void Dispose(){
   if(root)UnityEngine.Object.Destroy(root);
   if(glowMaterial)UnityEngine.Object.Destroy(glowMaterial);if(gooMaterial)UnityEngine.Object.Destroy(gooMaterial);
   if(essenceMaterial)UnityEngine.Object.Destroy(essenceMaterial);
  }
 }
}
