namespace IslandGame {
 // Walk or run (phone feedback #1, U3 2026-11-30). The kernel moves the hero at stick strength x run speed and reports run1 either way;
 // the view shows the walk clip below a requested speed, with hysteresis so a stick held near the line does not flicker.
 // requested = stick strength x movementSpeed (m/s, NativeBattle.HeroRequestedSpeed); 0 = no stick (AUTO, or the kernel's last
 // frames after a release). Pure: one per hero view, stepped once per drawn hero frame.
 public sealed class HeroGait {
  // m/s (walk_suggestion.json: 1.05 = half stick at 2.1 m/s; back to the walk below 0.95).
  public const float RunFrom=1.05f,WalkBelow=.95f;
  // The walk <-> run swap blends this long with the normalized gait phase kept (RuntimeAnimationPlayer, CombatPoseBlend.Gait).
  public const float BlendSeconds=.2f;
  // No stick for this long while the kernel still runs = AUTO or a run without the pad: the run. Shorter = a release tail, gait kept.
  public const float ReleaseHold=.25f;
  // Below this the stick is let go (the kernel's own dead zone is a stick of 0.1 = 0.21 m/s).
  public const float NoStick=.05f;
  bool moving,walking;float released,swapAge=BlendSeconds;
  public bool Walking=>walking;
  // gait: the kernel's clip is the run. dt: the frame's display advance (s). Returns true when the walk clip is shown.
  public bool Step(bool gait,float requested,float dt){
   if(dt<0)dt=0;swapAge+=dt;
   if(!gait){moving=walking=false;released=0;return false;}
   bool was=walking,entering=!moving;moving=true;
   if(requested<NoStick){released+=dt;if(released>=ReleaseHold||entering)walking=false;}
   else{released=0;walking=entering||!walking?requested<(entering?RunFrom:WalkBelow):requested<RunFrom;}
   if(!entering&&was!=walking)swapAge=0;
   return walking;
  }
  // The pose blend for this frame: a walk <-> run swap in progress blends as Gait; anything else as given.
  public CombatPoseBlend Blend(CombatPoseBlend policy)=>policy==CombatPoseBlend.Locomotion&&swapAge<BlendSeconds?CombatPoseBlend.Gait:policy;
 }
}
