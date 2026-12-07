// Authored packs and the hold event of a chapter region (TECH_PLAN_KO.md 3-1, 3-2). No random: members stand at their
// authored approach points. A region's packs appear (dormant: visible, still, not a target) when the region is entered;
// a pack activates once its `after` steps are done and the hero is within activation range of its centre (boundary included);
// it is cleared when every member is dead. The event clock (EventDef.clock) starts when the hero enters the circle; with
// 'inside' (default) it runs only while the hero stands in the circle, with 'started' it runs on to the end. Active time
// only: a paused kernel does not step, so pause is excluded by construction.
import type {CompiledChapter,MobKind,RegionId} from './chapter-types';
import type {ChapterRoute} from './chapter-route';

// Relative body sizes and health tiers. Each region supplies its base health and retains the 1:2:4 member weighting.
export const CHAPTER_MOBS=Object.freeze({
 small:{hp:90,bodyHeight:31},
 large:{hp:180,bodyHeight:53},
 elite:{hp:360,bodyHeight:53},
} as Record<MobKind,{hp:number;bodyHeight:number}>);

export const CHAPTER_SPECIES={slime:1003,sandSpitter:1101,drowned:1102,hillock:1199} as const;
// Ground radius (cm) of each species as drawn: the hero's cut reaches the body it sees. The walking body
// (radius: spacing, blocking, pack checks) stays the data's; a species drawn larger than it is cut at this radius instead.
// Measured on the idle pose at the ChapterCreature display scale (maintenance/hitbox-widen-20261205/silhouette.txt): ground
// distance of the drawn vertices from the body centre, between the 90th and 98th percentile (outlying tail / anchor tips left out).
// Sand spitter 0.49-0.58 m, drowned 0.28-0.34 m, hillock 0.82-0.95 m below 1.3 m (the band a cut reaches). Slime: the data's.
export const CHAPTER_HIT_RADIUS:Record<number,number>={1003:14.5,1101:50,1102:34,1199:90};
export const HILLOCK_DEATH_SECONDS=3.8;
// Authored clips run at 60 frames/s. Extra time belongs to anticipation only.
function swing(frames:number,contactFrame:number,anticipation:number,reach:number,damage:number){
 const clipHit=contactFrame/60;
 return {duration:frames/60+anticipation,hit:clipHit+anticipation,clipHit,reach,damage};
}
export const HILLOCK_DRAW_SECONDS=138/60;
export const FIELD_ATTACKS={
 claw:swing(70,39,0,96,7),
 sweep:swing(144,58,0,174,10),
 slam:swing(99,64,0,185,12),
 punch:swing(66,19,0,150,7),
 drownedSweep:swing(157,65,.30,110,8),
 drownedSlam:swing(277,95,.74,120,11),
} as const;
export const DOUBLE_PINCH=swing(85,47,0,FIELD_ATTACKS.claw.reach,FIELD_ATTACKS.claw.damage);
export type FieldAttack=keyof typeof FIELD_ATTACKS;
export type FieldMob={id:number;species:number;room:number;pack:string;kind:MobKind;level:number;x:number;y:number;elevation:number;hp:number;maxHP:number;
 radius:number;hitRadius:number;bodyHeight:number;state:string;facing:number;nextAttack:number;dormant:boolean;until?:number;frozenUntil?:number;killElement?:string;
 drawStart?:number;heading?:number;attackClip?:number;clipHit?:number;warningRadius?:number;warningHalfAngle?:number;
 attack?:FieldAttack;attackCount?:number;attackStart?:number;hitAt?:number;aimX?:number;aimY?:number};

