// Chapter run (TECH_PLAN_KO.md 3, step 1b): ChapterRoute + RegionFieldEngine + ChapterRunEngine and the training kernel's
// mode:'chapter'. The nine items of TECH_PLAN 8 (1b), plus the walkable invariants and the kernel bundle.
// Old modes are not touched by this file; their goldens stay in the existing tests.
import test from 'node:test';import assert from 'node:assert/strict';import vm from 'node:vm';import {createHash} from 'node:crypto';import {createRequire} from 'node:module';
import {ChapterRunEngine,CHAPTER_PROTOCOL} from '../../src/lib/chapter/chapter-run-engine';
import {chapterOne,CHAPTER1_DEF,compileChapter} from '../../src/lib/chapter/chapter-data';
import {corridorExcess,segmentDistance,project} from '../../src/lib/chapter/region-walk';
import {regionReward,rareAtLeastOne,runRareAtLeastOne,expectedItems,expectedRares} from '../../src/lib/chapter/chapter-rewards';
import {forkRandom,forkSeedState} from '../../src/lib/rpg-mount-forks';
import {SOURCE_TRAVERSAL} from '../../src/lib/rpg-traversal-profile';

type Input={x:number;y:number;auto:boolean;paused?:boolean;readyTile?:string};
const AUTO:Input={x:0,y:0,auto:true,readyTile:'A'};
// One kernel tick, the same order as training-client-kernel advance(): hints, pause, commands, step.
function tick(g:ChapterRunEngine,input:Input,commands:any[]=[]){g.acceptClientHints(input);g.paused=!!input.paused;const r=commands.map(c=>input.paused?false:g.command({...input,...c} as any));g.step(.02,input as any);return r;}
const firstChoice=(seed:number)=>Math.min(2,Math.floor(forkRandom(forkSeedState(seed)).value*3))+1;
const SEED:Record<number,number>={};for(let s=1;Object.keys(SEED).length<3;s++)SEED[firstChoice(s)]??=s;
const dist=(a:{x:number;y:number},b:{x:number;y:number})=>Math.hypot(a.x-b.x,a.y-b.y);
// The route tests drive AUTO without skills (the Unity boot turns AUTO skills on), which loses 910-1155 HP over the trial: more than
// the trial hero has (HERO_VITALS.chapterHP, set for the skill AUTO run). They test the route, not survival, so the hero gets 100,000.
function chapterRun(seed:number,forkSeed?:number,chapter?:any){const g=forkSeed===undefined?new ChapterRunEngine(seed):new ChapterRunEngine(seed,forkSeed,chapter);g.hero.hp=g.hero.maxHP=100000;return g;}
// AUTO through tile A to its forward gate, checking the walkable invariant every tick.
function autoRun(seed:number,traversal=false,watch?:(g:ChapterRunEngine,t:number)=>void){
 const g=chapterRun(111,seed);if(traversal)g.traversal=SOURCE_TRAVERSAL;let t=0,heroOut=0,mobOut=0;
 for(;t<20000&&g.status==='playing'&&g.route.tile==='A';t++){tick(g,AUTO);if(g.field.walk.excess(g.hero.x,g.hero.y,20)>1e-6)heroOut++;
  for(const m of g.field.mobs)if(!m.dormant&&m.hp>0&&g.field.walk.excess(m.x,m.y,m.radius)>1e-6)mobOut++;watch?.(g,t);}
 return {g,t,heroOut,mobOut};
}

test('AUTO crosses from A to B on all three branches, always on walkable ground',()=>{
 const rows:any[]=[];
 for(const traversal of [false,true])for(const choice of [1,2,3]){let p1=-1,p1On=-1;
  const {g,t,heroOut,mobOut}=autoRun(SEED[choice],traversal,g=>{if(p1On<0&&g.route.packs.P1==='active')p1On=g.elapsed;if(p1<0&&g.route.packs.P1==='cleared')p1=g.elapsed;});
  assert.equal(g.status,'playing');assert.equal(g.terminal,null);assert.equal(g.phase,'loading');assert.equal(g.route.tile,'B');
  assert.deepEqual(g.route.picks,{A:choice});const branch=['a1','a2','a3'][choice-1];
  assert.deepEqual(g.route.visited,['ridge',branch,'joinA','hollow']);assert.deepEqual(g.route.settled.map(s=>s.region),['ridge',branch,'joinA']);
  assert.equal(heroOut,0,'hero left the open corridors');assert.equal(mobOut,0,'an active mob left the open corridors');
  assert.equal(g.field.walkStuckTicks,0,'AUTO walk stuck ticks');
  const kills={1:19+8+12,2:19+19+12,3:19+9+12}[choice];assert.equal(g.field.kills,kills);
  rows.push({run:traversal?'source-run':'default',choice,seconds:+g.elapsed.toFixed(2),ticks:t,kills:g.field.kills,P1_clear_s:+(p1-p1On).toFixed(2),autoWalkTicks:g.field.autoWalkTicks,stuck:g.field.walkStuckTicks,heroHP:g.hero.hp});}
 console.log(JSON.stringify(rows));
});

// Runs AUTO until `until` holds, then returns the engine (for the manual tests).
function autoUntil(seed:number,until:(g:ChapterRunEngine)=>boolean,limit=20000){const g=chapterRun(111,seed);for(let t=0;t<limit&&g.status==='playing'&&!until(g);t++)tick(g,AUTO);assert(until(g),'condition not reached');return g;}
const toward=(g:ChapterRunEngine,p:{x:number;y:number}):Input=>{const d=dist(g.hero,p)||1;return {x:(p.x-g.hero.x)/d,y:(p.y-g.hero.y)/d,auto:false,readyTile:'A'};};

function practiceChapter(forkSeed:number){
 const g=new ChapterRunEngine(111,forkSeed);
 g.traversal=SOURCE_TRAVERSAL;g.autoSkills=true;
 g.skillIds=['spark','frostshot','lightningball','arcdischarge','',''];
 g.skillEnabled=g.skillIds.map(Boolean);g.skillSupportCounts=[4,0,0,0,0,0];
 return g;
}

test('a stationary hero at the approach boundary still receives the committed melee hit',()=>{
 for(const [species,edge,damage] of [[1101,84,7],[1102,98,8]]){
  const g=chapterRun(111,27),m=g.field.mobs.find(mob=>mob.species===species)!;
  g.field.mobs=[m];m.dormant=false;m.state='walk';
  m.x=g.hero.x+edge+1e-8;m.y=g.hero.y;
  const input={...AUTO,auto:false},health=g.hero.hp;
  tick(g,input);assert.equal(m.state,'windup');
  while(g.elapsed<m.hitAt!)tick(g,input);
  assert.equal(g.hero.hp,health-damage);
 }
});

