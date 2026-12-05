// Chapter design -> kernel chapter data (TECH_PLAN_KO.md 2-1, maintenance/chapter1-design-20261129).
// Reads the design files (data.json, level_A_v2/coordinates.json, level_A_v2/packs.json) and writes
// src/lib/chapter/data/chapter1.json. Display-only fields (descriptions, time budgets, graphs) are dropped.
// Coordinates stay tile-local metres (X east, Z north); the kernel converts them to cm in chapter-data.ts.
// Usage: node scripts/rpg/import-chapter-design.mjs [designDir] [--check]
//   designDir defaults to ../../maintenance/chapter1-design-20261129 (from the repo root).
//   --check: fail when the written file would change (the JSON in the repo is stale).
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';

const repo=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../..');
const args=process.argv.slice(2),check=args.includes('--check');
const designDir=path.resolve(repo,args.find(a=>!a.startsWith('--'))??'../../maintenance/chapter1-design-20261129');
const read=f=>JSON.parse(fs.readFileSync(path.join(designDir,f),'utf8'));
const design=read('data.json'),coords=read('level_A_v2/coordinates.json'),packsA=read('level_A_v2/packs.json');
// A prop survey (tech-director 2026-11-30): CSV rows by `no` (csv-N) and the fence pieces in order (fence-N, 1-based).
const SURVEY='../chapter1-map-collision-20261130/';
const surveyRows=read(SURVEY+'props_near_roads_A.json'),surveyFences=read(SURVEY+'fences_A.json');
const fail=m=>{throw new Error('import-chapter-design: '+m);};
const near=(a,b)=>Math.abs(a-b)<=1e-9*Math.max(1,Math.abs(a),Math.abs(b));

// ---- tiles and markers ----
// B uses the design's three paths. C projects the designed segment lengths onto a straight meadow.
const markerList=obj=>Object.entries(obj).map(([id,xz])=>({id,xz_m:[xz[0],xz[1]]}));
const aOrigin=coords.terrain.child_prefab_local_xyz_m;

// ---- A props: collision, walk margin and display edits (data.json tile_props.A, map collision plan 2, 2026-11-30) ----
// Kernel props are circles. A fence segment a->b becomes a chain of circles from a to b (both ends) no farther apart than
// segment_collision.max_circle_spacing_m. Props lower than MIN_BLOCK_HEIGHT_M are ground decor and never block.
const MIN_BLOCK_HEIGHT_M=.4;
const tileProps=design.tile_props?.A??fail('data.json tile_props.A');
const round4=v=>Math.round(v*1e4)/1e4;
function propCircles(o){
 if(o.height_m<MIN_BLOCK_HEIGHT_M)return [];const base={kind:o.kind,height_m:o.height_m};
 if(o.shape==='circle')return [{id:o.id,...base,xz_m:[o.x,o.z],radius_m:o.r}];
 if(o.shape!=='segment')fail('obstacle '+o.id+' shape '+o.shape);
 const seg=tileProps.segment_collision;if(seg.model!=='closed_capsule'||!seg.include_both_ends)fail('segment_collision model');
 const len=Math.hypot(o.b[0]-o.a[0],o.b[1]-o.a[1]),n=Math.max(1,Math.ceil(len/seg.max_circle_spacing_m-1e-9)),out=[];
 for(let k=0;k<=n;k++)out.push({id:o.id+'#'+k,...base,xz_m:[round4(o.a[0]+(o.b[0]-o.a[0])*k/n),round4(o.a[1]+(o.b[1]-o.a[1])*k/n)],radius_m:o.r});
 return out;
}
// Visible walk boundary (data.json tile_props.A.boundary, level_A_v2/BOUNDARY_A_KO.md, 2026-11-30): every entry is one more placement of a
// plain source prop (display, Unity); kernel=true entries also block with one circle of radius r at the pivot (body and projectiles).
const BOUNDARY_SOURCES=new Set(['PT_Generic_Shrub_01_green','PT_Generic_Shrub_01_dead','PT_Ore_Rock_01','PT_Ore_Rock_01_split','PT_Menhir_Rock_02',
 'PT_Fruit_Tree_01_logs','PT_Fruit_Tree_01_dead','PT_Pine_Tree_03_stump','PT_Pine_Tree_03_green','PT_River_Rock_Pile_02']);
