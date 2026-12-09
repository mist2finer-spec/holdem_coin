// MobSteer (maintenance/tutorial-yujin-20261209/TECH_PLAN_KO.md 4-1, K2): how field mobs move, shared by the story field and,
// after the user's check (K4), the chapter field. The rules follow the Cinderwake study (read only, rewritten here):
//  - wander while calm: pick one of 12 directions by score inside a 2-4 m home ring, walk at 40% speed, rest 1-3 s
//  - notice: every 0.3 s, a target within 5 m, or within 15 m in sight, sets alert = 6 s (else alert runs down); the one that
//    notices first stops 0.4 s and turns to look
//  - wake the others: a mob that becomes alert wakes every calm mob within 7 m, which wakes its own neighbours (a chain);
//    a woken mob reacts after 0.2-0.8 s
//  - push apart: overlapping bodies add offset * (min - dist) / dist, at most min(6 dt, 1) of it per step
//  - go around: in sight with a free next step = straight at the target; otherwise a route waypoint (FieldWalk.nextStep) every
//    0.8 s or on reaching it; a walk without routes (corridors) tries the direction turned by +-30 / +-60 degrees
//  - turn at most turnRate degrees a second and walk along the heading, slowed by cos(heading error) (no sideways slide)
// Movement only: attacks, damage and when a mob may act stay with the engine (it reads mode, heading and the distance).
// Kernel rules: random = the seeded integer PRNG below; Math.atan2 / cos / sin become kernel-math ports in a bundle; no **.
import type {FieldPoint,FieldWalk} from './field-walk';

const clamp=(v:number,a:number,b:number)=>Math.max(a,Math.min(b,v));
const PI2=Math.PI*2,DEG=Math.PI/180;
// The heading difference b - a wrapped into (-PI, PI].
// Guard (TD review R2): a non-finite difference is 0, a very large one is reduced first (% is exact), so the loops end.
export function angleDelta(a:number,b:number){let d=b-a;if(!Number.isFinite(d))return 0;if(d>4*Math.PI||d<-4*Math.PI)d%=PI2;
 while(d>Math.PI)d-=PI2;while(d<=-Math.PI)d+=PI2;return d;}

// Seeded random in [0, 1): mulberry32 (Math.imul and shifts only, the same bits in V8 and Jint).
export function seededRandom(seed:number){let s=seed>>>0;
 return ()=>{s=(s+0x6D2B79F5)>>>0;let t=s;t=Math.imul(t^(t>>>15),t|1);t^=t+Math.imul(t^(t>>>7),t|61);return ((t^(t>>>14))>>>0)/4294967296;};}

// Tuning (cm, s, degrees). Per mob: speed, turnRate and reach live on the agent.
export const STEER_RULES=Object.freeze({
 wanderSpeed:.4,// fraction of the mob's speed while calm
 homeRing:[200,400] as readonly [number,number],// each mob's home radius, picked once from this range
 wanderStep:[120,280] as readonly [number,number],// how far one wander walk goes
 wanderDirections:12,
 rest:[1,3] as readonly [number,number],// seconds between wander walks
 wanderGiveUp:4,// a wander walk that has not arrived after this many seconds rests
 sensePoll:.3,senseNear:500,senseFar:1500,alertSeconds:6,
 noticePause:.4,// the mob that notices stops this long and turns to look
 react:[.2,.8] as readonly [number,number],// a woken mob's delay
 wakeRelay:700,
 repath:.8,arriveWaypoint:12,
 searchesPerStep:1,// route searches one step may run (Jint: up to about 1 ms each, K0-K2 report); the rest wait a step
 detourAngles:[30,60,90] as readonly number[],detourProbe:60,// both sides of each (the side picked last time first), probed along the line
 pushRate:6,
 fanSpacing:26,// chase: a neighbour this close (beyond the two bodies) and nearer the target sends the mob around it (chapter approachMelee)
 faceRate:1.5,// turnRate multiplier while standing (holding or noticing): turning in place reads faster than walking turns
});
export type SteerRules=typeof STEER_RULES;
export type SteerMode='rest'|'wander'|'notice'|'react'|'chase'|'hold';