test('all nine practice routes reach an explorable Willowford with the three species in each field and one melee boss',()=>{
 const seeds=new Map<string,number>();
 for(let seed=1;seed<500&&seeds.size<9;seed++){
  const a=forkRandom(forkSeedState(seed)),b=forkRandom(a.state);
  const pair=(1+Math.floor(3*a.value))+','+(1+Math.floor(3*b.value));
  if(!seeds.has(pair))seeds.set(pair,seed);
 }
 assert.equal(seeds.size,9);
 const times:Record<string,number>={};
 for(const [pair,seed] of seeds){
  const g=practiceChapter(seed),species=new Map<string,Set<number>>(),patterns=new Set<string>(),maps:string[]=[];
  let lastTile='',deathAt:number|null=null,bodySeconds=0;
  for(let i=0;i<17000&&g.status==='playing'&&g.phase!=='hub';i++){
   const id=g.route.tile;
   if(id!==lastTile){
    assert.equal(g.map.chapterTile,id);maps.push(g.map.environment);
    if(lastTile){const elapsed=g.elapsed;tick(g,{...AUTO,readyTile:lastTile});assert.equal(g.elapsed,elapsed);assert.equal(g.phase,'loading');}
    lastTile=id;
   }
   tick(g,{...AUTO,readyTile:id});
   const region=g.route.region;
   if(region==='hub')continue;
   const seen=species.get(region)??new Set<number>();species.set(region,seen);
   for(const m of g.field.mobs.filter(m=>g.route.regionDef.packs.includes(m.pack))){
    seen.add(m.species);
    if(m.species!==1199)continue;
    if(m.state==='windup'){assert(m.attackStart!<m.hitAt!&&m.hitAt!<m.until!);patterns.add(m.attack!);}
    if(m.state==='death'){deathAt??=g.elapsed;bodySeconds=g.elapsed-deathAt;}
   }
  }
  assert.equal(g.terminal,'shelter',pair);assert.equal(g.phase,'hub');assert.equal(g.status,'playing');assert(g.hero.hp>0);
  assert.equal(Object.values(g.route.picks).join(','),pair);assert.equal(g.route.visited.length,9);
  assert.deepEqual(g.route.settled.map(t=>t.region),g.route.visited);
  assert.deepEqual(maps,['A','B','C','hub'].map(id=>'chapter-tile-v1-'+id));
  for(const [region,seen] of species)assert.deepEqual([...seen].sort((a,b)=>a-b),region==='boss'?[1199]:[1003,1101,1102],region);
  assert.deepEqual([...patterns].sort(),['punch','slam','sweep']);assert(bodySeconds>=3.76);
  assert.equal(g.map.tileSource,'willowford-v1');assert.equal(g.view().warning,null);
  assert.deepEqual([g.hero.x,g.hero.y],[-3200,5000]);times[pair]=Math.round(g.elapsed*10)/10;
  if(pair==='1,1'){
   const street=g.chapter.corridors.hub;let bridgeHeight=0;
   for(const p of street.points.slice(1)){
    for(let steps=0;steps<500&&dist(g.hero,p)>8;steps++){
     tick(g,{...toward(g,p),readyTile:'hub'});bridgeHeight=Math.max(bridgeHeight,g.hero.elevation);
    }
    assert(dist(g.hero,p)<=8,'village street segment reached');
   }
   assert(bridgeHeight>=18);assert(g.hero.x>3700);
   for(const side of street.sidePaths!)for(let i=1;i<side.length;i++)for(let j=0;j<=10;j++){
    const a=side[i-1],b=side[i];assert(g.field.walk.excess(a.x+(b.x-a.x)*j/10,a.y+(b.y-a.y)*j/10,g.field.heroRadius)<=0);
   }
  }
 }
 // Route seconds with the field's 'wide' cut and the drawn body radii (hitRadius) in the packs.
 console.log(JSON.stringify({chapterRouteSeconds:times}));assert(Math.abs(times['1,1']-192)<12);assert(Math.abs(times['2,2']-256)<12);assert(Math.abs(times['3,3']-219)<12);
});

test('both manual fork buttons keep their pick and RNG, then AUTO carries the selection into the village',()=>{
 for(const choice of [1,2,3]){
  const g=practiceChapter(37);
  for(const fork of ['A','B']){
   const f=g.chapter.forks[fork];
   for(let t=0;t<16000&&!(g.route.region===f.entry&&dist(g.hero,f.at)<280);t++)tick(g,{...AUTO,readyTile:g.route.tile});
   assert.equal(g.route.region,f.entry);
   for(let t=0;t<300&&g.phase!=='fork';t++)tick(g,{...toward(g,f.at),readyTile:fork});
   const state=g.route.forkRng;assert.equal(g.phase,'fork');
   const control={x:0,y:0,auto:false,readyTile:fork};
   assert.deepEqual(tick(g,control,[{fork:choice}]),[true]);assert.equal(g.route.picks[fork],choice);
   assert.deepEqual(tick(g,control,[{fork:choice}]),[false]);assert.equal(g.route.forkRng,state);
  }
  for(let t=0;t<16000&&g.phase!=='hub'&&g.status==='playing';t++)tick(g,{...AUTO,readyTile:g.route.tile});
  assert.equal(g.terminal,'shelter');assert.deepEqual(g.route.picks,{A:choice,B:choice});
 }
});

