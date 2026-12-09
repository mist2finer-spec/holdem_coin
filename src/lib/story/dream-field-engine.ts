// DreamFieldEngine (TECH_PLAN_KO.md 1-2, 1-4, 3-2, 3-3; K3): the yujin dream field the story kernel runs for boot `mode:'story'`.
// Stages: arrive (cue dream.in) -> walk (to the river) -> river (cue shadows.rise) -> shadows (cut / fled / endured)
// -> after (cue shadows.end, then 3 s or 4 m) -> skyfall (cue dragon.roar, fireballs; the dash lesson) -> cave -> done.
// The kernel decides that something happened and raises a cue; Unity plays the beat and answers {cueDone: serial}. While a cue
// waits, or the dash lesson waits for the dash, the field stands still (no step, no elapsed). Flags and items are written here only.
// The hero is field/planar-hero.ts (the chapter's Pink Glass hero: kit, instant cancel, dash) on the 2 m grid (field/cell-walk.ts).
// Nothing kills the hero in the dream (user default 2026-12-09): fireballs stop at floorHP and leave the hero staggered.
import {PlanarHero,type PlanarHeroHost} from '../field/planar-hero';
import {CellWalk} from '../field/cell-walk';
import {SOURCE_TRAVERSAL} from '../rpg-traversal-profile';
import type {UnityInput} from '../rpg-unity-boss-engine';
import {ShadowPack,type Shadow,type ShadowTouch} from './shadow-pack';
import {Skyfall} from './skyfall';
import type {CompiledDream,Fireball,ShadowOutcome,StoryAbilities,StoryCueId,StoryItem,StoryStage} from './story-types';
import {STORY_LANE_Y} from './story-data';

export const STORY_PROTOCOL='island-story-v1';
export const STORY_FLAGS=Object.freeze({shadows:'yujin.dream.shadows',shadowsCut:'yujin.dream.shadowsCut'});
const clamp=(v:number,a:number,b:number)=>Math.max(a,Math.min(b,v));
// Boot flags kept: namespaced keys (chapter.scene.topic) with a string, number or boolean value.
const FLAG_KEY=/^[a-z][a-z0-9]*(\.[A-Za-z0-9]+)+$/;
export function bootFlags(raw:unknown){const out:Record<string,string|number|boolean>={};if(!raw||typeof raw!=='object'||Array.isArray(raw))return out;
 for(const [k,v] of Object.entries(raw as Record<string,unknown>))if(FLAG_KEY.test(k)&&(typeof v==='string'||typeof v==='boolean'||(typeof v==='number'&&Number.isFinite(v))))out[k]=v;
 return out;}

export class DreamFieldEngine {
 readonly walk:CellWalk;readonly player:PlanarHero;readonly hero:PlanarHero['state'];
 readonly shadows:ShadowPack;readonly skyfall:Skyfall;
 elapsed=0;paused=false;status:'playing'|'complete'='playing';stage:StoryStage='arrive';
 cue:{id:StoryCueId;serial:number}|null=null;teach:'dash'|null=null;
 abilities:StoryAbilities={attack:false,dash:false,dodge:false};
 flags:Record<string,string|number|boolean>;items:StoryItem[]=[];staggered=false;fx:any[]=[];
 // the kernel host writes these (stageProfile); the story has no skills
 skillSupportCounts=Array<number>(6).fill(0);skillIds=Array<string>(6).fill('');skillEnabled=Array<boolean>(6).fill(false);
 readonly map:ReturnType<DreamFieldEngine['buildMap']>;
 private cueSerial=0;private effectSerial=0;private mobSerial=0;private attacked=false;private lessonDone=false;
 private afterFrom={x:0,y:0,at:0};private readonly touches:ShadowTouch[]=[];
 constructor(readonly dream:CompiledDream,readonly seed=111,flags?:unknown){
  this.walk=new CellWalk({cell:dream.cell,originX:dream.originX,originY:dream.originY,rows:dream.rows});
  this.player=new PlanarHero(this.heroHost(),dream.def.heroHP);this.player.traversal=SOURCE_TRAVERSAL;this.hero=this.player.state;
  this.shadows=new ShadowPack(dream,this.walk,seed);this.skyfall=new Skyfall(dream,this.walk,seed);this.flags=bootFlags(flags);
  const h=this.hero;h.x=dream.start.x;h.y=dream.start.y;this.player.face(dream.riverCue.x-h.x,dream.riverCue.y-h.y);
  this.map=this.buildMap();this.raise('dream.in');
 }
 get heroRadius(){return this.dream.heroRadius;}
 get kills(){return this.shadows.cut;}
 setKitTempo(v:unknown){return this.player.setKitTempo(v);}

