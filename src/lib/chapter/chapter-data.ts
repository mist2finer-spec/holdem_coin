// Chapter data: JSON (tile-local metres) -> kernel cm, frozen, and its validation (TECH_PLAN_KO.md 2-3, 2-4).
// This is the only place that converts design metres to kernel units: x = (tile origin X + X) x 100, y = 5000 + (origin Z + Z) x 100.
import natureMap from '../generated/unity-nature-map.json';
import chapter1Json from './data/chapter1.json';
import type {ChapterDef,CompiledChapter,CompiledDressing,CompiledExit,CompiledTile,Corridor,Obstacle,Pt,RegionDef,RegionId,Terrain,TileDef,ValidationResult,XZ} from './chapter-types';
import {corridorExcess,segmentDistance} from './region-walk';

export const CHAPTER_LANE_Y=5000;
// Body radii come from the data (one source each): the hero's heroRadius_m (CompiledChapter.heroRadius) and the mobs' mobRadius_m
// (CompiledChapter.mobRadius, design mob_body_sizes 2026-11-30: small 0.29 m, large / elite 0.43 m diameter).

const bodyCm=(m:number)=>Math.round(m*1e8)/1e6;
export function deepFreeze<T>(o:T):T{if(o&&typeof o==='object'&&!Object.isFrozen(o)){for(const v of Object.values(o as any))deepFreeze(v);Object.freeze(o);}return o;}

// Tile terrain sources the kernel knows. 'nature-central-v1' = the central Polytope terrain (Unity NatureAuthoredMap.prefab),
// the same grid as UnityBossEngine's standalone map.
type TileSource={terrain:Terrain|null;bridge:any;obstacles:Obstacle[]};
const TILE_SOURCES:Record<string,TileSource>={
 'nature-central-v1':{terrain:{originX:natureMap.originX,originZ:natureMap.originZ,step:natureMap.step,width:natureMap.width,height:natureMap.height,heights:[...natureMap.heights]},
  bridge:JSON.parse(JSON.stringify(natureMap.bridge)),obstacles:natureMap.obstacles.map((o:any)=>({x:o.x,y:o.y,radius:o.radius}))},
 'chapter-meadow-v1':{terrain:null,bridge:null,obstacles:[]},
 'willowford-v1':{terrain:null,bridge:null,obstacles:[]},
};

// Ground height (cm) of a tile terrain (heights in m on a metre grid), the boss engine's groundAt (bilinear, clamped; the
// bridge deck raises it). Lives here because it converts the terrain's metres to kernel cm.
const clamp=(v:number,a:number,b:number)=>Math.max(a,Math.min(b,v));
export function terrainGround(t:Terrain,bridge:any,laneY:number,x:number,y:number){
 const z=(y-laneY)/100,gx=clamp((x/100-t.originX)/t.step,0,t.width-1),gz=clamp((z-t.originZ)/t.step,0,t.height-1),ix=Math.min(t.width-2,Math.floor(gx)),iz=Math.min(t.height-2,Math.floor(gz)),a=t.heights;
 const low=a[iz*t.width+ix]+(a[iz*t.width+ix+1]-a[iz*t.width+ix])*(gx-ix),high=a[(iz+1)*t.width+ix]+(a[(iz+1)*t.width+ix+1]-a[(iz+1)*t.width+ix])*(gx-ix);let ground=(low+(high-low)*(gz-iz))*100;
 const b=bridge;if(b&&x>=b.from&&x<=b.to&&Math.abs(z)<=.65){const h=b.heightCore as number[],i=(x-b.from)/(b.to-b.from)*(h.length-1),n=Math.floor(i);ground=Math.max(ground,h[n]+(h[Math.min(n+1,h.length-1)]-h[n])*(i-n));}
 return ground;
}

function toKernel(tile:TileDef,xz:XZ):Pt{const o=tile.origin_m??[0,0];return {x:(o[0]+xz[0])*100,y:CHAPTER_LANE_Y+(o[1]+xz[1])*100};}
// A chapter prop -> kernel obstacle (cm); height only when the data gives one.
function propObstacle(t:TileDef,p:TileDef['props'][number]):Obstacle{
 const o:Obstacle={...toKernel(t,p.xz_m),radius:p.radius_m*100};if(p.height_m!==undefined)o.height=p.height_m*100;return o;}