test('1b-2: manual {fork:n} picks the branch; the hold refuses other input; no random drawn; old ids and bad numbers refused',()=>{
 const c=chapterOne(),F=c.tiles.A.markers.F;
 for(const choice of [1,2,3] as const){
  // AUTO clears the ridge; the last 3 m to F is walked by hand so AUTO does not pick.
  const g=autoUntil(SEED[3],g=>g.route.packs.P2==='cleared'&&dist(g.hero,F)<300&&!g.hero.motion);
  const rng=g.route.forkRng;let t=0;while(g.phase!=='fork'&&t++<400)tick(g,toward(g,F));
  assert.equal(g.phase,'fork');assert.equal(g.route.forkRng,rng);
  const v:any=g.view();assert.deepEqual(v.fork,{id:'A',choices:[{choice:1,icon:'stone',region:'a1',name:'납작돌길',alignmentSlot:null},{choice:2,icon:'leaf',region:'a2',name:'눕나무골',alignmentSlot:null},{choice:3,icon:'stakes',region:'a3',name:'말뚝비탈',alignmentSlot:null}]});
  assert.deepEqual(v.objective,{kind:'fork'});assert.equal(v.dashReady,false);
  // held: the stick, attack and dash do nothing; the old id and 0/4 are refused
  const at={x:g.hero.x,y:g.hero.y};
  assert.deepEqual(tick(g,{x:-1,y:0,auto:false,readyTile:'A'},[{attack:true},{dash:true},{fork:'inner'},{fork:0},{fork:4},{fork:'2'}]),[false,false,false,false,false,false]);
  for(let i=0;i<30;i++)tick(g,{x:-1,y:0,auto:false,readyTile:'A'});assert.equal(g.phase,'fork');assert.deepEqual({x:g.hero.x,y:g.hero.y},at);
  assert.deepEqual(tick(g,{x:0,y:0,auto:false,readyTile:'A'},[{fork:choice}]),[true]);
  assert.equal(g.route.forkRng,rng,'a button pick draws nothing');assert.equal(g.route.region,['a1','a2','a3'][choice-1]);
  assert.deepEqual(g.route.taken,[{fork:'A',choice,region:['a1','a2','a3'][choice-1]}]);
  assert.deepEqual(tick(g,AUTO,[{fork:1}]),[false],'a second pick is refused');
  for(let i=0;i<20000&&g.route.tile==='A';i++)tick(g,AUTO);assert.equal(g.route.tile,'B');assert.deepEqual(g.route.picks,{A:choice});}
});

test('1b-3: no backtrack: past F the ridge closes, past J the branch closes, and pushing back stays in the new corridor',()=>{
 const c=chapterOne();
 for(const choice of [1,2,3] as const){const branch=['a1','a2','a3'][choice-1];
  // ridge closes after the hero leaves the F circle inside the branch
  let g=autoUntil(SEED[choice],g=>g.route.closed.includes('ridge'));assert.equal(g.route.region,branch);
  assert.deepEqual([...g.route.closed].sort(),[...['a1','a2','a3'].filter(x=>x!==branch),'ridge'].sort());
  // (map collision plan 2) the branch corridor = its base band + its walk margin
  const band=(r:string)=>corridorExcess(c.corridors[r],g.hero.x,g.hero.y,20)-c.corridors[r].margin;
  const S=c.tiles.A.markers.S;let worst=-Infinity;for(let i=0;i<250;i++){tick(g,toward(g,S));worst=Math.max(worst,band(branch),g.field.walk.excess(g.hero.x,g.hero.y,20));}
  assert(worst<=1e-6,'pushing back toward S left the branch corridor by '+worst);assert.deepEqual(g.route.openRegions(),[branch]);
  // the branch closes after J; pushing back toward the branch stays in joinA
  g=autoUntil(SEED[choice],g=>g.route.region==='joinA'&&g.route.closed.includes(branch));const back=c.corridors[branch].points[c.corridors[branch].points.length-2];
  worst=-Infinity;for(let i=0;i<250;i++){tick(g,toward(g,back));worst=Math.max(worst,corridorExcess(c.corridors.joinA,g.hero.x,g.hero.y,20)-c.corridors.joinA.margin);}
  assert(worst<=1e-6,'pushing back toward the branch left joinA by '+worst);
  assert.deepEqual(g.route.openRegions(),['joinA']);}
});

test('1b-4: the packs of the branches not taken stay dormant to the end and never appear in a snapshot',()=>{
 const own:Record<number,string[]>={1:['P4'],2:['P3','P3b'],3:['P5']};
 for(const choice of [1,2,3]){const others=[1,2,3].filter(c=>c!==choice).flatMap(c=>own[c]);const seen=new Set<string>();
  const {g}=autoRun(SEED[choice],false,(g,t)=>{if(t%25===0)for(const m of (g.view() as any).mobs)seen.add(m.pack);for(const id of others)assert.equal(g.route.packs[id],'dormant');});
  for(const id of others){assert.equal(g.route.packs[id],'dormant');assert(!seen.has(id),id+' appeared');}
  for(const id of [...own[choice],'P1','P2','P6'])assert.equal(g.route.packs[id],'cleared');}
});

test('1b-5: the "inside" event clock (data option): 12 s of active time, pause and stepping out do not count, AUTO stands on the mark',async()=>{
 const {compileChapter}=await import('../../src/lib/chapter/chapter-data');const d=JSON.parse(JSON.stringify(CHAPTER1_DEF));d.events[0].clock='inside';
 const c=compileChapter(d),E=c.events['a2-brace'];
 const g=chapterRun(111,SEED[2],c);for(let t=0;t<20000&&g.route.events['a2-brace'].state!=='running';t++)tick(g,AUTO);const st=g.route.events['a2-brace'];
 assert.equal(g.phase,'event');assert.equal((g.view() as any).objective.kind,'event');assert(st.activeTime>0&&st.activeTime<=.02+1e-9);
 // 100 paused ticks: no time
 const t0=g.field.elapsed,a0=st.activeTime;for(let i=0;i<100;i++)tick(g,{...AUTO,paused:true},[{attack:true}]);assert.equal(g.field.elapsed,t0);assert.equal(st.activeTime,a0);
 for(let i=0;i<100;i++)tick(g,AUTO);
 // step out of the circle (stick away), the clock stops; come back, it runs again
 const out={x:E.at.x-1000,y:E.at.y};let i=0;while(dist(g.hero,E.at)<=E.radius+1&&i++<200)tick(g,toward(g,out));const a1=st.activeTime;
 for(let k=0;k<50;k++)tick(g,toward(g,out));assert.equal(st.activeTime,a1,'outside the circle the clock stands');assert.equal(st.state,'running');
 let ticksInside=0,guard=0;while(st.state==='running'&&guard++<2000){tick(g,AUTO);if(dist(g.hero,E.at)<=E.radius+1e-9)ticksInside++;}
 assert.equal(st.state,'done');assert(Math.abs(st.activeTime-12)<.02+1e-9,'active time '+st.activeTime);
 assert.equal(g.route.flaskBonus,4);assert.equal(g.route.packs.P3b,'dormant','P3b waits for the hero after the event');
 for(let k=0;k<20000&&g.route.tile==='A';k++)tick(g,AUTO);assert.equal(g.route.tile,'B');assert.equal(g.route.packs.P3b,'cleared');
});

