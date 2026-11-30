using NUnit.Framework;
using Newtonsoft.Json.Linq;

namespace IslandGame.Tests {
 // DashHudView reads the kernel dash keys for the HUD dash button (maintenance/dash-button-20261129/BRIEF_UNITY_KO.md).
 public sealed class DashHudViewTests {
  static JObject State(bool ready,double cooldown,double total=1){
   return new JObject{{"dashReady",ready},{"dashCooldown",cooldown},{"dashCooldownTotal",total}};
  }

  [Test]
  public void Ready_dash_is_available_without_cover(){
   var view=DashHudView.Read(State(true,0));
   Assert.IsTrue(view.Available);
   Assert.AreEqual(0f,view.CoverFill);
  }

  [Test]
  public void Cooldown_keeps_the_button_on_under_a_cover(){
   var view=DashHudView.Read(State(false,.25,1));
   Assert.IsTrue(view.Available,"a press during the cooldown goes to the kernel, which refuses it");
   Assert.AreEqual(.25f,view.CoverFill,1e-4f);
   Assert.AreEqual(1f,DashHudView.Read(State(false,3,1)).CoverFill,"clamped");
  }

  [Test]
  public void Not_ready_with_no_cooldown_means_no_dash_here(){
   var view=DashHudView.Read(State(false,0));
   Assert.IsFalse(view.Available,"boss intro / boss defeated");
   Assert.AreEqual(0f,view.CoverFill);
  }

  [Test]
  public void Missing_keys_mean_no_dash(){
   Assert.IsFalse(DashHudView.Read(new JObject()).Available);
   Assert.IsFalse(DashHudView.Read(null).Available);
   Assert.IsFalse(DashHudView.Read(new JObject{{"dashReady","yes"}}).Available);
   Assert.AreEqual(0f,DashHudView.Read(new JObject{{"dashReady",true},{"dashCooldown",.5}}).CoverFill,"no total");
  }
 }
}
