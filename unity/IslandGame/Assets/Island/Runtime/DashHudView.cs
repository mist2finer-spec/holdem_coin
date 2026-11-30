using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // Read-only view of the kernel's hero dash keys (src/lib/rpg-hero-dash.ts via the mount and boss engines):
 // dashReady, dashCooldown and dashCooldownTotal at the top of the snapshot. The HUD reads them only through this view.
 // The button is not gated on dashReady: the HUD state is a frame behind the kernel, and the kernel refuses a press during the cooldown.
 public readonly struct DashHudView {
  // False = no dash in this scene: the keys are missing (old bundle, other engines), or dashReady is false with no cooldown left
  // (boss intro, after the boss falls, the walk to the exit).
  public readonly bool Available;
  // Seconds of cooldown still to run and its full length (0 when unavailable or ready).
  public readonly float Cooldown;
  public readonly float Total;

  DashHudView(bool available,float cooldown,float total){
   Available=available;
   Cooldown=cooldown;
   Total=total;
  }

  public static DashHudView Read(JObject state){
   var ready=state?["dashReady"];
   if(ready==null||ready.Type!=JTokenType.Boolean)return default;
   float cooldown=Number(state["dashCooldown"]),total=Number(state["dashCooldownTotal"]);
   bool available=(bool)ready||cooldown>0;
   return available?new DashHudView(true,cooldown,total):default;
  }

  // Share of the cooldown still to run, 0..1 (the grey cover); 0 = no cover.
  public float CoverFill=>Total>0&&Cooldown>0?Mathf.Clamp01(Cooldown/Total):0;

  static float Number(JToken token){
   if(token==null)return 0;
   return token.Type==JTokenType.Float||token.Type==JTokenType.Integer?(float)token:0;
  }
 }
}
