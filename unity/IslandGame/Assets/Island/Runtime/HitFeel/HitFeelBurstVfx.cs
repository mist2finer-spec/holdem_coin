using System;
using UnityEngine;
using UnityEngine.Rendering;
namespace IslandGame {
 // skill-vfx-hitfeel-20261129: the kill burst (light + shards) of CombatHitFeel. Two pooled particle systems on the battle layer;
 // every burst is a few Emit calls (no allocation, no new objects). Real-time display only.
 public sealed class HitFeelBurstVfx:IDisposable {
  readonly GameObject root;readonly ParticleSystem glow,shards;readonly Material glowMaterial,shardMaterial;readonly Mesh shardMesh;
  public int Bursts{get;private set;}
  public int LiveParticles=>(glow?glow.particleCount:0)+(shards?shards.particleCount:0);
  public HitFeelBurstVfx(Transform parent,Shader shader){
   root=new GameObject("Hit feel · kill bursts");root.layer=30;root.transform.SetParent(parent,false);
   if(!shader)shader=Shader.Find("Island/Hit Burst");
   glowMaterial=new Material(shader){name="Hit feel · glow"};glowMaterial.SetFloat("_Soft",1);glowMaterial.SetFloat("_Intensity",2.2f);
   shardMaterial=new Material(shader){name="Hit feel · shards"};shardMaterial.SetFloat("_Soft",0);shardMaterial.SetFloat("_Intensity",1.6f);
   shardMesh=ShardMesh();
   glow=System("Kill glow",glowMaterial,null,48);shards=System("Kill shards",shardMaterial,shardMesh,192);
  }
  // A thin irregular triangle (both faces drawn by the shader).
  static Mesh ShardMesh(){
   var m=new Mesh{name="Hit feel · shard"};
   m.vertices=new[]{new Vector3(-.5f,-.35f,0),new Vector3(.55f,-.2f,.05f),new Vector3(-.05f,.6f,-.04f)};
   m.uv=new[]{Vector2.zero,Vector2.right,Vector2.up};m.colors=new[]{Color.white,Color.white,Color.white};m.triangles=new[]{0,1,2};
     m.RecalculateBounds();return m;
  }
  ParticleSystem System(string name,Material material,Mesh mesh,int max){
   var go=new GameObject(name);go.layer=30;go.transform.SetParent(root.transform,false);var ps=go.AddComponent<ParticleSystem>();
   ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
   var main=ps.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=max;
   main.startLifetime=.3f;main.startSpeed=0;main.gravityModifier=mesh?1.4f:0;main.startRotation3D=mesh;
   var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;
   var color=ps.colorOverLifetime;color.enabled=true;var g=new Gradient();
   g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},mesh?new[]{new GradientAlphaKey(1,0),
     new GradientAlphaKey(1,.55f),new GradientAlphaKey(0,1)}:new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.75f,.35f),new GradientAlphaKey(0,1)});
   color.color=g;
   var size=ps.sizeOverLifetime;size.enabled=true;
   size.size=new ParticleSystem.MinMaxCurve(1,mesh?AnimationCurve.Linear(0,1,1,.35f):new AnimationCurve(new Keyframe(0,.45f),new Keyframe(.25f,1),
     new Keyframe(1,1.2f)));
   if(mesh){var rot=ps.rotationOverLifetime;rot.enabled=true;rot.separateAxes=true;rot.x=new ParticleSystem.MinMaxCurve(-14,14);
     rot.y=new ParticleSystem.MinMaxCurve(-14,14);rot.z=new ParticleSystem.MinMaxCurve(-14,14);}
   var r=go.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
   if(mesh){r.renderMode=ParticleSystemRenderMode.Mesh;r.mesh=mesh;r.alignment=ParticleSystemRenderSpace.Local;
     }else r.renderMode=ParticleSystemRenderMode.Billboard;
   ps.Play();return ps;
  }
  // One kill: an element-coloured glow with a white core at `at`, shards thrown up and along the hit direction. shardsAllowed = false
  // (frame budget level >= 1) keeps only the glow.
  public void Play(Vector3 at,Color color,Vector3 direction,in HitFeelTuning t,bool shardsAllowed){
   Bursts++;var e=new ParticleSystem.EmitParams{position=at,velocity=Vector3.zero,applyShapeToPosition=false};
   e.startLifetime=t.burstSeconds;e.startSize=t.burstGlowMeters;e.startColor=Clamp(color,1);glow.Emit(e,1);
   e.startLifetime=t.burstSeconds*.7f;e.startSize=t.burstGlowMeters*.45f;e.startColor=new Color32(255,255,255,255);glow.Emit(e,1);
   if(!shardsAllowed||t.shardCount<=0)return;
   var flat=new Vector3(direction.x,0,direction.z);if(flat.sqrMagnitude<1e-4f)flat=Vector3.right;flat.Normalize();
   var bright=Clamp(Color.Lerp(color,Color.white,.35f),1);
   for(int i=0;i<t.shardCount;i++){
    var v=flat*UnityEngine.Random.Range(.2f,1.1f)+Vector3.up*UnityEngine.Random.Range(.55f,1.25f)+UnityEngine.Random.insideUnitSphere*.75f;
    e.position=at+UnityEngine.Random.insideUnitSphere*.08f;e.velocity=v.normalized*t.shardSpeed*UnityEngine.Random.Range(.55f,1.15f);
    e.startLifetime=UnityEngine.Random.Range(.28f,.5f);e.startSize=t.shardSize*UnityEngine.Random.Range(.6f,1.35f);
    e.rotation3D=new Vector3(UnityEngine.Random.Range(0,360f),UnityEngine.Random.Range(0,360f),UnityEngine.Random.Range(0,360f));
    e.startColor=i%3==0?new Color32(255,255,255,255):bright;shards.Emit(e,1);
   }
  }
  // Particle colours are 8 bit: an HDR element colour is scaled down to its largest channel (the shader adds the brightness back).
  static Color32 Clamp(Color c,float a){float m=Mathf.Max(1,Mathf.Max(c.r,Mathf.Max(c.g,c.b)));return new Color(c.r/m,c.g/m,c.b/m,a);}
  public void Clear(){if(glow)glow.Clear();if(shards)shards.Clear();}
  public void Dispose(){if(root)UnityEngine.Object.Destroy(root);if(glowMaterial)UnityEngine.Object.Destroy(glowMaterial);
    if(shardMaterial)UnityEngine.Object.Destroy(shardMaterial);if(shardMesh)UnityEngine.Object.Destroy(shardMesh);}
 }
}
