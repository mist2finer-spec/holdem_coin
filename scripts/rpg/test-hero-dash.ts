import test from 'node:test';import assert from 'node:assert/strict';
import {MountSundayEngine} from '../../src/lib/rpg-mount-sunday-engine';
import {DASH_RULES,planDash} from '../../src/lib/rpg-hero-dash';
import {PINK_IAI} from '../../src/lib/rpg-hero-kit-iai';
import {SOURCE_TRAVERSAL} from '../../src/lib/rpg-traversal-profile';
import {UnityBossEngine} from '../../src/lib/rpg-unity-boss-engine';
import {BOSS_CONTACT} from '../../src/lib/rpg-boss-contact';
// Dash button (user 2026-11-29, maintenance/dash-button-20261129/BRIEF_KO.md): the approach dash AUTO used is now a button.
// AUTO walks to the enemy; the button dashes a short way on its own cooldown, cuts an attack at once, and is not the roll.
const idle={x:0,y:0,auto:false};
const dash={...idle,dash:true};
const OLD_APPROACH_MAX=360;
function lane(kit=false):any{
 const g:any=kit?new MountSundayEngine(111,SOURCE_TRAVERSAL):new MountSundayEngine();if(kit)g.heroKit=PINK_IAI;
 g.readyZone=0;g.spawned=30;g.groundAt=()=>0;g.hero.elevation=0;g.hero.x=g.zone.minX+1200;g.mobs=[];return g;
}
function mob(g:any,id:number,x:number,y=0){
 return {id,x:g.hero.x+x,y:g.hero.y+y,elevation:0,hp:1e6,maxHP:1e6,radius:12.5,bodyHeight:31,state:'idle',room:0,nextAttack:1e9};
}
const run=(g:any,seconds:number,input:any=idle)=>{for(let i=0;i<Math.round(seconds/.02);i++)g.step(.02,input);};
const near=(a:number,b:number,eps:number,label?:string)=>assert(Math.abs(a-b)<eps,label??`${a} vs ${b}`);

test('AUTO never dashes on its own: it walks to the enemy at every distance, plain and kit hero',()=>{
 for(const kit of [false,true])for(const distance of [600,300,140,70,-300]){
  const g=lane(kit),name=`${kit?'kit':'plain'} ${distance}`;g.mobs=[mob(g,1,distance)];const gap0=Math.abs(g.mobs[0].x-g.hero.x);let rushed=false;
  for(let i=0;i<60;i++){g.step(.02,{...idle,auto:true});if(g.hero.motion?.kind==='rush'||g.hero.action==='dash')rushed=true;}
  assert.equal(rushed,false,name);
  if(Math.abs(distance)>=300)assert(Math.abs(g.mobs[0].x-g.hero.x)<gap0-100,'walked closer '+name);
 }
});

test('the dash button moves a short set distance and reports its cooldown in the view',()=>{
 const g=lane(),start=g.hero.x;
 assert.deepEqual([g.view().dashReady,g.view().dashCooldown,g.view().dashCooldownTotal],[true,0,DASH_RULES.cooldown]);
 assert(g.command(dash));
 assert.equal(g.hero.motion.kind,'rush');assert.equal(g.hero.action,'dash');assert.equal(g.hero.motion.definitionId,'hero-dash');
 assert.equal(g.hero.motion.duration,DASH_RULES.duration);
 let v=g.view();assert.equal(v.dashReady,false);near(v.dashCooldown,DASH_RULES.cooldown,1e-9);assert.equal(v.dashCooldownTotal,DASH_RULES.cooldown);
 run(g,DASH_RULES.duration+.04);
 assert.equal(g.hero.motion,null);near(g.hero.x-start,DASH_RULES.distance,1,`moved ${g.hero.x-start}`);
 assert(DASH_RULES.distance<=OLD_APPROACH_MAX/2+1e-9,'about half of the old approach dash or less');
 assert(!g.command(dash),'on cooldown');
 run(g,.5-DASH_RULES.duration-.04);v=g.view();near(v.dashCooldown,DASH_RULES.cooldown-.5,.021);assert(!g.command(dash));
 run(g,DASH_RULES.cooldown-.5);v=g.view();assert.equal(v.dashReady,true);assert.equal(v.dashCooldown,0);assert(g.command(dash));
 run(g,.5,{...idle,paused:true});near(g.view().dashCooldown,DASH_RULES.cooldown,1e-9,'the cooldown waits while paused');
});

