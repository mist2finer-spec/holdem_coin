// PlanarHero (maintenance/tutorial-yujin-20261209/TECH_PLAN_KO.md 1-2, K0): the Pink Glass hero on a plane field, taken out of
// RegionFieldEngine so the chapter field and the story field share it. It owns the hero's state (the snapshot `hero`), movement
// (8 cm substeps through a FieldWalk, bodies block while closing in), the sword kit host, the instant attack cancel, the dash,
// the roll / slide / jump, being hurt, and the AUTO walk. Skills, potions, elements, mobs and the AUTO goal stay with the engine
// (PlanarHeroHost). The code is the chapter engine's, moved as it was: the chapter replay hashes are the same before and after.
import {cancelAttack,stepAttackCancel} from '../rpg-action-cancel';
import {DashCooldown,dashInput,dashMotionTo,planDashPlanar} from '../rpg-hero-dash';
import {type TraversalProfile,jumpDuration,jumpHeight,actionDistance,beginJump,sampleJump,landJump,JUMP_LANDING_SECONDS} from '../rpg-traversal-profile';
import {settleLanding} from '../rpg-traversal';
import {PINK_IAI,type HeroKit,type IaiHost,type HitboxReviewMode,iaiCommand,iaiPress,iaiStep,iaiCanReach} from '../rpg-hero-kit-iai';
import {MOUNT_RULES} from '../rpg-mount-rules';
import type {UnityInput} from '../rpg-unity-boss-engine';
import type {FieldBody,FieldPoint,FieldWalk} from './field-walk';

const clamp=(v:number,a:number,b:number)=>Math.max(a,Math.min(b,v));
type Bounds={minX:number;maxX:number;minY:number;maxY:number};

// What the hero asks of the field engine. Getters are read when used (the engine swaps its walk and mob list).
export interface PlanarHeroHost {
 readonly elapsed:number;readonly walk:FieldWalk;readonly heroRadius:number;
 // true while the engine holds the hero (chapter: a fork waits). Motions still finish.
 readonly hold:boolean;
 // Every body on the field (dormant and dead ones are skipped here) and the ones the kit may hit.
 bodies():ReadonlyArray<FieldBody>;activeMobs():any[];
 groundAt(x:number,y:number):number;readonly obstacles:ReadonlyArray<any>;bounds():Bounds;
 strike(mob:any,damage:number,point:any,contactAt:number):void;sees(mob:any):boolean;
 // The engine's whole command (a cancel replays the input through it, the kit and AUTO send commands through it).
 command(input:UnityInput):boolean;skillReady(slot:number):boolean;
 // Present only while the engine picks skills for AUTO: the leftmost ready slot with a target, -1 = none.
 readonly autoSkill?:()=>number;
 // A motion the hero does not own (chapter: 'skill'), stepped at its age.
 stepMotion?(motion:any,age:number):void;
 // Where AUTO walks when no active body is alive; null = stand.
 autoGoal():FieldPoint|null;
}
export type PlanarHeroState={x:number;y:number;elevation:number;airHeight:number;facing:number;direction:FieldPoint;hp:number;maxHP:number;action:string;serial:number;motion:any};

export class PlanarHero {
 readonly state:PlanarHeroState;
 dead=false;
 heroKit:HeroKit=PINK_IAI;
 // The hero's cut in the field: the filled 'wide' fan (D; the A-D hitboxReview override was removed 2026-12-07).
 hitShape:HitboxReviewMode='wide';kitTempo?:number;traversal?:TraversalProfile;
 // AUTO walk metrics (tests): ticks AUTO walked toward the path and ticks it moved less than 30% of a run step there.
 autoWalkTicks=0;walkStuckTicks=0;
 private dashCooldown=new DashCooldown();private attackSerial=0;private nextDodge=0;
 constructor(private readonly host:PlanarHeroHost,maxHP:number){
  this.state={x:0,y:0,elevation:0,airHeight:0,facing:1,direction:{x:1,y:0},hp:maxHP,maxHP,action:'stay1',serial:0,motion:null};}
 // One counter for the kit rows, rolls, dashes and the engine's skills (attackId in the snapshot).
 nextAttackId(){return ++this.attackSerial;}
 setKitTempo(v:unknown){if(!Number.isInteger(v)||(v as number)<0||(v as number)>=this.heroKit.tempo.stages.length)return false;this.kitTempo=v as number;return true;}
 get runSpeed(){return this.heroKit.runSpeed??this.traversal?.run??MOUNT_RULES.speed;}

