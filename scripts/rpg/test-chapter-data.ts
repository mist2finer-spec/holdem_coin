// Chapter data (TECH_PLAN_KO.md 2, step 1a): the JSON written by scripts/rpg/import-chapter-design.mjs, its kernel conversion
// and validateChapter's six checks, plus deliberately broken copies that must be refused.
import test from 'node:test';import assert from 'node:assert/strict';
import {CHAPTER1_DEF,CHAPTER_LANE_Y,compileChapter,validateChapter,chapterOne,tileGround} from '../../src/lib/chapter/chapter-data';
import type {ChapterDef} from '../../src/lib/chapter/chapter-types';
import {corridorExcess,RegionWalk} from '../../src/lib/chapter/region-walk';
import natureMap from '../../src/lib/generated/unity-nature-map.json';

const copy=():ChapterDef=>JSON.parse(JSON.stringify(CHAPTER1_DEF));
const A=()=>CHAPTER1_DEF.tiles.find(t=>t.id==='A')!;

test('chapter 1 contains four playable tiles, both branch events and the single boss pack',()=>{
 const d=CHAPTER1_DEF;assert.equal(d.id,'windward_field');assert.equal(d.regions.length,13);assert.equal(d.edges.length,16);
 assert.deepEqual(d.tiles.map(t=>[t.id,t.status]),[['A','built'],['B','built'],['C','built'],['hub','built']]);
 assert.deepEqual(d.regions.filter(r=>r.tile==='A').map(r=>r.id),['ridge','a1','a2','a3','joinA']);
 const aPacks=d.packs.filter(p=>d.regions.find(r=>r.id===p.region)!.tile==='A');
 assert.equal(d.packs.length,18);assert.deepEqual(aPacks.map(p=>p.id),['P1','P2','P4','P3','P3b','P5','P6']);
 assert.deepEqual(d.events.map(e=>[e.id,e.region,e.seconds]),[['a2-brace','a2',12],['b2-bridge','b2',14]]);
 assert.equal(d.packs.find(p=>p.region==='boss')!.members.length,1);
 assert.deepEqual(d.forks.find(f=>f.id==='A')!.choices,['a1','a2','a3']);
 // pack order inside a region follows its path: P1 -> P2, P3 -> event -> P3b (packs.json "직전 무리·사건을 정리한 진행선 위")
 assert.deepEqual(aPacks.map(p=>[p.id,p.after]),[['P1',[]],['P2',['P1']],['P4',[]],['P3',[]],['P3b',['a2-brace']],['P5',[]],['P6',[]]]);
 assert.deepEqual(d.packs.find(p=>p.id==='b2-Q4')!.after,['b2-bridge']);assert.deepEqual(d.events[1].after,['b2-Q3']);
 assert.deepEqual(d.events[0].after,['P3']);
 assert.equal(aPacks.reduce((n,p)=>n+p.members.length,0),9+10+8+10+9+9+12);
 // alignment slots exist and are empty
 assert(d.regions.every(r=>r.alignmentSlot===null)&&d.branchRules.every(b=>b.alignmentSlot===null));
 // a branch region's reward is computed from the fork (not copied numbers)
 assert.deepEqual(d.regions.filter(r=>'fromBranch' in r.reward).map(r=>r.id),['a1','a2','a3','b1','b2','b3']);
});