 // ---- the hero's host (field/planar-hero.ts) ----
 private heroHost():PlanarHeroHost{const engine=this,none:any[]=[];return {
  get elapsed(){return engine.elapsed;},get walk(){return engine.walk;},get heroRadius(){return engine.heroRadius;},hold:false,
  bodies:()=>this.shadows.shadows,activeMobs:()=>this.shadows.shadows.filter(s=>this.shadows.isTarget(s)),groundAt:()=>0,obstacles:none,
  bounds:()=>this.bounds(),strike:(m,d,p,at)=>this.hit(m,d,p,at),sees:m=>this.walk.lineClear(this.hero.x,this.hero.y,m.x,m.y),
  command:i=>this.command(i),skillReady:()=>false,autoGoal:()=>null};}
 private bounds(){const d=this.dream;return {minX:d.originX,maxX:d.originX+d.width*d.cell,minY:d.originY,maxY:d.originY+d.height*d.cell};}
 // A kit row's contact on a shadow (the chapter's damage fx).
 private hit(m:Shadow,damage:number,point:any,contactAt:number){const motion=this.hero.motion;if(!this.shadows.isTarget(m))return;this.shadows.strike(m,damage,this.elapsed);
  this.fx.push({id:++this.effectSerial,kind:'damage',room:0,born:this.elapsed,x:point.x,value:damage,target:'mob'+m.id,damageKind:motion?.kind??'attack',attackId:motion?.attackId,
   definitionId:motion?.definitionId,strike:0,contactAt,point,...(motion?.kind==='attack'?{contactRevision:this.player.heroKit.revision,part:'iai-edge'}:{})});}

 // ---- cues ----
 private raise(id:StoryCueId){this.cue={id,serial:++this.cueSerial};}
 // Unity hint {cueDone: serial}: only the waiting cue's serial releases it.
 acceptClientHints(raw:unknown){if(!raw||typeof raw!=='object'||!this.cue)return;if((raw as any).cueDone===this.cue.serial)this.finishCue();}
 private finishCue(){const id=this.cue!.id;this.cue=null;const h=this.hero;
  if(id==='dream.in')this.stage='walk';
  else if(id==='shadows.rise'){this.stage='shadows';this.abilities.attack=true;this.shadows.emerge(this.elapsed,h);}
  else if(id==='shadows.end'){this.stage='after';this.afterFrom={x:h.x,y:h.y,at:this.elapsed};}
  else if(id==='dragon.roar'){this.stage='skyfall';this.skyfall.start(this.elapsed);}
 }

 // ---- commands ----
 // The story has no AUTO, skills, potions or element: the stick and the buttons the stage allows (abilities). While the dash
 // lesson waits only the dash is taken, and it releases the field.
 private fieldInput(input:UnityInput):UnityInput{return {...input,auto:false};}
 command(input:UnityInput):boolean{const i:any=input;
  if(this.paused||input.paused||this.status!=='playing'||this.cue)return false;
  if(i.skill!==undefined||i.potion||i.ertel!==undefined||i.kitTempo!==undefined||i.fork!==undefined)return false;
  const field=this.fieldInput(input);
  if(this.teach==='dash'){if(!i.dash)return false;const ok=this.player.command(field)===true;if(ok){this.teach=null;this.lessonDone=true;this.stage='cave';}return ok;}
  if(i.attack&&this.stage==='shadows')this.attacked=true;
  if((i.attack&&!this.abilities.attack)||(i.dash&&!this.abilities.dash)||((i.dodge||i.slide||i.jump)&&!this.abilities.dodge))return false;
  const own=this.player.command(field);if(own!==undefined)return own;
  if(i.attack)return this.player.press(field);
  return false;
 }

