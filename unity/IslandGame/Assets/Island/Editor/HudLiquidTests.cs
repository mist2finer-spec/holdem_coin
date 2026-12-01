using System;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // HUD liquid motion (maintenance/phone-feedback-20261130/BRIEF_U2_HUD_KO.md): slosh, carrying sway, snapshot view, vertex weights.
 public sealed class HudLiquidTests {
  static LiquidSlosh NewSlosh()=>new LiquidSlosh(HudLiquidTuning.SloshDecay,HudLiquidTuning.SloshFrequency,HudLiquidTuning.SloshLimit);

  [Test]
  public void Slosh_kick_moves_the_surface_then_settles(){
   var s=NewSlosh();
   s.Kick(10,HudLiquidTuning.Impulse(-.3f));
   Assert.AreEqual(0,s.Displacement(10),1e-6f,"a kick starts from the resting surface");
   float peak=0;
   for(int i=1;i<=30;i++)peak=Mathf.Max(peak,Mathf.Abs(s.Displacement(10+i/60f)));
   Assert.Greater(peak,.02f,"a 30% hit visibly sloshes");
   Assert.Less(s.Envelope(12),peak*.01f,"settled after 2 s");
  }

  [Test]
  public void Second_kick_keeps_the_surface_continuous(){
   var s=NewSlosh();
   s.Kick(0,.5f);
   float before=s.Displacement(.137f),speed=s.Velocity(.137f);
   s.Kick(.137f,-.4f);
   Assert.AreEqual(before,s.Displacement(.137f),1e-5f,"no jump in height");
   Assert.AreEqual(speed-.4f,s.Velocity(.137f),1e-3f,"the kick adds to the speed");
  }

  [Test]
  public void Slosh_height_depends_on_time_not_on_queries(){
   var a=NewSlosh();var b=NewSlosh();
   a.Kick(1,.6f);b.Kick(1,.6f);
   for(int i=0;i<100;i++)a.Displacement(1+i*.01f);
   Assert.AreEqual(a.Displacement(1.5f),b.Displacement(1.5f),1e-7f);
  }

  [Test]
  public void Slosh_is_clamped(){
   var s=NewSlosh();
   for(int i=0;i<20;i++)s.Kick(i*.01f,50);
   Assert.LessOrEqual(Mathf.Abs(s.A),HudLiquidTuning.SloshLimit+1e-6f);
   Assert.LessOrEqual(Mathf.Abs(s.B),HudLiquidTuning.SloshLimit+1e-6f);
  }

  [Test]
  public void Impulse_follows_the_change(){
   Assert.AreEqual(0,HudLiquidTuning.Impulse(0));
   Assert.Less(HudLiquidTuning.Impulse(-.2f),0,"a drop throws one way");
   Assert.Greater(HudLiquidTuning.Impulse(.2f),0,"a refill the other");
   Assert.Less(Mathf.Abs(HudLiquidTuning.Impulse(.002f)),.01f,"regen ticks only nudge");
   Assert.GreaterOrEqual(Mathf.Abs(HudLiquidTuning.Impulse(-1f/3)),HudLiquidTuning.KickMinimum,"one flask charge");
  }

  static HudLiquidView View(float x,float y,float elapsed,string kind=null,float start=0,float facing=1){
   var hero=new JObject{{"x",x},{"y",y},{"facing",facing}};
   if(kind!=null)hero["motion"]=new JObject{{"kind",kind},{"start",start}};
   return HudLiquidView.Read(new JObject{{"hero",hero},{"elapsed",elapsed},{"movementSpeed",600}});
  }

  [Test]
  public void View_reads_the_hero_and_rejects_missing_keys(){
   var v=View(120,5000,3.5f,"rush",3.4f,-1);
   Assert.IsTrue(v.Valid);
   Assert.AreEqual(120,v.X);
   Assert.AreEqual(600,v.RunSpeed);
   Assert.IsTrue(v.Throw);
   Assert.AreEqual(3.4f,v.MotionStart,1e-6f);
   Assert.AreEqual(-1,v.Facing);
   Assert.IsFalse(HudLiquidView.Read(null).Valid);
   Assert.IsFalse(HudLiquidView.Read(new JObject{{"hero",new JObject{{"x",1}}}}).Valid,"no clock");
   Assert.IsFalse(View(0,0,1,"attack").Throw);
   Assert.AreEqual(HudLiquidTuning.FallbackRunSpeed,HudLiquidView.Read(new JObject{{"hero",new JObject{{"x",1}}},{"elapsed",1}}).RunSpeed);
  }

  // Runs the tracker + sway at a frame rate; the kernel snapshot advances at 20 Hz like a batched session.
  static HudCarrySway Run(float fps,float seconds,float vx,float throwAt=-1){
   var tracker=new HudHeroMotionTracker();var sway=new HudCarrySway();
   float dt=1/fps,elapsed=0,x=0,start=-1;
   for(float t=0;t<seconds;t+=dt){
    float kernel=Mathf.Floor(t*20)/20;
    if(kernel>elapsed){x+=vx*(kernel-elapsed);elapsed=kernel;}
    if(throwAt>=0&&t>=throwAt&&start<0)start=elapsed;
    bool throwing=start>=0&&elapsed-start<.22f;
    sway.Advance(dt,tracker.Observe(View(x,0,elapsed,throwing?"rush":null,start),dt));
   }
   return sway;
  }

  [Test]
  public void Running_right_tilts_the_liquid_back_and_stopping_settles_it(){
   var run=Run(60,2,600);
   Assert.Less(run.Tilt,-HudLiquidTuning.MaxTilt*.7f,"liquid piles at the trailing (left) wall");
   Assert.Greater(run.Chop,HudLiquidTuning.ChopRun*.7f);
   var left=Run(60,2,-600);
   Assert.Greater(left.Tilt,HudLiquidTuning.MaxTilt*.7f);
   var stand=Run(60,2,0);
   Assert.AreEqual(0,stand.Tilt,1e-4f);
   Assert.AreEqual(0,stand.Chop,1e-4f);
  }

  [Test]
  public void Sway_is_about_the_same_at_30_and_60_fps(){
   var a=Run(30,1.3f,600);var b=Run(60,1.3f,600);
   Assert.AreEqual(a.Tilt,b.Tilt,.006f);
  }

  [Test]
  public void Dash_throws_the_liquid_once_and_it_settles(){
   var tracker=new HudHeroMotionTracker();var sway=new HudCarrySway();
   float dt=1/60f,peak=0;int throws=0;
   for(int f=0;f<240;f++){
    float t=f*dt;bool rush=t>=.5f&&t<.72f;
    var input=tracker.Observe(View(0,0,t,rush?"rush":null,.5f),dt);
    if(input.Throw!=0)throws++;
    sway.Advance(dt,input);
    peak=Mathf.Max(peak,Mathf.Abs(sway.Tilt));
   }
   Assert.AreEqual(1,throws,"one throw per dash");
   Assert.Greater(peak,.03f,"visible throw");
   Assert.Less(Mathf.Abs(sway.Tilt),.004f,"settled 3 s later");
  }

  [Test]
  public void Clock_jump_resets_the_velocity(){
   var tracker=new HudHeroMotionTracker();
   tracker.Observe(View(0,0,1),.016f);
   var input=tracker.Observe(View(5000,0,9),.016f);
   Assert.AreEqual(0,input.Side,1e-6f,"a new run or a long pause is not a sprint");
  }

  [Test]
  public void Stopped_kernel_clock_lets_the_liquid_settle(){
   var tracker=new HudHeroMotionTracker();var sway=new HudCarrySway();
   float dt=1/60f;
   for(int f=0;f<60;f++)sway.Advance(dt,tracker.Observe(View(f*10,0,f*dt),dt));
   Assert.Less(sway.Tilt,-.02f,"running");
   for(int f=0;f<180;f++)sway.Advance(dt,tracker.Observe(View(600,0,1),dt));
   Assert.AreEqual(0,sway.Tilt,.003f,"paused for 3 s");
  }

  [Test]
  public void Orb_weights_pin_the_floor_the_top_and_the_wall(){
   Assert.AreEqual(0,HudLiquidShape.Weight(.5f,0,HudVesselShape.Circle),"liquid floor");
   Assert.AreEqual(0,HudLiquidShape.Weight(.5f,1,HudVesselShape.Circle),"full orb");
   Assert.AreEqual(1,HudLiquidShape.Weight(.5f,.5f,HudVesselShape.Circle),1e-6f,"middle");
   Assert.AreEqual(0,HudLiquidShape.Weight(.5f+HudLiquidShape.OrbRadius,.5f,HudVesselShape.Circle),"wall");
   Assert.AreEqual(0,HudLiquidShape.Weight(.02f,.5f,HudVesselShape.Circle),"outside the orb");
   Assert.AreEqual(1,HudLiquidShape.Weight(.02f,.5f,HudVesselShape.Chamber),"flask chamber follows across");
   Assert.AreEqual(-1,HudLiquidShape.Span(0,.4f,HudVesselShape.Chamber));
   Assert.AreEqual(1,HudLiquidShape.Span(.99f,.5f,HudVesselShape.Circle));
   Assert.IsTrue(HudLiquidShape.TextureFollows(.42f,.42f));
   Assert.IsFalse(HudLiquidShape.TextureFollows(.74f,.42f));
  }

  [Test]
  public void Frame_path_does_not_allocate(){
   var tracker=new HudHeroMotionTracker();var sway=new HudCarrySway();var s=NewSlosh();
   var view=View(0,0,0);var moving=View(30,0,.05f);
   tracker.Observe(view,.016f);
   long before=GC.GetAllocatedBytesForCurrentThread();
   for(int i=0;i<1000;i++){
    var input=tracker.Observe((i&1)==0?moving:view,.016f);
    sway.Advance(.016f,input);
    s.Kick(i*.016f,HudLiquidTuning.Impulse(-.05f));
    s.Displacement(i*.016f+.008f);
   }
   Assert.AreEqual(0,GC.GetAllocatedBytesForCurrentThread()-before);
  }
 }
}
