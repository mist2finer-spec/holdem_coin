using UnityEngine;

namespace IslandGame {
 // Tuning for the HUD liquid motion (health / mana orbs and the flask belt): phone feedback #5, 2026-11-30.
 // Heights are in units of the vessel's square (1 = the full art height). The shader reads the same numbers as globals.
 public static class HudLiquidTuning {
  // Slow idle swell of the waterline (always on, drawn by the shader from time alone).
  public const float IdleAmplitude=.022f;
  public const float IdleSpeed=1.2f;

  // Slosh after a value change (hit, heal, potion, mana use): a damped oscillation per vessel.
  public const float SloshDecay=3.1f;       // 1/s, the envelope e^(-decay t)
  public const float SloshFrequency=9.5f;   // rad/s (about 1.5 Hz)
  public const float SloshLimit=.075f;      // clamp on each oscillation coefficient
  public const float KickGain=1.15f;        // surface speed per unit of fill change
  public const float KickMinimum=.16f;      // speed for any change at or above KickThreshold
  public const float KickThreshold=.012f;   // smaller changes (regen ticks) only get the proportional part

  // Carrying sway: the hero's run tilts every liquid; a dash or dodge throws it.
  public const float MaxTilt=.045f;         // rise at the vessel wall at full run speed
  public const float TiltFrequency=7.5f;    // rad/s of the tilt spring
  public const float TiltDamping=2.2f;      // 1/s
  public const float TiltLimit=.085f;
  public const float DashKick=.62f;         // tilt speed added by a dash or dodge start
  public const float VelocitySmoothing=.09f;// seconds
  public const float ChopRun=.0045f;        // small ripples while running
  public const float ChopDash=.011f;
  public const float ChopSmoothing=.18f;    // seconds

  // Light inside the liquid and on the glass.
  public const float CausticStrength=.17f;
  public const float Distortion=.0035f;
  public const float GlassSway=.0045f;
  public const float GlassPulse=.06f;

  // Snapshot jumps longer than this (pause, scene change) reset the hero velocity estimate.
  public const float MaxObservedGap=.5f;
  public const float FallbackRunSpeed=600f;

  // Fill change -> surface speed kick. Sign follows the change (a drop throws the surface one way, a refill the other).
  public static float Impulse(float delta){
   float size=Mathf.Abs(delta);
   if(size<1e-5f)return 0;
   float speed=KickGain*size+(size>=KickThreshold?KickMinimum:0);
   return Mathf.Sign(delta)*speed;
  }
 }
}