test('1a: metres -> kernel cm in one place (x = world X x 100, y = 5000 + world Z x 100), frozen',()=>{
 const c=chapterOne(),o=A().origin_m!;assert.deepEqual(o,[-10.07671,-42.186172]);
 assert.equal(o[0],natureMap.originX,'A origin = the central terrain origin (x)');assert(Math.abs(o[1]-natureMap.originZ)<1e-6,'A origin = the central terrain origin (z)');
 // F (62, 32): the east-bank layout of 2026-11-30 (DESIGN_KO.md)
 const fx=A().markers.find(m=>m.id==='F')!.xz_m;assert.deepEqual(fx,[62,32]);
 const F=c.tiles.A.markers.F;assert(Math.abs(F.x-(o[0]+fx[0])*100)<1e-9&&Math.abs(F.y-(CHAPTER_LANE_Y+(o[1]+fx[1])*100))<1e-9);
 assert.equal(c.corridors.ridge.halfWidth,190);assert.equal(c.corridors.a1.halfWidth,160);assert.equal(c.corridors.ridge.clearings[0].halfWidth,275);
 const p=c.packs.P4;assert(Math.abs(p.members[0].approach.x-(p.center.x+227))<1e-9);
 assert(Object.isFrozen(c)&&Object.isFrozen(c.packs.P1.members[0].approach)&&Object.isFrozen(c.tiles.A.terrain!.heights));
 assert(!Object.isFrozen(natureMap.heights),'the shared terrain JSON is copied, not frozen');
 // the source trunks plus the chapter props of A (map collision plan 2: 8 circles + 5 fence rails as circle chains)
 assert.equal(c.tiles.A.obstacles.length,natureMap.obstacles.length+A().props.length);assert.equal(c.tiles.B.built,true);
 // the kernel ground is the boss engine's grid: (0,0) of the tile is the grid's first sample
 assert.equal(tileGround(c.tiles.A,c.tiles.A.markers.S.x,c.tiles.A.markers.S.y),tileGround(c.tiles.A,(o[0]+39)*100,CHAPTER_LANE_Y+(o[1]+53)*100));
});

test('1a: validateChapter passes chapter 1 (6 checks), 9 paths entry -> boss -> hub; ground dips are warnings only',()=>{
 const v=validateChapter(copy());assert.deepEqual(v.errors,[]);assert.equal(v.paths.length,9);
 for(const p of v.paths){assert.equal(p[0],'ridge');assert.deepEqual(p.slice(-2),['boss','hub']);assert.equal(p.length,9);}
 assert.equal(new Set(v.paths.map(p=>p.join('>'))).size,9);
 // TECH_PLAN 10-1: the A trench (X 32-34, Z 30-48). The 2026-11-30 layout moved the paths to the east bank: no waypoint sits in it.
 assert.deepEqual(v.warnings,[],'the east-bank layout has no ground warning');
});

test('1a (TD 1c M1): the ground check still warns: P4 moved into the trench (33, 36) -> waypoint and centerline warnings, no error',()=>{
 // The chapter props are cleared: a1 moved across the orchard would pass the csv-16 rail (check 3, an error), not a ground dip.
 const d=copy();d.tiles.find(t=>t.id==='A')!.markers.find(m=>m.id==='P4')!.xz_m=[33,36];d.tiles.find(t=>t.id==='A')!.props=[];
 const v=validateChapter(d);assert.deepEqual(v.errors,[],'ground dips are warnings only');
 assert(v.warnings.some(w=>w.startsWith('ground: a1 waypoint P4')),'waypoint warning: '+JSON.stringify(v.warnings));
 assert(v.warnings.some(w=>w.includes('centerline dips')),'centerline dip warning: '+JSON.stringify(v.warnings));
 assert(v.warnings.every(w=>w.startsWith('ground:')));console.log(JSON.stringify({trenchWarnings:v.warnings}));
});

test('1a: every pack member and the path are inside the corridors and clear of obstacles (A)',()=>{
 const c=chapterOne();let worst=-Infinity;
 for(const p of Object.values(c.packs))for(const m of p.members)for(const q of [m.contact,m.approach])worst=Math.max(worst,corridorExcess(c.corridors[p.region],q.x,q.y,c.mobRadius[m.kind]));
 assert(worst<=0,'worst member excess '+worst);
 let clear=Infinity;for(const r of ['ridge','a1','a2','a3','joinA']){const pts=c.corridors[r].points;for(let i=1;i<pts.length;i++)for(const o of c.tiles.A.obstacles){const dx=pts[i].x-pts[i-1].x,dy=pts[i].y-pts[i-1].y,l=dx*dx+dy*dy,t=Math.max(0,Math.min(1,((o.x-pts[i-1].x)*dx+(o.y-pts[i-1].y)*dy)/l));clear=Math.min(clear,Math.hypot(o.x-pts[i-1].x-dx*t,o.y-pts[i-1].y-dy*t)-o.radius);}}
 assert(clear>=170,'centerline to obstacle edge '+clear);console.log(JSON.stringify({minCenterlineClearance_m:+(clear/100).toFixed(2)}));
});

