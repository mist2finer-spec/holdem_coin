// Story kernel K3 (maintenance/tutorial-yujin-20261209/TECH_PLAN_KO.md 3-2, 3-3; src/lib/story, StoryCombatKernel.js.txt).
// Recorded input runs through the built bundle (the protocol Unity uses): the three shadow outcomes (cut / fled / endured), the
// dash lesson's stop and release, fireballs that never kill, and the walk into the cave. The same batches replayed into the TS
// engine give the same snapshots. STORY_RECORD_DIR=<dir> writes <run>.boot.json / .batches.txt / .node.jsonl for the Jint replay.
import test from 'node:test';import assert from 'node:assert/strict';import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';import vm from 'node:vm';
import {createHash} from 'node:crypto';
import {CellWalk} from '../../src/lib/field/cell-walk';
import {yujinDream,validateDream} from '../../src/lib/story/story-data';
import {DreamFieldEngine,STORY_PROTOCOL} from '../../src/lib/story/dream-field-engine';

const BUNDLE=readFileSync('unity/IslandGame/Assets/Island/Resources/StoryCombatKernel.js.txt','utf8');
const dream=yujinDream(),walk=new CellWalk({cell:dream.cell,originX:dream.originX,originY:dream.originY,rows:dream.rows,searchLimit:900});
type Snap=any;type Plan='cut'|'fled'|'endured';
const dist=(a:{x:number;y:number},b:{x:number;y:number})=>Math.sqrt((a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y));
function kernel(boot:any){const c:any=vm.createContext({});vm.runInContext(BUNDLE,c);const first=JSON.parse(c.stageInitialize(JSON.stringify(boot)));
 return {c,first,advance(line:string){return JSON.parse(c.stageAdvance(line));}};}
// The stick toward a goal along a grid route (next waypoint farther than 40 cm), unit length.
function stickTo(h:Snap,goal:{x:number;y:number}){const route=walk.path(h.x,h.y,goal.x,goal.y,dream.heroRadius,10)??[];
 const next=route.find(p=>dist(p,h)>40)??goal,d=dist(next,h);return d>1?{x:(next.x-h.x)/d,y:(next.y-h.y)/d}:{x:0,y:0};}