// A mob as the steering sees it. The engine keeps its own fields on the same object; mode / heading / moved are for the view.
export type SteerAgent={
 id:number;x:number;y:number;radius:number;hp:number;
 speed:number;// cm/s at full pace
 turnRate:number;// degrees per second
 reach:number;// stop this far (centre to centre) from the target
 heading:number;// radians, kernel x/y plane (0 = +x)
 homeX:number;homeY:number;
 mode:SteerMode;moved:number;alert:number;
 // steering state (engine code leaves these alone)
 homeRadius:number;timer:number;poll:number;repathIn:number;hasWaypoint:boolean;wayX:number;wayY:number;
 detourIn:number;detourTurn:number;goalX:number;goalY:number;
};
export type SteerTarget={x:number;y:number;radius:number};

export class MobSteer {
 readonly random:()=>number;
 private readonly way:FieldPoint={x:0,y:0};private searches=Infinity;
 // sight(a, b): nothing blocks the line (default: the walk's lineClear; a walk without one sees everything).
 constructor(readonly walk:FieldWalk,seed:number,readonly rules:SteerRules=STEER_RULES,private readonly sight?:(ax:number,ay:number,bx:number,by:number)=>boolean){
  this.random=seededRandom(seed);}
 private sees(ax:number,ay:number,bx:number,by:number){return this.sight?this.sight(ax,ay,bx,by):this.walk.lineClear?this.walk.lineClear(ax,ay,bx,by):true;}
 private between(r:readonly [number,number]){return r[0]+(r[1]-r[0])*this.random();}

 // A new calm agent at (x, y): home there, a home ring from the rules, a first rest, a staggered first poll.
 spawn(id:number,x:number,y:number,o:{radius:number;hp:number;speed:number;turnRate:number;reach:number;heading?:number}):SteerAgent{
  return {id,x,y,radius:o.radius,hp:o.hp,speed:o.speed,turnRate:o.turnRate,reach:o.reach,heading:o.heading??0,homeX:x,homeY:y,mode:'rest',moved:0,alert:0,
   homeRadius:this.between(this.rules.homeRing),timer:this.between(this.rules.rest),poll:this.random()*this.rules.sensePoll,repathIn:0,hasWaypoint:false,
   wayX:x,wayY:y,detourIn:0,detourTurn:0,goalX:x,goalY:y};}

 // One step for every living agent (array order). target null = nothing to notice (everyone calms down).
 step(dt:number,agents:SteerAgent[],target:SteerTarget|null){
  this.searches=this.rules.searchesPerStep;this.sense(dt,agents,target);
  for(const a of agents){if(a.hp<=0){a.moved=0;continue;}const x=a.x,y=a.y;
   if(a.alert>0&&target)this.chase(dt,a,agents,target);else this.wander(dt,a,agents,target);
   a.moved=Math.sqrt((a.x-x)*(a.x-x)+(a.y-y)*(a.y-y));}
 }
 // One step where the engine picks every goal (K3: story shadows on a ring around the hero, a touch step in). No noticing,
 // waking or wandering: goal(a, out) writes the point and returns the pace (cm/s). > 0 = walk there (route, turn limit,
 // push, bodies block) and stand facing the target within `stop` cm of it; 0 = stand facing the target (push only);
 // < 0 = leave the agent alone this step (held by the engine). The same route-search budget as step(): call one of the two
 // once per field step. Pass only the agents that take part (the story pack leaves out shadows under the water or fading).
 stepGoals(dt:number,agents:SteerAgent[],target:SteerTarget|null,goal:(a:SteerAgent,out:FieldPoint)=>number,stop:number){
  this.searches=this.rules.searchesPerStep;const g=this.goal;
  for(const a of agents){if(a.hp<=0){a.moved=0;continue;}const x=a.x,y=a.y,pace=goal(a,g);
   if(pace<0){a.moved=0;continue;}
   const dx=g.x-a.x,dy=g.y-a.y;
   if(pace===0||dx*dx+dy*dy<=stop*stop){a.mode='hold';a.hasWaypoint=false;
    if(target)this.turnToward(dt,a,target.x-a.x,target.y-a.y,this.rules.faceRate);this.push(dt,a,agents,target);}
   else{a.mode='chase';this.travel(dt,a,agents,target,g.x,g.y,pace,stop);}
   a.moved=Math.sqrt((a.x-x)*(a.x-x)+(a.y-y)*(a.y-y));}
 }
 private readonly goal:FieldPoint={x:0,y:0};

