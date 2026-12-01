using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IslandGame.Tests {
 // U3 (phone feedback #1): walk below the requested walk speed, run above, with hysteresis; the side view walks with walkSide.
 public sealed class HeroGaitTests {
  const float Dt=1/60f;
  static AnimationClip Timed(string n,float len){var c=new AnimationClip{name=n};c.SetCurve("",typeof(Transform),"localPosition.x",AnimationCurve.Linear(0,0,len,0));return c;}

  // Phone feedback 2026-12-01: the walk speeds up with the stick before the run (field run speed 3.855 m/s = traversal run).
  const float Full=3.855f;
  [Test] public void Enters_walk_or_run_by_the_requested_speed(){
   Assert.IsTrue(new HeroGait().Step(true,.2f*Full,Dt),"stick 0.2 (0.77 m/s): walk");
   Assert.IsTrue(new HeroGait().Step(true,1.05f,Dt),"1.05 m/s (the old run line): a faster walk now");
   Assert.IsTrue(new HeroGait().Step(true,.4f*Full,Dt),"stick 0.4 (1.54 m/s): walk");
   Assert.IsFalse(new HeroGait().Step(true,.6f*Full,Dt),"stick 0.6: run");
   Assert.IsFalse(new HeroGait().Step(true,Full,Dt),"full stick: run");
   Assert.IsFalse(new HeroGait().Step(true,0,Dt),"no stick (AUTO): run");
   Assert.IsFalse(new HeroGait().Step(false,.5f,Dt),"not a run clip: never the walk");
  }

  [Test] public void Run_line_and_hysteresis(){
   Assert.That(HeroGait.RunFrom,Is.InRange(1.5f,1.69f),"above the old 1.05, within the walk's foot speed");
   Assert.That(HeroGait.RunFrom-HeroGait.WalkBelow,Is.InRange(.1f,.25f),"a hysteresis band of 0.1-0.25 m/s (2.6-6.5% of the field stick)");
   var g=new HeroGait();Assert.IsTrue(g.Step(true,1.2f,Dt));
   Assert.IsTrue(g.Step(true,HeroGait.RunFrom-.001f,Dt),"walking just below the run line: stays walking");
   Assert.IsFalse(g.Step(true,HeroGait.RunFrom,Dt),"at the run line: run");
   Assert.IsFalse(g.Step(true,HeroGait.WalkBelow+.05f,Dt),"running inside the band: stays running");
   Assert.IsFalse(g.Step(true,HeroGait.WalkBelow,Dt));
   Assert.IsTrue(g.Step(true,HeroGait.WalkBelow-.001f,Dt),"below WalkBelow: walk again");
  }

  [Test] public void Kit_walk_feet_keep_up_to_the_run_line(){
   var kit=Battle3DAssets.LoadKit();if(!kit)Assert.Ignore("no kit asset");
   float natural=kit.StridePerClipSecond(kit.walk);
   Assert.AreEqual(.8444f,natural,1e-3f,"the walk clip's own speed (m/s at 1x)");
   Assert.That(natural*HeroGait.MaxGaitRate,Is.GreaterThanOrEqualTo(HeroGait.RunFrom),"the fastest walk plays within the rate cap: no foot slide");
   Assert.That(HeroGait.MaxGaitRate,Is.InRange(1.5f,2f),"cadence cap (rate x clip speed)");
  }

  [Test] public void Release_tail_keeps_the_walk_and_auto_runs_after_the_hold(){
   var g=new HeroGait();Assert.IsTrue(g.Step(true,.6f,Dt));
   for(int i=0;i<12;i++)Assert.IsTrue(g.Step(true,0,Dt),"0.2 s after the release: the kernel's last run frames keep the walk");
   for(int i=0;i<6;i++)g.Step(true,0,Dt);
   Assert.IsFalse(g.Step(true,0,Dt),"no stick for 0.25 s while still moving (AUTO): run");
   Assert.IsFalse(g.Step(false,0,Dt),"stopped");Assert.IsTrue(g.Step(true,.6f,Dt),"a new walk from a stand");
  }

  [Test] public void Swap_blends_as_gait_for_02_s_and_entry_keeps_locomotion(){
   var g=new HeroGait();g.Step(true,.5f,Dt);
   Assert.AreEqual(CombatPoseBlend.Locomotion,g.Blend(CombatPoseBlend.Locomotion),"entering the walk from idle: the plain blend");
   for(int i=0;i<30;i++)g.Step(true,.5f,Dt);
   g.Step(true,2f,Dt);Assert.AreEqual(CombatPoseBlend.Gait,g.Blend(CombatPoseBlend.Locomotion),"walk -> run");
   Assert.AreEqual(CombatPoseBlend.AttackEntry,g.Blend(CombatPoseBlend.AttackEntry),"an attack keeps its own blend");
   for(int i=0;i<13;i++)g.Step(true,2f,Dt);
   Assert.AreEqual(CombatPoseBlend.Locomotion,g.Blend(CombatPoseBlend.Locomotion),"after 0.2 s");
  }

  [Test] public void Walk_clips_view_loop_and_stride(){
   var a=ScriptableObject.CreateInstance<Battle3DAssets>();
   try{
    a.run=Timed("run",.5f);a.runQuarter=Timed("runQ",.8f);a.walk=Timed("walk",4/3f);a.walkSide=Timed("walkS",4/3f);
    Assert.AreSame(a.walk,a.ViewClip(a.walk,true),"quarter view: walk");Assert.AreSame(a.walkSide,a.ViewClip(a.walk,false),"side view: walkSide");
    Assert.IsTrue(a.Loops(a.walk)&&a.Loops(a.walkSide));Assert.IsTrue(a.IsGait(a.walkSide)&&a.IsWalk(a.walk)&&!a.IsRun(a.walk)&&a.IsGait(a.run));
    a.walkStrideMeters=.9806f;Assert.AreEqual(.9806f/(4/3f),a.StridePerClipSecond(a.walkSide),1e-4f,"0.7355 m per clip second");
    a.walkSide=null;Assert.AreSame(a.walk,a.ViewClip(a.walk,false),"no walkSide: walk in both views");
   }finally{Object.DestroyImmediate(a);}
  }

  [Test] public void Kit_walks_are_seamless_77_frame_loops_on_the_run_tracks(){
   var kit=Battle3DAssets.LoadKit();if(!kit)Assert.Ignore("no kit asset");
   Assert.AreEqual(1.0836f,kit.walkStrideMeters,1e-4f);
   var run=AnimationUtility.GetCurveBindings(kit.run).Select(b=>b.path+"|"+b.propertyName).OrderBy(x=>x).ToArray();
   foreach(var w in new[]{kit.walk,kit.walkSide}){
    Assert.IsNotNull(w);Assert.AreEqual(77/60f,w.length,1e-3f,w.name+" 1.2833 s");Assert.IsTrue(AnimationUtility.GetAnimationClipSettings(w).loopTime,w.name+" loops");
    var bw=AnimationUtility.GetCurveBindings(w).Select(b=>b.path+"|"+b.propertyName).OrderBy(x=>x).ToArray();
    CollectionAssert.AreEqual(run,bw,w.name+": same tracks as the run (blend without missing curves)");
   }
   Assert.AreEqual("PG_walk_loop_mb2b",kit.walk.name);Assert.AreEqual("PG_walk_loop_side_mb2b",kit.walkSide.name);
  }
 }
}