test('the stick picks the way; a released stick turns to the nearest enemy and stops short of it',()=>{
 let g=lane(),start=g.hero.x;assert(g.command({...dash,x:-1}));assert.equal(g.hero.facing,-1);
 assert.equal(g.hero.motion.to.x,start-DASH_RULES.distance);
 g=lane();g.mobs=[mob(g,1,-200)];start=g.hero.x;assert(g.command(dash));assert.equal(g.hero.facing,-1);
 assert.equal(g.hero.motion.to.x,start-(200-DASH_RULES.stopGap));run(g,DASH_RULES.duration+.04);
 assert(Math.abs(g.hero.x-g.mobs[0].x)>=32.5,'stops at the body, never through it');
 g=lane();g.mobs=[mob(g,1,-200)];start=g.hero.x;assert(g.command({...dash,x:1}),'the stick wins over the enemy');
 assert.equal(g.hero.motion.to.x,start+DASH_RULES.distance);
 g=lane();g.mobs=[mob(g,1,-(DASH_RULES.seekRange+100))];g.hero.facing=1;start=g.hero.x;assert(g.command(dash));
 assert.equal(g.hero.motion.to.x,start+DASH_RULES.distance,'none in range: facing');
 g=lane();g.mobs=[mob(g,1,60)];start=g.hero.x;assert(g.command(dash));
 assert.equal(g.hero.motion.to.x,start+DASH_RULES.minTravel,'an adjacent enemy still gets the short step');
 const dead=lane();dead.mobs=[{...mob(dead,1,-200),hp:0}];dead.hero.facing=1;start=dead.hero.x;assert(dead.command(dash));
 assert.equal(dead.hero.motion.to.x,start+DASH_RULES.distance,'dead enemies are ignored');
 assert.deepEqual(planDash({x:0,y:0,facing:1},0,[{x:300,hp:1}]),{dir:1,travel:DASH_RULES.distance});
});

test('a dash press cuts a normal attack or a kit cut and sheathe at once, AUTO on or off; on cooldown it leaves them alone',()=>{
 const g=lane();g.mobs=[mob(g,1,400)];assert(g.command({...idle,attack:true}));run(g,.06);const attack=g.hero.motion.attackId;
 assert(g.command(dash));assert.equal(g.hero.motion.kind,'rush','no 0.04 s stay1 cut');assert.equal(g.hero.motion.cancelledAttackId,attack);
 run(g,.55);assert(g.command({...idle,attack:true}));const held=g.hero.motion.attackId;
 assert(!g.command(dash),'on cooldown');assert.equal(g.hero.motion.kind,'attack');assert.equal(g.hero.motion.attackId,held);
 for(const auto of [false,true]){
  const k=lane(true),input={...idle,auto};k.mobs=[mob(k,1,70)];for(let i=0;i<40&&k.hero.motion?.kind!=='attack';i++)k.step(.02,input);
  if(!auto)assert(k.command({...idle,attack:true}));assert.equal(k.hero.motion?.kind,'attack');assert.equal(k.hero.motion.kit,PINK_IAI.id);
  const row=k.hero.motion.attackId;assert(k.command({...input,dash:true}));
  assert.equal(k.hero.motion.kind,'rush',`kit row auto ${auto}`);assert.equal(k.hero.motion.cancelledAttackId,row);
  run(k,DASH_RULES.cooldown+.02,input);
  for(let i=0;i<200&&k.hero.motion?.kind!=='recover';i++){if(!k.hero.motion&&!auto)k.command({...idle,attack:true});k.step(.02,input);}
  assert.equal(k.hero.motion?.kind,'recover',`reached the sheathe auto ${auto}`);
  assert(k.command({...input,dash:true}));assert.equal(k.hero.motion.kind,'rush',`kit sheathe auto ${auto}`);
 }
});

test('dash and roll keep separate cooldowns',()=>{
 const g=lane();assert(g.command(dash));assert.equal(g.view().dodgeReady,true,'the dash does not spend the roll');
 run(g,DASH_RULES.duration+.04);assert(g.command({...idle,dodge:true}));assert.equal(g.hero.motion.kind,'dodge');
 const r=lane();assert(r.command({...idle,dodge:true}));assert.equal(r.view().dashReady,true,'the roll does not spend the dash');
 run(r,.5);assert(r.view().dodgeReady===false);assert(r.command(dash));assert.equal(r.hero.motion.kind,'rush');
});

// Boss fight (user 2026-11-29 "the boss fight needs the dash too"): UnityBossEngine owns the dash in zone 10 and in the standalone boss
// mode. Same {dash:true}, same rules and view keys (the boss engine is their only source; the mount wrapper passes them through).
const still={x:0,y:0,auto:false};
function zone10(kit:boolean){const g:any=new MountSundayEngine(111,SOURCE_TRAVERSAL,9);if(kit)g.heroKit=PINK_IAI;g.syncBoss();
 const b=g.bossEncounter;g.acceptClientHints({readyBoss:true});g.step(.02,still);
 const intro=g.view();for(let t=0;t<200&&b.introStage!=='none';t++)g.step(.02,still);
 assert.equal(b.introStage,'none');return {g,b,intro};}
const keys=(v:any)=>[v.dashReady,v.dashCooldown,v.dashCooldownTotal];