function compileDressing(t:TileDef):CompiledDressing|null{const d=t.dressing;if(!d)return null;const at=(xz:XZ)=>toKernel(t,xz);
 const piece=(p:{id:string;kind:string;name:string;xz_m:XZ})=>({id:p.id,kind:p.kind,name:p.name,at:at(p.xz_m)});
 return {hide:d.hide.map(piece),move:d.move.map(m=>({...piece(m),to:at(m.to_xz_m),yaw:m.yaw_deg})),
  groundDecor:d.groundDecor.map(g=>({kind:g.kind,at:at(g.xz_m),tolerance:g.tolerance_m*100})),
  gates:d.gates.map(g=>({at:g.at,a:at(g.a_xz_m),b:at(g.b_xz_m),posts:g.posts.map(p=>({source:p.source,end:p.end,at:at(p.xz_m)}))})),
  boundary:(d.boundary??[]).map(b=>({id:b.id,source:b.source,at:at(b.xz_m),yaw:b.yaw_deg,scale:b.scale}))};}
// Walk margin of a region on its tile (cm) and its axis clips in kernel coordinates (tile x -> kernel x, tile z -> kernel y).
function compileMargin(t:TileDef|undefined,region:RegionId){const w=t?.walk;if(!t||!w)return {margin:0,marginClip:[]};
 const o=t.origin_m??[0,0];
 return {margin:bodyCm(w.margin_m[region]??0),marginClip:w.clip.filter(c=>c.region===region).map(c=>c.axis==='x'?{axis:'x' as const,min:(o[0]+c.min_m)*100}:
  {axis:'y' as const,min:CHAPTER_LANE_Y+(o[1]+c.min_m)*100})};}

// Pure: the input def is copied, never frozen or changed (the compiled chapter holds and freezes its own copy).
export function compileChapter(input:ChapterDef):CompiledChapter{
 const def:ChapterDef=JSON.parse(JSON.stringify(input));
 const tiles:Record<string,CompiledTile>={};
 for(const t of def.tiles){const markers:Record<string,Pt>={};for(const m of t.markers)markers[m.id]=toKernel(t,m.xz_m);
  const src=t.status==='built'&&t.source?TILE_SOURCES[t.source]:undefined,props=t.props.map(p=>propObstacle(t,p));
  const lo=toKernel(t,[0,0]),hi=toKernel(t,t.extent_m);
  tiles[t.id]={id:t.id,built:!!src,source:t.source,camera:{...t.camera},markers,terrain:src?src.terrain:null,bridge:src?src.bridge??null:null,
   obstacles:src?[...src.obstacles,...props]:props,bounds:src?{minX:lo.x,maxX:hi.x,minY:lo.y,maxY:hi.y}:null,
   marginCuts:(t.walk?.cuts??[]).map(c=>({...toKernel(t,c.xz_m),radius:c.radius_m*100})),dressing:compileDressing(t)};}
 const corridors:Record<string,Corridor>={},regions:Record<string,RegionDef>={};
 for(const r of def.regions){regions[r.id]=r;const t=tiles[r.tile],source=def.tiles.find(tile=>tile.id===r.tile);if(!t||!source)continue;
  corridors[r.id]={region:r.id,tile:r.tile,points:r.via.map(id=>t.markers[id]).filter(Boolean),halfWidth:bodyCm(r.halfWidth_m),
   clearings:r.clearings.filter(c=>t.markers[c.marker]).map(c=>({...t.markers[c.marker],halfWidth:c.halfWidth_m*100})),
   ...(r.sidePaths_m?{sidePaths:r.sidePaths_m.map(path=>path.map(p=>toKernel(source,p)))}:{}),...compileMargin(source,r.id)};}
 const packs:CompiledChapter['packs']={},events:CompiledChapter['events']={};
 for(const p of def.packs){const r=regions[p.region],t=r&&tiles[r.tile],c=t?.markers[p.center];if(!c)continue;
  packs[p.id]={id:p.id,region:p.region,center:c,activation:p.activation_m*100,after:[...p.after],mobLevel:p.mobLevel,
   members:p.members.map(m=>({kind:m.kind,contact:{x:c.x+m.contact_m[0]*100,y:c.y+m.contact_m[1]*100},approach:{x:c.x+m.approach_m[0]*100,y:c.y+m.approach_m[1]*100}}))};}
 for(const e of def.events){const r=regions[e.region],t=r&&tiles[r.tile],at=t?.markers[e.marker];if(!at)continue;
  events[e.id]={id:e.id,region:e.region,at,radius:e.radius_m*100,kind:e.kind,clock:e.clock??'inside',seconds:e.seconds,after:[...e.after],bonusFlaskPoints:e.bonusFlaskPoints};}
 const forks:CompiledChapter['forks']={};
 for(const f of def.forks){const r=regions[f.entry],at=r&&tiles[r.tile]?.markers[f.at];if(!at)continue;
  forks[f.id]={id:f.id,entry:f.entry,marker:f.at,at,radius:f.radius_m*100,choices:[...f.choices] as [RegionId,RegionId,RegionId],merge:f.merge,base:{...f.base}};}
 // Region exits with their trigger point and radius in cm (an exit whose marker is missing is left out; validation reports it).
 const exits:Record<RegionId,CompiledExit>={};
 for(const r of def.regions){const e=r.exit;
  if('marker' in e){const at=tiles[r.tile]?.markers[e.marker];if(at)exits[r.id]={kind:e.kind,to:e.to,marker:e.marker,at,radius:e.radius_m*100};}
  else exits[r.id]={...e};}
 return deepFreeze({def,laneY:CHAPTER_LANE_Y,heroRadius:def.heroRadius_m*100,
  // mob radii rounded to 1e-6 cm (0.145 m x 100 = 14.499999999999998 in floating point)
  mobRadius:{small:bodyCm(def.mobRadius_m.small),large:bodyCm(def.mobRadius_m.large),elite:bodyCm(def.mobRadius_m.elite)},tiles,corridors,packs,events,regions,forks,exits});
}