 // ---- notice and wake ----
 sense(dt:number,agents:SteerAgent[],target:SteerTarget|null){const R=this.rules;
  // alert runs down every step; a poll that notices the target fills it again.
  for(const a of agents){if(a.hp<=0)continue;a.alert=Math.max(0,a.alert-dt);a.poll-=dt;if(a.poll>0)continue;
   a.poll+=R.sensePoll;if(a.poll<=0)a.poll=R.sensePoll;if(!target)continue;
   const dx=target.x-a.x,dy=target.y-a.y,d2=dx*dx+dy*dy;
   if(!(d2<R.senseNear*R.senseNear||(d2<R.senseFar*R.senseFar&&this.sees(a.x,a.y,target.x,target.y))))continue;
   const calm=a.alert<=0;a.alert=R.alertSeconds;
   if(calm){a.mode='notice';a.timer=R.noticePause;a.repathIn=0;a.hasWaypoint=false;this.wake(a,agents);}}
 }
 // The chain: every calm living agent within wakeRelay of a newly woken one wakes (and reacts after a short delay).
 wake(from:SteerAgent,agents:SteerAgent[]){const R=this.rules,r2=R.wakeRelay*R.wakeRelay,queue:SteerAgent[]=[from];
  for(let i=0;i<queue.length;i++){const s=queue[i];
   for(const o of agents){if(o===s||o.hp<=0||o.alert>0)continue;const dx=o.x-s.x,dy=o.y-s.y;if(dx*dx+dy*dy>=r2)continue;
    o.alert=R.alertSeconds;o.mode='react';o.timer=this.between(R.react);o.repathIn=0;o.hasWaypoint=false;queue.push(o);}}
 }

 // ---- calm: wander around home ----
 private wander(dt:number,a:SteerAgent,agents:SteerAgent[],target:SteerTarget|null){const R=this.rules;
  if(a.mode!=='rest'&&a.mode!=='wander'){a.mode='rest';a.timer=this.between(R.rest);}
  if(a.mode==='rest'){a.timer-=dt;this.push(dt,a,agents,target);if(a.timer>0)return;
   if(!this.pickWander(a)){a.timer=this.between(R.rest);return;}a.mode='wander';a.timer=R.wanderGiveUp;}
  a.timer-=dt;
  const dx=a.goalX-a.x,dy=a.goalY-a.y;
  if(dx*dx+dy*dy<=R.arriveWaypoint*R.arriveWaypoint||a.timer<=0){a.mode='rest';a.timer=this.between(R.rest);this.push(dt,a,agents,target);return;}
  this.travel(dt,a,agents,target,a.goalX,a.goalY,a.speed*R.wanderSpeed);
 }
 // 12 directions from a random start; a spot scores for staying in the home ring, a clear walk, keeping the heading and, outside
 // the inner half of the ring, heading home. false = no walkable spot.
 private pickWander(a:SteerAgent){const R=this.rules,n=R.wanderDirections,start=this.random()*PI2,len=this.between(R.wanderStep);
  const hx=Math.cos(a.heading),hy=Math.sin(a.heading),fromHome=Math.sqrt((a.x-a.homeX)*(a.x-a.homeX)+(a.y-a.homeY)*(a.y-a.homeY));
  let best=-Infinity,bx=0,by=0;
  for(let i=0;i<n;i++){const t=start+PI2*i/n,dx=Math.cos(t),dy=Math.sin(t),sx=a.x+dx*len,sy=a.y+dy*len;
   const hdx=sx-a.homeX,hdy=sy-a.homeY,home=Math.sqrt(hdx*hdx+hdy*hdy);
   if(home>a.homeRadius||this.walk.excess(sx,sy,a.radius)>1e-9||!this.walkable(a.x,a.y,sx,sy,a.radius))continue;
   const back=fromHome>a.homeRadius*.5?(fromHome-home)/len*3:0,score=(dx*hx+dy*hy)*2+back+this.random();
   if(score>best){best=score;bx=sx;by=sy;}}
  if(best===-Infinity)return false;a.goalX=bx;a.goalY=by;return true;
 }
 // A straight walk a -> b keeps the body on walkable ground (checked every 40 cm).
 private walkable(ax:number,ay:number,bx:number,by:number,r:number){const dx=bx-ax,dy=by-ay,n=Math.max(1,Math.ceil(Math.sqrt(dx*dx+dy*dy)/40));
  for(let i=1;i<=n;i++)if(this.walk.excess(ax+dx*i/n,ay+dy*i/n,r)>1e-9)return false;return true;}

