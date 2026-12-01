import test from 'node:test';import assert from 'node:assert/strict';
import arena from '../../src/lib/generated/zone-ten-arena.json';
import {UnityBossEngine,KIT_BOSS_SCALE,KIT_BOSS_LEASH} from '../../src/lib/rpg-unity-boss-engine';
import {MountSundayEngine} from '../../src/lib/rpg-mount-sunday-engine';
import {BOSS_CONTACT} from '../../src/lib/rpg-boss-contact';
import {SOURCE_TRAVERSAL as p} from '../../src/lib/rpg-traversal-profile';
import {PINK_IAI} from '../../src/lib/rpg-hero-kit-iai';
import {ZONE_TEN_INNER_ROCKS as ROCKS,ZONE_TEN_INNER_ROCK_PREFIX,arenaObstacles} from '../../src/lib/rpg-zone-ten-rocks';
import {DETOUR_RULES,detourGroups,detourDirection} from '../../src/lib/rpg-obstacle-detour';
// Zone-10 arena inner rocks + walking round them (2026-11-30, maintenance/phone-feedback-20261130/BRIEF_STORM_BOSSROCKS_KO.md B).
const C=arena.center,S=KIT_BOSS_SCALE,BOSS_GROW=100*S,REACH=190*S,DT=.02,idle={x:0,y:0,auto:false};
const inner=(o:any)=>String(o.source).startsWith(ZONE_TEN_INNER_ROCK_PREFIX);
// The four groups (rocks that touch), each as its centre and its rocks.
const GROUPS=detourGroups(arenaObstacles(arena).filter(inner),0).map(g=>({x:g.members.reduce((s,m)=>s+m.x,0)/g.members.length,y:g.members.reduce((s,m)=>s+m.y,0)/g.members.length,n:g.members.length}));
function kitBoss(){const b:any=new UnityBossEngine(111,{slimeCount:0,bossHP:2000,playerHP:100000},arena);b.traversal=p;b.enterArena(false);b.heroKit=PINK_IAI;b.step(DT,idle);return b;}
function place(a:any,x:number,y:number,b?:any){a.x=x;a.y=y;if(b)a.elevation=b.groundAt(x,y);}
// Behind group k as seen from the arena centre: the hero `out` cm past the group centre, the boss `back` cm before it (same line).
function behind(k:number,out:number,back:number){const g=GROUPS[k],r=Math.hypot(g.x-C.x,g.y-C.y),u={x:(g.x-C.x)/r,y:(g.y-C.y)/r};
 return {hero:{x:g.x+u.x*out,y:g.y+u.y*out},boss:{x:g.x-u.x*back,y:g.y-u.y*back},u};}
const straight=(a:any,g:any)=>{const dx=g.x-a.x,dy=g.y-a.y,d=Math.hypot(dx,dy);return d>1e-6?{x:dx/d,y:dy/d}:{x:0,y:0};};

test('1. data: nine rocks in four groups join the arena obstacles once; ground, sizes and spacing keep the walks open',()=>{
 const all=arenaObstacles(arena),rocks=all.filter(inner);assert.equal(rocks.length,9);assert.equal(all.length,arena.obstacles.length+9);
 assert.deepEqual(all.slice(0,arena.obstacles.length),arena.obstacles,'the boundary boulders first, unchanged');
 assert.equal(GROUPS.length,4);assert.deepEqual(GROUPS.map(g=>g.n).sort(),[2,2,2,3]);
 assert.equal(arenaObstacles({...arena,revision:'other'}),arena.obstacles,'another arena revision keeps its own obstacles');
 const b=kitBoss();assert.equal(b.map.obstacles.filter(inner).length,9,'the engine uses them');
 for(const o of rocks){assert.ok(Math.abs(o.baseElevation-(b.groundAt(o.x,o.y)-14))<1,'sunk 14 cm into the floor like the boulders: '+o.source);
  const ext=Math.hypot(o.x-C.x,o.y-C.y)+o.radius;assert.ok(ext+BOSS_GROW<KIT_BOSS_LEASH.radius,'the leash ring stays clear of the boss-grown rock: '+ext);
  assert.ok(o.radius>=30&&o.height>=80,'big enough to stand behind');}
 for(const a of rocks)for(const c of rocks){if(a===c)continue;const gap=Math.hypot(a.x-c.x,a.y-c.y)-a.radius-c.radius;
  const same=detourGroups(rocks,0).some(g=>g.members.some(m=>m.x===a.x&&m.y===a.y)&&g.members.some(m=>m.x===c.x&&m.y===c.y));
  if(!same)assert.ok(gap>2*(BOSS_GROW+DETOUR_RULES.pad),'groups apart: the boss passes between them ('+gap.toFixed(0)+' cm)');}
 // Boss start, hero arena entry walk (x 2400 -> 2700) and the line between them are clear.
 const near=(x:number,y:number,r:number)=>rocks.some(o=>Math.hypot(o.x-x,o.y-y)<o.radius+r);
 assert.ok(!near(arena.boss.x,arena.boss.y,BOSS_CONTACT.bodyRadius*S+20),'boss start');for(let x=2400;x<=3700;x+=10)assert.ok(!near(x,C.y,BOSS_CONTACT.heroRadius+40),'entry line at '+x);
 // The boss walking groups: the inner rocks only (the boulder ring is one wall-sized group and is left out).
 assert.equal(detourGroups(b.map.obstacles,BOSS_GROW).length,4);
});

