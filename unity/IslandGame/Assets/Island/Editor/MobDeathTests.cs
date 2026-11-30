using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // hitfeel-death-20261130: styled mob death timing, the shipped death table, the snapshot view of a corpse, the multi-kill shake being
 // off, and the rush trail direction.
 public sealed class MobDeathTests {
  const float Hold=.07f;

  [Test] public void DeathRestsBeforeContactAndSquashesDuringTheHold(){
   var d=MobDeathTuning.Standard;var before=MobDeathTiming.Pose(-.01f,Hold,d,false);
   Assert.AreEqual(1,before.wide);Assert.AreEqual(1,before.tall);Assert.AreEqual(0,before.along);Assert.IsFalse(before.gone);
   var hold=MobDeathTiming.Pose(.03f,Hold,d,false);
   Assert.Greater(hold.wide,1f);Assert.Less(hold.tall,1f);Assert.AreEqual(0,hold.along,"the hold stays in place (the hit feel shakes it)");
  }

  [Test] public void LaunchPushesOffWithAHopThenSwellsWhiteAndPops(){
   var d=MobDeathTuning.Standard;float prev=-1;
   for(int i=0;i<=10;i++){var p=MobDeathTiming.Pose(Hold+d.launchSeconds*i/10f,Hold,d,false);Assert.GreaterOrEqual(p.along,prev);prev=p.along;}
   Assert.AreEqual(d.launchMeters,prev,1e-4f);
   var mid=MobDeathTiming.Pose(Hold+d.launchSeconds*.5f,Hold,d,false);Assert.AreEqual(d.hopMeters,mid.lift,1e-4f);Assert.Greater(mid.tilt,0f);
   var swellEnd=MobDeathTiming.Pose(MobDeathTiming.PopAt(Hold,d)-1e-4f,Hold,d,false);
   Assert.AreEqual(d.swellScale,swellEnd.tall,.02f);Assert.AreEqual(d.whitePeak,swellEnd.white,.02f);Assert.AreEqual(0,swellEnd.lift);
   var pop=MobDeathTiming.Pose(MobDeathTiming.PopAt(Hold,d)+d.popSeconds*.5f,Hold,d,false);
   Assert.Greater(pop.wide,d.swellScale);Assert.Less(pop.tall,d.swellScale);Assert.Less(pop.shadow,1f);Assert.IsFalse(pop.gone);
   var gone=MobDeathTiming.Pose(MobDeathTiming.End(Hold,d,false),Hold,d,false);
   Assert.IsTrue(gone.gone);Assert.AreEqual(0,gone.wide);Assert.AreEqual(0,gone.tall);Assert.AreEqual(0,gone.shadow);
   Assert.LessOrEqual(MobDeathTiming.End(Hold,MobDeathTuning.Strong,false),.45f,"the body is gone inside the kernel's 0.5 s corpse window");
  }

  [Test] public void AnElectricKillIsPushedOffThenReleasedToItsBurn(){
   var d=MobDeathTuning.Standard;float end=MobDeathTiming.End(Hold,d,true);Assert.AreEqual(Hold+d.launchSeconds,end,1e-5f);
   var p=MobDeathTiming.Pose(end+.5f,Hold,d,true);
   Assert.IsTrue(p.released);Assert.IsFalse(p.gone);Assert.AreEqual(d.launchMeters,p.along,1e-4f);Assert.AreEqual(1,p.wide,1e-4f);
   Assert.IsFalse(MobDeathTiming.Pose(Hold+d.launchSeconds*.5f,Hold,d,true).released);
  }

  [Test] public void LevelsGrowFromLightToStrong(){
   var l=MobDeathTuning.Defaults();Assert.AreEqual(3,l.Length);
   for(int i=1;i<3;i++){Assert.Greater(l[i].launchMeters,l[i-1].launchMeters);Assert.Greater(l[i].swellScale,l[i-1].swellScale);
    Assert.Greater(l[i].gooCount,l[i-1].gooCount);Assert.Greater(l[i].essenceCount,l[i-1].essenceCount);Assert.Greater(l[i].glowMeters,l[i-1].glowMeters);}
  }

  [Test] public void ShippedTableGivesTheSlimeStandardDeath(){
   var p=Resources.Load<CombatHitFeelProfile>(CombatHitFeelProfile.ResourceName);Assert.IsNotNull(p);
   Assert.IsNotNull(p.deaths,"CombatHitFeel links the death table");Assert.IsNotNull(p.gooShader);Assert.IsTrue(p.gooShader.isSupported);
   Assert.IsTrue(p.deaths.enabled);Assert.AreEqual(1,p.deaths.level);
   Assert.IsTrue(p.deaths.Find(1003,-1,out var t,out var goo,out _,out bool burn));Assert.AreEqual("기본",t.name);Assert.Greater(goo.g,goo.r);Assert.IsTrue(burn,"1e2: electric kills burn away after the launch");
   Assert.IsTrue(p.deaths.Find(1003,2,out var strong,out _,out _,out _));Assert.AreEqual("강하게",strong.name);
   Assert.IsTrue(p.deaths.Find(1102,-1,out _,out _,out _,out bool otherBurn),"other species still die (they are drawn as slimes)");Assert.IsTrue(otherBurn,"both entries burn on electric");
  }

  // 1e2: with the shipped table an electric kill takes the burn path (styled launch, then BurnDissolve), a physical kill still pops.
  [Test] public void AnElectricKillWithTheShippedTableBurnsAfterItsLaunch(){
   var p=Resources.Load<CombatHitFeelProfile>(CombatHitFeelProfile.ResourceName);
   var state=JObject.Parse("{'mobs':[{'id':3,'hp':0,'species':1003},{'id':4,'hp':0,'species':1003,'killElement':'electric'}]}");
   foreach(var id in new[]{"mob3","mob4"}){
    Assert.IsTrue(HitFeelSnapshot.Corpse(state,id,out int species,out bool electric));
    bool styled=p.deaths.Find(species,-1,out var d,out _,out _,out bool burnOnElectric);Assert.IsTrue(styled);
    bool burns=electric&&(!styled||burnOnElectric);Assert.AreEqual(id=="mob4",burns,id);
    var after=MobDeathTiming.Pose(MobDeathTiming.End(Hold,d,burns)+.05f,Hold,d,burns);
    if(burns){Assert.IsTrue(after.released,"handed to the burn");Assert.IsFalse(after.gone);}else Assert.IsTrue(after.gone,"physical kill pops");
   }
  }

  // 1e2: the quarter-view snapshot buffer shows a kill (hp/state/until) from the next snapshot as soon as its contact is drawn; the
  // killElement comes along, so the hit feel sees an electric corpse (burn) rather than a plain one (pop).
  [Test] public void BufferedElectricKillKeepsItsElement(){
   var alive=JObject.Parse("{'id':'s','elapsed':1.0,'mobs':[{'id':1,'hp':10,'species':1003,'x':0,'y':0}],'fx':[]}");
   var dead=JObject.Parse("{'id':'s','elapsed':1.1,'mobs':[{'id':1,'hp':0,'species':1003,'x':0,'y':0,'state':'death','until':1.1,'killElement':'electric'}],"+
    "'fx':[{'kind':'damage','target':'mob1','attackId':1,'contactAt':1.02,'element':'electric','killElement':'electric'}]}");
   var buffer=new CombatSnapshotBuffer();buffer.Sample(alive,0,true,.04f);var shown=buffer.Sample(dead,.07,true,.04f);
   Assert.Less(buffer.Time,1.1f,"still between the two snapshots");
   Assert.IsTrue(HitFeelSnapshot.Corpse(shown,"mob1",out _,out bool burns),"the kill is shown once its contact is drawn");Assert.IsTrue(burns,"with its element");
  }

  [Test] public void ADisabledTableMeansTheDeathBefore(){
   var t=MobDeathTable.CodeDefaults();
   try{Assert.IsTrue(t.Find(1001,-1,out _,out _,out _,out _));t.enabled=false;Assert.IsFalse(t.Find(1001,-1,out _,out _,out _,out _));
     t.enabled=true;t.entries=new MobDeathEntry[0];Assert.IsFalse(t.Find(1001,-1,out _,out _,out _,out _));}
   finally{Object.DestroyImmediate(t);}
  }

  [Test] public void MultiKillShakeIsOffButCanBeTurnedOn(){
   var p=Resources.Load<CombatHitFeelProfile>(CombatHitFeelProfile.ResourceName);
   foreach(var t in p.presets)Assert.IsFalse(t.multiKillShake,t.name);
   foreach(var t in HitFeelTuning.Defaults())Assert.IsFalse(t.multiKillShake,t.name);
   Assert.Greater(p.Tuning.shakeMeters,0f,"the amount stays, so turning the toggle on brings the shake back");
  }

  [Test] public void SnapshotReadsTheCorpseSpeciesAndBurn(){
   var state=JObject.Parse("{'mobs':[{'id':3,'hp':0,'species':1003},{'id':4,'hp':0,'species':1001,'killElement':'electric'},{'id':5,'hp':9,'species':1003}]}");
   Assert.IsTrue(HitFeelSnapshot.Corpse(state,"mob3",out int s,out bool burns));Assert.AreEqual(1003,s);Assert.IsFalse(burns);
   Assert.IsTrue(HitFeelSnapshot.Corpse(state,"mob4",out _,out burns));Assert.IsTrue(burns);
   Assert.IsFalse(HitFeelSnapshot.Corpse(state,"mob5",out _,out _));Assert.IsFalse(HitFeelSnapshot.Corpse(state,"mob6",out _,out _));
  }

  [Test] public void RushTrailFollowsADepthDashAndKeepsTheSideView(){
   DashTrailDirection.Resolve(true,-1,0,-1,out float yaw,out int side);Assert.AreEqual(0,yaw);Assert.AreEqual(-1,side,"side view: as before");
   DashTrailDirection.Resolve(false,0,0,1,out yaw,out side);Assert.AreEqual(0,yaw);Assert.AreEqual(1,side);
   // Local +x of the trail root must be the travel direction in world (x, 0, y).
   float[][] dirs={new[]{0f,1f},new[]{0f,-1f},new[]{.6f,.8f},new[]{-.8f,-.6f}};
   foreach(var d in dirs){
    DashTrailDirection.Resolve(true,d[0],d[1],1,out yaw,out side);Assert.AreEqual(1,side);
    var travel=Quaternion.Euler(0,yaw,0)*Vector3.right;
    Assert.AreEqual(d[0],travel.x,1e-4f);Assert.AreEqual(d[1],travel.z,1e-4f);
   }
  }
 }
}
