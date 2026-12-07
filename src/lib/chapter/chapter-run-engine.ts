// ChapterRunEngine (TECH_PLAN_KO.md 3-1, 3-3): the facade the training kernel runs for boot `mode:'chapter'`.
// It owns the run phases (loading -> combat / event / fork -> complete), the region transitions (fork pick, region exit,
// closing the region left behind) and the snapshot. Combat on the tile is RegionFieldEngine. The cleared chapter ends in
// an explorable village. The local preview carries reward tickets only.
import {isHitboxReviewMode} from '../rpg-hero-kit-iai';
import type {UnityInput} from '../rpg-unity-boss-engine';
import type {TraversalProfile} from '../rpg-traversal-profile';
import type {Choice,CompiledChapter,Pt} from './chapter-types';
import {chapterOne} from './chapter-data';
import {ChapterRoute} from './chapter-route';
import {RegionFieldEngine} from './region-field-engine';
import {corridorExcess} from './region-walk';
import {regionCleared,pendingEvent} from './region-packs';

export const CHAPTER_PROTOCOL='island-chapter-v1';
const clamp=(v:number,a:number,b:number)=>Math.max(a,Math.min(b,v));
const dist=(a:Pt,b:Pt)=>Math.hypot(a.x-b.x,a.y-b.y);

export class ChapterRunEngine {
 readonly chapter:CompiledChapter;readonly route:ChapterRoute;readonly field:RegionFieldEngine;map:ReturnType<ChapterRunEngine['buildMap']>;
 status:'playing'|'dead'='playing';phase:'loading'|'combat'|'event'|'fork'|'hub'='loading';
 terminal:null|'shelter'=null;paused=false;auto=true;readyTile:string|null=null;
 constructor(readonly seed=111,forkSeed:number=seed,chapter:CompiledChapter=chapterOne()){
  this.chapter=chapter;this.route=new ChapterRoute(chapter,forkSeed);
  this.field=new RegionFieldEngine(chapter,this.route,this.tileIndex);this.map=this.buildMap();
 }
 // ---- the fields the training kernel writes / reads like the other engines ----
 get skillSupportCounts(){return this.field.skillSupportCounts;}set skillSupportCounts(v:number[]){this.field.skillSupportCounts=v;}
 get skillIds(){return this.field.skillIds;}set skillIds(v:string[]){this.field.skillIds=v;}
 get skillEnabled(){return this.field.skillEnabled;}set skillEnabled(v:boolean[]){this.field.skillEnabled=v;}
 get autoSkills(){return this.field.autoSkills;}set autoSkills(v:boolean){this.field.autoSkills=v;}
 get traversal(){return this.field.traversal;}set traversal(v:TraversalProfile|undefined){this.field.traversal=v;}
 get hero(){return this.field.hero;}
 get elapsed(){return this.field.elapsed;}
 get tileIndex(){return Math.max(0,this.chapter.def.tiles.findIndex(t=>t.id===this.route.tile));}
 setKitTempo(v:unknown){return this.field.setKitTempo(v);}
 setErtel(v:unknown){return this.field.setErtel(v);}
 // Unity hint: the tile scene is ready (readyTile: 'A'), as readyZone was for the 10-zone route.
 acceptClientHints(raw:unknown){if(!raw||typeof raw!=='object')return;const t=(raw as any).readyTile;if(typeof t==='string'&&t===this.route.tile)this.readyTile=t;}
 // Lobby entries "보스" / "마을" (2026-12-06): a fresh run starts in the chapter's boss region or its hub instead of the entry.
 // Only those two, and only before the first step. The regions skipped are neither visited nor settled (practice, nothing paid).
 startAt(region:unknown):boolean{
  const def=this.chapter.def;if((region!==def.boss&&region!==def.hub)||this.field.elapsed>0||this.route.region!==def.entry)return false;
  this.route.region=region;this.route.visited=[region];this.field.enterTile(this.tileIndex);this.map=this.buildMap();
  this.readyTile=null;this.phase='loading';return true;
 }