// Boundary fill (2026-11-30, BRIEF_COMBO6_BOUNDARY_KO.md 2부, user: "grass that stops you like a wall: block it with props so the boundary
// is certain"): level_A_v2/boundary_fill_A.json, made by maintenance/phone-feedback-20261130/work-combo6-boundary/fill.py where the walk
// area's edge had no visible prop within 0.45 m. Same schema as data.json boundary (ids bf-NNN); appended after the design's entries.
const fill=read('level_A_v2/boundary_fill_A.json');
if(!Array.isArray(fill)||fill.some(f=>!/^bf-\d{3}$/.test(f.id)))fail('boundary_fill_A.json ids');
const boundary=[...(tileProps.boundary??fail('data.json tile_props.A.boundary')),...fill];
if(new Set(boundary.map(b=>b.id)).size!==boundary.length)fail('boundary ids repeat');
for(const b of boundary){if(!BOUNDARY_SOURCES.has(b.source))fail('boundary '+b.id+' source '+b.source);
 if(!(b.scale>0)||!(b.r>0)||typeof b.kernel!=='boolean')fail('boundary '+b.id+' scale / r / kernel');}
const aBoundaryProps=boundary.filter(b=>b.kernel).map(b=>({id:b.id,kind:'boundary',height_m:b.height_m,xz_m:[b.x,b.z],radius_m:b.r}));
const aProps=[...tileProps.obstacles.flatMap(propCircles),...aBoundaryProps];
// Walk band (walk_band): an open region is walkable to hw + its margin (clearings 2.75 + margin), never past the tile bounds.
// walk_margin_clip limits a region's extra margin to one side of an axis; fork_margin_cut sets the margin to 0 near the fork.
const cut=tileProps.fork_margin_cut,cutAt=coords.markers.find(m=>m.id===cut.fork)??fail('fork_margin_cut marker '+cut.fork);
if(cut.center_xz_m.join()!==cutAt.xz_m.join()||cut.walk_margin_inside_m!==0||cut.boundary!=='inclusive')fail('fork_margin_cut '+JSON.stringify(cut));
const aWalk={margin_m:{...tileProps.walk_margin_by_region},
 clip:tileProps.walk_margin_clip.map(c=>{if(c.affects!=='extra_margin_only')fail('walk_margin_clip affects '+c.affects);return {region:c.region,axis:c.axis,min_m:c.min_inclusive_m};}),
 cuts:[{marker:cut.fork,xz_m:[...cut.center_xz_m],radius_m:cut.radius_m}]};
// Display edits for Unity (hide / move / ground decor / gates): each names the scene prop by its source name and tile pivot.
const csvRow=id=>{const no=+/^csv-(\d+)$/.exec(id)?.[1];return surveyRows.find(r=>r.no===no)??fail('survey row '+id);};
const fenceEnd=(id,end)=>{const m=/^fence-(\d+)$/.exec(id);if(m)return (surveyFences.fences[+m[1]-1]??fail('fence '+id))[end];
 const o=tileProps.obstacles.find(x=>x.id===id);if(o?.shape==='segment')return o[end];const r=csvRow(id);return r[end==='a'?'fence_from':'fence_to'];};
const piece=id=>{const r=csvRow(id);return {id,kind:r.kind,name:r.name,xz_m:[r.x,r.z]};};
const aDressing={
 hide:tileProps.hide.map(piece),
 move:tileProps.move.map(m=>({...piece(m.id),to_xz_m:[...m.to],yaw_deg:m.yaw_deg})),
 groundDecor:tileProps.hide_ground_decor.map(g=>({kind:g.kind,xz_m:[...g.position_xz_m],tolerance_m:tileProps.ground_decor_match_tolerance_m})),
 gates:tileProps.gates.map(g=>({at:g.at,a_xz_m:[...g.a],b_xz_m:[...g.b],posts:g.post_sources.map(p=>({source:p.id,end:p.end,xz_m:[...fenceEnd(p.id,p.end)]}))})),
 boundary:boundary.map(b=>({id:b.id,source:b.source,xz_m:[b.x,b.z],yaw_deg:b.yaw_deg,scale:b.scale})),
};
for(const g of aDressing.gates)for(const [i,p] of g.posts.entries()){const want=i===0?g.a_xz_m:g.b_xz_m;
 if(Math.hypot(p.xz_m[0]-want[0],p.xz_m[1]-want[1])>.011)fail('gate '+g.at+' post '+p.source+'.'+p.end+' '+p.xz_m+' vs '+want);}