const digest=(seed:number,traversal=false)=>{const h=createHash('sha256');const g=chapterRun(111,seed);if(traversal)g.traversal=SOURCE_TRAVERSAL;
 for(let t=0;t<20000&&g.route.tile==='A';t++){tick(g,AUTO,t%97===13?[{dash:true}]:t%61===7?[{attack:true}]:[]);h.update(JSON.stringify(g.view()));}return h.digest('hex');};
test('1b-6: same seed -> same snapshot digest; another fork seed -> another route',()=>{
 for(const choice of [1,2,3]){assert.equal(digest(SEED[choice]),digest(SEED[choice]));}
 assert.notEqual(digest(SEED[1]),digest(SEED[2]));
 // no Math.random / Date in the chapter modules
 const g1=chapterRun(111,SEED[1]),orig=Math.random;let used=false;Math.random=()=>{used=true;return orig();};
 try{for(let t=0;t<3000&&g1.status==='playing';t++)tick(g1,AUTO);}finally{Math.random=orig;}assert.equal(used,false);
});

test('1b-7: settlement happens once per region (ids are unique), only at fork pick / region exit / trial end',()=>{
 for(const choice of [1,2,3]){const {g}=autoRun(SEED[choice]);const ids=g.route.settled.map(s=>s.region);assert.equal(new Set(ids).size,ids.length);assert.deepEqual(ids,g.route.visited.slice(0,-1));
  const before=JSON.stringify(g.route.settled);assert.equal(g.route.settle('ridge',999),null);assert.equal(g.route.settle(ids[1],999),null);assert.equal(JSON.stringify(g.route.settled),before);
  // ridge settles at the pick, the branch at J, joinA at X; times increase
  const at=g.route.settled.map(s=>s.at);assert(at[0]<at[1]&&at[1]<at[2]);}
 // nothing is settled before the fork pick
 const g=autoUntil(SEED[1],g=>g.route.packs.P2==='cleared');assert.deepEqual(g.route.settled,[]);
});

test('1b-8: tickets match the design tables (closed forms); whole-chapter expectations of data.json reproduce',()=>{
 const def=CHAPTER1_DEF;
 // region cards (design data.json regions[].reward); branch cards are base x rule
 const card:Record<string,[number,number,number,number,number]>={ridge:[1050,20,1,.25,.08],a1:[600,28,4,.1625,.06],a2:[1920,96,4,.55,.08],a3:[440,22,4,.1375,.48],joinA:[620,16,1,.3,.08],
  hollow:[720,18,1,.25,.08],b1:[750,42,4,.1625,.06],b2:[2400,144,4,.55,.08],b3:[550,33,4,.1375,.48],joinB:[440,14,1,.3,.08],terrace:[900,24,2,.25,.08],boss:[900,40,2,.55,.1],hub:[0,0,0,0,0]};
 for(const [id,[xp,gold,rolls,itemP,rareP]] of Object.entries(card)){const t=regionReward(def,id);
  for(const [k,v] of Object.entries({xp,gold,rolls,itemP,rareP}))assert(Math.abs((t as any)[k]-v)<1e-9,`${id}.${k} ${(t as any)[k]} vs ${v}`);}
 assert.equal(regionReward(def,'a3').choice,3);assert.equal(regionReward(def,'ridge').choice,null);
 // one ticket: P(rare >= 1) = 1 - (1 - itemP x rareP)^rolls
 const a3=regionReward(def,'a3');assert(Math.abs(rareAtLeastOne(a3)-(1-Math.pow(1-.1375*.48,4)))<1e-15);
 // the design's first-run table (DESIGN_KO.md): ① only, ② only, ③ only, AUTO (mean of the 9 paths)
 const path=(a:number,b:number)=>['ridge',['a1','a2','a3'][a-1],'joinA','hollow',['b1','b2','b3'][b-1],'joinB','terrace','boss','hub'].map(id=>regionReward(def,id));
 const sum=(ts:any[],f:(t:any)=>number)=>ts.reduce((n,t)=>n+f(t),0),row=(ts:any[])=>({xp:sum(ts,t=>t.xp),gold:sum(ts,t=>t.gold),items:sum(ts,expectedItems),rares:sum(ts,expectedRares),rare1:runRareAtLeastOne(ts)});
 const want={1:{xp:5980,gold:202,items:4.00,rares:.316,rare1:.275},2:{xp:8950,gold:372,items:7.10,rares:.590,rare1:.453},3:{xp:5620,gold:187,items:3.80,rares:.766,rare1:.546}};
 for(const k of [1,2,3]){const r=row(path(k,k)),w=(want as any)[k];assert(Math.abs(r.xp-w.xp)<1e-6&&Math.abs(r.gold-w.gold)<1e-6,`path ${k} xp/gold`);assert(Math.abs(r.items-w.items)<.005&&Math.abs(r.rares-w.rares)<.0005&&Math.abs(r.rare1-w.rare1)<.0005,`path ${k} `+JSON.stringify(r));}
 const all=[1,2,3].flatMap(a=>[1,2,3].map(b=>row(path(a,b)))),mean=(f:(r:any)=>number)=>all.reduce((n,r)=>n+f(r),0)/9;
 assert(Math.abs(mean(r=>r.xp)-6850)<1e-6);assert(Math.abs(mean(r=>r.gold)-253.7)<.05);assert(Math.abs(mean(r=>r.items)-4.97)<.005);assert(Math.abs(mean(r=>r.rares)-.557)<.0005);assert(Math.abs(mean(r=>r.rare1)-.430)<.0005);
 // the run's settled tickets are these tickets
 const {g}=autoRun(SEED[3]);for(const s of g.route.settled){const {at,...t}=s;assert.deepEqual(t,regionReward(def,s.region));}
});