test('1a: broken data is refused (reverse link, waypoint on an obstacle, member outside, missing step, two-way fork, duplicate id)',()=>{
 const has=(d:ChapterDef,re:RegExp)=>{const v=validateChapter(d);assert(v.errors.some(e=>re.test(e)),'expected '+re+' in '+JSON.stringify(v.errors));};
 // reverse link: joinA -> ridge (the merge back to the first fork)
 let d=copy();d.edges.push({from:'joinA',to:'ridge'});has(d,/^1: .*cycle/);has(d,/^1: region joinA edges/);
 // a waypoint moved onto an obstacle (the nearest obstacle centre to P1, in tile-local metres)
 d=copy();{const t=d.tiles.find(t=>t.id==='A')!,o=t.origin_m!,obs=natureMap.obstacles.map((x:any)=>[x.x/100-o[0],(x.y-CHAPTER_LANE_Y)/100-o[1]]).sort((a:any,b:any)=>Math.hypot(a[0]-18,a[1]-23)-Math.hypot(b[0]-18,b[1]-23))[0];
  t.markers.find(m=>m.id==='P1')!.xz_m=[obs[0],obs[1]];}has(d,/^3: region ridge centerline passes/);
 // a pack member pushed 5 m out of its corridor
 d=copy();d.packs[0].members[0].approach_m=[0,5];has(d,/^4: pack P1 member 0 approach point is .* outside ridge/);
 // the event waits for a pack that does not exist; a pack waits for itself
 d=copy();d.events[0].after=['P9'];has(d,/^5: a2-brace waits for P9/);has(d,/^5: P3b in region a2 can never activate/);
 d=copy();d.packs[1].after=['P2'];has(d,/^5: P2 in region ridge can never activate/);
 // a fork with two choices / a doubled icon
 d=copy();d.forks[0].choices=['a1','a1','a3'];has(d,/^2: fork A needs three different choices/);
 d=copy();d.branchRules[2].icon='leaf';has(d,/^2: branch rules/);
 // duplicate region id
 d=copy();d.regions[4].id='a1';has(d,/^6: region id a1 is not unique/);
 // a path that skips the boss
 d=copy();d.edges=d.edges.filter(e=>!(e.from==='terrace'));d.edges.push({from:'terrace',to:'hub'});has(d,/does not end entry -> boss -> hub|is not on any path/);
});

test('1a: the import script output is current (design files -> chapter1.json)',async()=>{
 const {execFileSync}=await import('node:child_process'),{existsSync}=await import('node:fs');
 if(!existsSync('../../maintenance/chapter1-design-20261129/data.json')){console.log('design folder not found: skipped');return;}
 execFileSync(process.execPath,['scripts/rpg/import-chapter-design.mjs','--check'],{stdio:'pipe'});
});

test('1a: compileChapter is pure: same def -> same compiled numbers',()=>{
 const a=compileChapter(copy()),b=compileChapter(copy());assert.deepEqual(JSON.parse(JSON.stringify(a.corridors)),JSON.parse(JSON.stringify(b.corridors)));
 assert.deepEqual(JSON.parse(JSON.stringify(a.packs)),JSON.parse(JSON.stringify(b.packs)));
});

