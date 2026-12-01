using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IslandGame {
 // HUD liquid motion for the v5 battle HUD (phone feedback #5): wraps the ThirdParty GlassOrbHUD orbs and VesperFlasks
 // without editing them. One shared material (Resources/IslandHud/v5/HudLiquid.shader) on their liquid, surface and glass
 // layers; per-vertex data from HudLiquidMesh; per-frame globals (time, carrying tilt, chop) set here.
 // Idle frames rebuild no mesh: only a value change kicks a vessel and dirties its layers once.
 public sealed class HudLiquidFx {
  const string ShaderPath="IslandHud/v5/HudLiquid";
  static readonly int TimeId=Shader.PropertyToID("_IslandHudLiquidTime");
  static readonly int SwayId=Shader.PropertyToID("_IslandHudLiquidSway");
  static readonly int SloshId=Shader.PropertyToID("_IslandHudLiquidSlosh");
  static readonly int LightId=Shader.PropertyToID("_IslandHudLiquidLight");

  sealed class Vessel {
   public readonly LiquidSlosh Slosh=new LiquidSlosh(HudLiquidTuning.SloshDecay,HudLiquidTuning.SloshFrequency,HudLiquidTuning.SloshLimit);
   public readonly List<Graphic> Layers=new List<Graphic>();
   public readonly List<HudLiquidMesh> Effects=new List<HudLiquidMesh>();
  }

  readonly Material material;
  readonly List<Vessel> vessels=new List<Vessel>();
  readonly HudHeroMotionTracker tracker=new HudHeroMotionTracker();
  readonly HudCarrySway sway=new HudCarrySway();
  bool enabled=true;

  public bool Available=>material!=null;
  public float Tilt=>sway.Tilt;
  public float Chop=>sway.Chop;

  public HudLiquidFx(Canvas canvas){
   var shader=Resources.Load<Shader>(ShaderPath);
   if(!shader||!shader.isSupported)return;
   material=new Material(shader){name="HudLiquid (runtime)",hideFlags=HideFlags.DontSave};
   if(canvas)canvas.additionalShaderChannels|=AdditionalCanvasShaderChannels.TexCoord1|AdditionalCanvasShaderChannels.TexCoord2;
   SetConstants();
  }

  // Liquid layers are the ThirdParty fill graphics; glass layers are the plain images drawn after them (refraction,
  // reflection, flask glass). The vessel image under the liquid keeps the default UI material (moving it onto this shader measured
  // one more SetPass, not fewer). Returns the vessel id for Splash, or -1.
  public int Attach(GameObject instance,HudVesselShape shape){
   if(material==null||!instance)return -1;
   var vessel=new Vessel();
   float phase=Mathf.Repeat(vessels.Count*.618034f+.13f,1);
   bool afterLiquid=false;
   foreach(var g in instance.GetComponentsInChildren<MaskableGraphic>(true)){
    bool liquid=g is GlassOrbUI.OrbFillGraphic||g is Vesper.UI.FlaskLiquidGraphic;
    if(liquid)afterLiquid=true;
    else if(!(afterLiquid&&g is Image))continue;
    var role=liquid?HudLiquidLayer.Body:HudLiquidLayer.Glass;
    var effect=g.gameObject.AddComponent<HudLiquidMesh>();
    effect.Initialize(vessel.Slosh,shape,role,phase);
    vessel.Layers.Add(g);
    vessel.Effects.Add(effect);
   }
   if(vessel.Layers.Count==0)return -1;
   vessels.Add(vessel);
   Apply(vessel);
   return vessels.Count-1;
  }

  // A shown value changed by delta (0..1 fill units). Small regen ticks only nudge; hits, heals and potions slosh.
  public void Splash(int id,float delta,float now){
   if(id<0||id>=vessels.Count||!enabled)return;
   float speed=HudLiquidTuning.Impulse(delta);
   if(speed==0)return;
   var vessel=vessels[id];
   vessel.Slosh.Kick(now,speed);
   foreach(var g in vessel.Layers)if(g)g.SetVerticesDirty();
  }

  public void Tick(in HudLiquidView view,float now,float dt){
   if(material==null)return;
   var input=tracker.Observe(view,dt);
   sway.Advance(dt,input);
   Shader.SetGlobalFloat(TimeId,now);
   Shader.SetGlobalVector(SwayId,enabled?new Vector4(sway.Tilt,sway.Chop,0,0):Vector4.zero);
  }

  // Off = the ThirdParty look exactly (default UI material, no extra vertex data). Used for before/after review.
  public bool Enabled{
   get=>enabled;
   set{
    if(enabled==value)return;
    enabled=value;
    foreach(var vessel in vessels)Apply(vessel);
   }
  }

  public float Envelope(int id,float now)=>id>=0&&id<vessels.Count?vessels[id].Slosh.Envelope(now):0;

  public void Dispose(){
   if(material)Object.Destroy(material);
  }

  void Apply(Vessel vessel){
   for(int i=0;i<vessel.Layers.Count;i++){
    var g=vessel.Layers[i];
    if(!g)continue;
    g.material=enabled?material:null;
    vessel.Effects[i].enabled=enabled;
    g.SetVerticesDirty();
   }
  }

  static void SetConstants(){
   Shader.SetGlobalVector(SloshId,new Vector4(HudLiquidTuning.SloshDecay,HudLiquidTuning.SloshFrequency,
    HudLiquidTuning.IdleAmplitude,HudLiquidTuning.IdleSpeed));
   Shader.SetGlobalVector(LightId,new Vector4(HudLiquidTuning.CausticStrength,HudLiquidTuning.Distortion,
    HudLiquidTuning.GlassSway,HudLiquidTuning.GlassPulse));
  }
 }
}