test('1b-9: dash and the instant cut work on the plane (both axes), with their own cooldown; a skill press cuts through 0.04 s',()=>{
 const g=autoUntil(SEED[1],g=>g.route.packs.P1==='active'&&g.hero.motion?.kind==='attack');const row=g.hero.motion,at={x:g.hero.x,y:g.hero.y};
 assert.deepEqual(tick(g,{x:0,y:1,auto:false,readyTile:'A'},[{dash:true}]),[true]);const m=g.hero.motion;
 assert.equal(m.kind,'rush');assert.equal(m.cancelledAttackId,row.attackId);assert.equal(g.hero.action,'dash');assert(Math.abs(m.to.x-m.from.x)<1e-9&&m.to.y-m.from.y>=40,'dash along +y: '+JSON.stringify([m.from,m.to]));
 assert.deepEqual(tick(g,{x:0,y:1,auto:false,readyTile:'A'},[{dash:true}]),[false],'cooldown');
 for(let i=0;i<12;i++)tick(g,{x:0,y:0,auto:false,readyTile:'A'});assert(g.hero.y>at.y+20,'moved in depth');assert(g.field.walk.excess(g.hero.x,g.hero.y,20)<=1e-6);
 const v:any=g.view();assert.equal(v.movementMode,'plane');assert.equal(v.dashReady,false);assert(v.dashCooldown>0&&v.dashCooldownTotal===1);
 // a roll cuts a row at once too (instantCutInput), toward -x
 const g2=autoUntil(SEED[1],g=>g.route.packs.P1==='active'&&g.hero.motion?.kind==='attack');const row2=g2.hero.motion;
 assert.deepEqual(tick(g2,{x:-1,y:-.2,auto:false,readyTile:'A'},[{dodge:true}]),[true]);assert.equal(g2.hero.motion.kind,'dodge');assert.equal(g2.hero.motion.cancelledAttackId,row2.attackId);assert(g2.hero.motion.to.x<g2.hero.motion.from.x&&g2.hero.motion.to.y<g2.hero.motion.from.y);
 // a skill press during a row: the 0.04 s cut, then the skill (kit 'cancel' switch)
 const g3=autoUntil(SEED[1],g=>g.route.packs.P1==='active'&&g.hero.motion?.kind==='attack'&&g.elapsed-g.hero.motion.pressedAt>.2);g3.skillEnabled=[true,false,false,false,false,false];g3.skillIds=['stormcall','','','','',''];
 assert.deepEqual(tick(g3,{x:0,y:0,auto:false,readyTile:'A'},[{skill:0}]),[true]);assert.equal(g3.hero.motion.kind,'cancel');assert.equal(g3.hero.motion.next.kind,'skill');
 for(let i=0;i<3;i++)tick(g3,{x:0,y:0,auto:false,readyTile:'A'});assert.equal(g3.hero.motion.kind,'skill');
 // the stick drives both axes when free
 const g4=autoUntil(SEED[1],g=>g.route.packs.P1==='cleared'&&!g.hero.motion);const y0=g4.hero.y;for(let i=0;i<10;i++)tick(g4,{x:0,y:-1,auto:false,readyTile:'A'});assert(g4.hero.y<y0-50,'stick -y moves the hero toward the camera');
});

test('1b: loading waits for readyTile, the snapshot carries the chapter keys and no 10-zone keys',()=>{
 const g=chapterRun(111,SEED[1]);let v:any=g.view();assert.equal(v.phase,'loading');
 for(let i=0;i<20;i++)tick(g,{x:0,y:0,auto:true,readyTile:'B'} as any);assert.equal(g.phase,'loading');assert.equal(g.elapsed,0);
 assert.deepEqual(tick(g,{x:0,y:0,auto:true} as any,[{attack:true}]),[false]);
 tick(g,AUTO);v=g.view();assert.equal(v.phase,'combat');assert.equal(v.protocol,CHAPTER_PROTOCOL);assert.equal(v.chapterRun,true);
 assert.deepEqual(v.chapter,{id:'windward_field',revision:2});assert.deepEqual(v.region,{id:'ridge',name:'새풀고개',role:'common',shape:'갈림',mobLevel:2});
 assert.equal(v.tile,'A');assert.equal(v.nextTile,'B');assert.equal(v.room,0);assert.equal(v.movementMode,'plane');assert.equal(v.cameraMode,'QuarterView');assert.equal(v.heroKit,'pink-iai');
 assert.deepEqual(v.objective,{kind:'pack',left:2,total:2,mobsLeft:19,mobsTotal:19});
 for(const k of ['routeZone','totalRooms','zoneKills','totalPerZone','mountSunday','mountCampaign'])assert(!(k in v),k);
 assert.equal(v.mobs.length,19);assert(v.mobs.every((m:any)=>m.dormant&&m.state==='idle'&&m.level===2));
 const map:any=g.map;assert.equal(map.chapterTile,'A');assert.equal(map.tileSource,'nature-central-v1');assert.deepEqual(map.corridors.map((c:any)=>c.region),['ridge','a1','a2','a3','joinA']);
 assert.deepEqual(map.gates,[]);assert.deepEqual(map.regionGates.map((r:any)=>[r.region,r.kind,r.marker]),[['ridge','fork','F'],['a1','region','J'],['a2','region','J'],['a3','region','J'],['joinA','tile','X']]);
});

// The chapter kernel bundle (in memory, same esbuild options as scripts/build-unity-training-kernel.cjs; nothing is written).
// Since the 2026-12-07 cleanup 4 the chapter run has its own bundle (ChapterCombatKernel); the mount/boss boots stay in TrainingCombatKernel.
const esbuild=createRequire(process.cwd()+'/mini-services/poker-server/package.json')('esbuild');
const bundle=esbuild.buildSync({entryPoints:['src/lib/chapter-client-kernel.ts'],bundle:true,write:false,platform:'browser',format:'iife',target:'es2020',minify:true}).outputFiles[0].text;
test('1b: chapter kernel mode:"chapter" runs the same engine (snapshot = engine view), map once, other modes are boot errors',()=>{
 // AUTO with skills, as the Unity boot (the trial hero's HP is set for that run, HERO_VITALS.chapterHP): the same practice skills
 // on both sides (kernel profile = the engine fields below).
 const ids=['spark','frostshot','lightningball','arcdischarge','',''],skills=ids.map(a=>({activeId:a,enabled:!!a,supportIds:[]}));
 const c:any=vm.createContext({});vm.runInContext(bundle,c);const boot={mode:'chapter',seed:111,forkSeed:SEED[2],traversalProfile:'source-run-v2',kitTempo:1,autoSkills:true,build:{skills}};
 const first=JSON.parse(c.stageInitialize(JSON.stringify(boot)));assert.equal(first.protocol,CHAPTER_PROTOCOL);assert(first.map&&first.map.chapterTile==='A');assert.equal(first.traversalProfile,'source-run-v2');
 const g=new ChapterRunEngine(111,SEED[2]);g.traversal=SOURCE_TRAVERSAL;g.setKitTempo(1);g.autoSkills=true;g.skillIds=ids;g.skillEnabled=ids.map(a=>!!a);g.skillSupportCounts=ids.map(()=>0);let maps=0;
 for(let t=0;t<20000&&g.status==='playing'&&g.route.tile==='A';t++){const commands=t%89===3?[{dash:true}]:[];tick(g,AUTO,commands);const s=JSON.parse(c.stageAdvance(JSON.stringify({steps:1,input:AUTO,commands,snapshot:true})));if(s.map)maps++;
  if(t%50===0||g.status!=='playing'){const v=JSON.parse(JSON.stringify(g.view()));for(const k of Object.keys(v))assert.deepEqual(s[k],v[k],k+' @'+t);}}
 assert(g.status==='dead'||g.route.tile==='B');assert.equal(maps,g.route.tile==='B'?1:0);
 for(const fork of [SEED[1],SEED[2],SEED[3]]){const h=new ChapterRunEngine(111,fork);h.traversal=SOURCE_TRAVERSAL;h.setKitTempo(1);h.autoSkills=true;h.skillIds=ids;h.skillEnabled=ids.map(a=>!!a);h.skillSupportCounts=ids.map(()=>0);
  for(let t=0;t<20000&&h.route.tile==='A';t++)tick(h,AUTO);assert.equal(h.route.tile,'B','boot AUTO drive, fork seed '+fork+', HP left '+h.hero.hp);}
 for(const mode of ['mount','boss'])assert.throws(()=>c.stageInitialize(JSON.stringify({mode,seed:111})),/Unknown local chapter mode/);
 assert.throws(()=>c.stageInitialize('{"mode":"unknown"}'));
});

