using UnityEngine;

namespace IslandGame {
 // One vessel's slosh after a value change: x(t) = e^(-k dt) (A cos(w dt) + B sin(w dt)), dt = now - Start.
 // The shader evaluates the same formula from (Start, A, B) in the vertex data, so the CPU only rebuilds the mesh on a kick.
 // A kick keeps the surface position continuous and adds to its speed.
 public sealed class LiquidSlosh {
  readonly float decay,frequency,limit;
  public float Start{get;private set;}
  public float A{get;private set;}
  public float B{get;private set;}

  public LiquidSlosh(float decay,float frequency,float limit){
   this.decay=decay;
   this.frequency=frequency;
   this.limit=limit;
  }

  public float Displacement(float now){
   float dt=Mathf.Max(0,now-Start);
   float angle=frequency*dt;
   return Mathf.Exp(-decay*dt)*(A*Mathf.Cos(angle)+B*Mathf.Sin(angle));
  }

  public float Velocity(float now){
   float dt=Mathf.Max(0,now-Start);
   float angle=frequency*dt,cos=Mathf.Cos(angle),sin=Mathf.Sin(angle);
   float a=-decay*A+frequency*B,b=-decay*B-frequency*A;
   return Mathf.Exp(-decay*dt)*(a*cos+b*sin);
  }

  // Largest height the current motion can still reach.
  public float Envelope(float now){
   float dt=Mathf.Max(0,now-Start);
   return Mathf.Exp(-decay*dt)*Mathf.Sqrt(A*A+B*B);
  }

  public void Kick(float now,float speed){
   if(speed==0)return;
   float x=Displacement(now),v=Velocity(now)+speed;
   Start=now;
   A=Mathf.Clamp(x,-limit,limit);
   B=Mathf.Clamp((v+decay*A)/frequency,-limit,limit);
  }

  public void Reset(float now){
   Start=now;
   A=B=0;
  }
 }
}
