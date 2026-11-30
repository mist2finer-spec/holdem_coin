// Authored packs and the hold event of a chapter region (TECH_PLAN_KO.md 3-1, 3-2). No random: members stand at their
// authored approach points. A region's packs appear (dormant: visible, still, not a target) when the region is entered;
// a pack activates once its `after` steps are done and the hero is within activation range of its centre (boundary included);
// it is cleared when every member is dead. The event clock (EventDef.clock) starts when the hero enters the circle; with
// 'inside' (default) it runs only while the hero stands in the circle, with 'started' it runs on to the end. Active time
// only: a paused kernel does not step, so pause is excluded by construction.
import type {CompiledChapter,MobKind,RegionId} from './chapter-types';
import type {ChapterRoute} from './chapter-route';

// Member stats. Small = the plain slime (MOUNT_RULES slimeHP 90, body height 31 cm). Large / elite: a PROVISIONAL HP factor
// (x2 / x4) until the mob level table (step 4). The body radius is data (chapter.mobRadius). Level is carried for the display only.
export const CHAPTER_MOBS=Object.freeze({
 small:{hp:90,bodyHeight:31},
 large:{hp:180,bodyHeight:53},
 elite:{hp:360,bodyHeight:53},
} as Record<MobKind,{hp:number;bodyHeight:number}>);

export type FieldMob={id:number;species:number;room:number;pack:string;kind:MobKind;level:number;x:number;y:number;elevation:number;hp:number;maxHP:number;
 radius:number;bodyHeight:number;state:string;facing:number;nextAttack:number;dormant:boolean;until?:number;frozenUntil?:number;killElement?:string};

// The members of every pack of a region, dormant at their approach points (pack order, then member order).
export function spawnRegionPacks(chapter:CompiledChapter,region:RegionId,room:number,nextId:()=>number,ground:(x:number,y:number)=>number):FieldMob[]{
 const out:FieldMob[]=[];
 for(const id of chapter.regions[region]?.packs??[]){const p=chapter.packs[id];if(!p)continue;
  for(const m of p.members){const s=CHAPTER_MOBS[m.kind],q=m.approach;
   out.push({id:nextId(),species:1003,room,pack:p.id,kind:m.kind,level:p.mobLevel,x:q.x,y:q.y,elevation:ground(q.x,q.y),hp:s.hp,maxHP:s.hp,radius:chapter.mobRadius[m.kind],bodyHeight:s.bodyHeight,
    state:'idle',facing:Math.sign(p.center.x-q.x)||-1,nextAttack:0,dormant:true});}}
 return out;
}
const done=(route:ChapterRoute,id:string)=>route.packs[id]==='cleared'||route.events[id]?.state==='done';
// One tick of pack activation / clearing and the event clock for the current region. Returns the event bonus earned this tick.
export function stepRegionPacks(chapter:CompiledChapter,route:ChapterRoute,hero:{x:number;y:number},mobs:FieldMob[],dt:number,elapsed:number){
 const region=chapter.regions[route.region];if(!region)return 0;
 for(const id of region.packs){const p=chapter.packs[id];if(!p)continue;const state=route.packs[id];
  if(state==='dormant'&&p.after.every(a=>done(route,a))&&Math.hypot(hero.x-p.center.x,hero.y-p.center.y)<=p.activation+1e-9){
   route.packs[id]='active';for(const m of mobs)if(m.pack===id){m.dormant=false;m.state='walk';m.nextAttack=elapsed;}}
  if(route.packs[id]==='active'&&!mobs.some(m=>m.pack===id&&m.hp>0))route.packs[id]='cleared';}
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