 // ---- movement ----
 face(x:number,y:number){const d=Math.hypot(x,y);if(d<.001)return;this.state.direction={x:x/d,y:y/d};if(Math.abs(x)>.001)this.state.facing=Math.sign(x);}
 // Bodies block the hero only while it closes in (MountSundayEngine.walk); a roll passes them, a jump clears the low ones.
 private heroBody(x:number,y:number){const h=this.state,host=this.host,kind=h.motion?.kind;if(kind==='dodge')return false;const feet=h.motion?.jump?.worldY??host.groundAt(x,y)+h.airHeight;
  return host.bodies().some(m=>!m.dormant&&m.hp>0&&(kind!=='jump'||feet<m.elevation+m.bodyHeight)&&Math.hypot(x-m.x,y-m.y)<host.heroRadius+m.radius&&Math.hypot(x-m.x,y-m.y)<Math.hypot(h.x-m.x,h.y-m.y));}
 move(dx:number,dy:number){this.host.walk.moveBody(this.state,dx,dy,this.host.heroRadius,(x,y)=>this.heroBody(x,y));}

 // ---- kit host (planar, as UnityBossEngine room 1) ----
 kitHost():IaiHost{const h=this.state,host=this.host,auto=host.autoSkill;
  return {hero:h,mobs:host.activeMobs(),elapsed:host.elapsed,planar:true,heroRadius:host.heroRadius,nextAttackId:()=>++this.attackSerial,
  face:(x,y)=>this.face(x,y),advance:(dx,dy=0)=>this.move(dx,dy),strike:(m,d,p,at)=>host.strike(m,d,p,at),
  clear:m=>host.sees(m),command:i=>host.command(i),
  skillReady:s=>host.skillReady(s),...(auto?{autoSkill:()=>auto()}:{}),tempo:this.kitTempo,hitShape:this.hitShape};}

 // ---- commands ----
 // The kit, the instant cut, the dash and the roll / slide / jump. undefined = not the hero's own command (the engine goes on
 // with its skills, then press()).
 command(input:UnityInput):boolean|undefined{const h=this.state,host=this.host;
  const kit=iaiCommand(this.kitHost(),this.heroKit,input);if(kit!==undefined)return kit;
  const cancelled=cancelAttack(h,input,host.elapsed,()=>host.command(input));if(cancelled!==undefined)return cancelled;
  if(dashInput(input))return this.dash(input);
  if(input.dodge||input.slide||input.jump){if(host.elapsed<this.nextDodge)return false;this.nextDodge=host.elapsed+1;
   const x=clamp(input.x,-1,1),y=clamp(input.y,-1,1),d=Math.hypot(x,y),dir=d>.1?{x:x/d,y:y/d}:h.direction;this.face(dir.x,dir.y);
   const kind=input.jump?'jump':input.slide?'slide':'dodge',roll=kind==='dodge'?this.heroKit.dodge:undefined,duration=input.jump?(this.traversal?jumpDuration(this.traversal):.7):roll?.duration??.45,distance=roll?.distance??(this.traversal?actionDistance(this.traversal,kind,duration):220);
   h.motion={kind,start:host.elapsed,duration,hitAt:0,from:{x:h.x,y:h.y},to:{x:h.x+dir.x*distance,y:h.y+dir.y*distance},attackId:++this.attackSerial};
   if(input.jump&&this.traversal){h.motion.jump=beginJump(h.elevation);h.motion.flightDuration=duration;h.motion.duration+=JUMP_LANDING_SECONDS;}
   h.action=input.jump?'jump1':input.slide?'sliding1':'avoid1';h.serial++;return true;}
  return undefined;
 }
 // The attack button (the last command the engine tries).
 press(input:UnityInput){return iaiPress(this.kitHost(),this.heroKit,clamp(input.x,-1,1),clamp(input.y,-1,1));}
 private dash(input:UnityInput){const host=this.host;if(!this.dashCooldown.ready(host.elapsed))return false;const h=this.state,plan=planDashPlanar(h,{x:clamp(input.x,-1,1),y:clamp(input.y,-1,1)},host.activeMobs(),host.heroRadius);
  this.dashCooldown.start(host.elapsed);this.face(plan.dir.x,plan.dir.y);
  h.motion=dashMotionTo(h,{x:h.x+plan.dir.x*plan.travel,y:h.y+plan.dir.y*plan.travel},host.elapsed,++this.attackSerial);h.action='dash';h.serial++;return true;}
 // A hit on the hero. Kept as the chapter engine had it (TECH_PLAN 7: the dash motion's kind is 'rush', see K0-K2 report).
 hurt(damage:number){
  const h=this.state;if(h.motion?.kind==='dodge'||h.motion?.kind==='dash'||h.airHeight>=40)return;
  h.hp=Math.max(0,h.hp-damage);if(h.hp===0)this.dead=true;
 }