test('zone 10: the dash goes along both ground axes, turns to the boss with the stick released and stops short of its body',()=>{
 for(const kit of [false,true]){
  const name=kit?'kit':'plain';let {g,b,intro}=zone10(kit);
  assert.deepEqual(keys(intro),[false,0,DASH_RULES.cooldown],name+': off during the entrance');
  assert.deepEqual(keys(g.view()),[true,0,DASH_RULES.cooldown],name+': ready after it');
  assert.deepEqual(keys(b.view()),keys(g.view()),name+': boss engine is the source');
  let from={x:b.hero.x,y:b.hero.y};assert.equal(g.command({...still,y:1,dash:true}),true,name+' stick');
  assert.equal(b.hero.motion.kind,'rush');assert.equal(b.hero.action,'dash');assert.equal(b.hero.motion.definitionId,'hero-dash');
  near(b.hero.motion.to.x,from.x,1e-6);near(b.hero.motion.to.y,from.y+DASH_RULES.distance,1e-6);
  const v=g.view();assert.equal(v.dashReady,false);near(v.dashCooldown,DASH_RULES.cooldown,1e-9);assert.equal(v.dashCooldownTotal,DASH_RULES.cooldown);
  run(g,DASH_RULES.duration+.04,still);assert.equal(b.hero.motion,null);assert(b.hero.y-from.y>100,`${name} moved along y ${b.hero.y-from.y}`);
  assert(!g.command({...still,dash:true}),name+' on cooldown');
  ({g,b}=zone10(kit));b.hero.x=b.boss.x-240;b.hero.y=b.boss.y;from={x:b.hero.x,y:b.hero.y};const r=b.bodyRadius,gap=Math.hypot(b.boss.x-from.x,b.boss.y-from.y);
  assert(g.command({...still,dash:true}),name+' seek');const to=b.hero.motion.to,travel=Math.hypot(to.x-from.x,to.y-from.y);
  near(travel,Math.max(DASH_RULES.minTravel,Math.min(DASH_RULES.distance,gap-DASH_RULES.stopGap-(r-DASH_RULES.stopGapRadius))),1e-6,name+' travel '+travel);
  assert((to.x-from.x)*(b.boss.x-from.x)+(to.y-from.y)*(b.boss.y-from.y)>.99*travel*gap,name+' toward the boss');
  run(g,DASH_RULES.duration+.04,still);
  assert(Math.hypot(b.hero.x-b.boss.x,b.hero.y-b.boss.y)>=r+BOSS_CONTACT.heroRadius-1,name+' not inside the boss body');
 }
});

test('zone 10: a dash press cuts a normal attack, a kit row or the sheathe at once; on cooldown it changes nothing',()=>{
 const cut=(g:any,b:any,label:string)=>{const id=b.hero.motion.attackId;assert.equal(g.command({...still,dash:true}),true,label);
  assert.equal(b.hero.motion.kind,'rush',label);assert.equal(b.hero.motion.cancelledAttackId,id,label+' cancelledAttackId');};
 const refused=(g:any,b:any,label:string)=>{const motion=structuredClone(b.hero.motion),action=b.hero.action,serial=b.hero.serial;
  assert.equal(g.command({...still,dash:true}),false,label);assert.deepEqual(b.hero.motion,motion,label+' motion');
  assert.equal(b.hero.action,action,label+' action');assert.equal(b.hero.serial,serial,label+' serial');};
 let z=zone10(false);assert(z.g.command({...still,x:1,attack:true}));z.g.step(.02,still);assert.equal(z.b.hero.motion.kind,'attack');
 cut(z.g,z.b,'normal attack');run(z.g,.6,still);assert(z.g.command({...still,x:1,attack:true}));z.g.step(.02,still);refused(z.g,z.b,'attack, cooldown');
 z=zone10(true);assert(z.g.command({...still,x:1,attack:true}));z.g.step(.02,still);assert.equal(z.b.hero.motion.kit,PINK_IAI.id);cut(z.g,z.b,'kit row');
 z=zone10(true);assert(z.g.command({...still,x:1,attack:true}));for(let t=0;t<200&&z.b.hero.motion?.kind!=='recover';t++)z.g.step(.02,still);
 assert.equal(z.b.hero.motion?.kind,'recover');cut(z.g,z.b,'kit sheathe');
 z=zone10(false);assert(z.g.command(dash));run(z.g,DASH_RULES.duration+.04,still);assert(z.g.command({...still,dodge:true}),'the dash does not spend the roll');
});

test('standalone boss mode carries the dash keys; its slime bridge dashes along x only, its arena on both axes',()=>{
 const g=new UnityBossEngine(111);g.groundAt=()=>0;g.map.obstacles=[];g.step(.02,still);const v:any=g.view();
 assert.deepEqual(keys(v),[true,0,DASH_RULES.cooldown]);
 const y=g.hero.y;assert(g.command({...still,y:1,dash:true}));assert.equal(g.hero.motion!.to.y,y,'bridge: no depth');
 assert.notEqual(g.hero.motion!.to.x,g.hero.x);
 const a=new UnityBossEngine(111,{slimeCount:0,bossHP:1e6});a.enterArena();a.hero.x=a.boss.x;a.hero.y=a.boss.y-450;
 assert(a.command({...still,x:-1,dash:true}));near(a.hero.motion!.to.x,a.hero.x-DASH_RULES.distance,1e-6);
 a.hero.motion=null;(a as any).dashCooldown.start(-10);assert(a.command(dash));
 assert(a.hero.motion!.to.y>a.hero.y+DASH_RULES.minTravel-1e-6,'released stick: toward the boss (+y)');
});