const cPaths=design.drafts.C_paths,cDraft=design.drafts.C_waypoints_xz_m;
const cMarkers={};let along=4;
const cRoute=[...cPaths.terrace,...cPaths.boss.slice(1)];
for(const [i,id] of cRoute.entries()){
 if(i){const from=cDraft[cRoute[i-1]],to=cDraft[id];along+=Math.hypot(to[0]-from[0],to[1]-from[1]);}
 cMarkers[id]=[round4(along),20];
}
cMarkers.B=[round4(cMarkers.H[0]+Math.hypot(cDraft.B[0]-cDraft.H[0],cDraft.B[1]-cDraft.H[1])),20];

// Routes walked in the Willowford editor's check_village.py, in its camera-plane metres (right, up).
// Map each pair once into metres local to a tile whose Unity X/Z origin is (-45,-37).
const south=[[0,-32],[0,-26.7],[0,-20.4],[.1,-16.7],[-.44,-13.45],[-1.43,-8.1],[-1.13,-4.25]];
const right=[[1.23,-2.21],[1.48,.12],[1.38,2.66],[.89,4.77]];
const north=[[.91,6.07],[1.47,8.42],[2.93,11.4],[3.20,15.09],[2.80,18.43],[2.16,22.87],[1.29,25],[-.48,27.49],[-1.11,30.42],[-.94,33.5],[-.31,37.5]];
const villageXZ=([r,u])=>[round4(u+45),round4(37-r)];
const villageMain=[...south,...right,...north].map(villageXZ);
const villageSides=[
 [south.at(-1),[-2.73,-2.1],[-2.76,-.24],[-2.75,1.30],[-1.29,3.10],right.at(-1)],
 [[0,-16],[-3.9,-15.46],[-6.1,-16.7],[-8.83,-17.50],[-10.6,-17.8]],
 [south.at(-1),[-5.10,-4.19],[-8.15,-5.69],[-10.4,-7.2]],
 [[.1,-13.45],[3.05,-11.75],[6.83,-10.37],[9.3,-9.3]],
 [[-2.73,-2.1],[-4.29,-1.20],[-6.01,-.63],[-7.6,-.9]],
 [[3.20,15.09],[4.75,12.88],[6.90,10.9]]
].map(path=>path.map(villageXZ));
const tiles=[
 {id:'A',status:'built',source:'nature-central-v1',origin_m:[aOrigin[0],aOrigin[2]],extent_m:[...coords.terrain.extent_xz_m],
  camera:{mode:'QuarterView',fixed:true},markers:coords.markers.map(m=>({id:m.id,xz_m:[...m.xz_m]})),props:aProps,walk:aWalk,dressing:aDressing},
 {id:'B',status:'built',source:'chapter-meadow-v1',origin_m:[0,0],extent_m:[100,100],camera:{mode:'QuarterView',fixed:true},markers:markerList(design.drafts.B_waypoints_xz_m),props:[]},
 {id:'C',status:'built',source:'chapter-meadow-v1',origin_m:[0,0],extent_m:[128,40],camera:{mode:'QuarterView',fixed:true},markers:markerList(cMarkers),props:[]},
 {id:'hub',status:'built',source:'willowford-v1',origin_m:[-45,-37],extent_m:[97,74],camera:{mode:'QuarterView',fixed:true},
  markers:villageMain.map((xz_m,i)=>({id:'street-'+i,xz_m})),props:[]},
];
const tileOf=layout=>layout==='hub'?'hub':layout;

// ---- region paths (via) ----
const via={};
for(const s of coords.segments)via[s.region]=[...s.via];
for(const [k,v] of Object.entries(design.drafts.B_paths))via[k]=[...v];
for(const [k,v] of Object.entries(design.drafts.C_paths))via[k]=[...v];
via.hub=tiles.find(t=>t.id==='hub').markers.map(m=>m.id);

