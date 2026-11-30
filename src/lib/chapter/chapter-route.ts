// ChapterRoute (TECH_PLAN_KO.md 3-1): the run's route state, no combat. Region graph, fork picks, settlement and the
// no-backtrack closing. The fork stream is K2-K4's (forkSeedState / forkRandom, own seed, one step per AUTO pick only;
// a button pick draws nothing).
import {forkRandom,forkSeedState} from '../rpg-mount-forks';
import type {Choice,CompiledChapter,ForkId,PackId,RegionId,EventId} from './chapter-types';
import {regionReward,type RewardTicket} from './chapter-rewards';

export type PackState='dormant'|'active'|'cleared';
export type EventState={state:'waiting'|'running'|'done';activeTime:number;startedAt:number|null;doneAt:number|null};
export type SettledTicket=RewardTicket&{at:number};

export class ChapterRoute {
 readonly forkSeed:number;forkRng:number;
 region:RegionId;
 picks:Partial<Record<ForkId,Choice>>={};
 taken:Array<{fork:ForkId;choice:Choice;region:RegionId}>=[];
 visited:RegionId[]=[];
 settled:SettledTicket[]=[];
 // Regions that can never be walked again: the left-behind region (once the hero is past the junction) and the two
 // branches not taken at a fork (from the pick on).
 closed:RegionId[]=[];
 // The region just left and the junction point it is joined at; walkable until the hero is past the junction.
 previous:{region:RegionId;at:{x:number;y:number};radius:number}|null=null;
 packs:Record<PackId,PackState>={};
 events:Record<EventId,EventState>={};
 flaskBonus=0;
 constructor(readonly chapter:CompiledChapter,forkSeed:number){
  this.forkSeed=forkSeed>>>0;this.forkRng=forkSeedState(this.forkSeed);this.region=chapter.def.entry;this.visited.push(this.region);
  for(const p of chapter.def.packs)this.packs[p.id]='dormant';
  for(const e of chapter.def.events)this.events[e.id]={state:'waiting',activeTime:0,startedAt:null,doneAt:null};
 }
 get regionDef(){return this.chapter.regions[this.region];}
 get tile(){return this.regionDef.tile;}
 // Walkable regions now: the current one, the one just left (until past the junction), and none ahead (a fork waits for its
 // pick; the next region opens when the hero reaches the exit, which needs the gate open). Same tile only.
 openRegions():RegionId[]{const out=[this.region];const p=this.previous;if(p&&!this.closed.includes(p.region)&&this.chapter.regions[p.region]?.tile===this.tile)out.push(p.region);return out;}
 // Fork of the current region's exit, if it is one and not picked yet.
 pendingFork(){const e=this.chapter.exits[this.region];if(!e||e.kind!=='fork')return null;const f=this.chapter.forks[e.fork];return f&&!this.picks[f.id]?f:null;}
 // AUTO pick: one step of the fork stream, choice = floor(value x 3) + 1 (the K2 rule).
 autoChoice():Choice{const n=forkRandom(this.forkRng);this.forkRng=n.state;return (Math.min(2,Math.floor(n.value*3))+1) as Choice;}
 // Pick a branch of the pending fork: settle the fork region, close the two other branches, enter the chosen one.
 pick(choice:Choice,at:number){
  const f=this.pendingFork();if(!f||![1,2,3].includes(choice))return false;
  const to=f.choices[choice-1];this.picks[f.id]=choice;this.taken.push({fork:f.id,choice,region:to});
  for(const other of f.choices)if(other!==to&&!this.closed.includes(other))this.closed.push(other);
  this.enter(to,at,f.at,f.radius);return true;
 }
 // Leave the current region for `to` through the junction point: settle the current one, keep it walkable until past the junction.
 enter(to:RegionId,at:number,junction:{x:number;y:number},radius:number){
  this.settle(this.region,at);if(this.previous&&!this.closed.includes(this.previous.region))this.closed.push(this.previous.region);
  this.previous={region:this.region,at:{x:junction.x,y:junction.y},radius};this.region=to;if(!this.visited.includes(to))this.visited.push(to);
 }
 closePrevious(){const p=this.previous;if(!p)return;if(!this.closed.includes(p.region))this.closed.push(p.region);this.previous=null;}
 // Once per region (the region id is unique in the chapter): a second call does nothing.
 settle(region:RegionId,at:number){if(this.settled.some(t=>t.region===region))return null;const t={...regionReward(this.chapter.def,region),at};this.settled.push(t);return t;}
 view(){return {picks:{...this.picks},taken:this.taken.map(t=>({...t})),visited:[...this.visited],settled:this.settled.map(t=>({...t})),closed:[...this.closed],forkSeed:this.forkSeed,
  packs:{...this.packs},events:Object.fromEntries(Object.entries(this.events).map(([k,v])=>[k,{...v}]))};}
}