// ---- TD review 1a/1b (TD_REVIEW_1AB_KO.md M1, S3, S4) ----
test('1a (M1): forks and exits are compiled to cm in chapter-data.ts; the engine files read no metre field and convert nothing',async()=>{
 const c=chapterOne(),d=CHAPTER1_DEF,{readFileSync}=await import('node:fs');
 const f=c.forks.A,fd=d.forks.find(x=>x.id==='A')!;assert.deepEqual(f.at,c.tiles.A.markers.F);assert.equal(f.marker,'F');assert.equal(f.radius,fd.radius_m*100);assert.deepEqual(f.choices,['a1','a2','a3']);
 for(const r of d.regions.filter(r=>r.tile==='A')){const e=c.exits[r.id],de=r.exit;assert.equal(e.kind,de.kind);
  if(de.kind==='region'||de.kind==='tile'||de.kind==='boss'){assert(e.kind!=='fork'&&'at' in e);assert.deepEqual(e.at,c.tiles.A.markers[de.marker]);assert.equal(e.radius,de.radius_m*100);}}
 assert.deepEqual(Object.keys(c.exits),d.regions.map(r=>r.id));assert.equal(c.events['a2-brace'].clock,'started','design event_clock latch_on_first_entry');
 // static: only chapter-data.ts converts (x100 / 100, *_m fields); the engine files never do
 for(const file of ['chapter-route.ts','chapter-run-engine.ts','region-field-engine.ts','region-packs.ts','region-walk.ts','chapter-rewards.ts']){
  const src=readFileSync('src/lib/chapter/'+file,'utf8').replace(/\/\/.*$/mg,'');
  assert(!/[*/]\s*100\b/.test(src),file+' converts units (x100 or /100)');assert(!/\b\w+_m\b/.test(src),file+' reads a metre field');}
});

test('1a (S3): exit, fork and event marks must stand inside their own corridor; a missing exit marker is refused',()=>{
 const has=(d:ChapterDef,re:RegExp)=>{const v=validateChapter(d);assert(v.errors.some(e=>re.test(e)),'expected '+re+' in '+JSON.stringify(v.errors));};
 // the a2 event mark moved onto ridge's start S (far from a2)
 let d=copy();d.events[0].marker='S';has(d,/^3: region a2 event a2-brace mark S is .* m outside its corridor/);
 // joinA's exit moved to a marker of the ridge (P1)
 d=copy();{const r=d.regions.find(r=>r.id==='joinA')!;(r.exit as any).marker='P1';}has(d,/^3: region joinA exit P1 is .* m outside its corridor/);
 d=copy();{const r=d.regions.find(r=>r.id==='joinA')!;(r.exit as any).marker='NOPE';}has(d,/^3: region joinA exit marker NOPE is not a marker of tile A/);
 // a fork point that is not the end of the ridge (and off its corridor): F -> X
 d=copy();d.forks[0].at='X';has(d,/^3: region ridge fork point X is .* m outside its corridor/);
 // an unknown event clock mode
 d=copy();(d.events[0] as any).clock='always';has(d,/^5: event a2-brace clock always/);
 d=copy();(d.events[0] as any).clock='started';assert.deepEqual(validateChapter(d).errors,[]);
});

test('1a (S4): validateChapter / compileChapter never freeze or change the def they are given',()=>{
 const d=copy(),before=JSON.stringify(d);validateChapter(d);const c=compileChapter(d);
 assert(!Object.isFrozen(d)&&!Object.isFrozen(d.regions)&&!Object.isFrozen(d.tiles[0].markers[0].xz_m));assert.equal(JSON.stringify(d),before);
 assert(Object.isFrozen(c.def)&&c.def!==d);d.regions[0].name='changed';assert.notEqual(c.def.regions[0].name,'changed');
 assert(!Object.isFrozen(CHAPTER1_DEF),'the shared JSON module stays unfrozen');
});