// ---- forks, branch rules ----
const radius=coords.trigger_rules;
// Region exits come from the design (data.json regions[].exit, 2026-11-30): kind, marker, position and radius for all 13.
const exitDef=id=>design.regions.find(r=>r.id===id)?.exit??fail('no exit for '+id);
const forks=design.forks.map(f=>{const e=exitDef(f.entry);if(e.kind!=='fork_choice'||e.fork_id!==f.id)fail('fork '+f.id+' entry exit');
 const next=e.next.map(n=>n.region_id);if(next.join()!==f.choices.join()||e.next.some((n,i)=>n.choice!==i+1))fail('fork '+f.id+' choices vs exit next');
 return {id:f.id,entry:f.entry,at:e.marker_id,radius_m:e.radius_m,choices:[...f.choices],merge:f.merge,base:{mobLevel:f.base_mob_level,xp:f.base_xp,gold:f.base_gold}};});
const branchRules=design.branch_rules.map(r=>({choice:r.choice,icon:r.icon,mobLevelDelta:r.mob_level_delta,
 xpMult:r.xp_mult,goldMult:r.gold_mult,itemMult:r.item_mult,rareMult:r.rare_mult,alignmentSlot:null}));
const base=design.base_drop;

// ---- packs and events ----
// Event clock (data.json event_clock, 2026-11-30): 'latch_on_first_entry' = 'started' (runs from the first eligible entry to the end,
// outside the circle too, re-entry continues, pause stops it); 'inside' = only while the hero stands in the circle.
const CLOCK={latch_on_first_entry:'started',inside:'inside'};
const clockDef=design.event_clock,clockEvent=clockDef.events.find(e=>e.region_id===coords.event.region&&e.marker_id===coords.event.marker)??fail('event_clock of '+coords.event.marker);
const event={id:'a2-brace',region:coords.event.region,marker:coords.event.marker,radius_m:clockDef.trigger_radius_m,kind:'hold',clock:CLOCK[clockDef.mode]??fail('event clock mode '+clockDef.mode),
 seconds:clockEvent.duration_s,after:[],bonusFlaskPoints:design.flask_rules.event2_bonus_points};
if(clockEvent.duration_s!==coords.event.duration_s)fail('event duration data.json vs coordinates.json');
const packs=packsA.packs.map(p=>({id:p.id,region:p.region,center:p.id,activation_m:p.activation_radius_m,after:[],mobLevel:p.mob_level,
 members:p.members.map(m=>({kind:m.kind,contact_m:[...m.contact_offset_xz_m],approach_m:[...m.approach_offset_xz_m]}))}));
for(const p of packsA.packs){const counts={small:0,large:0,elite:0};for(const m of p.members)counts[m.kind]++;
 if(counts.small!==p.small||counts.large!==p.large_normal||counts.elite!==p.elite||p.members.length!==p.total)fail('pack '+p.id+' member counts');
 if(!coords.markers.some(m=>m.id===p.id&&m.xz_m[0]===p.center_xz_m[0]&&m.xz_m[1]===p.center_xz_m[1]))fail('pack '+p.id+' centre is not its marker');}
const bridgeClock=clockDef.events.find(e=>e.region_id==='b2')??fail('b2 event');
const bridgeEvent={id:'b2-bridge',region:'b2',marker:'EV',radius_m:clockDef.trigger_radius_m,kind:'hold',clock:CLOCK[clockDef.mode],
 seconds:bridgeClock.duration_s,after:[],bonusFlaskPoints:design.flask_rules.event2_bonus_points};
const events=[event,bridgeEvent];
// Use the design card's pack size and its centre on each selected route. The second joinB pack follows the first.
const centres={hollow:['P0'],b1:['Q2'],b2:['Q3','Q4'],b3:['Q5'],joinB:['X','OUT'],terrace:['P6','P7','P9'],boss:['B']};
for(const [id,markers] of Object.entries(centres)){
 const r=design.regions.find(r=>r.id===id);
 if(markers.length!==r.packs.length)fail('pack coordinates for '+id);
 markers.forEach((center,i)=>{
  const count=r.packs[i],isBoss=id==='boss';
  const members=Array.from({length:count},(_,j)=>{
   const angle=2*Math.PI*j/count,ring=j%2===0?1.1:1.8;
   const pos=isBoss?[0,0]:[round4(Math.cos(angle)*ring),round4(Math.sin(angle)*ring)];
   const last=j===count-1,elite=last&&i===markers.length-1&&r.end_elite;
   return {kind:isBoss||elite?'elite':last&&r.choice===3?'large':'small',contact_m:pos,approach_m:[...pos]};
  });
  packs.push({id:id+'-'+center,region:id,center,activation_m:isBoss?7.2:5.5,after:[],mobLevel:r.mob_level,members});
 });
}
// after: the previous pack or event along the region's path ("직전 무리·사건을 정리한 진행선 위", packs.json activation).
for(const [region,list] of Object.entries(via)){let prev=null;
 for(const marker of list){const pack=packs.find(p=>p.region===region&&p.center===marker),ev=events.find(e=>e.region===region&&e.marker===marker);
  const item=pack??ev;if(!item)continue;item.after=prev?[prev]:[];prev=item.id;}}
