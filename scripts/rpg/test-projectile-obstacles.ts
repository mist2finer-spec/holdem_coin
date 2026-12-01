import test from 'node:test';import assert from 'node:assert/strict';
import {ElementalCombat,sweepCircle,sweepBoxMiss,obstacleSweep,elementLineClear,type ElementWorld,type ElementTarget,type ElementObstacle} from '../../src/lib/rpg-elemental-combat';
import {MountSundayEngine} from '../../src/lib/rpg-mount-sunday-engine';
import {REFERENCE_SKILLS,skillTarget} from '../../src/lib/rpg-reference-skills';
import {SOURCE_TRAVERSAL as p} from '../../src/lib/rpg-traversal-profile';
// Projectile rule (2026-11-30, maintenance/phone-feedback-20261130 brief A, user: "an obstacle is where the range ends"):
// every kernel obstacle stops a projectile at its surface and blocks sight, at any height; the box pre-test changes no answer.
const LB=REFERENCE_SKILLS.lightningball,ARC=REFERENCE_SKILLS.arcdischarge,DT=.02,idle={x:0,y:0,auto:false,readyZone:0,readyBoss:true};
function fixture(obstacles:ElementObstacle[]){const targets:ElementTarget[]=[],events:any[]=[],hits:any[]=[];
 const w:ElementWorld={targets,obstacles,ground:()=>0,emit:e=>events.push(e),damage:(t,d)=>{t.hp-=d;hits.push(t.id);},impulse:()=>{}};
 const target=(id:number,x:number,y=0)=>{const t={id,x,y,elevation:0,hp:1000,radius:12.5,bodyHeight:31};targets.push(t);return t;};
 return {w,events,hits,fx:new ElementalCombat(),target};}
function run(f:ReturnType<typeof fixture>,from:number,seconds:number){for(let i=1;i<=Math.round(seconds/DT);i++)f.fx.step(from+i*DT,DT,f.w);}
const origin={x:0,y:0,elevation:0};

test('1. box pre-test: a skipped obstacle never has a finite sweep, and the first hit / sight answer equals the full scan',()=>{
 let seed=12345;const rnd=()=>(seed=(seed*1103515245+12345)%2147483648)/2147483648;let skipped=0,hitsSeen=0;
 for(let n=0;n<4000;n++){
  const a={x:rnd()*2000-1000,y:rnd()*2000-1000,elevation:30},len=rnd()<.2?0:rnd()*600,ang=rnd()*Math.PI*2,b={x:a.x+Math.cos(ang)*len,y:a.y+Math.sin(ang)*len,elevation:30};
  const obstacles=Array.from({length:12},()=>({x:a.x+rnd()*1200-600,y:a.y+rnd()*1200-600,radius:5+rnd()*120}));const pad=rnd()*30;
  for(const o of obstacles)if(sweepBoxMiss(a,b,o,o.radius+pad)){skipped++;assert.equal(sweepCircle(a,b,o,o.radius+pad),Infinity);}
  let full=Infinity,who:ElementObstacle|undefined;for(const o of obstacles){const t=sweepCircle(a,b,o,o.radius+pad);if(t<full){full=t;who=o;}}
  const fast=obstacleSweep(a,b,obstacles,pad);assert.equal(fast.fraction,full);assert.equal(fast.wall,who);if(who)hitsSeen++;
  assert.equal(elementLineClear(a,b,obstacles),!obstacles.some(o=>Number.isFinite(sweepCircle(a,b,o,o.radius+2))));
 }
 assert.ok(skipped>20000&&hitsSeen>500,`cases cover both sides (skipped ${skipped}, hits ${hitsSeen})`);
});

test('2. lightning ball: the launch range ends at the first wall surface, the burst is there (reason wall) and the target behind is not hit',()=>{
 const f=fixture([{x:300,y:0,radius:10,height:180}]),behind=f.target(1,330);
 f.fx.lightningBall(LB,origin,{x:100,y:0},0,1,150,f.w);run(f,0,1.5);
 const launch=f.events.find(e=>e.kind==='elemental-launch'),burst=f.events.find(e=>e.kind==='elemental-burst');
 const surface=300-10-LB.ballRadius;assert.ok(Math.abs(launch.range-surface)<1e-9,'launch range = distance to the wall surface');
 assert.equal(burst.reason,'wall');assert.ok(Math.abs(burst.x-surface)<1e-6&&Math.abs(burst.z)<1e-9,'bursts on the surface');
 assert.ok(Math.hypot(behind.x-burst.x,behind.y-burst.z)<LB.radius+behind.radius,'the target is inside the blast radius');
 assert.deepEqual(f.hits,[],'but the wall shields it');assert.equal(f.fx.ballView(1.5).length,0);
});