test('2. boss walks round a rock group to a hero standing behind it (every group); straight walking stays stuck on it',()=>{
 for(let k=0;k<4;k++){const run=(detour:boolean)=>{const b=kitBoss(),s=behind(k,115,190);place(b.hero,s.hero.x,s.hero.y,b);place(b.boss,s.boss.x,s.boss.y,b);
   if(!detour)b.detour=(a:any,g:any)=>straight(a,g);b.bossIdleUntil=0;b.bossChaseUntil=b.bossAt=1e9;let best=Infinity,walkStill=0;
   for(let i=0;i<500;i++){const q={x:b.boss.x,y:b.boss.y};b.step(DT,idle);best=Math.min(best,Math.hypot(b.hero.x-b.boss.x,b.hero.y-b.boss.y));
    if(b.boss.action==='walk'&&Math.hypot(b.boss.x-q.x,b.boss.y-q.y)<.2*110*DT)walkStill++;
    assert.ok(Math.hypot(b.boss.x-C.x,b.boss.y-C.y)<=KIT_BOSS_LEASH.radius+1e-6,'leash kept');}
   return {best,walkStill,hp:b.hero.hp};};
  const go=run(true),old=run(false);
  assert.ok(Math.hypot(behind(k,115,190).hero.x-C.x,behind(k,115,190).hero.y-C.y)<KIT_BOSS_LEASH.radius,'the hero stands inside the leash');
  assert.ok(go.best<=REACH+1,`group ${k}: the boss reaches the hero (${go.best.toFixed(0)} cm)`);assert.equal(go.walkStill,0,'never walks in place');
  assert.ok(old.best>REACH+60,`group ${k}: straight walking cannot pass (${old.best.toFixed(0)} cm)`);assert.equal(old.walkStill,0,'stuck straight walker stands (idle), not walking in place');}
});

test('3. rune beams stop at the new rocks: a hero behind any group takes no line or ring tick; in the open the same beams tick',()=>{
 const ticks=(k:number,kind:'line'|'ring',rocks:boolean)=>{const b=kitBoss(),s=behind(k,115,170);if(!rocks)b.map={...b.map,obstacles:b.map.obstacles.filter((o:any)=>!inner(o))};
  place(b.hero,s.hero.x,s.hero.y,b);place(b.boss,s.boss.x,s.boss.y,b);b.bossIdleUntil=b.bossChaseUntil=b.bossAt=1e9;b.startBeams(kind);
  const end=b.beams[0].stopAt,seen=new Set<number>();let n=0,cut=Infinity;
  while(b.elapsed<end){b.step(DT,idle);place(b.hero,s.hero.x,s.hero.y,b);for(const f of b.fx)if(f.kind==='damage'&&f.target==='hero'&&!seen.has(f.id)){seen.add(f.id);n++;}
   if(kind==='line'&&b.beams.length)cut=Math.min(cut,b.view().beams[0].cut);}
  return {n,cut};};
 for(let k=0;k<4;k++){const line=ticks(k,'line',true),open=ticks(k,'line',false);
  assert.equal(line.n,0,`group ${k}: line beam blocked`);assert.ok(open.n>=10,`group ${k}: open line ticks ${open.n}`);assert.ok(line.cut<170+60,'the view cut ends at the rock: '+line.cut);
  assert.equal(ticks(k,'ring',true).n,0,`group ${k}: turning ring beams blocked every tick`);assert.ok(ticks(k,'ring',false).n>=5,`group ${k}: open ring ticks`);}
});

test('4. AUTO hero walks round a group to the boss behind it and cuts it; the boss is never left walking in place',()=>{
 for(let k=0;k<4;k++){const b=kitBoss(),s=behind(k,-170,-120);place(b.hero,s.boss.x,s.boss.y,b);place(b.boss,s.hero.x,s.hero.y,b);b.bossIdleUntil=b.bossChaseUntil=b.bossAt=1e9;
  const hp=b.boss.hp;let stuck=0;for(let i=0;i<400&&b.boss.hp===hp;i++){const q={x:b.hero.x,y:b.hero.y};b.step(DT,{x:0,y:0,auto:true});if(b.hero.action==='run1'&&Math.hypot(b.hero.x-q.x,b.hero.y-q.y)<p.run*DT*.3)stuck++;}
  assert.ok(b.boss.hp<hp,`group ${k}: the AUTO hero got round and hit the boss`);assert.equal(stuck,0,`group ${k}: no stuck running ticks`);}
});