if(event.after.join()!==clockEvent.required_completed_pack)fail('event '+event.id+' after '+event.after+' vs '+clockEvent.required_completed_pack);

// ---- regions ----
const ROLE={ridge:'common',hollow:'common',terrace:'common',joinA:'merge',joinB:'merge',boss:'boss',hub:'hub'};
// The exit marker must be the tile's marker at the exit position. A forward exit is 'region' on the same tile, 'boss' into the boss
// region, 'hub' into the hub and 'tile' to another tile.
const tileMarker=(tile,id)=>tiles.find(t=>t.id===tile)?.markers.find(m=>m.id===id);
const exitOf=r=>{
 const e=r.exit,tile=tileOf(r.layout);
 if(e.kind==='terminal'){if(e.next.length||e.radius_m!==0)fail('terminal exit of '+r.id);return {kind:'terminal'};}
 const m=tileMarker(tile,e.marker_id);if(!m)fail('exit marker '+e.marker_id+' of '+r.id+' is not a marker of tile '+tile);
 const reference=tile==='C'?cDraft[e.marker_id]:m.xz_m;
 if(reference[0]!==e.position_xz_m[0]||reference[1]!==e.position_xz_m[1])fail('exit '+r.id+' position '+e.position_xz_m+' vs marker '+reference);
 if(e.kind==='fork_choice'){const fork=forks.find(f=>f.entry===r.id);if(!fork||fork.id!==e.fork_id)fail('fork exit of '+r.id);return {kind:'fork',fork:fork.id};}
 if(e.kind!=='forward'||e.next.length!==1)fail('exit kind '+e.kind+' of '+r.id);
 const to=e.next[0].region_id,target=design.regions.find(x=>x.id===to)??fail('exit target '+to);
 if(to===design.chapter.terminal)return {kind:'hub',to,marker:e.marker_id,radius_m:e.radius_m};
 const kind=to===design.chapter.boss?'boss':tileOf(target.layout)===tile?'region':'tile';
 return {kind,to,marker:e.marker_id,radius_m:e.radius_m};
};
const width=coords.width;
// Health tuning for the bundled practice loadout at the design's regional combat budgets.
// A large member has twice the regional health, the end elite four times. The boss uses its single health pool.
const mobHP={ridge:500,a1:450,a2:390,a3:1120,joinA:165,hollow:910,b1:735,b2:480,b3:1080,joinB:165,terrace:250,boss:5700};
const regions=design.regions.map(r=>{
 const role=ROLE[r.id]??(r.choice?'branch':fail('role of '+r.id)),fork=forks.find(f=>f.choices.includes(r.id));
 const regionPacks=packs.filter(p=>p.region===r.id).map(p=>p.id),ev=events.find(e=>e.region===r.id)?.id??null;
 if(regionPacks.length!==r.packs_count)fail('region '+r.id+' pack count');
 let reward;
 if(fork){const rule=design.branch_rules.find(b=>b.choice===r.choice),f=design.forks.find(x=>x.id===fork.id);
  // The design's precomputed card must be the rule applied to the fork base (TECH_PLAN 4): the kernel computes it, not the JSON.
  const want={xp:f.base_xp*rule.xp_mult,gold:f.base_gold*rule.gold_mult,rolls:base.rolls_per_branch,item_p:base.item_p*rule.item_mult,rare_given_item_p:base.rare_given_item_p*rule.rare_mult};
  for(const k of Object.keys(want))if(!near(want[k],r.reward[k]))fail('branch reward '+r.id+'.'+k+' '+r.reward[k]+' vs rule '+want[k]);
  if(f.base_mob_level+rule.mob_level_delta!==r.mob_level)fail('branch mob level '+r.id);
  reward={fromBranch:fork.id};}
 else reward={xp:r.reward.xp,gold:r.reward.gold,rolls:r.reward.rolls,itemP:r.reward.item_p,rareP:r.reward.rare_given_item_p};
 return {id:r.id,name:r.id==='hub'?'별가림쉼터':r.name,tile:tileOf(r.layout),role,shape:r.shape,mobLevel:r.mob_level,
  ...(r.id in mobHP?{baseMobHP:mobHP[r.id]}:{}),choice:r.choice??null,via:via[r.id]??fail('via of '+r.id),
  // walk_band.road_half_width_source: a region's own hw (data.json regions[].hw) overrides the coordinates width.
 halfWidth_m:role==='hub'?.85:r.hw??(role==='branch'?width.branch_m:width.common_m)/2,
 ...(role==='hub'?{sidePaths_m:villageSides}:{}),
  clearings:regionPacks.map(id=>({marker:packs.find(p=>p.id===id).center,halfWidth_m:role==='boss'?7:width.clearing_m/2})),
  packs:regionPacks,event:ev,exit:exitOf(r),reward,alignmentSlot:null};
});

