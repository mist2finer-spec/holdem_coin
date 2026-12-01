import test from 'node:test';import assert from 'node:assert/strict';
import {ElementalCombat,sweepCircle,type ElementWorld,type ElementTarget,type ElementObstacle} from '../../src/lib/rpg-elemental-combat';
import {MountSundayEngine} from '../../src/lib/rpg-mount-sunday-engine';
import {REFERENCE_SKILLS,STORM_WALL,skillAim,stormGround} from '../../src/lib/rpg-reference-skills';
import {SOURCE_TRAVERSAL as p} from '../../src/lib/rpg-traversal-profile';
import {ChapterRunEngine} from '../../src/lib/chapter/chapter-run-engine';
import {UnityBossEngine} from '../../src/lib/rpg-unity-boss-engine';
import {PINK_IAI} from '../../src/lib/rpg-hero-kit-iai';
import zoneTenArena from '../../src/lib/generated/zone-ten-arena.json';
// Storm-call wall rule (2026-11-30, maintenance/phone-feedback-20261130/BRIEF_STORM_BOSSROCKS_KO.md A, user: "the storm never forms
// past a wall; with a wall it forms in front of it, overlapping is fine").
const S=REFERENCE_SKILLS.stormcall,DT=.02,idle={x:0,y:0,auto:false,readyZone:0,readyBoss:true};
const hero=(x=0,y=0,dx=1,dy=0)=>({x,y,direction:{x:dx,y:dy}});
function fixture(obstacles:ElementObstacle[]){const targets:ElementTarget[]=[],events:any[]=[],hits:number[]=[];
 const w:ElementWorld={targets,obstacles,ground:()=>0,emit:e=>events.push(e),damage:(t,d)=>{t.hp-=d;hits.push(t.id);},impulse:()=>{}};
 const target=(id:number,x:number,y=0)=>{const t={id,x,y,elevation:0,hp:1000,radius:12.5,bodyHeight:31};targets.push(t);return t;};
 return {w,events,hits,fx:new ElementalCombat(),target};}
const run=(f:ReturnType<typeof fixture>,seconds:number)=>{for(let i=1;i<=Math.round(seconds/DT);i++)f.fx.step(i*DT,DT,f.w);};

test('1. a target behind a wall: the storm forms pad cm before the wall surface, the target behind takes 0, one in front is hit',()=>{
 const wall={x:300,y:0,radius:40},f=fixture([wall]),behind=f.target(1,360),front=f.target(2,200,60);
 const c=skillAim(hero(),[behind],S,130,()=>false,[wall]);
 assert.ok(Math.abs(c.x-(300-40-STORM_WALL.pad))<1e-9&&Math.abs(c.y)<1e-9,'in front of the wall on the hero -> target line: '+JSON.stringify(c));
 assert.ok(Math.hypot(behind.x-c.x,behind.y-c.y)<=S.radius,'the hidden target is inside the storm radius');
 f.fx.cast(S.id,1,{x:0,y:0,elevation:0},{...c,elevation:0},0,1,S.damage,f.w);run(f,.1);
 assert.equal(behind.hp,1000,'the wall shields it');assert.equal(front.hp,1000-S.damage,'the open side is hit');
 const strike=f.events.find(e=>e.kind==='elemental-strike');assert.equal(strike.blocked,false);assert.equal(strike.x,c.x);
});

test('2. no wall on the way: the point is the old one (target in sight, ahead along the facing, obstacles off the line)',()=>{
 const off=[{x:150,y:200,radius:60},{x:-300,y:0,radius:50}],t={x:400,y:30,hp:1};
 assert.deepEqual(skillAim(hero(),[t],S,130,undefined,off),{x:400,y:30});
 assert.deepEqual(skillAim(hero(),[t],S,130,()=>true,[]),skillAim(hero(),[t],S,130,()=>true));
 assert.deepEqual(skillAim(hero(0,0,0,1),[],S,88,undefined,off),{x:0,y:88},'no target: ahead along the facing');
 assert.deepEqual(skillAim(hero(0,0,0,1),[],S,88,undefined,off),skillAim(hero(0,0,0,1),[],S,88));
 // Other skills ignore the obstacles (their own flight / throw rules stop them).
 const lb=REFERENCE_SKILLS.lightningball;assert.deepEqual(skillAim(hero(),[t],lb,130,undefined,[{x:200,y:15,radius:30}]),skillAim(hero(),[t],lb,130));
});