test('lobby 보스 / 마을 (2026-12-06): startAt boss or hub begins a fresh run there; boot key startRegion; nothing else accepted',()=>{
 const boss=practiceChapter(111);assert.equal(boss.startAt('boss'),true);
 assert.equal(boss.route.region,'boss');assert.equal(boss.route.tile,'C');assert.equal(boss.map.chapterTile,'C');assert.equal(boss.phase,'loading');
 assert.deepEqual(boss.route.visited,['boss']);assert.deepEqual(boss.route.settled,[]);
 const start=boss.chapter.corridors.boss.points[0];assert.deepEqual([boss.hero.x,boss.hero.y],[start.x,start.y]);
 assert(boss.field.mobs.length>0&&boss.field.mobs.every(m=>m.pack==='boss-B'),'only the boss pack is spawned');
 assert.equal(boss.startAt('hub'),false,'once only');
 tick(boss,{...AUTO,readyTile:'A'});assert.equal(boss.phase,'loading','waits for tile C');
 for(let i=0;i<17000&&boss.status==='playing'&&boss.phase!=='hub';i++)tick(boss,{...AUTO,readyTile:boss.route.tile});
 assert.equal(boss.status,'playing');assert.equal(boss.terminal,'shelter','AUTO beats the boss from a fresh start and walks into the village');
 assert.equal(boss.map.tileSource,'willowford-v1');
 const hub=practiceChapter(111);assert.equal(hub.startAt('hub'),true);assert.equal(hub.map.tileSource,'willowford-v1');
 tick(hub,{...AUTO,readyTile:'hub'});assert.equal(hub.phase,'hub');assert.equal(hub.terminal,'shelter');assert.equal(hub.field.mobs.length,0);
 const late=practiceChapter(111);tick(late,AUTO);for(const r of ['ridge','a1','nowhere',1,null])assert.equal(practiceChapter(111).startAt(r),false,String(r));
 assert.equal(late.startAt('boss'),false,'not after the run started');
 const c:any=vm.createContext({});vm.runInContext(bundle,c);
 const first=JSON.parse(c.stageInitialize(JSON.stringify({mode:'chapter',seed:111,startRegion:'hub',build:{skills:[]}})));
 assert.equal(first.tile,'hub');assert.equal(first.map.tileSource,'willowford-v1');
 assert.throws(()=>c.stageInitialize(JSON.stringify({mode:'chapter',seed:111,startRegion:'a1'})));
});

test('1b-5b: a pack activates only after its `after` steps (P2 after P1, P3b after the event), inside its activation circle',async()=>{
 const {ChapterRoute}=await import('../../src/lib/chapter/chapter-route');const {spawnRegionPacks,stepRegionPacks}=await import('../../src/lib/chapter/region-packs');
 const c=chapterOne(),route=new ChapterRoute(c,1);let id=0;const mobs=spawnRegionPacks(c,'ridge',0,()=>++id,()=>0);
 const P1=c.packs.P1.center,P2=c.packs.P2.center;
 stepRegionPacks(c,route,P2,mobs,.02,0);assert.equal(route.packs.P2,'dormant','P2 waits for P1');assert.equal(route.packs.P1,'dormant','P1 is 11 m away');
 stepRegionPacks(c,route,{x:P1.x+250,y:P1.y},mobs,.02,0);assert.equal(route.packs.P1,'active','2.5 m is inside (boundary included)');
 for(const m of mobs)if(m.pack==='P1')m.hp=0;stepRegionPacks(c,route,P2,mobs,.02,0);assert.equal(route.packs.P1,'cleared');
 stepRegionPacks(c,route,P2,mobs,.02,0);assert.equal(route.packs.P2,'active');assert(mobs.filter(m=>m.pack==='P2').every(m=>!m.dormant));
 // a2: P3b waits for the event even with the hero on its centre
 route.region='a2';const a2=spawnRegionPacks(c,'a2',0,()=>++id,()=>0);route.packs.P3='cleared';for(const m of a2)if(m.pack==='P3')m.hp=0;
 stepRegionPacks(c,route,c.packs.P3b.center,a2,.02,0);assert.equal(route.packs.P3b,'dormant');route.events['a2-brace'].state='done';
 stepRegionPacks(c,route,c.packs.P3b.center,a2,.02,0);assert.equal(route.packs.P3b,'active');
});

// ---- TD review 1a/1b (TD_REVIEW_1AB_KO.md M1, M2, event clock field) ----
test('1b (M1): one hero radius: chapter heroRadius_m = the field hero = MOUNT_RULES.heroRadius (kit and dash tuning)',async()=>{
 const {MOUNT_RULES}=await import('../../src/lib/rpg-mount-sunday-engine');const c=chapterOne(),g=chapterRun(111,1);
 assert.equal(c.heroRadius,CHAPTER1_DEF.heroRadius_m*100);assert.equal(c.heroRadius,MOUNT_RULES.heroRadius);assert.equal(g.field.heroRadius,c.heroRadius);
 // mob bodies are data too (design mob_body_sizes 2026-11-30): small 0.29 m, large / elite 0.43 m diameter
 assert.deepEqual(c.mobRadius,{small:14.5,large:21.5,elite:21.5});assert.deepEqual(CHAPTER1_DEF.mobRadius_m,{small:.145,large:.215,elite:.215});
 for(const m of g.field.mobs)assert.equal(m.radius,c.mobRadius[m.kind]);assert(g.field.mobs.some(m=>m.kind==='small')&&g.field.mobs.some(m=>m.kind==='large'));
});

