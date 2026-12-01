using UnityEngine;

namespace IslandGame {
 // What the hero's movement does to the carried liquids this frame.
 public readonly struct HudCarryInput {
  public readonly float Side;  // sideways velocity / run speed (signed, clamped to +-1.5)
  public readonly float Speed; // overall speed / run speed (0..1.5)
  public readonly int Throw;   // -1 / +1 on the frame a dash or dodge starts (its facing), else 0

  public HudCarryInput(float side,float speed,int throwDirection){
   Side=side;
   Speed=speed;
   Throw=throwDirection;
  }
 }

 // Turns snapshots into a smoothed hero velocity. The kernel clock (elapsed) times the steps, so the estimate does not
 // depend on how often the snapshot arrives or on the render frame rate.
 public sealed class HudHeroMotionTracker {
  const float Clamp=1.5f,StillAfter=.25f;
  bool anchored;
  float lastX,lastY,lastElapsed,lastThrow=-1,frozen;
  float rawSide,rawSpeed,side,speed;

  public HudCarryInput Observe(in HudLiquidView view,float dt){
   int throwDirection=0;
   if(!view.Valid){
    anchored=false;
    rawSide=rawSpeed=0;
   }else if(!anchored){
    Anchor(view);
   }else{
    float step=view.Elapsed-lastElapsed;
    if(step<0||step>HudLiquidTuning.MaxObservedGap){
     Anchor(view);
     rawSide=rawSpeed=0;
    }else if(step>0){
     float dx=(view.X-lastX)/(step*view.RunSpeed),dy=(view.Y-lastY)/(step*view.RunSpeed);
     rawSide=Mathf.Clamp(dx,-Clamp,Clamp);
     rawSpeed=Mathf.Min(Clamp,Mathf.Sqrt(dx*dx+dy*dy));
     Anchor(view);
     frozen=0;
    }else if((frozen+=dt)>StillAfter){
     rawSide=rawSpeed=0;// the kernel clock stopped (pause, menu, fork choice): the liquid settles
    }
    if(view.Throw&&view.MotionStart!=lastThrow)throwDirection=view.Facing<0?-1:1;
   }
   if(view.Valid&&view.Throw)lastThrow=view.MotionStart;
   if(dt>0){
    float follow=1-Mathf.Exp(-dt/HudLiquidTuning.VelocitySmoothing);
    side+=(rawSide-side)*follow;
    speed+=(rawSpeed-speed)*follow;
   }
   return new HudCarryInput(side,speed,throwDirection);
  }

  void Anchor(in HudLiquidView view){
   anchored=true;
   lastX=view.X;
   lastY=view.Y;
   lastElapsed=view.Elapsed;
  }
 }

 // Shared tilt of every HUD liquid (a damped spring toward a run-speed tilt; dash / dodge starts throw it) and the running chop.
 // The tilt spring uses the closed-form damped step, so it settles the same way at any frame rate.
 public sealed class HudCarrySway {
  float tiltSpeed;
  public float Tilt{get;private set;}
  public float Chop{get;private set;}

  public void Advance(float dt,in HudCarryInput input){
   if(input.Throw!=0){
    tiltSpeed-=input.Throw*HudLiquidTuning.DashKick;
    Chop=Mathf.Max(Chop,HudLiquidTuning.ChopDash);
   }
   if(dt<=0)return;
   float target=-Mathf.Clamp(input.Side,-1,1)*HudLiquidTuning.MaxTilt;
   Spring(dt,target);
   float chopTarget=Mathf.Clamp01(input.Speed)*HudLiquidTuning.ChopRun;
   Chop+=(chopTarget-Chop)*(1-Mathf.Exp(-dt/HudLiquidTuning.ChopSmoothing));
  }

  void Spring(float dt,float target){
   const float w=HudLiquidTuning.TiltFrequency,k=HudLiquidTuning.TiltDamping;
   float offset=Tilt-target;
   float coefficient=(tiltSpeed+k*offset)/w;
   float decay=Mathf.Exp(-k*dt),cos=Mathf.Cos(w*dt),sin=Mathf.Sin(w*dt);
   float next=decay*(offset*cos+coefficient*sin);
   tiltSpeed=decay*(tiltSpeed*cos-(k*coefficient+w*offset)*sin);
   Tilt=target+next;
   if(Mathf.Abs(Tilt)>HudLiquidTuning.TiltLimit){
    Tilt=Mathf.Sign(Tilt)*HudLiquidTuning.TiltLimit;
    if(tiltSpeed*Tilt>0)tiltSpeed=0;
   }
  }
 }
}