// One recorded run. Unity answers a cue three batches after it appears. Returns the batches, snapshots and what was seen.
function play(plan:Plan,seed:number,opt:{standInSkyfall?:number;lessonWait?:number}={}){
 const boot={mode:'story',scene:'yujin-dream',seed};const k=kernel(boot);let s:Snap=k.first;
 const lines:string[]=[],snaps:string[]=[],seen:any={stages:[] as string[],cues:[] as string[],minHP:Infinity,lessonFrozen:0,lessonHeld:true,lessonBall:null,
  teachBlast:null,refusedEarly:{attack:false,dash:false,dodge:false},endureResetOnAttack:null,stagger:false};
 let cueSeen=0,lessonSeen=0,skyfallSince=-1;
 for(let i=0;i<6000&&s.status==='playing';i++){
  const st=s.story,h=s.hero,steps=1+(i%3);let input:any={x:0,y:0,auto:false};const commands:any[]=[];
  if(st.stage!==seen.stages[seen.stages.length-1])seen.stages.push(st.stage);
  if(st.cue){if(seen.cues[seen.cues.length-1]!==st.cue.id+'#'+st.cue.serial)seen.cues.push(st.cue.id+'#'+st.cue.serial);
   // a wrong serial first: it must not release the cue
   cueSeen++;if(cueSeen===1)input.cueDone=st.cue.serial+7;if(cueSeen>=3){input.cueDone=st.cue.serial;cueSeen=0;}}
  else if(st.teach==='dash'){lessonSeen++;
   if(lessonSeen<=(opt.lessonWait??4)){input={x:0,y:1,auto:false};commands.push({attack:true},{dodge:true});seen.lessonFrozen++;}
   else{const dir=stickTo(h,dream.cave);input={...dir,auto:false};commands.push({dash:true});lessonSeen=0;}}
  else if(st.stage==='walk'){input={...stickTo(h,dream.riverCue),auto:false};
   if(i%7===0){commands.push({attack:true});commands.push({dash:true});commands.push({dodge:true});}}
  else if(st.stage==='shadows'){
   const live=s.mobs.filter((m:any)=>m.shadow==='active'&&m.hp>0);
   if(plan==='cut'&&live.length){let t=live[0];for(const m of live)if(dist(m,h)<dist(t,h))t=m;const d=dist(t,h);
    if(d>110)input={x:(t.x-h.x)/d,y:(t.y-h.y)/d,auto:false};else commands.push({attack:true,x:(t.x-h.x)/d,y:(t.y-h.y)/d});}
   else if(plan==='fled')input={...stickTo(h,dream.start),auto:false};
   else if(plan==='endured'&&seen.endureResetOnAttack===null&&st.shadows.endure>2.5){
    // one attack press away from everyone resets the count (the press itself may miss or hit)
    commands.push({attack:true,x:0,y:-1});seen.endurePress=st.shadows.endure;seen.endureResetOnAttack='pending';}}
  else if(st.stage==='after'){if(plan==='cut')input={...stickTo(h,dream.cave),auto:false};}
  else if(st.stage==='skyfall'||st.stage==='cave'){if(skyfallSince<0)skyfallSince=s.elapsed;
   if(s.elapsed-skyfallSince>=(opt.standInSkyfall??0))input={...stickTo(h,dream.cave),auto:false};}
  const before=s;const line=JSON.stringify({steps,input,commands,snapshot:true});lines.push(line);const raw=k.c.stageAdvance(line);s=JSON.parse(raw);snaps.push(raw);
  // checks on the step just made
  if(before.story.stage==='walk'&&!before.story.cue&&commands.length){seen.refusedEarly.attack||=before.hero.motion===null&&s.hero.motion?.kind==='attack';
   seen.refusedEarly.dash||=s.hero.action==='dash';seen.refusedEarly.dodge||=s.hero.action==='avoid1';}
  if(before.story.teach==='dash'&&!commands.some(c=>c.dash)){seen.lessonHeld&&=s.elapsed===before.elapsed&&s.hero.x===before.hero.x&&s.hero.y===before.hero.y&&s.story.teach==='dash';
   seen.lessonBall=before.story.skyfall.find((b:any)=>b.teach);}
  if(before.story.teach==='dash'&&commands.some(c=>c.dash))seen.lessonRelease={teach:s.story.teach,action:s.hero.action,moved:dist(s.hero,before.hero),stage:s.story.stage};
  if(seen.endureResetOnAttack==='pending'&&!before.story.cue){seen.endureResetOnAttack=s.story.shadows.endure<seen.endurePress;}
  for(const f of s.fx)if(f.kind==='skyfall-blast'&&f.teach)seen.teachBlast=f;
  seen.minHP=Math.min(seen.minHP,s.hero.hp);seen.stagger||=s.story.staggered;if(s.status==='dead')throw Error('dead');
 }
 if(seen.stages[seen.stages.length-1]!==s.story.stage)seen.stages.push(s.story.stage);
 return {boot,lines,snaps,final:s,seen,first:k.first};
}
const sha=(a:string[])=>createHash('sha256').update(a.join('\n')).digest('hex');
const RUNS:Array<{name:string;plan:Plan;seed:number;opt?:any}>=[{name:'cut',plan:'cut',seed:7},{name:'fled',plan:'fled',seed:7},{name:'endured',plan:'endured',seed:7,opt:{standInSkyfall:12}}];
const results:Record<string,ReturnType<typeof play>>={};
const run=(name:string)=>{if(!results[name]){const r=RUNS.find(r=>r.name===name)!;results[name]=play(r.plan,r.seed,r.opt);
 const dir=process.env.STORY_RECORD_DIR;if(dir){mkdirSync(dir,{recursive:true});const x=results[name];writeFileSync(`${dir}/${name}.boot.json`,JSON.stringify(x.boot));
  writeFileSync(`${dir}/${name}.batches.txt`,x.lines.join('\n'));writeFileSync(`${dir}/${name}.node.jsonl`,x.snaps.join('\n')+'\n');}}return results[name];};