test('3. minimum distance: never nearer than minAhead unless the surface is nearer (then 1 cm before it)',()=>{
 const at=(surface:number)=>stormGround({x:0,y:0},{x:500,y:0},[{x:surface+30,y:0,radius:30}]).x;
 assert.ok(Math.abs(at(23)-22)<1e-9,'hugging the wall (hero radius 22): 1 cm before the surface');
 assert.ok(Math.abs(at(50)-STORM_WALL.minAhead)<1e-9,'wall surface at 50 cm: minAhead 45');
 assert.ok(Math.abs(at(100)-(100-STORM_WALL.pad))<1e-9,'wall surface at 100 cm: 15 cm before it');
 assert.ok(Math.abs(stormGround({x:0,y:0},{x:30,y:0},[{x:300,y:0,radius:30}]).x-30)<1e-9,'a near aim in front of the wall stays');
});

test('4. box obstacles: the pre-tested sweep gives the same point as a full scan of every obstacle',()=>{
 let seed=4242;const rnd=()=>(seed=(seed*1103515245+12345)%2147483648)/2147483648;let clipped=0;
 for(let n=0;n<3000;n++){
  const a={x:rnd()*2000-1000,y:rnd()*2000-1000},len=rnd()*600,ang=rnd()*Math.PI*2,b={x:a.x+Math.cos(ang)*len,y:a.y+Math.sin(ang)*len};
  // Obstacles around the segment's bounding box, many just outside / on its edges.
  const obstacles=Array.from({length:10},()=>({x:Math.min(a.x,b.x)-60+rnd()*(Math.abs(b.x-a.x)+120),y:Math.min(a.y,b.y)-60+rnd()*(Math.abs(b.y-a.y)+120),radius:5+rnd()*60}))
   .filter(o=>Math.hypot(o.x-a.x,o.y-a.y)>o.radius);
  let f=Infinity;for(const o of obstacles)f=Math.min(f,sweepCircle(a,b,o,o.radius));
  const d=Math.hypot(b.x-a.x,b.y-a.y),k=f<=1&&d>1e-6?Math.max(0,f*d-STORM_WALL.pad,Math.min(STORM_WALL.minAhead,f*d-1))/d:1;
  const want={x:a.x+(b.x-a.x)*k,y:a.y+(b.y-a.y)*k},got=stormGround(a,b,obstacles);if(k<1)clipped++;
  assert.ok(Math.abs(got.x-want.x)<1e-9&&Math.abs(got.y-want.y)<1e-9,'case '+n);
  for(const o of obstacles)assert.ok(Math.hypot(got.x-o.x,got.y-o.y)>=o.radius-1e-9||k===0,'never inside an obstacle (case '+n+')');
 }
 assert.ok(clipped>500,'cases cover clipped points: '+clipped);
});

test('5. chain (variant 2) skips targets behind a wall; side strikes (variant 3) stop in front of it',()=>{
 const wall={x:120,y:0,radius:30},a=fixture([wall]);a.target(1,0);const hidden=a.target(2,250),open=a.target(3,-200);
 a.fx.cast(S.id,2,{x:-400,y:0,elevation:0},{x:0,y:0,elevation:0},0,1,S.damage,a.w);run(a,.6);
 assert.equal(hidden.hp,1000,'no chain through the wall');assert.equal(open.hp,1000-S.damage,'the open one is chained');
 const b=fixture([wall]);b.fx.cast(S.id,3,{x:-400,y:0,elevation:0},{x:0,y:0,elevation:0},0,1,S.damage,b.w);run(b,.8);
 const east=b.events.filter(e=>e.kind==='elemental-strike'&&Math.abs(e.z)<1e-9&&e.x>1);
 assert.equal(east.length,1);assert.ok(Math.abs(east[0].x-(120-30-STORM_WALL.pad))<1e-9,'east side strike before the wall: '+east[0].x);
 const west=b.events.find(e=>e.kind==='elemental-strike'&&Math.abs(e.z)<1e-9&&e.x<-1);assert.ok(Math.abs(west.x+145)<1e-9,'open sides keep 145 cm');
});