// Willowford plan.py's footing on the village streets: valley floor, peripheral hills and arched bridge deck.
function willowfordFooting(r:number,u:number){
 const smooth=(a:number,b:number,v:number)=>{const t=clamp((v-a)/(b-a),0,1);return t*t*(3-2*t);};
 const stream=-23.5+.47*Math.sin(r*.32)+.11*r+1.65*Math.sin(r*.115);
 const valley=-1.65*(1-smooth(1.75,4.24,Math.abs(u-stream)));
 const edge=Math.max(smooth(21,37,Math.abs(r)),smooth(40,55,u),smooth(35,48,-u));
 const ground=valley+edge*(1.4+.88*Math.sin(.16*r+.11*u)+.65*Math.cos(.19*u-.08*r));
 if(Math.abs(r)>2.22||Math.abs(u+23.5)>4.46)return ground;
 const bridge=(u+23.5)/4.45;// squared as a product, not **: the Unity bundles allow only correctly rounded operations (kernel-math.ts)
 return Math.max(ground,.065+.12*Math.max(0,1-bridge*bridge));
}
export function tileGround(t:CompiledTile,x:number,y:number){
 if(t.source==='willowford-v1')return 100*willowfordFooting((CHAPTER_LANE_Y-y)/100,x/100);
 return t.terrain?terrainGround(t.terrain,t.bridge,CHAPTER_LANE_Y,x,y):0;
}

// Expected successors of a region from its exit (the edges must say the same).
function exitTargets(def:ChapterDef,r:RegionDef):RegionId[]|null{
 const e=r.exit;if(e.kind==='fork'){const f=def.forks.find(x=>x.id===e.fork);return f?[...f.choices]:null;}
 if(e.kind==='terminal')return [];return [e.to];}