test('1. data: 30 x 30 grid, legend, markers, shadow spawns and a walkable route start -> river -> lesson -> cave',()=>{
 assert.equal(dream.width,30);assert.equal(dream.height,30);assert.deepEqual(validateDream(dream),[]);
 assert.equal(dream.originX,-3000);assert.equal(dream.originY,2000);assert.equal(dream.cell,200);
});

test('2. boot: mode story + a known scene only; the first snapshot carries the map and the dream.in cue',()=>{
 assert.throws(()=>kernel({mode:'chapter',scene:'yujin-dream'}),/Unknown local story mode/);
 assert.throws(()=>kernel({mode:'story',scene:'nope'}),/Unknown story scene/);
 assert.throws(()=>kernel({mode:'story'}),/Unknown story scene/);
 const {first}=kernel({mode:'story',scene:'yujin-dream',seed:3,flags:{'yujin.prologue.seen':true,'bad key':1,'x.y':{}}});
 assert.equal(first.storyRun,true);assert.equal(first.chapterRun,true);assert.equal(first.protocol,STORY_PROTOCOL);
 assert.equal(first.cameraMode,'QuarterView');assert.equal(first.movementMode,'plane');assert.equal(first.inputSpace,'world-xz');
 assert.equal(first.map.tileSource,'dream-grid-v1');assert.equal(first.map.chapterTile,'dream');assert.equal(first.map.laneY,5000);
 assert.equal(first.map.grid.rows.length,30);assert.equal(first.map.grid.rowOrder,'south-first');
 assert.deepEqual(first.map.markers.map((m:any)=>m.id),['start','riverCue','dashTeach','cave']);
 assert.deepEqual(first.story.cue,{id:'dream.in',serial:1});assert.equal(first.story.stage,'arrive');
 assert.deepEqual(first.story.abilities,{attack:false,dash:false,dodge:false});assert.deepEqual(first.story.flags,{'yujin.prologue.seen':true});
 assert.equal(first.dashReady,false);assert.equal(first.dodgeReady,false);
});

test('3. a cue holds the field until Unity answers its serial (a wrong serial does nothing)',()=>{
 const k=kernel({mode:'story',scene:'yujin-dream',seed:1});const go=(input:any,commands:any[]=[])=>k.advance(JSON.stringify({steps:5,input,commands,snapshot:true}));
 let s=go({x:1,y:0,auto:false},[{attack:true}]);assert.equal(s.elapsed,0);assert.equal(s.hero.x,k.first.hero.x);
 s=go({x:1,y:0,auto:false,cueDone:2});assert.equal(s.story.cue.serial,1);assert.equal(s.elapsed,0);
 s=go({x:1,y:0,auto:false,cueDone:1});assert.equal(s.story.cue,null);assert.equal(s.story.stage,'walk');assert.ok(s.elapsed>0);assert.ok(s.hero.x>k.first.hero.x);
 s=go({x:1,y:0,auto:false,paused:true});const t=s.elapsed;s=go({x:1,y:0,auto:false,paused:true},[{attack:true}]);assert.equal(s.elapsed,t);
});

