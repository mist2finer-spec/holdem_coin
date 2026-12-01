// Local training presentation skills. World units: 100 = one Unity metre.
// The equipped gem chooses the skill, independently of its hotbar position/camera.
import {obstacleSweep,type ElementObstacle} from './rpg-elemental-combat';
export type SkillPoint={x:number;y:number};
export const REFERENCE_SKILLS={
 cleave:{id:'sun-cleave',duration:.82,hitAt:.36,cooldown:4,mana:50,radius:240,reach:340,damage:150},
 stormcall:{id:'storm-call',duration:.94,hitAt:.48,cooldown:6,mana:65,radius:240,reach:600,damage:180},
 water:{id:'water-ring',duration:1.05,hitAt:.48,cooldown:4.5,mana:50,radius:18,reach:600,damage:120},
 // Ertel trial skills (2026-11-23, maintenance/ertel-electric-20261123, practice slots 3/4). Numbers are temporary, for the user to tune.
 // Lightning ball: launched at hitAt from the hero toward the aim (skillAim: the nearest target in reach, else the facing), flies `speed`
 // cm/s along the ground at `height` above it and bursts on the first target or wall it touches, or at `range`; the burst hurts every
 // target within `radius` (+ its body). size scales the ball and burst radii, count launches that many balls `spread` degrees apart
 // (later nodes/traits; now 1/1). speed 880 = the VFX's own 12 m in 1.36 s flight.
 lightningball:{id:'lightning-ball',duration:.82,hitAt:.3,cooldown:3,mana:50,radius:90,reach:550,damage:150,range:550,speed:880,height:60,ballRadius:22,size:1,count:1,spread:12},
 // Arc discharge (a thrown mine): lands `throwDistance` ahead of the hero (toward the aim) `throwSeconds` after hitAt, then bursts when
 // a living target comes within `trigger` (+ its body) or `fuse` seconds after landing, hurting every target within `radius`. At most
 // `maxActive` mines (flying or placed) per caster: one more makes the oldest burst at once.
 arcdischarge:{id:'arc-discharge',duration:.82,hitAt:.3,cooldown:3,mana:55,radius:150,reach:300,damage:170,throwDistance:275,throwSeconds:.35,trigger:150,fuse:3,maxActive:2},
} as const;
export type LightningBallSpec=typeof REFERENCE_SKILLS.lightningball;
export type ArcDischargeSpec=typeof REFERENCE_SKILLS.arcdischarge;
export function referenceSkill(activeId:string){if(activeId==='lightningball')return REFERENCE_SKILLS.lightningball;if(activeId==='arcdischarge')return REFERENCE_SKILLS.arcdischarge;return ['icespear','icenova','frostshot'].includes(activeId)?REFERENCE_SKILLS.water:['stormcall','arc','spark','lightningstrike'].includes(activeId)?REFERENCE_SKILLS.stormcall:REFERENCE_SKILLS.cleave;}
// REV2-PORT-HOOK(LIGHTNING-TARGET): the trial scene picks the lightning point at the slash contact; the kernel locks it at cast start.
// `ahead` is the fallback distance in front of the hero (the pink-iai kit passes its body-scaled 88 for storm-call only).
// The nearest living target inside the skill's reach (undefined = none). skillAim and the AUTO skill pick share it.
// sees (the engine's sight line, elementLineClear): a target behind an obstacle is never aimed at (2026-11-30 projectile rule).
export function skillTarget<T extends SkillPoint&{hp:number}>(hero:SkillPoint,targets:ReadonlyArray<T>,skill:{readonly reach:number},sees?:(t:T)=>boolean):T|undefined{
 const near=targets.filter(t=>t.hp>0&&Math.hypot(t.x-hero.x,t.y-hero.y)<=skill.reach).sort((a,b)=>Math.hypot(a.x-hero.x,a.y-hero.y)-Math.hypot(b.x-hero.x,b.y-hero.y));
 return sees?near.find(sees):near[0];
}
// obstacles / outside: storm-call only (stormGround). The point is locked at cast start (motion.target): the kernel strike and Unity both use it.
export function skillAim<T extends SkillPoint&{hp:number}>(hero:SkillPoint&{direction:SkillPoint},targets:ReadonlyArray<T>,skill:{readonly id:string;readonly reach:number},ahead=130,sees?:(t:T)=>boolean,
 obstacles?:ReadonlyArray<ElementObstacle>,outside?:(x:number,y:number)=>boolean){
 const target=skillTarget(hero,targets,skill,sees);
 // Lock the ground target at cast start: movement during the wind-up can evade it. A target in sight gives the point; else the
 // nearest one behind an obstacle gives the direction (the point then stops in front of it); else `ahead` along the facing.
 if(skill.id==='storm-call'){const t=target??(sees?skillTarget(hero,targets,skill):undefined);
  const aim=t?{x:t.x,y:t.y}:{x:hero.x+hero.direction.x*ahead,y:hero.y+hero.direction.y*ahead};return obstacles?stormGround(hero,aim,obstacles,STORM_WALL,outside):aim;}
 const d=target?Math.hypot(target.x-hero.x,target.y-hero.y):0;
 const direction=target&&d>.001?{x:(target.x-hero.x)/d,y:(target.y-hero.y)/d}:hero.direction;
 return {x:hero.x+direction.x*ahead,y:hero.y+direction.y*ahead};
}
// Storm-call wall rule (2026-11-30, BRIEF_STORM_BOSSROCKS_KO.md A, user: "the storm never forms past a wall; with a wall it forms
// in front of it, overlapping is fine"): the ground point moves back along from -> aim to `pad` cm before the first obstacle surface
// on the way (obstacleSweep, the projectile rule, with its box pre-test), but no nearer `from` than minAhead unless the surface itself
// is nearer (then 1 cm before it). No obstacle on the way: aim unchanged. Targets past the wall take nothing: the strike's own sight
// rule (ElementalCombat.step, centre -> target line clear) already stops them.
// outside (chapter field: RegionWalk.excess > 0, past the walk area's visible boundary props, most of which are not obstacle circles):
// the first such point on the line is a wall surface too, found to `step` cm and refined by halving.
export const STORM_WALL=Object.freeze({pad:15,minAhead:45,step:10});
export function stormGround(from:SkillPoint,aim:SkillPoint,obstacles:ReadonlyArray<ElementObstacle>,R=STORM_WALL,outside?:(x:number,y:number)=>boolean):SkillPoint{
 const dx=aim.x-from.x,dy=aim.y-from.y,d=Math.hypot(dx,dy);if(d<1e-6)return {x:aim.x,y:aim.y};
 const f=obstacleSweep(from,aim,obstacles,0).fraction;let surface=f<=1?f*d:Infinity;
 if(outside)surface=Math.min(surface,walkEdge(from,dx/d,dy/d,Math.min(d,surface),outside,R.step));
 if(!(surface<=d))return {x:aim.x,y:aim.y};
 const k=Math.max(0,surface-R.pad,Math.min(R.minAhead,surface-1))/d;return {x:from.x+dx*k,y:from.y+dy*k};
}
// Distance along (ux, uy) from `from` to the walk area's edge within `length` (Infinity: inside all the way, or `from` itself outside).
function walkEdge(from:SkillPoint,ux:number,uy:number,length:number,outside:(x:number,y:number)=>boolean,step:number){
 if(!(length>0)||outside(from.x,from.y))return Infinity;
 for(let s=Math.min(step,length);;s=Math.min(s+step,length)){
  if(outside(from.x+ux*s,from.y+uy*s)){let a=Math.max(0,s-step),b=s;for(let i=0;i<8;i++){const m=(a+b)/2;if(outside(from.x+ux*m,from.y+uy*m))b=m;else a=m;}return a;}
  if(s>=length)return Infinity;}
}
export function skillContains(target:SkillPoint&{radius?:number;elevation?:number},center:SkillPoint,radius:number){return Math.hypot(target.x-center.x,target.y-center.y)<=radius+(target.radius??0);}
// A visible, low horizontal sword crescent supplements the imported narrow blade
// trajectory. Evaluate its moving edge, never apply a screen-space damage radius.
export function packSwordContact(phase:number,from:number,to:number,hero:SkillPoint&{facing:number;elevation:number;airHeight:number;motion?:{comboStep?:number}|null},target:SkillPoint&{radius:number;elevation:number;bodyHeight?:number}){
 if(phase<from||phase>to||Math.abs(target.elevation-hero.elevation-hero.airHeight)>65)return null;
 const reverse=(hero.motion?.comboStep??1)%2===0?-1:1;
 const a=reverse*(-100+200*(phase-from)/(to-from))*Math.PI/180;
 const dx=target.x-hero.x,dy=target.y-hero.y,ux=Math.cos(a)*hero.facing,uy=Math.sin(a);
 const along=Math.max(20,Math.min(105,dx*ux+dy*uy));
 return Math.hypot(dx-ux*along,dy-uy*along)<=target.radius+9?{point:{x:target.x,y:target.elevation+20,z:target.y},part:'crescent'}:null;
}