test('1b (M2): every ticket pays whole xp and gold (rounded once in regionReward); the chances stay exact',()=>{
 for(const r of CHAPTER1_DEF.regions){const t=regionReward(CHAPTER1_DEF,r.id);assert(Number.isInteger(t.xp)&&Number.isInteger(t.gold),r.id+' '+t.xp+' / '+t.gold);}
 assert.equal(regionReward(CHAPTER1_DEF,'a3').xp,440);assert.equal(regionReward(CHAPTER1_DEF,'a3').itemP,.25*.55);
 for(const choice of [1,2,3]){const {g}=autoRun(SEED[choice]);for(const s of g.route.settled)assert(Number.isInteger(s.xp)&&Number.isInteger(s.gold));
  assert(JSON.stringify((g.view() as any).route.settled).match(/"xp":\d+,"gold":\d+,/g)!.length===3);}
});

test('1b: chapter 1 event clock is "started" (design 2026-11-30): it keeps counting outside the circle, pause excluded (1b-5)',()=>{
 const c=chapterOne(),E=c.events['a2-brace'];assert.equal(E.clock,'started');
 const g=chapterRun(111,SEED[2],c);for(let t=0;t<20000&&g.route.events['a2-brace'].state!=='running';t++)tick(g,AUTO);
 const st=g.route.events['a2-brace'];assert.equal(st.state,'running');const out={x:E.at.x-1000,y:E.at.y};
 assert.equal(g.phase,'event');assert.equal((g.view() as any).objective.kind,'event');
 let i=0;while(dist(g.hero,E.at)<=E.radius+1&&i++<200)tick(g,toward(g,out));const a1=st.activeTime;for(let k=0;k<50;k++)tick(g,toward(g,out));
 assert(dist(g.hero,E.at)>E.radius);assert(Math.abs(st.activeTime-(a1+1))<1e-9,'started clock runs outside: '+(st.activeTime-a1));
 assert.equal(g.phase,'event','still the event phase outside the circle');
 for(let k=0;k<100;k++)tick(g,{...AUTO,paused:true});assert(Math.abs(st.activeTime-(a1+1))<1e-9,'pause still excluded');
 // walk back in (TD 1c S5): the clock carries on from where it was, it never restarts or drops
 let prev=st.activeTime,j=0;while(dist(g.hero,E.at)>E.radius&&j++<400){tick(g,toward(g,E.at));assert(st.activeTime>=prev);prev=st.activeTime;}
 assert(dist(g.hero,E.at)<=E.radius,'back inside');assert.equal(st.state,'running');assert(st.activeTime>a1+1,'re-entry continues: '+st.activeTime);
 tick(g,AUTO);assert(st.activeTime>prev,'still counting inside');
 let k=0;while(st.state==='running'&&k++<2000)tick(g,AUTO);assert.equal(st.state,'done');assert.equal(g.route.flaskBonus,4);
 for(let k=0;k<20000&&g.route.tile==='A';k++)tick(g,AUTO);assert.equal(g.route.tile,'B');assert(Math.abs(st.doneAt!-st.startedAt!-11.98)<.02+1e-9);
});

// ---- map collision plan 2 (maintenance/chapter1-map-collision-20261130): walk band = dirt + margin, props block ----
const K=(x:number,z:number)=>{const o=CHAPTER1_DEF.tiles[0].origin_m!;return {x:(o[0]+x)*100,y:5000+(o[1]+z)*100};};
test('2안: manual play walks past the dirt into the margin (ridge 1.9 + 1.5 m); AUTO keeps the dirt centerline',()=>{
 const c=chapterOne(),S=c.tiles.A.markers.S,P1=c.tiles.A.markers.P1,dx=P1.x-S.x,dy=P1.y-S.y,l=Math.hypot(dx,dy);
 const g=chapterRun(111,SEED[1]);tick(g,{x:0,y:0,auto:false,readyTile:'A'});
 for(let i=0;i<200;i++){tick(g,{x:-dy/l,y:dx/l,auto:false,readyTile:'A'});assert(g.field.walk.excess(g.hero.x,g.hero.y,20)<=1e-6);}
 const off=segmentDistance(g.hero,S,P1);assert(off>c.corridors.ridge.halfWidth-20+100,'past the dirt edge: '+off);
 assert(off<=c.corridors.ridge.halfWidth+c.corridors.ridge.margin-20+1e-6,'not past the margin: '+off);
 assert(off>=c.corridors.ridge.halfWidth+c.corridors.ridge.margin-20-8,'reaches the margin edge: '+off);
 // the ridge margin is clipped to tile X >= 37 (dry east bank at S): the other side stops at X 37
 const g2=chapterRun(111,SEED[1]);tick(g2,{x:0,y:0,auto:false,readyTile:'A'});for(let i=0;i<200;i++)tick(g2,{x:dy/l,y:-dx/l,auto:false,readyTile:'A'});
 assert(g2.hero.x>=K(37,0).x-1e-6&&g2.hero.x<K(37,0).x+8,'stops at the X 37 clip: '+g2.hero.x);
});

test('2안: a prop in the margin blocks the body (shrub csv-20 by P1, fence rail csv-3 by W0)',()=>{
 const sh=K(45.37,40.02);let g=autoUntil(SEED[1],g=>g.route.packs.P1==='cleared'&&!g.hero.motion);let min=Infinity;
 for(let i=0;i<300;i++){tick(g,toward(g,sh));min=Math.min(min,dist(g.hero,sh));assert(g.field.walk.excess(g.hero.x,g.hero.y,20)<=1e-6);}
 assert(min>=90+20-1e-6&&min<90+20+8,'stops at the shrub (0.9 m + body 0.2 m): '+min);
 // a2: past W0's north side the hero walks in the margin south into the csv-3 rail (circle chain r 0.15 m)
 g=autoUntil(SEED[2],g=>g.route.region==='a2'&&g.route.closed.includes('ridge')&&!g.hero.motion);const W=K(55,31);for(let i=0;i<200;i++)tick(g,toward(g,W));
 const a=K(54.66,26.78),b=K(54.54,28.98),c=chapterOne();min=Infinity;let marginTicks=0;
 for(let i=0;i<300;i++){tick(g,toward(g,K(54.6,27.9)));min=Math.min(min,segmentDistance(g.hero,a,b));if(corridorExcess(c.corridors.a2,g.hero.x,g.hero.y,20)>0)marginTicks++;}
 assert(min>=15+20-1e-6&&min<15+20+8,'stops at the rail: '+min);assert(marginTicks>0,'reached the rail through the margin');
});