// The six checks of TECH_PLAN 2-4. errors = the data must not be used; warnings = report, do not move anything.
export function validateChapter(def:ChapterDef):ValidationResult{
 const errors:string[]=[],warnings:string[]=[],err=(m:string)=>errors.push(m);
 const c=compileChapter(def),byId=new Map<string,RegionDef>();
 // 6. ids unique (regions are the settlement key)
 for(const r of def.regions){if(byId.has(r.id))err(`6: region id ${r.id} is not unique`);byId.set(r.id,r);}
 const unique=(list:string[],what:string)=>{const s=new Set<string>();for(const id of list){if(s.has(id))err(`6: ${what} id ${id} is not unique`);s.add(id);}};
 unique(def.packs.map(p=>p.id),'pack');unique(def.events.map(e=>e.id),'event');unique(def.forks.map(f=>f.id),'fork');unique(def.tiles.map(t=>t.id),'tile');
 for(const t of def.tiles)unique(t.markers.map(m=>`${t.id}:${m.id}`),'marker');
 // 1. graph: edges = exits, DAG, every path entry -> boss -> hub, path count = product of fork choices
 const succ=new Map<string,string[]>();for(const r of def.regions)succ.set(r.id,[]);
 for(const e of def.edges){if(!byId.has(e.from)||!byId.has(e.to)){err(`1: edge ${e.from}->${e.to} names a missing region`);continue;}succ.get(e.from)!.push(e.to);}
 for(const r of def.regions){const want=exitTargets(def,r),got=succ.get(r.id)!;if(!want){err(`1: region ${r.id} exit names a missing fork`);continue;}
  if(want.length!==got.length||want.some(x=>!got.includes(x)))err(`1: region ${r.id} edges [${got}] do not match its exit [${want}]`);}
 const indeg=new Map<string,number>();for(const r of def.regions)indeg.set(r.id,0);for(const [,list] of succ)for(const t of list)indeg.set(t,(indeg.get(t)??0)+1);
 const queue=def.regions.filter(r=>indeg.get(r.id)===0).map(r=>r.id),order:string[]=[];
 while(queue.length){const id=queue.shift()!;order.push(id);for(const t of succ.get(id)??[]){indeg.set(t,indeg.get(t)!-1);if(indeg.get(t)===0)queue.push(t);}}
 if(order.length!==def.regions.length)err(`1: the region graph has a cycle (backward link) through ${def.regions.filter(r=>!order.includes(r.id)).map(r=>r.id).join(', ')}`);
 const paths:RegionId[][]=[];
 const walk=(id:string,path:string[])=>{if(path.includes(id)||paths.length>1000)return;const next=[...path,id],s=succ.get(id)??[];if(!s.length){paths.push(next);return;}for(const t of s)walk(t,next);};
 if(byId.has(def.entry))walk(def.entry,[]);else err(`1: entry ${def.entry} is missing`);
 for(const p of paths){const b=p.indexOf(def.boss);if(p.at(-1)!==def.hub||b<0||b!==p.length-2)err(`1: path ${p.join('>')} does not end entry -> boss -> hub`);}
 const reach=new Set(paths.flat());for(const r of def.regions)if(!reach.has(r.id))err(`1: region ${r.id} is not on any path from the entry`);
 const expected=def.forks.reduce((n,f)=>n*f.choices.length,1);if(errors.length===0&&paths.length!==expected)err(`1: ${paths.length} paths, expected ${expected}`);
 // 2. forks: three choices, distinct icons, one merge for all; branch rules 1..3
 const rules=def.branchRules;if(rules.length!==3||new Set(rules.map(r=>r.icon)).size!==3||[1,2,3].some(n=>!rules.some(r=>r.choice===n)))err('2: branch rules must be choices 1, 2, 3 with three different icons');
 for(const f of def.forks){if(f.choices.length!==3||new Set(f.choices).size!==3)err(`2: fork ${f.id} needs three different choices`);
  const entry=byId.get(f.entry);if(!entry||entry.exit.kind!=='fork'||entry.exit.fork!==f.id)err(`2: fork ${f.id} entry ${f.entry} does not end in it`);
  if(entry&&entry.via.at(-1)!==f.at)err(`2: fork ${f.id} point ${f.at} is not the end of ${f.entry}`);
  f.choices.forEach((id,i)=>{const r=byId.get(id);if(!r){err(`2: fork ${f.id} choice ${id} is missing`);return;}
   if(r.role!=='branch'||r.choice!==i+1)err(`2: fork ${f.id} choice ${i+1} region ${id} has choice ${r.choice} / role ${r.role}`);
   if(!('fromBranch' in r.reward)||r.reward.fromBranch!==f.id)err(`2: branch ${id} reward must come from fork ${f.id}`);
   if(r.exit.kind!=='region'||r.exit.to!==f.merge)err(`2: branch ${id} does not go to the merge ${f.merge}`);
   if(r.via[0]!==f.at)err(`2: branch ${id} does not start at the fork point ${f.at}`);
   const rule=rules.find(b=>b.choice===i+1);if(rule&&r.mobLevel!==f.base.mobLevel+rule.mobLevelDelta)err(`2: branch ${id} mob level ${r.mobLevel} != ${f.base.mobLevel}+${rule.mobLevelDelta}`);});}
 // 3. paths inside the tile, joined end to start, clear of obstacles (centerline to obstacle edge >= halfWidth - hero radius)
 const hero=c.heroRadius;
 for(const r of def.regions){const tile=def.tiles.find(t=>t.id===r.tile),ct=c.tiles[r.tile];if(!tile||!ct){err(`3: region ${r.id} tile ${r.tile} is missing`);continue;}
  for(const id of r.via){const m=tile.markers.find(x=>x.id===id);if(!m){err(`3: region ${r.id} waypoint ${id} is not a marker of tile ${r.tile}`);continue;}
   if(m.xz_m[0]<0||m.xz_m[1]<0||m.xz_m[0]>tile.extent_m[0]||m.xz_m[1]>tile.extent_m[1])err(`3: region ${r.id} waypoint ${id} (${m.xz_m}) is outside tile ${r.tile}`);}
  if((r.exit.kind==='region'||r.exit.kind==='boss')&&r.via.at(-1)!==r.exit.marker)err(`3: region ${r.id} does not end at its exit ${r.exit.marker}`);
  if(r.exit.kind==='region'){const next=byId.get(r.exit.to);if(next&&next.via[0]!==r.exit.marker)err(`3: region ${next.id} does not start where ${r.id} ends (${r.exit.marker})`);}
  if((r.exit.kind==='region'||r.exit.kind==='tile'||r.exit.kind==='boss')&&!tile.markers.some(m=>m.id===(r.exit as any).marker))err(`3: region ${r.id} exit marker ${r.exit.marker} is not a marker of tile ${r.tile}`);
  if(!ct.built)continue;const cor=c.corridors[r.id];
  // trigger points (exit, fork point, event mark) must be standable: inside the region's own corridor with the hero body
  const points:Array<[string,Pt|undefined]>=[];const ex=c.exits[r.id];if(ex&&'at' in ex)points.push([`exit ${ex.marker}`,ex.at]);
  if(r.exit.kind==='fork'){const f=c.forks[r.exit.fork];points.push([`fork point ${f?.marker}`,f?.at]);}
  for(const e of def.events.filter(e=>e.region===r.id))points.push([`event ${e.id} mark ${e.marker}`,c.events[e.id]?.at]);
  for(const [what,q] of points){if(!q){err(`3: region ${r.id} ${what} is not a marker of tile ${r.tile}`);continue;}const e=corridorExcess(cor,q.x,q.y,hero);if(e>1e-9)err(`3: region ${r.id} ${what} is ${(e/100).toFixed(2)} m outside its corridor`);}
  let clear=Infinity,who='';for(let i=1;i<cor.points.length;i++)for(const o of ct.obstacles){const d=segmentDistance(o,cor.points[i-1],cor.points[i])-o.radius;if(d<clear){clear=d;who=`obstacle (${((o.x/100)-(tile.origin_m![0])).toFixed(1)}, ${(((o.y-CHAPTER_LANE_Y)/100)-tile.origin_m![1]).toFixed(1)})`;}}
  if(clear<cor.halfWidth-hero-1e-9)err(`3: region ${r.id} centerline passes ${(clear/100).toFixed(2)} m from ${who}; needs ${((cor.halfWidth-hero)/100).toFixed(2)} m`);
  // Ground warnings (TECH_PLAN 10-1: the A trench at X 32-34, Z 30-48). Reported, never moved here.
  for(const id of r.via){const m=tile.markers.find(x=>x.id===id),p=ct.markers[id];if(!m||!p)continue;const g=tileGround(ct,p.x,p.y)/100;
   if(g<-.3)warnings.push(`ground: ${r.id} waypoint ${id} (${m.xz_m}) is ${g.toFixed(2)} m (below the plain; trench?)`);}
  let low={g:Infinity,x:0,z:0};for(let i=1;i<cor.points.length;i++){const a=cor.points[i-1],b=cor.points[i],n=Math.max(1,Math.ceil(Math.hypot(b.x-a.x,b.y-a.y)/50));
   for(let k=0;k<=n;k++){const x=a.x+(b.x-a.x)*k/n,y=a.y+(b.y-a.y)*k/n,g=tileGround(ct,x,y)/100;if(g<low.g)low={g,x:x/100-tile.origin_m![0],z:(y-CHAPTER_LANE_Y)/100-tile.origin_m![1]};}}
  if(low.g<-.5)warnings.push(`ground: ${r.id} centerline dips to ${low.g.toFixed(2)} m at (${low.x.toFixed(1)}, ${low.z.toFixed(1)})`);}
 // 3b. a chapter prop never stands on a road (map collision plan 2: "길 위 소품은 치운다"): its circle stays out of every base band
 // (halfWidth and clearings) of its tile. Source trunks are check 3's (centerline clearance).
 for(const t of def.tiles){const ct=c.tiles[t.id];if(!ct?.built)continue;
  for(const p of t.props){const q=toKernel(t,p.xz_m),rad=p.radius_m*100;
   for(const r of def.regions.filter(r=>r.tile===t.id)){const e=corridorExcess(c.corridors[r.id],q.x,q.y,-rad);
    if(e<-1e-9)err(`3: prop ${p.id} (${p.xz_m}) is ${(-e/100).toFixed(2)} m into the road of ${r.id}`);}}}
 // 4. pack members inside their region's corridor or clearing and clear of obstacles
 for(const p of def.packs){const r=byId.get(p.region);if(!r){err(`4: pack ${p.id} region ${p.region} is missing`);continue;}
  if(!r.packs.includes(p.id))err(`4: region ${r.id} does not list pack ${p.id}`);
  const cp=c.packs[p.id],ct=c.tiles[r.tile];if(!cp){err(`4: pack ${p.id} centre ${p.center} is not a marker`);continue;}if(!ct?.built)continue;
  cp.members.forEach((m,i)=>{const rad=c.mobRadius[m.kind];for(const [what,q] of [['contact',m.contact],['approach',m.approach]] as const){
   const e=corridorExcess(c.corridors[r.id],q.x,q.y,rad);if(e>1e-9)err(`4: pack ${p.id} member ${i} ${what} point is ${(e/100).toFixed(2)} m outside ${r.id}`);
   const o=ct.obstacles.find(o=>Math.hypot(q.x-o.x,q.y-o.y)<o.radius+rad);if(o)err(`4: pack ${p.id} member ${i} ${what} point overlaps an obstacle`);}});}
 for(const r of def.regions)for(const id of r.packs)if(!def.packs.some(p=>p.id===id&&p.region===r.id))err(`4: region ${r.id} lists pack ${id} that is not its own`);
 // 5. activation order inside a region: known ids of the same region, no cycle, every requirement reachable
 for(const e of def.events)if(e.clock!==undefined&&e.clock!=='inside'&&e.clock!=='started')err(`5: event ${e.id} clock ${e.clock} is not 'inside' or 'started'`);
 for(const r of def.regions){const items=[...def.packs.filter(p=>p.region===r.id),...def.events.filter(e=>e.region===r.id)];
  if(r.event&&!def.events.some(e=>e.id===r.event&&e.region===r.id))err(`5: region ${r.id} event ${r.event} is missing`);
  for(const it of items)for(const a of it.after)if(!items.some(x=>x.id===a))err(`5: ${it.id} waits for ${a}, which is not in region ${r.id}`);
  const done=new Set<string>();let moved=true;while(moved){moved=false;for(const it of items)if(!done.has(it.id)&&it.after.every(a=>done.has(a))){done.add(it.id);moved=true;}}
  for(const it of items)if(!done.has(it.id))err(`5: ${it.id} in region ${r.id} can never activate (cycle or missing step)`);}
 return {errors,warnings,paths};
}

// The chapter the kernel runs. Compiled once per bundle and frozen.
export const CHAPTER1_DEF=chapter1Json as unknown as ChapterDef;
let chapter1:CompiledChapter|null=null;
export function chapterOne(){return chapter1??=compileChapter(CHAPTER1_DEF);}
