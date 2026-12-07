// Hero HP in the trial / practice modes (2026-11-30, maintenance/phone-feedback-20261130/BRIEF_HP_BEAM_KO.md, user: "lower the
// trial hero HP"). One table (rpg-hero-vitals); the boots below are the Unity ones (ChapterTrialSession.ChapterBoot,
// RpgSession.ReferenceBoot zone 10 with WithRunOptions: AUTO skills on, the practice loadout).
import test from 'node:test';import assert from 'node:assert/strict';
import {HERO_VITALS,potionHealAmount} from '../../src/lib/rpg-hero-vitals';
import {UNITY_BOSS_RULES} from '../../src/lib/rpg-unity-boss-engine';
import {BOSS_BEAM_RULES,beamTickDamage} from '../../src/lib/rpg-boss-beam';
import {chapterKernel} from '../../src/lib/chapter-client-kernel';
import '../../src/lib/training-client-kernel'; // owns the globals (mount/boss boots); the chapter boots use chapterKernel (cleanup 4 bundle split)
const G=globalThis as any,C=chapterKernel;
const loadout:[string,string[]][]=[['spark',['echo','elemental','reach','quick']],['frostshot',[]],['lightningball',[]],['arcdischarge',[]]];
const skills=Array.from({length:6},(_,i)=>i<loadout.length?{activeId:loadout[i][0],enabled:true,supportIds:loadout[i][1],trigger:null}:{activeId:'',enabled:false,supportIds:[],trigger:null});
// AUTO to the end; lowest HP share and the end state.
function run(boot:any,input:any,limit=4000){
 const K=boot.mode==='chapter'?C:G;
 let s=JSON.parse(K.stageInitialize(JSON.stringify(boot)));const max=s.hero.maxHP;let low=s.hero.hp;
 for(let i=0;i<limit&&s.status==='playing'&&s.terminal!=='shelter';i++){
  const controls=s.chapterRun?{...input,readyTile:s.tile}:input;
  s=JSON.parse(K.stageAdvance(JSON.stringify({steps:5,input:controls,commands:[],snapshot:true})));low=Math.min(low,s.hero.hp);}
 return {max,low:low/max,status:s.status,terminal:s.terminal,elapsed:s.elapsed};
}
test('1. one table: chapter 500, practice and the boss engine 10,000; potion = 30 % of max; boss hits keep their share of HP',()=>{
 assert.equal(HERO_VITALS.chapterHP,500);assert.equal(HERO_VITALS.practiceHP,10000);assert.equal(UNITY_BOSS_RULES.playerHP,HERO_VITALS.practiceHP);
 assert.equal(potionHealAmount(500),150);assert.equal(potionHealAmount(10000),3000);
 // Against the practice hero: blast 10 %, beam 20 %/s (2 % a tick), hook 1 % (as 10,000 / 20,000 / 1,000 of the old 100,000).
 assert.equal(UNITY_BOSS_RULES.blastDamage/HERO_VITALS.practiceHP,.1);assert.equal(beamTickDamage(UNITY_BOSS_RULES.blastDamage)/HERO_VITALS.practiceHP,.02);
 assert.equal(UNITY_BOSS_RULES.blastDamage*BOSS_BEAM_RULES.damageScale/HERO_VITALS.practiceHP,.2);assert.equal(UNITY_BOSS_RULES.hookDamage/HERO_VITALS.practiceHP,.01);
});
test('2. chapter 1, Unity boot, AUTO: the hero reaches the shelter and the orb goes visibly down',()=>{
 const r=run({mode:'chapter',seed:111,traversalProfile:'source-run-v2',autoSkills:true,build:{skills}},{x:0,y:0,auto:true,readyTile:'A'});
 assert.equal(r.max,HERO_VITALS.chapterHP);assert.equal(r.terminal,'shelter');assert.ok(r.low>=.2&&r.low<=.6,`lowest ${(r.low*100).toFixed(0)} %`);
 console.log(JSON.stringify({chapter:{lowest:+r.low.toFixed(3),seconds:+r.elapsed.toFixed(1)}}));
});
test('3. zone-10 boss practice, Unity boot, AUTO: the boss falls, the hero lives, beams and the blast take big bites',()=>{
 const r=run({mode:'mount',previewArena:false,seed:111,referencePreview:true,previewZone:9,traversalProfile:'source-run-v2',heroKit:'pink-iai',autoSkills:true,build:{skills}},
  {x:0,y:0,auto:true,readyZone:9,readyBoss:true});
 assert.equal(r.max,HERO_VITALS.practiceHP);assert.equal(r.status,'won');assert.ok(r.low>.2&&r.low<.9,`lowest ${(r.low*100).toFixed(0)} %`);
 console.log(JSON.stringify({zone10:{lowest:+r.low.toFixed(3),seconds:+r.elapsed.toFixed(1)}}));
});
test('4. chapter: the hero can die (status dead ends the run) and a health potion heals 30 % of max',()=>{
 let s=JSON.parse(C.stageInitialize(JSON.stringify({mode:'chapter',seed:111,traversalProfile:'source-run-v2',build:{skills}})));
 // AUTO walks into the first pack, then the hero stands still with AUTO off: the slimes (35 a hit) bring the 500 HP hero down.
 const near=(v:any)=>v.mobs.some((m:any)=>!m.dormant&&m.hp>0&&Math.hypot(m.x-v.hero.x,m.y-v.hero.y)<120);
 for(let i=0;i<5000&&!near(s);i++)s=JSON.parse(C.stageAdvance(JSON.stringify({steps:1,input:{x:0,y:0,auto:true,readyTile:'A'},commands:[],snapshot:true})));
 assert.ok(near(s),'reached the first pack');const idle={x:0,y:0,auto:false,readyTile:'A'};let potion=false;
 for(let i=0;i<20000&&s.status==='playing';i++){
  const commands=!potion&&s.hero.hp<=HERO_VITALS.chapterHP-200?[{potion:'health'}]:[];
  const before=s.hero.hp;s=JSON.parse(C.stageAdvance(JSON.stringify({steps:1,input:idle,commands,snapshot:true})));
  if(commands.length){potion=true;assert.ok(s.hero.hp>=before+potionHealAmount(HERO_VITALS.chapterHP)-35,`potion ${before} -> ${s.hero.hp}`);}
 }
 assert.ok(potion,'the potion was drunk');assert.equal(s.status,'dead');assert.equal(s.hero.hp,0);
});
