using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // skill-vfx-hitfeel-20261129: display hit feel timing (white flash, pose hold, shake / push, multi-kill shake) and the shipped presets.
 public sealed class HitFeelTimingTests {
  [Test] public void FlashIsFullThenFadesToZero(){
   Assert.AreEqual(0,HitFeelTiming.Flash(-.01f,.12f,.45f));
   Assert.AreEqual(1,HitFeelTiming.Flash(0,.12f,.45f));
   Assert.AreEqual(1,HitFeelTiming.Flash(.05f,.12f,.45f));
   float mid=HitFeelTiming.Flash(.09f,.12f,.45f);Assert.Greater(mid,0f);Assert.Less(mid,1f);
   Assert.AreEqual(0,HitFeelTiming.Flash(.12f,.12f,.45f));
  }

  [Test] public void HoldShakesThenPushesAndALiveMobReturns(){
   var t=HitFeelTuning.Standard;
   Assert.IsTrue(HitFeelTiming.Holding(0,t.holdSeconds));Assert.IsFalse(HitFeelTiming.Holding(t.holdSeconds,t.holdSeconds));
   Assert.IsFalse(HitFeelTiming.Holding(-.05f,t.holdSeconds));Assert.IsTrue(HitFeelTiming.HoldsDeath(-.05f,t.holdSeconds),"a dying mob waits for its hold");
   Assert.IsFalse(HitFeelTiming.HoldsDeath(-HitFeelTiming.Lead-.01f,t.holdSeconds));
   float a=HitFeelTiming.Offset(.004f,t,false),b=HitFeelTiming.Offset(.004f+1f/60,t,false);
   Assert.LessOrEqual(Mathf.Abs(a),t.jitterMeters+1e-5f);Assert.Less(a*b,0f,"the hold shake flips each 60 fps frame");
   float out1=HitFeelTiming.Offset(t.holdSeconds+HitFeelTiming.PushOutSeconds,t,false);Assert.AreEqual(t.pushMeters,out1,1e-4f);
   Assert.AreEqual(0,HitFeelTiming.Offset(t.holdSeconds+HitFeelTiming.PushOutSeconds+t.returnSeconds+.01f,t,false),1e-5f);
   Assert.AreEqual(t.pushMeters,HitFeelTiming.Offset(2,t,true),1e-5f,"a killed mob stays pushed");
   Assert.AreEqual(0,HitFeelTiming.Offset(-.01f,t,false));
  }

  [Test] public void HoldRestartsOnlyAfterItEnds(){
   Assert.IsFalse(HitFeelTiming.RestartsHold(1.03f,1f,.07f));
   Assert.IsTrue(HitFeelTiming.RestartsHold(1.2f,1f,.07f));
   Assert.IsTrue(HitFeelTiming.RestartsHold(1f,-100f,.07f));
  }

  [Test] public void MultiKillNeedsCountInsideWindow(){
   var k=new[]{1f,1.05f,float.NaN,float.NaN};
   Assert.IsFalse(HitFeelTiming.MultiKill(k,1.05f,.12f,3));
   k[2]=1.1f;Assert.IsTrue(HitFeelTiming.MultiKill(k,1.1f,.12f,3));
   Assert.IsFalse(HitFeelTiming.MultiKill(k,1.3f,.12f,3),"old kills fall out of the window");
   Assert.AreEqual(1,HitFeelTiming.Shake(0,.12f));Assert.AreEqual(0,HitFeelTiming.Shake(.12f,.12f));
  }

  [Test] public void ShippedProfileHasThreeOrderedPresetsAndShortHolds(){
   var p=Resources.Load<CombatHitFeelProfile>(CombatHitFeelProfile.ResourceName);Assert.IsNotNull(p);
   Assert.IsTrue(p.enabled);Assert.AreEqual(1,p.preset);Assert.AreEqual(3,p.presets.Length);
   Assert.IsNotNull(p.overlayShader);Assert.IsNotNull(p.burstShader);Assert.IsTrue(p.overlayShader.isSupported);Assert.IsTrue(p.burstShader.isSupported);
   for(int i=0;i<3;i++){var t=p.presets[i];Assert.IsFalse(string.IsNullOrEmpty(t.name));
    // Display only and short: a held mob pose never reaches 0.1 s; the camera shake stays a few centimetres.
    Assert.Greater(t.holdSeconds,0f);Assert.LessOrEqual(t.holdSeconds,.1f);Assert.LessOrEqual(t.shakeMeters,.06f);Assert.GreaterOrEqual(t.multiKillCount,3);}
   for(int i=1;i<3;i++){Assert.Greater(p.presets[i].flashPeak,p.presets[i-1].flashPeak);Assert.Greater(p.presets[i].holdSeconds,
     p.presets[i-1].holdSeconds);Assert.Greater(p.presets[i].shakeMeters,p.presets[i-1].shakeMeters);}
  }

  [Test] public void OffMeansTheLookBefore(){
   var p=ScriptableObject.CreateInstance<CombatHitFeelProfile>();
   try{p.enabled=false;var l=p.Look;Assert.AreEqual(1,l.hit);Assert.AreEqual(1,l.storm);Assert.AreEqual(1,l.ball);Assert.AreEqual(1,l.arc);
     Assert.AreEqual(1,l.water);Assert.AreEqual(1,l.glow);}
   finally{Object.DestroyImmediate(p);}
  }

  [Test] public void SnapshotReadsHeroHitsOnMobsAndDeaths(){
   var state=JObject.Parse("{'id':'s','hero':{'facing':-1},'mobs':[{'id':12,'hp':0},{'id':1,'hp':30}],"
    +"'fx':[{'kind':'damage','id':5,'target':'mob12','contactAt':2.5,'point':{'x':100,'y':20,'z':5100}},"
    +"{'kind':'damage','id':6,'target':'hero','contactAt':2.6}]}");
   var fx=HitFeelSnapshot.Fx(state);
   Assert.IsTrue(HitFeelSnapshot.HeroHitOnMob(fx[0],out int id,out string target,out float contact));Assert.AreEqual(5,id);Assert.AreEqual("mob12",
     target);Assert.AreEqual(2.5f,contact,1e-5f);
   Assert.IsFalse(HitFeelSnapshot.HeroHitOnMob(fx[1],out _,out _,out _),"a hit on the hero is not a mob reaction");
   Assert.AreEqual(new Vector3(1,.2f,1),HitFeelSnapshot.Point(fx[0]));
   Assert.IsTrue(HitFeelSnapshot.Dead(state,"mob12"));Assert.IsFalse(HitFeelSnapshot.Dead(state,"mob1"));Assert.IsFalse(HitFeelSnapshot.Dead(state,"mob120"));
   Assert.AreEqual(-1,HitFeelSnapshot.HeroFacing(state));
  }
 }
}
