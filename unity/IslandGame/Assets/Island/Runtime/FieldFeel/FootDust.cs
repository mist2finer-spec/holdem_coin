using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace IslandGame {
 // U1 (phone feedback #2, 2026-11-30): when a foot plants. Pure; fed the foot bone height above the actor's ground every pose.
 // The planted height differs per clip and rig, so the floor is learned: it follows the lowest height seen and creeps up slowly
 // (FloorRise m/s) so a new clip with higher soles re-arms. A plant = the foot rose Lift m over the floor and came back within Plant m.
 public struct FootPlantDetector {
  public const float Lift=.06f,Plant=.025f,FloorRise=.1f;
  float floor;bool armed,started;
  public float Floor=>floor;
  public bool Step(float height,float dt){
   if(!started){started=true;floor=height;return false;}
   floor=Mathf.Min(floor+FloorRise*Mathf.Max(0,dt),height);
   if(height>floor+Lift)armed=true;
   if(armed&&height<floor+Plant){armed=false;return true;}
   return false;
  }
  public void Reset(){started=armed=false;floor=0;}
 }
 public enum DustGait{Walk,Run,Dash}
 // DUST2 (user, 2026-11-30): pure rules of how much dust a spot and a step get.
 //  - "No dirt dust on grass": the amount follows the road mask (ChapterPathMask weight) - 0 below EarthStart, full from EarthFull,
 //    smooth in between so the road edge fades instead of cutting.
 //  - "Walking makes little dust": one walk puff every WalkEvery plants.
 public static class DustRules {
  public const float EarthStart=.35f,EarthFull=.8f;public const int WalkEvery=2;
  public static float EarthAmount(float earth)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(EarthStart,EarthFull,earth));
  public static bool WalkPuff(int plant)=>plant%WalkEvery==WalkEvery-1;
 }
 // One puff kind (named tuning). speed: impulse away from the motion (m/s); rise: upward impulse; inherit: share of the hero's ground
 // velocity the dust keeps; alpha: peak opacity scale; count: billboards per puff.
 public readonly struct DustPuff {
  public readonly float size,lifetime,speed,rise,inherit,alpha;public readonly int count;
  public DustPuff(float size,float lifetime,float speed,float rise,float inherit,float alpha,int count){
   this.size=size;this.lifetime=lifetime;this.speed=speed;this.rise=rise;this.inherit=inherit;this.alpha=alpha;this.count=count;}
 }
 // Pooled dust: one particle system on the battle layer, Emit only (no allocation, no new objects after construction).
 // DUST2 (user 2026-11-30: "not a round model - it should come out naturally, like the grass moving, like the real thing"):
 //  - a plant sends a low PLUME of several small smoke shreds, not one round puff: kicked back and sideways along the ground with a
 //    share of the hero's velocity, sliding until the exponential drag stops them, then the Noise module's curl noise (ramping in as
 //    they slow) curls them up and apart; the Noise module also wobbles size and spin a little so they keep moving like grass;
 //  - stretched billboards (along the velocity) while fast, growing wide and flat as they spread;
 //  - Island/Field Dust cuts each shred out of a scrolling, domain-warped noise texture: irregular silhouette, two cel tones, and a
 //    dissolve whose cut follows the noise so the shred tears and thins away (age + stable seed per particle as vertex streams).
 // No fluid sim. Ideas from kamindustries/Dust (MIT: momentum, velocity inheritance with damping) and Chop Chop's PuffOfDust
 // (Apache-2.0: plant puffs that scale with speed, dissolve); written fresh here, no code or art copied.
 public sealed class FootDustVfx:IDisposable {
  // size, lifetime, speed (kick), rise, inherit, alpha, shreds per plant
  public static readonly DustPuff Walk=new DustPuff(.22f,.8f,.35f,.1f,.15f,.5f,2);
  public static readonly DustPuff Run=new DustPuff(.34f,1.05f,1.1f,.26f,.3f,.95f,6);
  public static readonly DustPuff Dash=new DustPuff(.34f,.95f,1.9f,.36f,.35f,.9f,10);
  public static readonly DustPuff Land=new DustPuff(.3f,.9f,2.4f,.22f,.1f,.85f,16);
  public static readonly DustPuff DashEdge=new DustPuff(.36f,.85f,2.1f,.4f,.25f,.9f,10);
  public const float Drag=3.6f,Lift=.03f,CurlStrength=.45f,CurlFrequency=1.2f,CurlScroll=.6f,Wobble=.18f;
  public const float StretchVelocity=.1f,SideSpread=.55f,PlumeLength=.28f;
  public const int MaxParticles=256;
  readonly GameObject root;readonly ParticleSystem system;readonly Material material;readonly Texture2D noise;readonly Color earth;
  public int Puffs{get;private set;}
  public int LiveParticles=>system?system.particleCount:0;
  public FootDustVfx(Transform parent,FieldFeelAssets assets){
   earth=assets?assets.earthDust:new Color(.97f,.88f,.72f,.72f);
   root=new GameObject("Field feel · dust");root.layer=30;root.transform.SetParent(parent,false);
   var shader=assets&&assets.dust?assets.dust:Shader.Find("Island/Field Dust");material=new Material(shader){name="Field dust"};
   noise=DustNoiseTexture.Create();material.SetTexture(DustNoiseTexture.PropertyId,noise);
   system=root.AddComponent<ParticleSystem>();system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
   var main=system.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=MaxParticles;
   main.startSpeed=0;main.gravityModifier=-Lift;main.startSize3D=true;
   var emission=system.emission;emission.enabled=false;var shape=system.shape;shape.enabled=false;
   var limit=system.limitVelocityOverLifetime;limit.enabled=true;limit.drag=new ParticleSystem.MinMaxCurve(Drag);limit.multiplyDragByParticleSize=false;
   limit.multiplyDragByParticleVelocity=false;
   Curl(system.noise);Grow(system.sizeOverLifetime);Fade(system.colorOverLifetime);
   var r=root.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=material;r.renderMode=ParticleSystemRenderMode.Stretch;
   r.velocityScale=StretchVelocity;r.lengthScale=1;r.cameraVelocityScale=0;
   r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.sortMode=ParticleSystemSortMode.Distance;
   // uv.xy, age 0..1 (uv.z), stable random (uv.w): the shader's dissolve and per-shred noise offset.
   r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>{ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Color,
    ParticleSystemVertexStream.UV,ParticleSystemVertexStream.AgePercent,ParticleSystemVertexStream.StableRandomX});
   system.Play();
  }
  static void Curl(ParticleSystem.NoiseModule curl){
   curl.enabled=true;curl.quality=ParticleSystemNoiseQuality.Medium;curl.octaveCount=1;curl.damping=true;curl.frequency=CurlFrequency;
   curl.scrollSpeed=CurlScroll;curl.sizeAmount=Wobble;curl.rotationAmount=Wobble;
   curl.strength=new ParticleSystem.MinMaxCurve(CurlStrength,new AnimationCurve(new Keyframe(0,.1f),new Keyframe(.35f,.8f),new Keyframe(1,1)));
  }
  // Spreads wide and flat: width .6 -> 1.8, height .6 -> 1.15 of the start size.
  static void Grow(ParticleSystem.SizeOverLifetimeModule size){
   size.enabled=true;size.separateAxes=true;
   size.x=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.6f),new Keyframe(.3f,1.1f),new Keyframe(1,1.8f)));
   size.y=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.6f),new Keyframe(.3f,.95f),new Keyframe(1,1.15f)));
   size.z=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.6f),new Keyframe(1,1.8f)));
  }
  // Pops in fast; the shader's noise dissolve does the fading out (this only closes the last tenth).
  static void Fade(ParticleSystem.ColorOverLifetimeModule color){
   color.enabled=true;var g=new Gradient();
   g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
    new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.06f),new GradientAlphaKey(1,.9f),new GradientAlphaKey(0,1)});color.color=g;
  }
  public static DustPuff Foot(DustGait gait)=>gait==DustGait.Dash?Dash:gait==DustGait.Run?Run:Walk;
  // earth: road mask weight at the spot (DustRules.EarthAmount: none on grass). motion: the hero's ground velocity (m/s, may be zero);
  // the plume is kicked opposite it (ring: all round) and keeps puff.inherit of it.
  public void Play(Vector3 at,in DustPuff puff,float earth,Vector3 motion,bool ring,float amount=1){
   float k=DustRules.EarthAmount(earth)*amount;if(k<=.02f||!system)return;
   int n=Mathf.Max(1,Mathf.RoundToInt(puff.count*Mathf.Min(1,k)));Puffs++;
   motion.y=0;var away=motion.sqrMagnitude>1e-4f?-motion.normalized:Vector3.zero;var e=new ParticleSystem.EmitParams{applyShapeToPosition=false};
   for(int i=0;i<n;i++){Shred(ref e,at,puff,away,motion,ring,(i+UnityEngine.Random.value*.8f)/n);
    var c=this.earth;c.a*=puff.alpha*Mathf.Min(1,k)*UnityEngine.Random.Range(.75f,1f);e.startColor=c;system.Emit(e,1);}
  }
  // One shred of the plume: along a short strip behind the foot, low over the ground, kicked back / sideways (ring: out at angle t).
  static void Shred(ref ParticleSystem.EmitParams e,Vector3 at,in DustPuff puff,Vector3 away,Vector3 motion,bool ring,float t){
   Vector3 dir;
   if(ring){float a=t*Mathf.PI*2;dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));}
   else{var side=new Vector3(-away.z,0,away.x);dir=away+side*UnityEngine.Random.Range(-SideSpread,SideSpread);
    if(dir.sqrMagnitude<1e-4f){var r=UnityEngine.Random.insideUnitCircle;dir=new Vector3(r.x,0,r.y);}dir.Normalize();}
   float s=puff.size*UnityEngine.Random.Range(.7f,1.25f);float back=ring?puff.size*.5f:UnityEngine.Random.Range(0,PlumeLength);
   e.position=at+dir*back+Vector3.up*UnityEngine.Random.Range(.03f,.1f);
   e.velocity=dir*puff.speed*UnityEngine.Random.Range(.45f,1.2f)+Vector3.up*puff.rise*UnityEngine.Random.Range(.4f,1.3f)+motion*puff.inherit;
   e.startSize3D=new Vector3(s,s*UnityEngine.Random.Range(.7f,.9f),s);e.startLifetime=puff.lifetime*UnityEngine.Random.Range(.7f,1.25f);
   e.rotation=UnityEngine.Random.Range(0,360f);
  }
  public void Clear(){if(system)system.Clear();}
  public void Dispose(){if(root)UnityEngine.Object.Destroy(root);if(material)UnityEngine.Object.Destroy(material);if(noise)UnityEngine.Object.Destroy(noise);}
 }
 // DUST2: the shred noise. A 64x64 tileable two-octave value noise (R8, mip-mapped, bilinear, repeat), made once per dust system.
 public static class DustNoiseTexture {
  public const int Size=64;public static readonly int PropertyId=Shader.PropertyToID("_NoiseTex");
  public static Texture2D Create(int seed=7){
   var tex=new Texture2D(Size,Size,TextureFormat.R8,true,true){name="Field dust noise",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
   var px=new byte[Size*Size];
   for(int y=0;y<Size;y++)for(int x=0;x<Size;x++){
    float v=Octave(x,y,8,seed)*.65f+Octave(x,y,16,seed+31)*.35f;px[y*Size+x]=(byte)(Mathf.Clamp01(v)*255);}
   tex.SetPixelData(px,0);tex.Apply(true,true);return tex;
  }
  // Value noise with `cells` lattice cells across the texture (wraps, so the texture tiles).
  public static float Octave(int x,int y,int cells,int seed){
   float fx=x*(float)cells/Size,fy=y*(float)cells/Size;int ix=(int)fx,iy=(int)fy;float tx=fx-ix,ty=fy-iy;tx=tx*tx*(3-2*tx);ty=ty*ty*(3-2*ty);
   float a=Hash(ix%cells,iy%cells,seed),b=Hash((ix+1)%cells,iy%cells,seed),c=Hash(ix%cells,(iy+1)%cells,seed),d=Hash((ix+1)%cells,(iy+1)%cells,seed);
   return Mathf.Lerp(Mathf.Lerp(a,b,tx),Mathf.Lerp(c,d,tx),ty);
  }
  static float Hash(int x,int y,int seed){
   unchecked{uint h=(uint)(x*374761393+y*668265263+seed*1442695041);h=(h^(h>>13))*1274126177u;return (h^(h>>16))/4294967295f;}
  }
 }
}