for(const name of ['cut','fled','endured']as const)test(`4-${name}. recorded run: the ${name} outcome, its flags and items, the dash lesson, the cave`,()=>{
 const r=run(name),s=r.final,st=s.story,seen=r.seen;
 assert.equal(s.status,'complete');assert.equal(st.stage,'done');
 assert.deepEqual(seen.stages,['arrive','walk','river','shadows','after','skyfall','cave','done']);
 assert.deepEqual(seen.cues,['dream.in#1','shadows.rise#2','shadows.end#3','dragon.roar#4']);
 assert.equal(st.flags['yujin.dream.shadows'],name);
 if(name==='cut'){assert.equal(st.flags['yujin.dream.shadowsCut'],5);assert.equal(s.kills,5);assert.deepEqual(st.items,[]);}
 if(name==='fled'){assert.ok(st.flags['yujin.dream.shadowsCut']<5);assert.deepEqual(st.items,[]);}
 if(name==='endured'){assert.equal(st.flags['yujin.dream.shadowsCut'],0);assert.deepEqual(st.items,[{id:'strange-note',stats:{attackSpeedPct:5}}]);
  assert.notEqual(st.shadows.noteFrom,null);assert.ok(st.shadows.touches>=1,'touched at least once');assert.equal(seen.endureResetOnAttack,true);}
 // abilities: nothing but walking before the shadows; no dash before the lesson, never the roll
 assert.deepEqual(seen.refusedEarly,{attack:false,dash:false,dodge:false});
 assert.deepEqual(st.abilities,{attack:true,dash:true,dodge:false});
 // the lesson: frozen (no time, no move) while attack / roll / stick come in; the dash releases it and clears the ball
 assert.ok(seen.lessonFrozen>=4);assert.equal(seen.lessonHeld,true);assert.ok(seen.lessonBall,'a lesson ball under the hero');
 assert.equal(seen.lessonRelease.teach,null);assert.equal(seen.lessonRelease.action,'dash');assert.equal(seen.lessonRelease.stage,'cave');
 assert.ok(seen.teachBlast&&seen.teachBlast.hit===false,'the dash clears the lesson ball: '+JSON.stringify(seen.teachBlast));
 // shadows touch, never hurt; fireballs never kill
 assert.ok(seen.minHP>=1);assert.equal(s.mobs.length,0);
 console.log(JSON.stringify({run:name,batches:r.lines.length,t:+s.elapsed.toFixed(2),hp:s.hero.hp,minHP:seen.minHP,staggered:st.staggered,flags:st.flags,items:st.items,
  touches:st.shadows.touches,sha:sha(r.snaps).slice(0,16)}));
});

test('5. fireballs never kill: standing in the skyfall floors HP at 1 and leaves the hero staggered',()=>{
 const r=run('endured');assert.equal(r.seen.minHP,1);assert.equal(r.seen.stagger,true);assert.equal(r.final.story.staggered,true);
 const live=r.snaps.map(x=>JSON.parse(x)).reduce((n:number,x:any)=>Math.max(n,x.story.skyfall.filter((b:any)=>!b.teach).length),0);assert.ok(live<=6&&live>=2,'live fireballs '+live);
});

test('6. determinism and the TS engine: the same seed gives the same run; the batches replayed into DreamFieldEngine match the bundle',()=>{
 const a=run('fled'),b=play('fled',7);assert.equal(sha(a.snaps),sha(b.snaps));
 const c=play('fled',8);assert.notEqual(sha(c.snaps),sha(a.snaps));
 const g=new DreamFieldEngine(yujinDream(),7);
 const strip=(v:any)=>{const o=JSON.parse(JSON.stringify(v));delete o.map;delete o.localCombat;delete o.training;delete o.sequence;delete o.localProtocol;return o;};
 a.lines.forEach((line,i)=>{const batch=JSON.parse(line),input=batch.input;g.acceptClientHints(input);g.paused=!!input.paused;
  for(const e of batch.commands)if(!input.paused)g.command({...input,...e});for(let k=0;k<batch.steps;k++)g.step(.02,input);
  if(i%25===0||i===a.lines.length-1)assert.deepEqual(strip({...g.view(),training:true}),strip(JSON.parse(a.snaps[i])),'batch '+i);});
});