// Mount zone 1 (no obstacles of its own) with one test wall, as test-projectile-obstacles 7.
function mount(wall:ElementObstacle[]){const g:any=new MountSundayEngine(111,p,0);g.skillEnabled[0]=true;g.skillIds[0]='stormcall';g.acceptClientHints({readyZone:0});
 g.spawned=30;g.mobs=[];const zone={...g.zone,obstacles:wall.map(o=>({...o,x:g.hero.x+o.x,y:g.hero.y+o.y}))};Object.defineProperty(g,'zone',{value:zone});return g;}
function mob(g:any,id:number,dx:number,dy=0):any{const h=g.hero,x=h.x+dx,y=h.y+dy,m:any={id,species:1003,room:g.room,x,y,elevation:g.groundAt(x,y),hp:900,maxHP:900,radius:12.5,bodyHeight:31,state:'walk',facing:-1,nextAttack:1e9,frozenUntil:1e9};g.mobs.push(m);return m;}
test('6. engine: a cast at a mob behind a wall locks motion.target in front of the wall, the strike lands there, the mob keeps its HP',()=>{
 const g=mount([{x:200,y:0,radius:35}]),h0={x:g.hero.x,y:g.hero.y},hidden=mob(g,1,300);
 assert.equal(g.autoSkillSlot(),-1,'AUTO still saves the skill (nothing in sight)');
 assert.equal(g.command({...idle,skill:0}),true);const target={...g.hero.motion.target};
 assert.ok(Math.abs(target.x-(h0.x+200-35-STORM_WALL.pad))<1e-6&&Math.abs(target.y-h0.y)<1e-6,'motion.target in front of the wall: '+JSON.stringify(target));
 const seen:any[]=[];for(let i=0;i<80;i++){g.step(DT,idle);seen.push(...g.fx);}
 const strike=seen.find(f=>f.kind==='elemental-strike');assert.ok(strike,'struck');assert.equal(strike.x,target.x);assert.equal(strike.z,target.y);
 assert.equal(hidden.hp,900);
 const open=mount([{x:200,y:0,radius:35}]),seen2=mob(open,2,0,150);assert.equal(open.command({...idle,skill:0}),true);
 assert.deepEqual({x:open.hero.motion.target.x,y:open.hero.motion.target.y},{x:seen2.x,y:seen2.y},'a mob in sight: its own point, as before');
});

test('7. walk-area edge (chapter field boundary props): the point stops pad cm before the edge, nearer of edge and obstacle wins',()=>{
 const past=(x:number)=>x>200,at=(aim:number,obstacles:ElementObstacle[]=[])=>stormGround({x:0,y:0},{x:aim,y:0},obstacles,STORM_WALL,past).x;
 assert.ok(Math.abs(at(500)-(200-STORM_WALL.pad))<.1,'edge at 200: '+at(500));
 assert.equal(at(180),180,'an aim inside the walk area stays');
 assert.ok(Math.abs(at(500,[{x:150,y:0,radius:20}])-(130-STORM_WALL.pad))<1e-9,'the obstacle surface (130) is nearer than the edge');
 assert.equal(stormGround({x:300,y:0},{x:600,y:0},[],STORM_WALL,past).x,600,'from outside: unchanged (no wall in front)');
 assert.ok(Math.abs(stormGround({x:0,y:0},{x:500,y:0},[],STORM_WALL,x=>x>30).x-29)<.1,'edge 30 cm ahead: 1 cm before it (29)');
 // Engine: chapter tile A start, a mob 390 cm out across the corridor edge (190 + margin 150 from the line), in sight and in the kit
 // storm reach (407).
 const g=new ChapterRunEngine(111),f:any=g.field,h=f.hero,c=g.chapter.corridors[g.route.region].points,ux=c[1].x-c[0].x,uy=c[1].y-c[0].y,L=Math.hypot(ux,uy),nx=-uy/L,ny=ux/L;
 f.skillEnabled[0]=true;f.skillIds[0]='stormcall';f.resources.mana=1000;f.cooldowns[0]=0;
 for(const m of f.mobs)m.dormant=true;
 const mob={id:999,species:1003,room:f.room,x:h.x+nx*390,y:h.y+ny*390,elevation:0,hp:900,maxHP:900,radius:12.5,bodyHeight:31,state:'walk',facing:-1,nextAttack:1e9,frozenUntil:1e9,dormant:false};
 f.mobs.push(mob);assert.ok(f.walk.excess(mob.x,mob.y,0)>0,'the mob stands past the walk edge');
 assert.equal(f.command({x:0,y:0,auto:false,readyTile:'A',skill:0}),true);const t=f.hero.motion.target,d=Math.hypot(t.x-h.x,t.y-h.y);
 assert.ok(Math.abs(d-(340-STORM_WALL.pad))<.5,'stopped short of the mob: '+d);
 assert.ok(Math.abs((t.x-h.x)*ny-(t.y-h.y)*nx)<1e-6,'on the hero -> mob line');
 assert.ok(f.walk.excess(t.x,t.y,0)<=0&&f.walk.excess(h.x+nx*(d+STORM_WALL.pad+1),h.y+ny*(d+STORM_WALL.pad+1),0)>0,'pad cm inside the edge');
});