 command(input:UnityInput):boolean{const i:any=input;
  if(i.hitboxReview!==undefined){
   if(!this.field.hitboxReview||!isHitboxReviewMode(i.hitboxReview))return false;
   this.field.hitboxReview=i.hitboxReview;return true;
  }
  if(i.ertel!==undefined)return this.setErtel(i.ertel);if(i.kitTempo!==undefined)return this.setKitTempo(i.kitTempo);
  if(this.status!=='playing'||this.paused||input.paused||this.phase==='loading')return false;
  if(this.phase==='hub')return false;
  // {fork:1|2|3}: the branch button while a fork waits (the old 'inner'|'middle'|'outer' values are not taken). No random drawn.
  if(i.fork!==undefined)return this.phase==='fork'&&(i.fork===1||i.fork===2||i.fork===3)&&this.pick(i.fork);
  if(this.phase==='fork')return false;
  return this.field.command(input);
 }
 private pick(choice:Choice){if(!this.route.pick(choice,this.field.elapsed))return false;this.field.enterRegion(this.route.region);this.phase='combat';this.field.hold=false;return true;}

 step(dt:number,input:UnityInput){
  this.auto=input.auto;this.paused=!!input.paused;if(this.status!=='playing'||this.paused)return;dt=clamp(dt,0,.02);
  if(this.readyTile!==this.route.tile){this.phase='loading';return;}
  if(this.phase==='loading'){
   this.phase=this.route.region===this.chapter.def.hub?'hub':'combat';
   if(this.phase==='hub')this.terminal='shelter';
  }
  this.field.hold=this.phase==='fork';this.field.step(dt,input);
  if(this.field.dead){this.status='dead';return;}
  if(this.phase!=='hub')this.transitions(input);
 }
 private transitions(input:UnityInput){
  const route=this.route,h=this.field.hero,region=route.regionDef,gate=regionCleared(this.chapter,route);
  // No backtrack: the region left behind closes once the hero is on the new centerline and past the junction circle.
  const p=route.previous;if(p&&corridorExcess(this.chapter.corridors[route.region],h.x,h.y,this.field.heroRadius)<=1e-9&&dist(h,p.at)>p.radius+1e-9)route.closePrevious();
  const e=this.chapter.exits[route.region];
  if(e?.kind==='fork'){const f=route.pendingFork();if(f&&gate){if(this.phase!=='fork'&&dist(h,f.at)<=f.radius+1e-9)this.phase='fork';
    if(this.phase==='fork'&&input.auto)this.pick(route.autoChoice());}}
  else if(e&&'at' in e&&gate&&dist(h,e.at)<=e.radius+1e-9){
   const oldTile=route.tile;route.enter(e.to,this.elapsed,e.at,e.radius);
   if(route.tile!==oldTile){
    route.closePrevious();this.field.enterTile(this.tileIndex);this.map=this.buildMap();this.readyTile=null;this.phase='loading';
    if(route.region===this.chapter.def.hub)route.settle(route.region,this.elapsed);
    return;
   }
   this.field.enterRegion(e.to);
  }
  if(this.phase!=='fork')this.phase=route.events[region.event??'']?.state==='running'?'event':'combat';
  this.field.hold=this.phase==='fork';
 }