 // ---- step ----
 step(dt:number,input:UnityInput){const h=this.state,host=this.host;if(stepAttackCancel(h,host.elapsed))return;
  if(iaiStep(this.kitHost(),this.heroKit,dt,input))return;const m=h.motion;
  if(m){const age=host.elapsed-m.start;
   if(m.kind==='rush'){const t=clamp(age/m.duration,0,1),u=t*t*(3-2*t);this.move(m.from.x+(m.to.x-m.from.x)*u-h.x,m.from.y+(m.to.y-m.from.y)*u-h.y);}
   else if(m.kind==='jump'&&m.jump&&this.traversal){sampleJump(h,m,this.traversal,age);if(m.jump.landedAt===null){const t=clamp(age/m.flightDuration,0,1);this.move(m.from.x+(m.to.x-m.from.x)*t-h.x,m.from.y+(m.to.y-m.from.y)*t-h.y);}
    const wasLanded=m.jump.landedAt!==null,done=landJump(h,m,age,host.groundAt(h.x,h.y));if(!wasLanded&&m.jump.landedAt!==null)this.settle(m);if(done){h.motion=null;h.action='stay1';}return;}
   else if(m.kind==='dodge'||m.kind==='slide'||m.kind==='jump'){const t=clamp(age/m.duration,0,1);h.airHeight=m.kind==='jump'?(this.traversal?jumpHeight(this.traversal,age):400*t*(1-t)):0;this.move(m.from.x+(m.to.x-m.from.x)*t-h.x,m.from.y+(m.to.y-m.from.y)*t-h.y);}
   else host.stepMotion?.(m,age);
   if(age>=m.duration){if(m.kind==='dodge'||m.kind==='jump')this.settle(m);h.motion=null;h.airHeight=0;h.action='stay1';}return;}
  if(host.hold){h.action='stay1';return;}
  let x=clamp(input.x,-1,1),y=clamp(input.y,-1,1);const n=Math.hypot(x,y);if(n>1){x/=n;y/=n;}
  const autoMove=input.auto&&n<.1,autoSkill=host.autoSkill;let walking=false;
  if(autoMove&&autoSkill){const s=autoSkill();if(s>=0&&host.command({...input,skill:s}))return;}
  if(autoMove){let target:FieldBody|null=null,best=Infinity;for(const mob of host.bodies())if(!mob.dormant&&mob.hp>0){const d=Math.hypot(mob.x-h.x,mob.y-h.y);if(d<best){best=d;target=mob;}}
   if(target){if(iaiCanReach(this.kitHost(),this.heroKit,target)){this.face(target.x-h.x,target.y-h.y);host.command({...input,attack:true});return;}x=(target.x-h.x)/best;y=(target.y-h.y)/best;}
   else{const goal=host.autoGoal();x=y=0;if(goal){const d=Math.hypot(goal.x-h.x,goal.y-h.y);if(d>1e-6){x=(goal.x-h.x)/d;y=(goal.y-h.y)/d;walking=true;}}}}
  if(Math.hypot(x,y)>.1){const run=this.runSpeed,bx=h.x,by=h.y;this.move(x*run*dt,y*run*dt);this.face(x,y);h.action='run1';
   if(walking){this.autoWalkTicks++;if(Math.hypot(h.x-bx,h.y-by)<run*dt*.3)this.walkStuckTicks++;}}
  else h.action='stay1';
 }
 private settle(m:any){const host=this.host;settleLanding(this.state,m.from,host.activeMobs() as any,host.obstacles as any[],host.bounds(),(x,y)=>host.groundAt(x,y),true);}
 // Snapshot fields of the hero's buttons (after cooldownTotals in the chapter view). available=false: the dash button is off.
 readyView(available:boolean){const now=this.host.elapsed;
  return {jumpReady:now>=this.nextDodge,dodgeReady:now>=this.nextDodge,slideReady:now>=this.nextDodge,...this.dashCooldown.view(now,available)};}
}
