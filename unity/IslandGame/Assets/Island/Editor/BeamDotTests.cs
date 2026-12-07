using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // Damage-over-time ticks (2026-11-23, maintenance/boss-beam-dot-20261123): a tick fx carries dotId (fx id of the first tick of the
 // touch) and dotTotal; the HUD draws one running total per touch and the hit flash of a later tick is light. The zone-10 boss beam
 // that sent these left with cleanup 5 (2026-12-07); the chapter feedback path (CombatFeedbackRouter) still reads the keys.
 public sealed class BeamDotTests {
  static JObject Tick(int id,int dot,float at,float total)=>new JObject{{"id",id},{"kind","damage"},{"target","hero"},{"value",2000},{"dotId",dot},{"dotTotal",total},{"contactAt",at},{"definitionId","boss-beam"}};
  [Test] public void Hud_shows_one_running_total_per_touch(){
   var other=new JObject{{"id",1},{"kind","damage"},{"target","boss"},{"value",60},{"contactAt",1f}};
   var a=Tick(10,10,1f,2000);var b=Tick(11,10,1.1f,4000);var c=Tick(12,10,1.2f,6000);var all=new JArray{other,a,b,c};
   // Display clock 1.15: tick 11 is the newest reached one -> 10 hidden, 11 shown (4,000), 12 not reached yet (the HUD skips age < 0).
   Assert.IsFalse(BeamDotDisplay.Hidden(all,all[0],1.15f),"other damage drawn as before");
   Assert.IsTrue(BeamDotDisplay.Hidden(all,all[1],1.15f));Assert.IsFalse(BeamDotDisplay.Hidden(all,all[2],1.15f));
   Assert.AreEqual("4000",BeamDotDisplay.Amount(all[2]).ToString());Assert.AreEqual("60",BeamDotDisplay.Amount(all[0]).ToString());
   Assert.IsTrue(BeamDotDisplay.Hidden(all,all[2],1.25f));Assert.IsFalse(BeamDotDisplay.Hidden(all,all[3],1.25f));
   // A new touch (dotId 20) is its own number.
   all.Add(Tick(20,20,2f,2000));Assert.IsFalse(BeamDotDisplay.Hidden(all,all[3],2.05f));Assert.IsFalse(BeamDotDisplay.Hidden(all,all[4],2.05f));
  }
  [Test] public void Feedback_router_tells_first_and_later_beam_ticks(){
   Assert.AreEqual(0,CombatFeedbackRouter.DotTick(new JObject{{"id",5},{"kind","damage"}}),"not a tick");
   Assert.AreEqual(1,CombatFeedbackRouter.DotTick(Tick(10,10,1,2000)),"first tick: sound, spark, light flash");
   Assert.AreEqual(2,CombatFeedbackRouter.DotTick(Tick(11,10,1.1f,4000)),"later tick: light flash only");
  }
 }
}