 // ---- snapshot ----
 private objective(){const r=this.route.regionDef;
  if(this.terminal==='shelter')return {kind:'shelter'};if(this.phase==='fork')return {kind:'fork'};
  if(regionCleared(this.chapter,this.route))return {kind:'exit'};
  const ev=pendingEvent(this.chapter,this.route),st=r.event?this.route.events[r.event]:undefined;
  if(ev&&st)return {kind:'event',state:st.state,remaining:Math.max(0,ev.seconds-st.activeTime)};
  const left=r.packs.filter(id=>this.route.packs[id]!=='cleared').length,members=r.packs.flatMap(id=>this.chapter.packs[id]?.members??[]).length;
  const alive=this.field.mobs.filter(m=>r.packs.includes(m.pack)&&m.hp>0).length;
  return {kind:'pack',left,total:r.packs.length,mobsLeft:alive,mobsTotal:members};}
 private forkView(){const f=this.route.pendingFork();if(!f||this.phase!=='fork')return null;
  return {id:f.id,choices:f.choices.map((id,i)=>{const rule=this.chapter.def.branchRules.find(b=>b.choice===i+1)!,r=this.chapter.regions[id];return {choice:i+1,icon:rule.icon,region:id,name:r.name,alignmentSlot:null};})};}
 private nextTile(){const r=this.chapter.def.regions.find(r=>r.tile===this.route.tile&&(r.exit.kind==='tile'||r.exit.kind==='hub'));return r&&'to' in r.exit?this.chapter.regions[r.exit.to].tile:null;}
 view(){const r=this.route.regionDef,tile=this.chapter.tiles[this.route.tile],f=this.field.view(),fork=this.forkView();
  return {chapterRun:true,protocol:CHAPTER_PROTOCOL,chapter:{id:this.chapter.def.id,revision:this.chapter.def.revision},
   region:{id:r.id,name:r.name,role:r.role,shape:r.shape,mobLevel:r.mobLevel},tile:this.route.tile,nextTile:this.nextTile(),objective:this.objective(),
   ...(fork?{fork}:{}),route:this.route.view(),openRegions:this.route.openRegions(),gateOpen:regionCleared(this.chapter,this.route),flaskBonus:this.route.flaskBonus,terminal:this.terminal,
   routeStage:'chapter',room:this.tileIndex,unityBossMode:true,training:true,presentationRevision:'combat-view-v1',inputSpace:'world-xz',movementMode:'plane',cameraMode:tile.camera.mode,
   heroKit:this.field.heroKit.id,...(this.field.traversal?{traversalProfile:this.field.traversal.id}:{}),
   status:this.status,phase:this.phase,elapsed:this.field.elapsed,paused:this.paused,auto:this.auto,kills:this.field.kills,gold:0,
   walkBounds:tile.bounds,bossVisible:false,warning:null,...f};}
 // Tile map for Unity (sent when it changes, i.e. once per tile). `gates` stays the old empty list; region doors are regionGates.
 private buildMap(){const tile=this.chapter.tiles[this.route.tile],def=this.chapter.def.tiles.find(t=>t.id===tile.id)!,ground=(x:number,y:number)=>this.field.groundAt(x,y);
  return {chapterTile:tile.id,tileSource:tile.source,chapter:{id:this.chapter.def.id,revision:this.chapter.def.revision},unityBossMode:true,environment:'chapter-tile-v1-'+tile.id,laneY:this.chapter.laneY,
   terrain:tile.terrain,bridge:tile.bridge,obstacles:tile.obstacles,
   corridors:this.chapter.def.regions.filter(r=>r.tile===tile.id).map(r=>{const c=this.chapter.corridors[r.id];return {region:r.id,points:c.points.map(p=>({...p,elevation:ground(p.x,p.y)})),...(c.sidePaths?{sidePaths:c.sidePaths}:{}),halfWidth:c.halfWidth,clearings:c.clearings.map(k=>({...k})),
    margin:c.margin,marginClip:c.marginClip.map(k=>({...k}))};}),
   // map collision plan 2: no-margin circles (fork cut) and the scenery edits Unity applies on this tile (display only)
   marginCuts:tile.marginCuts.map(k=>({...k})),...(tile.dressing?{dressing:JSON.parse(JSON.stringify(tile.dressing))}:{}),
   markers:def.markers.map(m=>({id:m.id,...tile.markers[m.id],elevation:ground(tile.markers[m.id].x,tile.markers[m.id].y)})),
   regionGates:this.chapter.def.regions.filter(r=>r.tile===tile.id).flatMap((r):any[]=>{const e=this.chapter.exits[r.id];if(e?.kind==='fork'){const f=this.chapter.forks[e.fork];return f?[{region:r.id,kind:'fork',fork:f.id,marker:f.marker,...f.at,radius:f.radius}]:[];}
    if(e&&'at' in e)return [{region:r.id,kind:e.kind,to:e.to,marker:e.marker,...e.at,radius:e.radius}];return [];}),
   rooms:[],gates:[],tiles:[],width:0,height:0};}
}