test('5. AUTO zone-10 boss practice (kit, all tempos, skills on and off) still wins; nobody stands walking in place',()=>{
 const PRACTICE=['icespear','icenova','frostshot','stormcall','arc','spark'];
 for(const skills of [true,false])for(const tempo of [0,2]){const g:any=new MountSundayEngine(111,p,9);g.heroKit=PINK_IAI;g.kitTempo=tempo;g.syncBoss();
  if(skills)for(let i=0;i<6;i++){g.skillEnabled[i]=true;g.skillIds[i]=PRACTICE[i];}g.autoSkills=skills;let walkStill=0,prev:any=null;
  for(let t=0;t<30000&&g.status==='playing';t++){const input={x:0,y:0,auto:true,readyZone:9,readyBoss:true};g.acceptClientHints(input);g.step(DT,input);const b=g.bossEncounter;
   if(b&&b.room===1){if(prev&&b.boss.action==='walk'&&Math.hypot(b.boss.x-prev.x,b.boss.y-prev.y)<.2*110*DT)walkStill++;prev={x:b.boss.x,y:b.boss.y};}}
  assert.equal(g.status,'won',`skills ${skills} tempo ${tempo}`);assert.equal(walkStill,0);}
});

test('6. a knockback toward an inner rock stops before it, in the kernel and in the drawn path',()=>{
 for(let k=0;k<4;k++){const b=kitBoss(),g=GROUPS[k],r=Math.hypot(g.x-C.x,g.y-C.y),u={x:(g.x-C.x)/r,y:(g.y-C.y)/r};
  place(b.hero,g.x-u.x*150,g.y-u.y*150,b);place(b.boss,b.hero.x-u.x*150,b.hero.y-u.y*150,b);b.bossIdleUntil=b.bossChaseUntil=b.bossAt=1e9;
  b.warning={id:1,attackId:1,x:b.hero.x,z:b.hero.y-5000,radius:150,born:b.elapsed,explodeAt:b.elapsed+.01};let m:any=null;
  for(let i=0;i<40;i++){b.step(DT,idle);if(b.hero.motion?.kind==='knockback')m=b.hero.motion;}
  assert.ok(m,'knockback '+k);const free=(x:number,y:number)=>b.map.obstacles.every((o:any)=>Math.hypot(x-o.x,y-o.y)>=o.radius+18-1e-6);
  for(let f=0;f<=1;f+=.05)assert.ok(free(m.from.x+(m.to.x-m.from.x)*f,m.from.y+(m.to.y-m.from.y)*f),'drawn path clear of the rocks');
  assert.ok(Math.hypot(m.to.x-m.from.x,m.to.y-m.from.y)<200,'shortened by the rock');assert.ok(Math.hypot(b.hero.x-m.to.x,b.hero.y-m.to.y)<1e-6,'kernel ends where it is drawn');}
});

test('7. after the boss falls, AUTO walks round a rock between the hero and the village exit and arrives',()=>{
 const b:any=new UnityBossEngine(111,{slimeCount:0,bossHP:60},arena);b.enterArena();
 for(let i=0;i<5000&&!b.bossDefeated;i++)b.step(DT,{...idle,auto:true});assert.ok(b.bossDefeated);
 // Stand on the far side of the group nearest the exit direction, so the rock is between the hero and the first exit point.
 const e=arena.exitWaypoints[0],k=GROUPS.map((g,i)=>({i,d:Math.hypot(g.x-e.x,g.y-e.y)})).sort((a,c)=>a.d-c.d)[0].i,g=GROUPS[k],d=Math.hypot(e.x-g.x,e.y-g.y);
 place(b.hero,g.x-(e.x-g.x)/d*120,g.y-(e.y-g.y)/d*120,b);assert.ok(detourGroups(b.map.obstacles,BOSS_CONTACT.heroRadius).length===4);
 let stuck=0;for(let i=0;i<4000&&b.status==='playing';i++){const q={x:b.hero.x,y:b.hero.y};b.step(DT,{...idle,auto:true});if(b.hero.action==='run1'&&Math.hypot(b.hero.x-q.x,b.hero.y-q.y)<p.run*DT*.3)stuck++;}
 assert.equal(b.status,'won');assert.equal(stuck,0);
});

test('8. detourDirection: straight when clear, one side kept while the goal moves, goal inside a grown rock moved out',()=>{
 const groups=detourGroups([{x:0,y:0,radius:50}],20),memo={group:-1,side:1};
 assert.deepEqual(detourDirection({x:-300,y:200},{x:300,y:200},groups,memo),{x:1,y:0},'clear line: straight');assert.equal(memo.group,-1);
 const a=detourDirection({x:-300,y:5},{x:300,y:5},groups,memo);assert.equal(memo.group,0);assert.ok(a.y>0,'goal a little above: passes above');
 const b=detourDirection({x:-300,y:5},{x:300,y:-5},groups,memo);assert.ok(b.y>0,'the goal crossing below keeps the side');
 const inside=detourDirection({x:-300,y:0},{x:40,y:0},groups,{group:-1,side:1});assert.ok(Math.abs(Math.hypot(inside.x,inside.y)-1)<1e-9);
 const ring=detourGroups(arena.obstacles,BOSS_GROW);assert.equal(ring.length,0,'the boulder ring is a wall, not a group to walk round');
});