// ---- design revision 2026-11-30 (DESIGN_KO.md "2026-11-30 수정"): exits, event clock and mob bodies are design data ----
test('1c: every region exit, the event clock and the mob bodies follow data.json (no importer rule)',async()=>{
 const {existsSync,readFileSync}=await import('node:fs');const dir='../../maintenance/chapter1-design-20261129/';
 if(!existsSync(dir+'data.json')){console.log('design folder not found: skipped');return;}
 const design=JSON.parse(readFileSync(dir+'data.json','utf8')),d=CHAPTER1_DEF;
 assert.equal(design.regions.length,13);
 for(const r of design.regions){const e=r.exit,out=d.regions.find(x=>x.id===r.id)!.exit as any;
  if(e.kind==='terminal'){assert.equal(out.kind,'terminal');continue;}
  if(e.kind==='fork_choice'){assert.deepEqual(out,{kind:'fork',fork:e.fork_id});const f=d.forks.find(x=>x.id===e.fork_id)!;
   assert.equal(f.at,e.marker_id);assert.equal(f.radius_m,e.radius_m);assert.deepEqual(f.choices,e.next.map((n:any)=>n.region_id));continue;}
  const to=e.next[0].region_id;assert.equal(out.to,to,r.id);
  if(to===d.hub){assert.equal(out.kind,'hub');continue;}
  assert.equal(out.marker,e.marker_id,r.id);assert.equal(out.radius_m,e.radius_m,r.id);
  const tile=d.tiles.find(t=>t.id===d.regions.find(x=>x.id===r.id)!.tile)!;
  if(tile.id==='C'){
   const region=d.regions.find(x=>x.id===r.id)!;
   const points=region.via.map(id=>tile.markers.find(m=>m.id===id)!.xz_m);
   assert(points.every(p=>p[1]===20));assert(Math.abs(points.at(-1)![0]-points[0][0]-r.centerline_m)<.01);
  }else assert.deepEqual(tile.markers.find(m=>m.id===e.marker_id)!.xz_m,e.position_xz_m,r.id+' exit marker = position');}
 assert.deepEqual(d.forks.find(f=>f.id==='A')!.at,'F');assert.deepEqual(A().markers.find(m=>m.id==='F')!.xz_m,[62,32]);
 const ev=design.event_clock.events.find((e:any)=>e.marker_id==='E'),E=d.events[0];
 assert.equal(design.event_clock.mode,'latch_on_first_entry');assert.equal(E.clock,'started');assert.equal(E.radius_m,design.event_clock.trigger_radius_m);
 assert.equal(E.seconds,ev.duration_s);assert.deepEqual(E.after,[ev.required_completed_pack]);
 for(const k of ['small','large','elite'] as const)assert.equal(d.mobRadius_m[k],design.mob_body_sizes[k].radius_m);
});

// ---- map collision plan 2 (maintenance/chapter1-map-collision-20261130, data.json tile_props.A) ----
test('2안: tile_props.A -> chapter1.json: props (fence rails as circle chains), heights, walk margins, fork cut, dressing',async()=>{
 const a=A(),c=chapterOne();
 const ids=new Set(a.props.filter(p=>p.kind!=='boundary').map(p=>p.id.split('#')[0]));assert.equal(ids.size,13,'13 extra obstacles (block 15 minus the 5 fruit trees that keep their trunks)');
 const rails=['csv-3','csv-8','csv-12','csv-13','csv-16'];
 for(const id of rails){const chain=a.props.filter(p=>p.id.startsWith(id+'#'));assert(chain.length>=23,id+' chain '+chain.length);
  for(let i=1;i<chain.length;i++){const d=Math.hypot(chain[i].xz_m[0]-chain[i-1].xz_m[0],chain[i].xz_m[1]-chain[i-1].xz_m[1]);assert(d<=.1+1e-4,id+' spacing '+d);}
  assert(chain.every(p=>p.radius_m===.15&&p.height_m===1.58&&p.kind==='fence'));}
 // csv-16 rail is at its moved place (west of the ridge gate): ends (54.5, 34.66) and (52.3, 34.66)
 const r16=a.props.filter(p=>p.id.startsWith('csv-16#'));assert.deepEqual(r16[0].xz_m,[54.5,34.66]);assert.deepEqual(r16.at(-1)!.xz_m,[52.3,34.66]);
 assert(a.props.every(p=>(p.height_m??0)>=.4),'low props never block');
 // heights reach the kernel obstacles (cm) so projectiles and sight pass over a low prop; the source trunks keep no height
 const menhir=c.tiles.A.obstacles.find(o=>o.radius===66)!;assert.equal(menhir.height,262);
 assert.equal(c.tiles.A.obstacles.filter(o=>o.height===undefined).length,natureMap.obstacles.length);
 // walk band: hw from regions[].hw (a2 1.85, a3 1.7, joinA 2.2), margin per region, ridge clip X >= 37, F cut 6.5 m
 assert.deepEqual(['ridge','a1','a2','a3','joinA'].map(r=>[c.corridors[r].halfWidth,c.corridors[r].margin]),[[190,150],[160,120],[185,150],[170,130],[220,80]]);
 assert.deepEqual(c.corridors.ridge.marginClip,[{axis:'x',min:(a.origin_m![0]+37)*100}]);assert.deepEqual(c.corridors.a1.marginClip,[]);
 assert.deepEqual(c.tiles.A.marginCuts,[{...c.tiles.A.markers.F,radius:650}]);assert.deepEqual(c.corridors.hollow.margin,0);
 // dressing: hide 28, move 7, mushrooms 5, gates 4 (posts at the rail ends); fork barriers are not imported (later step)
 const d=c.tiles.A.dressing!;assert.deepEqual([d.hide.length,d.move.length,d.groundDecor.length,d.gates.length],[28,7,5,4]);
 assert.deepEqual(d.gates.map(g=>g.at),['ridge','a1','a2','a3']);assert(!JSON.stringify(CHAPTER1_DEF).includes('barrier'));
 const g=d.gates[0];assert.deepEqual(g.posts.map(p=>p.source+'.'+p.end),['csv-16.a','csv-8.a']);assert.deepEqual(g.posts[0].at,g.a);
 const move16=d.move.find(m=>m.id==='csv-16')!;assert.equal(move16.yaw,180);assert.equal(move16.name,'PT_Medieval_Village_Fence_02');
});