// combo6-boundary (2026-11-30, BRIEF_COMBO6_BOUNDARY_KO.md 2부 "props too"): the zone-10 arena edge is a wall the hero cannot cross, so
// a storm cast toward it stops pad cm inside the arena circle (before: only the arena's obstacle circles were passed to skillAim).
test('8. boss arena: the arena edge stops the storm point pad cm inside; obstacles still win when nearer; legacy (no arena) unchanged',()=>{
 const make=(obstacles:any[]|null)=>{const b:any=new UnityBossEngine(111,{slimeCount:0,bossHP:2000,playerHP:100000},zoneTenArena);b.traversal=p;b.enterArena(false);
  b.heroKit=PINK_IAI;b.bossIdleUntil=b.bossChaseUntil=b.bossAt=1e9;if(obstacles)b.map={...b.map,obstacles};
  b.skillEnabled[0]=true;b.skillIds[0]='stormcall';b.resources.mana=1000;b.cooldowns[0]=0;return b;};
 const A=zoneTenArena.center,R=zoneTenArena.radius;
 const cast=(b:any,dist:number)=>{b.boss.x=A.x-R*.8;b.boss.y=A.y;b.hero.x=A.x+dist;b.hero.y=A.y;b.hero.elevation=b.groundAt(b.hero.x,b.hero.y);b.hero.direction={x:1,y:0};
  assert.equal(b.command({...idle,skill:0}),true);return b.hero.motion.target;};
 // no target in reach (boss parked across the arena): the kit aims 88 cm ahead along the facing (PINK_IAI storm-call override)
 const ahead=PINK_IAI.skill.overrides['storm-call'].ahead!,near=R-80;
 const t=cast(make([]),near);assert.ok(ahead>80,'the aim lands past the edge');
 assert.ok(Math.abs(t.x-(A.x+R-STORM_WALL.pad))<.2&&Math.abs(t.y-A.y)<1e-9,'pad cm inside the arena edge: '+JSON.stringify(t)+' edge '+(A.x+R));
 const open=cast(make([]),0);assert.ok(Math.abs(open.x-(A.x+ahead))<1e-9,'from the centre: the kit aim as before');
 const rock={x:A.x+R-80+60,y:A.y,radius:5},hit=cast(make([rock]),near),want=stormGround({x:A.x+near,y:A.y},{x:A.x+near+ahead,y:A.y},[rock]).x;
 assert.ok(Math.abs(hit.x-want)<1e-9&&want<A.x+R-STORM_WALL.pad-1,'the nearer rock surface wins: '+hit.x);
 const legacy:any=new UnityBossEngine(111,{slimeCount:0,bossHP:2000,playerHP:100000});assert.equal(legacy.outsideArena(1e6,1e6,0),false,'no arena: no edge');
});