 // ---- alert: go to the target ----
 private chase(dt:number,a:SteerAgent,agents:SteerAgent[],target:SteerTarget){
  if(a.mode==='notice'||a.mode==='react'){a.timer-=dt;this.turnToward(dt,a,target.x-a.x,target.y-a.y,this.rules.faceRate);this.push(dt,a,agents,target);
   if(a.timer>0)return;a.mode='chase';}
  const dx=target.x-a.x,dy=target.y-a.y,d=Math.sqrt(dx*dx+dy*dy);
  if(d<=a.reach){a.mode='hold';a.hasWaypoint=false;this.turnToward(dt,a,dx,dy,this.rules.faceRate);this.push(dt,a,agents,target);return;}
  a.mode='chase';const side=this.fan(a,agents,dx/d,dy/d,d);
  if(side===0){this.travel(dt,a,agents,target,target.x,target.y,a.speed);return;}
  // Aim at the side of the reach ring away from the blocking neighbours.
  this.travel(dt,a,agents,target,target.x-dy/d*side*a.reach,target.y+dx/d*side*a.reach,a.speed);
 }
 // Neighbours nearer the target and within fanSpacing of the body: + = go to the left of the approach (perpendicular (-ny, nx)).
 private fan(a:SteerAgent,agents:SteerAgent[],nx:number,ny:number,d:number){let side=0;
  for(const o of agents){if(o===a||o.hp<=0||o.alert<=0)continue;const ox=a.x-o.x,oy=a.y-o.y,spacing=a.radius+o.radius+this.rules.fanSpacing,d2=ox*ox+oy*oy;
   if(d2>=spacing*spacing||ox*nx+oy*ny>=0)continue;// only the ones ahead (nearer the target)
   const dist=Math.sqrt(d2),lateral=-ny*ox+nx*oy;side+=(Math.abs(lateral)>.5?(lateral>0?1:-1):a.id<o.id?-1:1)*(1-dist/spacing);}
  return clamp(side*1.5,-1,1);}