// ---- visible walk boundary (#4, data.json tile_props.A.boundary, level_A_v2/BOUNDARY_A_KO.md) ----
// Boundary fill (2026-11-30, BRIEF_COMBO6_BOUNDARY_KO.md 2부): level_A_v2/boundary_fill_A.json adds FILL placements (ids bf-NNN) after the
// design's 246, every one a kernel circle (all are 0.4 m or taller): A obstacles 297 -> 297 + FILL.
const FILL=CHAPTER1_DEF.tiles.find(t=>t.id==='A')!.dressing!.boundary!.filter(b=>b.id.startsWith('bf-')).length;
test('경계: 246 design + the fill placements reach the dressing; the kernel ones are circles at the pivot (A obstacles 265 -> 297 + fill)',()=>{
 const a=A(),c=chapterOne(),d=c.tiles.A.dressing!;
 assert.equal(d.boundary.length,246+FILL);assert.equal(new Set(d.boundary.map(b=>b.id)).size,246+FILL);
 assert.equal(d.boundary.filter(b=>b.id.startsWith('bd-')).length,246);assert.ok(FILL>0);
 const circles=a.props.filter(p=>p.kind==='boundary');assert.equal(circles.length,32+FILL);
 assert.equal(c.tiles.A.obstacles.length,297+FILL);assert.equal(natureMap.obstacles.length+a.props.length-circles.length,265);
 const bd10=circles.find(p=>p.id==='bd-010')!;assert.deepEqual([bd10.xz_m,bd10.radius_m,bd10.height_m],[[68.431,.055],.429,.515]);
 const o=c.tiles.A.obstacles.find(o=>Math.abs(o.x-(a.origin_m![0]+68.431)*100)<1e-6&&Math.abs(o.y-(CHAPTER_LANE_Y+(a.origin_m![1]+.055)*100))<1e-6)!;
 assert.equal(o.radius,42.9);assert.equal(o.height,51.5);
 const p=d.boundary.find(b=>b.id==='bd-001')!;assert.deepEqual([p.source,p.yaw,p.scale],['PT_Pine_Tree_03_green',72,.619]);
 assert.deepEqual(p.at,{x:(a.origin_m![0]+44.837)*100,y:CHAPTER_LANE_Y+(a.origin_m![1]+54.203)*100});
 // every boundary circle stays off the base bands (check 3b) and the A data validates
 for(const b of circles)for(const r of ['ridge','a1','a2','a3','joinA']){const q={x:(a.origin_m![0]+b.xz_m[0])*100,y:CHAPTER_LANE_Y+(a.origin_m![1]+b.xz_m[1])*100};
  assert(corridorExcess(c.corridors[r],q.x,q.y,-b.radius_m*100)>=0,b.id+' on '+r);}
 assert.deepEqual(validateChapter(copy()).errors,[]);
});
// The fill never takes walkable ground: each fill circle lies wholly outside the walk area (base band and margin) in every open-region
// state of tile A, so walking and AUTO are unchanged (the walk area is the boundary the hero already stopped at).
test('경계 채움: every fill circle is outside the walk area in every route state of tile A, and no orchard gate is crossed',()=>{
 const c=chapterOne(),t=c.tiles.A,a=A();
 const states=[['ridge'],['ridge','a1'],['ridge','a2'],['ridge','a3'],['a1'],['a2'],['a3'],['joinA','a1'],['joinA','a2'],['joinA','a3'],['joinA']];
 const fills=c.tiles.A.dressing!.boundary.filter(b=>b.id.startsWith('bf-'));assert.equal(fills.length,FILL);
 const fillCircles=a.props.filter(p=>p.id.startsWith('bf-'));assert.equal(fillCircles.length,FILL,'every fill is a kernel circle');
 for(const s of states){const w=new RegionWalk(c.corridors,t.obstacles,()=>s,{tile:'A',cuts:t.marginCuts,bounds:t.bounds});
  for(const f of fillCircles){const q={x:(a.origin_m![0]+f.xz_m[0])*100,y:CHAPTER_LANE_Y+(a.origin_m![1]+f.xz_m[1])*100},r=f.radius_m*100;
   for(let k=0;k<16;k++){const u=k*Math.PI/8;assert.ok(w.excess(q.x+Math.cos(u)*r,q.y+Math.sin(u)*r,0)>0,f.id+' rim in the walk area of '+s.join('+'));}
   assert.ok(w.excess(q.x,q.y,0)>0,f.id+' centre in '+s.join('+'));}}
 const seg=(p:number[],a:number[],b:number[])=>{const dx=b[0]-a[0],dz=b[1]-a[1],l=dx*dx+dz*dz,u=Math.max(0,Math.min(1,((p[0]-a[0])*dx+(p[1]-a[1])*dz)/l));return Math.hypot(p[0]-a[0]-dx*u,p[1]-a[1]-dz*u);};
 for(const g of a.dressing!.gates)for(const f of fillCircles)assert.ok(seg(f.xz_m,g.a_xz_m,g.b_xz_m)>f.radius_m,f.id+' on the gate of '+g.at);
});

test('2안: a chapter prop on a road is refused (check 3); the A props all stay off the base bands',()=>{
 assert.deepEqual(validateChapter(copy()).errors,[]);
 const d=copy();d.tiles.find(t=>t.id==='A')!.props.push({id:'on-road',kind:'shrub',xz_m:[50,41.5],radius_m:.5,height_m:1.5});
 const v=validateChapter(d);assert(v.errors.some(e=>/^3: prop on-road \(50,41.5\) is .* m into the road of ridge/.test(e)),JSON.stringify(v.errors));
 // every A prop circle (as compiled into the kernel obstacles) is clear of every base band of A
 const c=chapterOne(),a=A();for(const p of a.props)for(const r of ['ridge','a1','a2','a3','joinA']){const q=c.tiles.A.obstacles.find(o=>Math.abs(o.x-(a.origin_m![0]+p.xz_m[0])*100)<1e-6&&Math.abs(o.y-(CHAPTER_LANE_Y+(a.origin_m![1]+p.xz_m[1])*100))<1e-6)!;
  assert(corridorExcess(c.corridors[r],q.x,q.y,-q.radius)>=0,p.id+' on '+r);}
});