const chapter={
 id:design.chapter.id,revision:2,name:design.chapter.name,number:design.chapter.number,
 entry:design.chapter.entry,boss:design.chapter.boss,hub:design.chapter.terminal,
 source:{design:'maintenance/chapter1-design-20261129',files:['data.json','level_A_v2/coordinates.json','level_A_v2/packs.json','level_A_v2/boundary_fill_A.json',
  SURVEY+'props_near_roads_A.json',SURVEY+'fences_A.json'],schema:design.schema_version},
 units:{space:'tile-local XZ m (X east, Z north)',time:'s'},
 heroRadius_m:.2,
 // Mob ground-plane collision radii (data.json mob_body_sizes, 2026-11-30): small 0.29 m, large / elite 0.43 m diameter.
 mobRadius_m:{small:design.mob_body_sizes.small.radius_m,large:design.mob_body_sizes.large.radius_m,elite:design.mob_body_sizes.elite.radius_m},
 tiles,regions,
 edges:design.connections.map(c=>({from:c.source,to:c.target})),
 forks,branchRules,packs,events,
 rewards:{rollsPerBranch:base.rolls_per_branch,itemP:base.item_p,rareGivenItemP:base.rare_given_item_p},
};

// Compact JSON: short number arrays stay on one line, so a coordinate change is a one-line diff.
function format(v,indent=''){
 if(Array.isArray(v)){if(v.every(x=>typeof x==='number'||typeof x==='string'||x===null)&&JSON.stringify(v).length<100)return JSON.stringify(v);
  if(!v.length)return '[]';const inner=indent+'  ';return '[\n'+v.map(x=>inner+format(x,inner)).join(',\n')+'\n'+indent+']';}
 if(v&&typeof v==='object'){const keys=Object.keys(v);if(!keys.length)return '{}';const one=JSON.stringify(v);
  if(one.length<100&&!keys.some(k=>Array.isArray(v[k])&&v[k].some(x=>x&&typeof x==='object')))return one.replace(/":/g,'":').replace(/,"/g,',"');
  const inner=indent+'  ';return '{\n'+keys.map(k=>inner+JSON.stringify(k)+': '+format(v[k],inner)).join(',\n')+'\n'+indent+'}';}
 return JSON.stringify(v);
}
const out=format(chapter)+'\n',file=path.join(repo,'src/lib/chapter/data/chapter1.json');
for(const target of [file,path.join(repo,'unity/IslandGame/Assets/Island/Chapter/Data/chapter1.json')]){
 if(check){if(!fs.existsSync(target)||fs.readFileSync(target,'utf8')!==out)throw new Error('Stale '+target+': run node scripts/rpg/import-chapter-design.mjs');}
 else{fs.mkdirSync(path.dirname(target),{recursive:true});fs.writeFileSync(target,out);}
}
console.log(JSON.stringify({file:path.relative(repo,file),bytes:Buffer.byteLength(out),regions:regions.length,packs:packs.length,checked:check}));