// The members of every pack of a region, dormant at their approach points (pack order, then member order).
export function spawnRegionPacks(chapter:CompiledChapter,region:RegionId,room:number,nextId:()=>number,ground:(x:number,y:number)=>number):FieldMob[]{
 const out:FieldMob[]=[];
 for(const id of chapter.regions[region]?.packs??[]){const p=chapter.packs[id];if(!p)continue;
  for(const [i,m] of p.members.entries()){const s=CHAPTER_MOBS[m.kind],q=m.approach;
   const boss=region===chapter.def.boss;
   const species=boss?CHAPTER_SPECIES.hillock:[CHAPTER_SPECIES.slime,CHAPTER_SPECIES.sandSpitter,CHAPTER_SPECIES.drowned][i%3];
   const base=chapter.regions[region].baseMobHP??CHAPTER_MOBS.small.hp;
   const hp=boss?base:base*s.hp/CHAPTER_MOBS.small.hp;
   out.push({id:nextId(),species,room,pack:p.id,kind:m.kind,level:p.mobLevel,x:q.x,y:q.y,elevation:ground(q.x,q.y),hp,maxHP:hp,radius:boss?58:chapter.mobRadius[m.kind],
    hitRadius:Math.max(boss?58:chapter.mobRadius[m.kind],CHAPTER_HIT_RADIUS[species]??0),
    bodyHeight:boss?205:species===CHAPTER_SPECIES.drowned?125:s.bodyHeight,
    state:'idle',facing:Math.sign(p.center.x-q.x)||-1,nextAttack:0,dormant:true});}}
 return out;
}
const done=(route:ChapterRoute,id:string)=>route.packs[id]==='cleared'||route.events[id]?.state==='done';
// One tick of pack activation / clearing and the event clock for the current region. Returns the event bonus earned this tick.
export function stepRegionPacks(chapter:CompiledChapter,route:ChapterRoute,hero:{x:number;y:number},mobs:FieldMob[],dt:number,elapsed:number){
 const region=chapter.regions[route.region];if(!region)return 0;
 for(const id of region.packs){const p=chapter.packs[id];if(!p)continue;const state=route.packs[id];
  if(state==='dormant'&&p.after.every(a=>done(route,a))&&Math.hypot(hero.x-p.center.x,hero.y-p.center.y)<=p.activation+1e-9){
   route.packs[id]='active';for(const m of mobs)if(m.pack===id){m.dormant=false;m.nextAttack=elapsed;
    if(m.species===CHAPTER_SPECIES.hillock){m.drawStart=elapsed;m.state='draw';}else m.state='walk';}}
  if(route.packs[id]==='active'&&!mobs.some(m=>m.pack===id&&(m.hp>0||m.species===CHAPTER_SPECIES.hillock&&elapsed-(m.until??elapsed)<HILLOCK_DEATH_SECONDS)))route.packs[id]='cleared';}
 let bonus=0;const evId=region.event,ev=evId?chapter.events[evId]:undefined,st=evId?route.events[evId]:undefined;
 if(ev&&st&&st.state!=='done'){const inside=Math.hypot(hero.x-ev.at.x,hero.y-ev.at.y)<=ev.radius+1e-9;
  if(st.state==='waiting'&&inside&&ev.after.every(a=>done(route,a))){st.state='running';st.startedAt=elapsed;}
  if(st.state==='running'&&(inside||ev.clock==='started')){st.activeTime+=dt;if(st.activeTime>=ev.seconds-1e-9){st.state='done';st.doneAt=elapsed;bonus=ev.bonusFlaskPoints;}}}
 return bonus;
}
// Gate of the current region: every pack cleared and the event (if any) done.
export function regionCleared(chapter:CompiledChapter,route:ChapterRoute,region:RegionId=route.region){
 const r=chapter.regions[region];if(!r)return false;return r.packs.every(id=>route.packs[id]==='cleared')&&(!r.event||route.events[r.event]?.state==='done');
}
// Startable event of the current region (its `after` done, not done yet), for AUTO to walk to and stand on.
export function pendingEvent(chapter:CompiledChapter,route:ChapterRoute){
 const id=chapter.regions[route.region]?.event,ev=id?chapter.events[id]:undefined,st=id?route.events[id]:undefined;
 return ev&&st&&st.state!=='done'&&ev.after.every(a=>done(route,a))?ev:null;
}