 // ---- movement ----
 // Toward (gx, gy): straight when it is in sight and the next step is free, else a route waypoint (grid) or a turned direction
 // (corridor). Then turn-limited walking plus the push.
 // stop: the route search's stop distance (default the agent's reach).
 private travel(dt:number,a:SteerAgent,agents:SteerAgent[],target:SteerTarget|null,gx:number,gy:number,speed:number,stop:number=a.reach){const R=this.rules,w=this.walk;
  let dx=gx-a.x,dy=gy-a.y,d=Math.sqrt(dx*dx+dy*dy);if(d<1e-6){this.push(dt,a,agents,target);return;}
  const step=Math.min(d,speed*dt),nx=a.x+dx/d*step,ny=a.y+dy/d*step;
  a.repathIn-=dt;a.detourIn-=dt;
  if(this.sees(a.x,a.y,gx,gy)&&w.excess(nx,ny,a.radius)<=1e-9){a.hasWaypoint=false;a.detourIn=0;}
  else if(w.nextStep){
   const wx=a.wayX-a.x,wy=a.wayY-a.y,arrived=a.hasWaypoint&&wx*wx+wy*wy<=R.arriveWaypoint*R.arriveWaypoint;
   // A due search waits for a step with budget left; meanwhile an old waypoint is still followed.
   if((!a.hasWaypoint||arrived||a.repathIn<=0)&&this.searches>0){this.searches--;a.repathIn=R.repath;a.hasWaypoint=w.nextStep(a.x,a.y,gx,gy,a.radius,stop,true,this.way);
    if(a.hasWaypoint){a.wayX=this.way.x;a.wayY=this.way.y;}}
   else if(arrived)a.hasWaypoint=false;
   if(!a.hasWaypoint){this.turnToward(dt,a,dx,dy,R.faceRate);this.push(dt,a,agents,target);return;}
   dx=a.wayX-a.x;dy=a.wayY-a.y;d=Math.sqrt(dx*dx+dy*dy);if(d<1e-6){this.push(dt,a,agents,target);return;}}
  else{
   if(a.detourIn<=0){a.detourIn=R.repath;const side=a.detourTurn<0?-1:1,base=Math.atan2(dy,dx);a.detourTurn=0;
    search:for(const deg of R.detourAngles)for(let k=0;k<2;k++){const turn=(k===0?side:-side)*deg*DEG,t=base+turn;
     if(this.probe(a,Math.cos(t),Math.sin(t))){a.detourTurn=turn;break search;}}}
   if(a.detourTurn!==0){const t=Math.atan2(dy,dx)+a.detourTurn;dx=Math.cos(t);dy=Math.sin(t);d=1;}}
  const forward=this.turnToward(dt,a,dx,dy,1),pace=speed*Math.max(0,forward);
  this.moveWith(dt,a,agents,target,Math.cos(a.heading)*pace*dt,Math.sin(a.heading)*pace*dt);
 }
 // A corridor probe: the body fits at 1/3, 2/3 and all of detourProbe along (ux, uy).
 private probe(a:SteerAgent,ux:number,uy:number){const w=this.walk,L=this.rules.detourProbe;
  for(let i=1;i<=3;i++){const px=a.x+ux*L*i/3,py=a.y+uy*L*i/3;if(w.excess(px,py,a.radius)>1e-9||w.obstacleAt(px,py,a.radius))return false;}return true;}
 // Turns the heading toward (dx, dy) by at most turnRate * scale * dt. Returns cos of the error left (1 = facing it).
 private turnToward(dt:number,a:SteerAgent,dx:number,dy:number,scale:number){if(dx*dx+dy*dy<1e-12)return 1;
  const want=Math.atan2(dy,dx),max=a.turnRate*DEG*scale*dt,err=angleDelta(a.heading,want),turn=clamp(err,-max,max);
  let h=a.heading+turn;if(h>Math.PI)h-=PI2;else if(h<=-Math.PI)h+=PI2;a.heading=h;return Math.cos(err-turn);}
 // Standing still: only the push.
 private push(dt:number,a:SteerAgent,agents:SteerAgent[],target:SteerTarget|null){this.moveWith(dt,a,agents,target,0,0);}
 // Moves by (mx, my) plus the push from overlapping agents. Bodies block the move while it closes in on them (chapter moveMob).
 private moveWith(dt:number,a:SteerAgent,agents:SteerAgent[],target:SteerTarget|null,mx:number,my:number){
  let px=0,py=0;
  for(const o of agents){if(o===a||o.hp<=0)continue;const ox=a.x-o.x,oy=a.y-o.y,min=a.radius+o.radius,d2=ox*ox+oy*oy;
   if(d2>=min*min)continue;const d=Math.sqrt(d2);if(d>.5){px+=ox*(min-d)/d;py+=oy*(min-d)/d;}else{const s=a.id<o.id?-1:1;px+=s*min*.5;}}
  // Touching a body (mob or target) and walking into it: keep only the part along its edge, so a crowd flows around.
  for(let i=-1;i<agents.length;i++){const o=i<0?target:agents[i];if(!o||o===a||(i>=0&&agents[i].hp<=0))continue;
   const ox=o.x-a.x,oy=o.y-a.y,r=a.radius+o.radius+1,d2=ox*ox+oy*oy;if(d2>=r*r||d2<1e-6)continue;
   const d=Math.sqrt(d2),ux=ox/d,uy=oy/d,into=mx*ux+my*uy;if(into>0){mx-=ux*into;my-=uy*into;}}
  const k=Math.min(this.rules.pushRate*dt,1),dx=mx+px*k,dy=my+py*k;if(dx===0&&dy===0)return;
  this.walk.moveBody(a,dx,dy,a.radius,(x,y)=>this.blocked(a,agents,target,x,y));
 }
 private blocked(a:SteerAgent,agents:SteerAgent[],target:SteerTarget|null,x:number,y:number){
  if(target){const r=a.radius+target.radius,dx=x-target.x,dy=y-target.y,d2=dx*dx+dy*dy;
   if(d2<r*r){const cx=a.x-target.x,cy=a.y-target.y;if(d2<cx*cx+cy*cy)return true;}}
  for(const o of agents){if(o===a||o.hp<=0)continue;const r=a.radius+o.radius,dx=x-o.x,dy=y-o.y,d2=dx*dx+dy*dy;
   if(d2<r*r){const cx=a.x-o.x,cy=a.y-o.y;if(d2<cx*cx+cy*cy-1e-9)return true;}}
  return false;}
}