 // ---- step ----
 step(dt:number,input:UnityInput){
  this.paused=!!input.paused;if(this.paused||this.status!=='playing'||this.cue||this.teach)return;dt=clamp(dt,0,.02);
  this.elapsed+=dt;const h=this.hero,now=this.elapsed;
  this.player.step(dt,this.fieldInput(input));h.elevation=0;
  const touches=this.touches;touches.length=0;const attacked=this.attacked;this.attacked=false;
  if(this.shadows.shadows.length)this.shadows.step(dt,now,h,attacked,touches);
  for(const t of touches)this.fx.push({id:++this.effectSerial,kind:'touch',room:0,born:t.at,x:h.x,value:0,target:'hero',source:'mob'+t.mob,point:{x:h.x,y:h.elevation+100,z:h.y}});
  if(this.stage==='shadows'&&this.shadows.outcome)this.settle(this.shadows.outcome);
  if(this.stage==='skyfall'||this.stage==='cave')this.skyfall.step(now,h,b=>this.blast(b));
  this.transitions();
  this.fx=this.fx.filter(f=>now-f.born<1.5).slice(-48);
 }
 private transitions(){const h=this.hero,d=this.dream;
  if(this.cue)return;// a cue raised this step (shadows.end) waits for its answer first
  if(this.stage==='walk'){const dx=h.x-d.riverCue.x,dy=h.y-d.riverCue.y;
   if(dx*dx+dy*dy<=d.riverCue.radius*d.riverCue.radius+1e-9){this.stage='river';this.shadows.place(h,()=>++this.mobSerial);this.raise('shadows.rise');}}
  else if(this.stage==='after'){const a=this.afterFrom,dx=h.x-a.x,dy=h.y-a.y,moved=d.def.after.moved_m*100;
   if(this.elapsed-a.at+1e-9>=d.def.after.wait_s||dx*dx+dy*dy>=moved*moved)this.raise('dragon.roar');}
  else if(this.stage==='skyfall'&&!this.lessonDone){const t=d.dashTeach,dx=h.x-t.x,dy=h.y-t.y;
   // the lesson: inside its circle, or past its line on the way north (so no walk to the cave skips it)
   if(dx*dx+dy*dy<=t.radius*t.radius+1e-9||h.y>=t.y){this.skyfall.teach(this.elapsed,h);this.teach='dash';this.abilities.dash=true;}}
  if((this.stage==='skyfall'||this.stage==='cave')&&this.inCave()){this.stage='done';this.status='complete';this.skyfall.stop();}
 }
 private inCave(){const w=this.walk,h=this.hero;return this.dream.rows[w.cellY(h.y)]?.[w.cellX(h.x)]==='C';}
 // The outcome is in: flags, the note for endured, the end cue.
 private settle(outcome:ShadowOutcome){
  this.flags[STORY_FLAGS.shadows]=outcome;this.flags[STORY_FLAGS.shadowsCut]=this.shadows.cut;
  if(outcome==='endured'&&!this.items.some(i=>i.id==='strange-note'))this.items.push({id:'strange-note',stats:{...this.dream.def.items['strange-note'].stats}});
  this.stage='after';this.raise('shadows.end');
 }
 // A fireball lands: a hero within radius + body is hit (no invulnerable motion but the roll, which the dream does not give).
 private blast(b:Fireball){const h=this.hero,R=this.dream.def.skyfall,dx=h.x-b.x,dy=h.y-b.y,reach=b.radius+this.heroRadius;
  const hit=dx*dx+dy*dy<reach*reach&&h.motion?.kind!=='dodge';let damage=0;
  if(hit){const floor=R.floorHP,before=h.hp;h.hp=Math.max(floor,h.hp-Math.round(h.maxHP*R.damagePct/100));damage=before-h.hp;if(h.hp<=floor)this.staggered=true;}
  this.fx.push({id:++this.effectSerial,kind:'skyfall-blast',room:0,born:b.hitAt,ball:b.id,x:b.x,y:b.y,radius:b.radius,teach:b.teach,hit,damage});
 }