test('3. heights do not let a projectile pass: a 20 cm kernel obstacle stops the ball (flying at 60 cm) and the drops',()=>{
 const low={x:200,y:0,radius:15,height:20,bodyHeight:20};
 const b=fixture([low]);b.target(1,400);b.fx.lightningBall(LB,origin,{x:100,y:0},0,1,150,b.w);run(b,0,1.5);
 assert.equal(b.events.find(e=>e.kind==='elemental-burst').reason,'wall');assert.deepEqual(b.hits,[]);
 const d=fixture([{...low,x:60}]);d.target(1,130);d.fx.cast('water-ring',1,origin,origin,0,1,120,d.w);run(d,0,2);
 const east=d.events.filter(e=>e.kind==='elemental-splash'&&e.blocked&&Math.abs(e.z)<1e-6);assert.equal(east.length,1);assert.deepEqual(d.hits,[]);
});

test('4. water drop: stops on the wall surface (one blocked splash, no bounce back) and never reaches the target behind',()=>{
 const f=fixture([{x:60,y:0,radius:15}]),front=f.target(2,-100),behind=f.target(1,130);
 f.fx.cast('water-ring',1,origin,origin,0,1,120,f.w);let east=0;
 for(let i=1;i<=100;i++){f.fx.step(i*DT,DT,f.w);for(const d of f.fx.view(i*DT))if(Math.abs(d.y)<1e-6&&d.x>0){east++;assert.ok(d.vx>0&&d.x<=60-15-18+1e-9);}}
 const splash=f.events.filter(e=>e.kind==='elemental-splash'&&e.blocked);assert.equal(splash.length,1);
 assert.ok(Math.abs(splash[0].x-(60-15-18))<1e-9,'splash at the surface');assert.equal(behind.hp,1000);assert.equal(front.hp,880);
 assert.ok(east<=3,'the east drop lives only until the wall');
});

test('5. arc discharge: the throw lands short of the wall and its burst does not hurt a target behind the wall',()=>{
 const f=fixture([{x:200,y:0,radius:20}]),behind=f.target(1,240);
 f.fx.arcMine(ARC,origin,{x:100,y:0},0,1,170,f.w);const th=f.events.find(e=>e.kind==='elemental-throw');
 assert.ok(Math.abs(th.x-(200-20-12))<1e-9,'lands before the wall');run(f,0,ARC.throwSeconds+ARC.fuse+.1);
 assert.ok(f.events.some(e=>e.kind==='elemental-burst'));assert.ok(Math.hypot(behind.x-th.x,behind.y-th.z)<=ARC.radius+behind.radius);assert.equal(behind.hp,1000);
});

test('6. aim: the nearest target behind an obstacle is skipped for the nearest one in sight; none in sight = no target',()=>{
 const wall=[{x:100,y:0,radius:20}],sees=(t:{x:number;y:number})=>elementLineClear({...origin,elevation:30},{...t,elevation:30},wall);
 const hidden={x:200,y:0,hp:1},open={x:-300,y:0,hp:1};
 assert.equal(skillTarget(origin,[hidden,open],LB),hidden,'without sight the nearest');
 assert.equal(skillTarget(origin,[hidden,open],LB,sees),open);assert.equal(skillTarget(origin,[hidden],LB,sees),undefined);
});

// Mount zone 1 (no obstacles of its own): the zone is shadowed on the instance with one test wall.
function mount(wall:ElementObstacle[]){const g:any=new MountSundayEngine(111,p,0);g.skillEnabled[0]=true;g.skillIds[0]='lightningball';g.acceptClientHints({readyZone:0});
 g.spawned=30;g.mobs=[];const zone={...g.zone,obstacles:wall.map(o=>({...o,x:g.hero.x+o.x,y:g.hero.y+o.y}))};Object.defineProperty(g,'zone',{value:zone});return g;}
function mob(g:any,id:number,dx:number,dy=0):any{const h=g.hero,x=h.x+dx,y=h.y+dy,m:any={id,species:1003,room:g.room,x,y,elevation:g.groundAt(x,y),hp:90,maxHP:90,radius:12.5,bodyHeight:31,state:'walk',facing:-1,nextAttack:1e9,frozenUntil:1e9};g.mobs.push(m);return m;}
test('7. engine: the skill aims past a mob behind a wall at one in sight, and AUTO casts nothing when every mob is behind it',()=>{
 const g=mount([{x:120,y:0,radius:25}]);const hidden=mob(g,1,220),open=mob(g,2,-320);
 assert.equal(g.autoSkillSlot(),0);assert.equal(g.command({...idle,skill:0}),true);const seen:any[]=[];
 for(let i=0;i<80;i++){g.step(DT,idle);seen.push(...g.fx);}
 const launch=seen.find(f=>f.kind==='elemental-launch');assert.ok(launch.dirX<-.99,'aims at the mob in sight');assert.equal(open.hp,0);assert.equal(hidden.hp,90);
 const solo=mount([{x:120,y:0,radius:25}]);mob(solo,1,220);assert.equal(solo.autoSkillSlot(),-1);
});