test('2안: no margin within 6.5 m of F (inclusive): the dirt is the edge there, the margin starts past the cut',()=>{
 const c=chapterOne(),F=c.tiles.A.markers.F,P2=c.tiles.A.markers.P2,g=chapterRun(111,SEED[1]),w=g.field.walk;
 const dx=P2.x-F.x,dy=P2.y-F.y,l=Math.hypot(dx,dy),n={x:-dy/l,y:dx/l};
 // a point 0.5 m past the ridge dirt (body included): outside the walk band at 5 m from F, inside at 8 m
 const at=(s:number,off:number)=>({x:F.x+dx/l*s+n.x*off,y:F.y+dy/l*s+n.y*off}),edge=c.corridors.ridge.halfWidth-20+50;
 for(const sgn of [1,-1]){const p5=at(500,sgn*edge),p8=at(800,sgn*edge);
  assert(w.excess(p5.x,p5.y,20)>0,'5 m from F: no margin ('+sgn+')');assert(w.baseExcess(p5.x,p5.y,20)>0);
  assert(w.excess(p8.x,p8.y,20)<=0,'8 m from F: margin ('+sgn+')');}
 // the cut is inclusive: a point exactly 6.5 m from F has no margin
 const q=at(Math.sqrt(650*650-edge*edge),edge);assert(Math.abs(dist(q,F)-650)<1e-6);assert(w.excess(q.x,q.y,20)>0);
 // by hand near F: the stick pushed sideways stays on the dirt inside the cut
 const h=autoUntil(SEED[1],g=>g.route.packs.P2==='cleared'&&dist(g.hero,F)<300&&!g.hero.motion);
 for(let i=0;i<150;i++){tick(h,{x:n.x,y:n.y,auto:false,readyTile:'A'});if(h.phase==='fork')break;if(dist(h.hero,F)<600)assert(corridorExcess(c.corridors.ridge,h.hero.x,h.hero.y,20)<=1e-6);}
});

test('2안: the margin never leads into a closed (or not yet picked) branch: every margin-only point belongs to an open region',()=>{
 const c=chapterOne(),tileRegions=['ridge','a1','a2','a3','joinA'],b=c.tiles.A.bounds!;
 const check=(g:ChapterRunEngine,what:string)=>{const w=g.field.walk,open=g.route.openRegions();let marginOnly=0;
  for(let x=b.minX;x<=b.maxX;x+=25)for(let y=b.minY;y<=b.maxY;y+=25){if(w.excess(x,y,20)>0||w.baseExcess(x,y,20)<=0)continue;marginOnly++;
   // a margin point may touch a closed band only where an open band is at least as deep (the base bands meet at F and J)
   const deepest=Math.min(...open.map(r=>corridorExcess(c.corridors[r],x,y,0)));
   for(const r of tileRegions)if(!open.includes(r))assert(corridorExcess(c.corridors[r],x,y,0)>deepest,what+': margin point in the base band of '+r);
   const own=tileRegions.reduce((a,r)=>corridorExcess(c.corridors[r],x,y,0)<corridorExcess(c.corridors[a],x,y,0)?r:a);assert(open.includes(own),what+': owner '+own);}
  return marginOnly;};
 // before the pick (ridge only), right after the pick (ridge kept until past F), after the ridge closed
 const n0=check(chapterRun(111,SEED[1]),'ridge only');assert(n0>1000,'margin points '+n0);
 for(const choice of [1,2,3] as const){const branch=['a1','a2','a3'][choice-1];
  check(autoUntil(SEED[choice],g=>g.route.region===branch),branch+' picked');check(autoUntil(SEED[choice],g=>g.route.closed.includes('ridge')),branch+' ridge closed');}
 // dynamic: after the pick, pushing into each closed branch reaches no farther than with the margins off (base bands only)
 const noMargin=JSON.parse(JSON.stringify(CHAPTER1_DEF));for(const k of Object.keys(noMargin.tiles[0].walk.margin_m))noMargin.tiles[0].walk.margin_m[k]=0;
 const flat=compileChapter(noMargin);
 const reach=(chapter:any,choice:number,other:string)=>{const g=chapterRun(111,SEED[choice],chapter),branch=['a1','a2','a3'][choice-1];
  for(let t=0;t<20000&&!(g.route.region===branch&&g.route.closed.includes('ridge')&&!g.hero.motion);t++)tick(g,AUTO);
  const pts=chapter.corridors[other].points,tgt=pts[1];let far=0;
  for(let i=0;i<600;i++){tick(g,toward(g,tgt));if(corridorExcess(chapter.corridors[other],g.hero.x,g.hero.y,0)<=0)far=Math.max(far,project(pts,g.hero).s);}return far;};
 const rows:any[]=[];
 for(const choice of [1,2,3]){for(const other of ['a1','a2','a3'].filter((_,i)=>i!==choice-1)){const m=reach(c,choice,other),f=reach(flat,choice,other);rows.push({choice,into:other,margin_m:m/100,base_m:f/100});
  assert(m<=f+8,`choice ${choice} into ${other}: ${m} with margins vs ${f} without`);assert(m<=c.forks.A.radius+c.corridors[other].halfWidth,`choice ${choice} into ${other}: ${m}`);}}
 console.log(JSON.stringify({closedBranchReach:rows}));
});

test('2안: the tile map carries the walk margins, the fork cut and the scenery edits for Unity (sent once per tile)',()=>{
 const g=chapterRun(111,SEED[1]),map:any=g.map,c=chapterOne();
 assert.deepEqual(map.corridors.map((k:any)=>[k.region,k.halfWidth,k.margin]),[['ridge',190,150],['a1',160,120],['a2',185,150],['a3',170,130],['joinA',220,80]]);
 assert.deepEqual(map.marginCuts,[{...c.tiles.A.markers.F,radius:650}]);
 assert.deepEqual([map.dressing.hide.length,map.dressing.move.length,map.dressing.groundDecor.length,map.dressing.gates.length],[28,7,5,4]);
 assert.equal(map.obstacles.length,c.tiles.A.obstacles.length);assert.equal(map.obstacles.filter((o:any)=>o.height!==undefined).length,c.def.tiles[0].props.length);
});
