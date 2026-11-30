// Dash button (user 2026-11-29, maintenance/dash-button-20261129/BRIEF_KO.md): the approach dash that AUTO used to start by
// itself, moved to a button the player presses. AUTO no longer dashes; it walks to the enemy. The dash is not the roll: it has
// its own cooldown and keeps the old approach-dash motion shape (kind 'rush', action 'dash') so the display keeps its clip and VFX.
// Side lanes: MountSundayEngine.dash (planDash, x only). Boss fight (user 2026-11-29 "the boss fight needs it too"):
// UnityBossEngine.dash (planDashPlanar, both ground axes in the arena, x only on its slime bridge). Same rules, cooldown and fields.
export const DASH_RULES=Object.freeze({
 distance:180,// cm. About half of the old approach dash (up to 360 cm), so it does not shoot too far forward.
 duration:.22,// s. Average 818 cm/s, above the run (578-600 cm/s), so the short dash still reads as a burst.
 cooldown:1,// s. The old AUTO dash waited 2.6 s; a button wants a shorter, steady beat.
 seekRange:520,// cm. With the stick released, turn toward the nearest living enemy within this (the old dash's outer band).
 stopGap:80,// cm. Stop this far short of the first enemy ahead along the dash, as the old approach dash did.
 minTravel:40,// cm. A press always moves at least this much; body contact still stops the hero at the enemy.
 stick:.1,// stick dead zone, the same 0.1 as the roll and the move input.
 stopGapRadius:12.5,// cm. stopGap was set on a slime (radius 12.5): a bigger body (the boss) stops that much earlier, same clearance.
});
export type DashRules={readonly [K in keyof typeof DASH_RULES]:number};
export type DashPlan={dir:number;travel:number};
type Body={x:number;hp:number};
type DashHero={x:number;y:number;facing:number};

// The command: {dash:true} (a tick command merged with the frame input, so input.x is the stick).
export const dashInput=(input:any)=>!!input?.dash;

// Nearest living body by |dx| on the given side (dir = +1 / -1), or by distance on either side when dir is 0.
function nearest(hero:DashHero,mobs:readonly Body[],dir:number,range:number){
 let best:Body|null=null,bestD=range;
 for(const m of mobs){if(m.hp<=0)continue;const dx=m.x-hero.x;if(dir!==0&&Math.sign(dx)!==dir)continue;const d=Math.abs(dx);if(d<=bestD){best=m;bestD=d;}}
 return best;
}

// Direction: the stick if it is pushed, else toward the nearest living enemy within seekRange, else where the hero faces.
// Travel: rules.distance, cut so the hero stops stopGap short of the first enemy ahead (never below minTravel).
export function planDash(hero:DashHero,stickX:number,mobs:readonly Body[],rules:DashRules=DASH_RULES):DashPlan{
 let dir=Math.abs(stickX)>rules.stick?Math.sign(stickX):0;
 if(dir===0){const seek=nearest(hero,mobs,0,rules.seekRange);dir=seek?Math.sign(seek.x-hero.x):0;}
 if(dir===0)dir=hero.facing<0?-1:1;
 const ahead=nearest(hero,mobs,dir,rules.distance+rules.stopGap);
 const travel=ahead?Math.max(rules.minTravel,Math.min(rules.distance,Math.abs(ahead.x-hero.x)-rules.stopGap)):rules.distance;
 return {dir,travel};
}

// The motion the engines step (stepHero 'rush': smoothstep from -> to, bodies and walls stop it).
export function dashMotion(hero:DashHero,plan:DashPlan,start:number,attackId:number,rules:DashRules=DASH_RULES){
 return dashMotionTo(hero,{x:hero.x+plan.dir*plan.travel,y:hero.y},start,attackId,rules);
}
export function dashMotionTo(hero:{x:number;y:number},to:{x:number;y:number},start:number,attackId:number,rules:DashRules=DASH_RULES){
 return {kind:'rush',start,duration:rules.duration,hitAt:0,from:{x:hero.x,y:hero.y},to,attackId,definitionId:'hero-dash'};
}

// ---- planar (boss engine) ----
type Vec={x:number;y:number};
type PlanarBody={x:number;y:number;hp:number;radius?:number};
type PlanarHero={x:number;y:number;facing:number;direction?:Vec};
export type PlanarDashPlan={dir:Vec;travel:number};
const unit=(x:number,y:number)=>{const d=Math.hypot(x,y);return d>1e-9?{x:x/d,y:y/d}:null;};
// Direction: the stick (both axes) if pushed, else toward the nearest living body within seekRange, else the hero's direction, else facing.
// Travel: rules.distance, cut so the hero stops stopGap short of the first living body in its path (never below minTravel).
export function planDashPlanar(hero:PlanarHero,stick:Vec,bodies:readonly PlanarBody[],heroRadius:number,rules:DashRules=DASH_RULES):PlanarDashPlan{
 let dir=Math.hypot(stick.x,stick.y)>rules.stick?unit(stick.x,stick.y):null;
 if(!dir){let best:PlanarBody|null=null,bestD=rules.seekRange;
  for(const b of bodies){if(b.hp<=0)continue;const d=Math.hypot(b.x-hero.x,b.y-hero.y);if(d<=bestD){best=b;bestD=d;}}
  if(best)dir=unit(best.x-hero.x,best.y-hero.y);}
 dir??=(hero.direction?unit(hero.direction.x,hero.direction.y):null)??{x:hero.facing<0?-1:1,y:0};
 let travel=rules.distance;
 for(const b of bodies){if(b.hp<=0)continue;const rx=b.x-hero.x,ry=b.y-hero.y,along=rx*dir.x+ry*dir.y,r=b.radius??0;
  if(along<=0||Math.abs(rx*dir.y-ry*dir.x)>=r+heroRadius)continue;
  travel=Math.min(travel,Math.max(rules.minTravel,along-rules.stopGap-Math.max(0,r-rules.stopGapRadius)));}
 return {dir,travel};
}


// Cooldown on the engine clock (elapsed; frozen while paused, like the roll's).
export class DashCooldown {
 private readyAt=0;
 constructor(readonly total:number=DASH_RULES.cooldown){}
 ready(now:number){return now+1e-9>=this.readyAt;}
 start(now:number){this.readyAt=now+this.total;}
 remaining(now:number){return Math.max(0,this.readyAt-now);}
 // Snapshot fields Unity reads: dashReady, dashCooldown (s left), dashCooldownTotal (s). available=false: the button is off.
 view(now:number,available=true){
  if(!available)return {dashReady:false,dashCooldown:0,dashCooldownTotal:this.total};
  return {dashReady:this.ready(now),dashCooldown:this.remaining(now),dashCooldownTotal:this.total};
 }
}