 // ---- snapshot ----
 private objective(){const d=this.dream;
  if(this.stage==='walk'||this.stage==='river')return {kind:'walk-to',x:d.riverCue.x,y:d.riverCue.y};
  if(this.stage==='skyfall'||this.stage==='cave')return {kind:'cave',x:d.cave.x,y:d.cave.y};
  return null;}
 view(){const h=this.hero,a=this.abilities,dashOn=a.dash&&!this.cue,evade=a.dodge&&!this.cue&&!this.teach,R=this.dream.def.shadows;
  return {chapterRun:true,storyRun:true,protocol:STORY_PROTOCOL,tile:'dream',room:0,routeStage:'story',unityBossMode:true,training:true,
   presentationRevision:'combat-view-v1',inputSpace:'world-xz',movementMode:'plane',cameraMode:'QuarterView',heroKit:this.player.heroKit.id,
   traversalProfile:SOURCE_TRAVERSAL.id,status:this.status,phase:'combat',elapsed:this.elapsed,paused:this.paused,auto:false,kills:this.kills,gold:0,
   walkBounds:this.bounds(),bossVisible:false,warning:null,
   hero:JSON.parse(JSON.stringify(h)),mobs:this.shadows.view(),fx:this.fx.map(f=>({...f})),
   resources:{mana:0,maxMana:0,potions:{health:0,mana:0},potionCooldowns:{health:0,mana:0}},cooldowns:Array(6).fill(0),cooldownTotals:Array(6).fill(4),
   ...this.player.readyView(dashOn),...(evade?{}:{jumpReady:false,dodgeReady:false,slideReady:false}),movementSpeed:this.player.runSpeed,
   story:{scene:this.dream.def.id,revision:this.dream.def.revision,stage:this.stage,cue:this.cue?{...this.cue}:null,teach:this.teach,abilities:{...a},
    objective:this.objective(),flags:{...this.flags},items:this.items.map(i=>({id:i.id,stats:{...i.stats}})),skyfall:this.skyfall.view(),staggered:this.staggered,
    shadows:{outcome:this.shadows.outcome,cut:this.shadows.cut,total:this.dream.shadowSpawns.length,endure:this.shadows.endure,endureNeed:R.endure_s,
     far:this.shadows.farFor,farNeed:R.fleeHold_s,touches:this.shadows.touches,noteFrom:this.shadows.noteFrom}}};}
 // The field map for Unity (first snapshot). grid.rows[0] is the south edge (y grows with the row index), as CellWalk reads it.
 private buildMap(){const d=this.dream,m=(id:string,p:{x:number;y:number},extra:object={})=>({id,x:p.x,y:p.y,elevation:0,...extra});
  return {chapterTile:'dream',tileSource:'dream-grid-v1',unityBossMode:true,environment:'story-'+d.def.id+'-v'+d.def.revision,laneY:STORY_LANE_Y,
   story:{scene:d.def.id,revision:d.def.revision},
   grid:{cell:d.cell,originX:d.originX,originY:d.originY,width:d.width,height:d.height,rowOrder:'south-first',rows:[...d.rows]},
   markers:[m('start',d.start),m('riverCue',d.riverCue,{radius:d.riverCue.radius}),m('dashTeach',d.dashTeach,{radius:d.dashTeach.radius}),m('cave',d.cave)],
   shadowSpawns:d.shadowSpawns.map(p=>({x:p.x,y:p.y})),
   terrain:null,bridge:null,obstacles:[],corridors:[],marginCuts:[],regionGates:[],rooms:[],gates:[],tiles:[],width:0,height:0};}
}
