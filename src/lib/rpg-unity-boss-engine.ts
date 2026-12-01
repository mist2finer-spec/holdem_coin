// Unity-only training encounter. The web RogueEngine, economy and its stage kernel stay unchanged.
import {ElementalCombat,elementalVariant,swordAction,elementLineClear,killElementOf,ertelOf,type Ertel} from './rpg-elemental-combat';
import {referenceSkill,skillAim,skillTarget,skillContains} from './rpg-reference-skills';
import {BOSS_CONTACT,hookContact} from './rpg-boss-contact';
import {HERO_CONTACT,heroAttackDefinition,weaponContact} from './rpg-hero-contact';
import {blocksAt,clearLanding,settleLanding} from './rpg-traversal';
import natureMap from './generated/unity-nature-map.json';
export const UNITY_BOSS_PROTOCOL='island-unity-boss-v2';
export type UnityInput={x:number;y:number;auto:boolean;paused?:boolean;attack?:boolean;jump?:boolean;slide?:boolean;dodge?:boolean;dash?:boolean;skill?:number;potion?:'health'|'mana'};
type Motion={next?:Motion;nextAction?:string;cancelledAttackId?:number;jump?:ReturnType<typeof beginJump>;flightDuration?:number;linkedSupports?:number;variant?:number;skillId?:string;target?:{x:number;y:number};radius?:number;damage?:number;kind:string;start:number;duration:number;hitAt:number;from:{x:number;y:number};to:{x:number;y:number};hits?:number[];done?:number;slot?:number;attackId?:number;hitMask?:number;definitionId?:string;timeline?:any;hitIds?:number[];comboStep?:number};
export type UnityRules={playerHP:number;bossHP:number;slimeCount:number;slimeHP:number;attackDamage:number;comboDuration:number;comboHitTimes:number[];warningSeconds:number;blastDamage:number;blastRadius:number;knockbackSeconds:number;hookDamage:number};
// Kit boss fight (2026-11-21): the boss is shown 3.2 m tall instead of the 6.5 m the contact profile was measured at. With a kit hero
// the boss body, hook arms (points and radii), body height and boss spacing (chase stop/re-engage, attack start, arena margin,
// obstacle radius) all scale by this one factor; the warning disc, damage, timing and pattern order do not. No kit = factor 1.
export const KIT_BOSS_HEIGHT=320;
export const KIT_BOSS_SCALE=KIT_BOSS_HEIGHT/(BOSS_CONTACT.bossHeight*100);
// Kit boss leash (brief 4, 2026-11-22, user: "make the boss's movement range smaller"): with a kit hero in the zone-10 arena the boss
// walks only inside this circle around the arena centre (cm; ~39% of the 1030 cm walking wall, so a hero knocked back from beside the
// boss lands well inside the rocks). Legacy / no kit / no arena: no leash.
export const KIT_BOSS_LEASH=Object.freeze({radius:400});
// Hero HP and boss hits (2026-11-30, BRIEF_HP_BEAM_KO.md): the hero has HERO_VITALS.practiceHP (as the zone-10 practice hero handed
// over by MountSundayEngine), and the blast (1,000; beam ticks 200 every .1 s) and hook (100) keep the share of HP they had
// against the 100,000 practice hero (10 %, 20 %/s, 1 %).
export const UNITY_BOSS_RULES:Readonly<UnityRules>=Object.freeze({playerHP:HERO_VITALS.practiceHP,bossHP:1_000_000_000,slimeCount:8,slimeHP:120,attackDamage:60,comboDuration:2.2,comboHitTimes:[.85,1.55],warningSeconds:2,blastDamage:1000,blastRadius:120,knockbackSeconds:1.8,hookDamage:100});
const clamp=(n:number,a:number,b:number)=>Math.max(a,Math.min(b,n));
const LANE_Y=5000,ARENA_X=2670;
const VILLAGE_EXIT_OPEN_SECONDS=.9;
const point=(x:number,y=LANE_Y)=>({x,y});
const distance=(a:{x:number;y:number},b:{x:number;y:number})=>Math.hypot(a.x-b.x,a.y-b.y);
const normalized=(x:number,y:number)=>{const n=Math.hypot(x,y);return n>1e-8?{x:x/n,y:y/n}:{x:1,y:0};};
import {cancelAttack,stepAttackCancel} from './rpg-action-cancel';
import {DashCooldown,dashInput,dashMotionTo,planDashPlanar} from './rpg-hero-dash';
import {type TraversalProfile,jumpDuration,jumpHeight,actionDistance,beginJump,sampleJump,landJump,JUMP_LANDING_SECONDS} from './rpg-traversal-profile';
import {type HeroKit,type IaiHost,iaiCommand,iaiPress,iaiStep,iaiCanReach,iaiSkill} from './rpg-hero-kit-iai';
import {BOSS_BEAM_RULES,type BossBeam,type BeamBlockers,makeBeam,beamAngle,beamContact,beamCut,beamView,beamTickDamage} from './rpg-boss-beam';
import {HERO_VITALS,potionHealAmount} from './rpg-hero-vitals';
import {arenaObstacles} from './rpg-zone-ten-rocks';
import {type DetourMemo,detourGroups,detourDirection} from './rpg-obstacle-detour';
export class UnityBossEngine {
 private elemental=new ElementalCombat();
 public bossDefeated=false;private defeatedAt=-1;private exitWaypoint=0;
 public introStage:'none'|'approach'|'reveal'='none';private introAt=0;private introStartX=0;
 public traversal?:TraversalProfile;
 // Opt-in AUTO skills (boot `autoSkills:true`, or handed over by MountSundayEngine at zone 10). Off = unchanged.
 public autoSkills=false;
 // Opt-in hero kit (handed over by MountSundayEngine at zone 10, or boot `heroKit` in the boss mode). Undefined = the engine's
 // own hero rules, unchanged. With a kit the attack rows, the kit skill timing and the kit AUTO reach come from rpg-hero-kit-iai
 // (planar in the boss room); dodge/jump/slide, knockback, the boss AI, HP and contacts stay this engine's.
 heroKit?:HeroKit;
 get bossScale(){return this.heroKit?KIT_BOSS_SCALE:1;}
 private get bodyRadius(){return BOSS_CONTACT.bodyRadius*this.bossScale;}
 // Kit tempo stage override (as MountSundayEngine.kitTempo); undefined = the kit's switches.tempo.
 kitTempo?:number;
 setKitTempo(v:unknown){if(!this.heroKit||!Number.isInteger(v)||(v as number)<0||(v as number)>=this.heroKit.tempo.stages.length)return false;this.kitTempo=v as number;return true;}
 // Kit boss rune beams (rpg-boss-beam.ts): the straight beam every third attack and the last-stand ring, kit only (no kit = none,
 // no view key). beamTickAt = the earliest time of the next beam damage tick (one clock for all beams); beamStreak = the running
 // touch (first tick fx id, total so far, last tick time) that the HUD shows as one number.
 beams:BossBeam[]=[];private ringDone=false;private beamTickAt=-1;private beamStreak:{id:number;total:number;at:number}|null=null;
 // Development start HP (boot `bossStartHP`, kit only): the boss starts at min(maxHP, v) so the last-stand ring is one hit away.
 // Equipped ertel (as MountSundayEngine.ertel): 'electric' tags normal-attack damage events (element) and their kills (killElement,
 // also on the 'boss-defeated' event); display only. null = none (default). Command {ertel:'electric'|null}.
 ertel:Ertel=null;
 setErtel(v:unknown){const e=ertelOf(v);if(e===undefined)return false;this.ertel=e;return true;}
 // element/killElement keys of a hero normal-attack damage event (none without an ertel: the old event).
 private attackElement(target:any){const e=this.ertel;if(!e)return {};if(target.hp<=0)target.killElement=e;return target.hp<=0?{element:e,killElement:e}:{element:e};}
 setStartHP(v:unknown){if(!this.heroKit||typeof v!=='number'||!Number.isFinite(v)||v<1)return false;this.boss.hp=Math.min(this.boss.maxHP,Math.floor(v));return true;}
 readonly rules:UnityRules;readonly map:any;elapsed=0;room=0;kills=0;status='playing';phase='combat';paused=false;auto=true;
 hero={x:1200,y:LANE_Y,elevation:0,airHeight:0,facing:1,direction:{x:1,y:0},hp:0,maxHP:0,action:'stay1',serial:0,motion:null as Motion|null};
 boss={id:9001,species:9001,unityBoss:true,room:1,x:3500,y:LANE_Y,elevation:0,hp:0,maxHP:0,radius:140,direction:{x:-1,y:0},state:'idle',action:'idle',facing:-1,motion:null as Motion|null};
 slimes:Array<any>=[];fx:Array<any>=[];warning:null|{id:number;attackId:number;x:number;z:number;radius:number;born:number;explodeAt:number}=null;
 skillSupportCounts=Array<number>(6).fill(0);skillIds=Array<string>(6).fill('');cooldowns=[0,0,0,0,0,0];cooldownTotals=[4,4,4,4,4,4];skillEnabled=[false,false,false,false,false,false];
 resources={mana:1000,maxMana:1000,potions:{health:3,mana:3},potionCooldowns:{health:0,mana:0}};
 private bossIdleUntil=0;private bossChaseUntil=0;private attackSerial=0;private heroComboStep=0;private previousHero={x:0,y:0,elevation:0,airHeight:0};
 private dodgeAt=0;private jumpAt=0;private attackAt=0;private bossAt=0;private bossTurn=0;private effectSerial=0;private rollRecoveryUntil=0;
 // Dash button (rpg-hero-dash). A new boss engine starts ready: the zone-10 entrance (walk-in + 1.25 s reveal) outlasts the 1 s cooldown.
 private dashCooldown=new DashCooldown();
 constructor(seed=111,rules:Partial<UnityRules>={},public readonly arena?:any){
  this.rules={...UNITY_BOSS_RULES,...rules,comboHitTimes:[...(rules.comboHitTimes??UNITY_BOSS_RULES.comboHitTimes)]};this.hero.hp=this.hero.maxHP=this.rules.playerHP;this.boss.hp=this.boss.maxHP=this.rules.bossHP;
  const width=185,height=216;this.map=arena?{seed,unityBossMode:true,zoneTenArena:true,environment:arena.revision,laneY:LANE_Y,zone:9,terrain:arena.terrain,obstacles:arenaObstacles(arena),arena,rooms:[],tiles:[],gates:[],width:0,height:0}:{seed,width,height,unityBossMode:true,environment:'nature-authored-v2',laneY:LANE_Y,
   rooms:[{id:0,x1:22,x2:44,y1:103,y2:105,elevation:0,kind:'slime',branch:'main'},{id:1,x1:55,x2:184,y1:25,y2:215,elevation:0,kind:'boss',branch:'main'}],
   tiles:Array(width*height).fill(0),gates:[],bridge:natureMap.bridge,terrain:{originX:natureMap.originX,originZ:natureMap.originZ,step:natureMap.step,width:natureMap.width,height:natureMap.height,heights:natureMap.heights},obstacles:natureMap.obstacles};
  for(let i=0;i<this.rules.slimeCount;i++)this.slimes.push({id:i+1,species:1003,room:0,x:1500+i*80,y:LANE_Y,elevation:0,hp:this.rules.slimeHP,maxHP:this.rules.slimeHP,radius:16,state:'walk',facing:-1,nextAttack:0});
  if(arena){this.boss.x=arena.boss.x;this.boss.y=arena.boss.y;this.hero.x=arena.entry.x;this.hero.y=arena.entry.y;}
  this.hero.elevation=this.groundAt(this.hero.x,this.hero.y);this.boss.elevation=this.groundAt(this.boss.x,this.boss.y);

 }
 enterArena(staged=false){this.slimes=[];this.room=1;this.phase='boss';this.hero.x=this.boss.x-240;this.hero.y=this.boss.y;this.hero.elevation=this.groundAt(this.hero.x,this.hero.y);this.bossIdleUntil=this.elapsed+.9;this.bossChaseUntil=this.elapsed+2.25;this.bossAt=this.elapsed+2.5;if(staged){this.introStage='approach';this.introAt=this.elapsed;this.hero.x=this.arena?this.arena.entry.x:this.boss.x-600;this.hero.y=this.arena?this.arena.entry.y:this.boss.y;this.introStartX=this.hero.x;this.hero.elevation=this.groundAt(this.hero.x,this.hero.y);this.phase='boss-approach';}}
 private effect(kind:string,x:number,value?:number,extra:any={}){this.fx.push({id:++this.effectSerial,kind,x,room:this.room,born:this.elapsed,value,...extra});if(this.fx.length>48)this.fx.splice(0,this.fx.length-48);}
 get slimeCleared(){return this.slimes.every(m=>m.hp<=0);}
 private bounds(){if(this.arena){const t=this.map.terrain;return {minX:t.originX*100,maxX:(t.originX+(t.width-1)*t.step)*100,minY:LANE_Y+t.originZ*100,maxY:LANE_Y+(t.originZ+(t.height-1)*t.step)*100};}return this.room===1?{minX:ARENA_X,maxX:8700,minY:1200,maxY:10300}:this.slimeCleared?{minX:1100,maxX:8700,minY:LANE_Y,maxY:LANE_Y}:{minX:1100,maxX:2140,minY:LANE_Y,maxY:LANE_Y};}
 private blocked(x:number,y:number,radius=18){return this.outsideArena(x,y,radius)||this.map.obstacles.some((o:any)=>Math.hypot(o.x-x,o.y-y)<o.radius+radius);}
 private heroBlocked(x:number,y:number){if(this.outsideArena(x,y,20))return true;const kind=this.hero.motion?.kind;if(kind==='dodge')return this.traversal?this.blocked(x,y):false;const feet=this.hero.motion?.jump?.worldY??this.groundAt(x,y)+this.hero.airHeight;if(kind==='jump')return this.map.obstacles.some((o:any)=>blocksAt(x,y,feet,o,(a,b)=>this.groundAt(a,b)))||this.room===1&&this.boss.hp>0&&blocksAt(x,y,feet,{...this.boss,bodyHeight:650*this.bossScale},(a,b)=>this.groundAt(a,b));return this.blocked(x,y)||this.room===1&&this.boss.hp>0&&Math.hypot(x-this.boss.x,y-this.boss.y)<this.bodyRadius+BOSS_CONTACT.heroRadius;}
 private separateBody(){
  if(this.room!==1||this.boss.hp<=0||this.hero.motion?.kind==='dodge')return;
  const dx=this.hero.x-this.boss.x,dy=this.hero.y-this.boss.y,r=this.bodyRadius+BOSS_CONTACT.heroRadius,d=Math.hypot(dx,dy);if(d>=r)return;
  const angle=d>1e-6?Math.atan2(dy,dx):Math.atan2(-this.boss.direction.y,-this.boss.direction.x),bounds=this.bounds();
  // A radial correction may be outside the arena or inside a tree. Search a bounded ring,
  // preferring the nearest direction, rather than clamping back into the boss cylinder.
  for(let i=0;i<=64;i++){const offset=i===0?0:Math.ceil(i/2)*Math.PI/32*(i%2?1:-1),a=angle+offset;
   const x=this.boss.x+Math.cos(a)*(r+.01),y=this.boss.y+Math.sin(a)*(r+.01);
   if(x<bounds.minX||x>bounds.maxX||y<bounds.minY||y>bounds.maxY||this.blocked(x,y))continue;
   this.hero.x=x;this.hero.y=y;return;
  }
 }

 private moveHero(x:number,y=this.hero.y){
  const b=this.bounds(),px=this.hero.x,py=this.hero.y;
  x=clamp(x,b.minX,b.maxX);y=this.room===1?clamp(y,b.minY,b.maxY):LANE_Y;
  // Small collision substeps keep a dash from tunnelling through authored tree trunks.
  const steps=Math.max(1,Math.ceil(Math.hypot(x-px,y-py)/8));
  for(let i=1;i<=steps;i++){const nx=px+(x-px)*i/steps,ny=py+(y-py)*i/steps;if(!this.heroBlocked(nx,ny)){this.hero.x=nx;this.hero.y=ny;}else if(Math.abs(nx-this.hero.x)>.001&&!this.heroBlocked(nx,this.hero.y))this.hero.x=nx;else if(Math.abs(ny-this.hero.y)>.001&&!this.heroBlocked(this.hero.x,ny))this.hero.y=ny;else break;}
  if(this.arena)return;
  if(this.hero.x>=ARENA_X&&this.slimeCleared){if(this.room!==1){this.bossIdleUntil=this.elapsed+.9;this.bossChaseUntil=this.bossIdleUntil+1.35;this.bossAt=this.bossChaseUntil+.25;}this.room=1;this.phase='boss';}else if(this.slimeCleared)this.phase='bridge';
 }
 // Dash button: both ground axes in the arena, x only on the slime bridge; own cooldown, not the roll's; no invulnerability (as the lanes).
 private dash(input:UnityInput){if(!this.dashCooldown.ready(this.elapsed))return false;const h=this.hero,planar=this.room===1;
  const plan=planDashPlanar(planar?h:{...h,direction:{x:h.facing,y:0}},this.inputDirection(input),this.skillTargets,BOSS_CONTACT.heroRadius);
  const dy=planar?plan.dir.y:0;this.dashCooldown.start(this.elapsed);this.faceHero(plan.dir.x,dy);
  h.motion=dashMotionTo(h,point(h.x+plan.dir.x*plan.travel,h.y+dy*plan.travel),this.elapsed,++this.attackSerial);h.action='dash';h.serial++;return true;}
 private inputDirection(input:UnityInput){let x=clamp(input.x,-1,1),y=this.room===1?clamp(input.y,-1,1):0;const length=Math.hypot(x,y);if(length>1){x/=length;y/=length;}return {x,y};}
 private faceHero(x:number,y:number){this.hero.direction=normalized(x,y);if(Math.abs(x)>.01)this.hero.facing=Math.sign(x);}
 // Kit host: the same contract MountSundayEngine gives the kit. planar = the boss room (QuarterView plane movement).
 private kitHost():IaiHost{this.boss.radius=this.bodyRadius;const h=this.hero,planar=this.room===1;return {hero:h,mobs:this.room===0?this.slimes:[this.boss],elapsed:this.elapsed,planar,heroRadius:BOSS_CONTACT.heroRadius,nextAttackId:()=>++this.attackSerial,
  face:(x,y)=>this.faceHero(x,planar?y:0),advance:(dx,dy=0)=>this.moveHero(h.x+dx,h.y+dy),strike:(m,d,p,at)=>this.kitStrike(m,d,p,at),
  clear:m=>this.sees(m),command:i=>this.command(i),
  skillReady:s=>this.castSpec(s)!==null,...(this.autoSkills?{autoSkill:()=>this.autoSkillSlot()}:{}),tempo:this.kitTempo};}
 // A kit row's contact (stepWeapon's damage event and death rule, the kit's damage number and contact point).
 private kitStrike(target:any,damage:number,point:any,contactAt:number){const m=this.hero.motion!;target.hp=Math.max(0,target.hp-damage);
  this.effect('damage',point.x,damage,{target:target.unityBoss?'boss':'mob'+target.id,damageKind:'attack',attackId:m.attackId,definitionId:m.definitionId,strike:0,contactAt,contactRevision:this.heroKit!.revision,point,part:'iai-edge',...this.attackElement(target)});
  if(target.hp<=0){this.kills++;target.state='death';if(target.unityBoss){this.defeatBoss();}else if(this.slimeCleared){this.phase='bridge';this.effect('slime-clear',this.hero.x);}}}
 command(input:UnityInput){
  if((input as any).ertel!==undefined)return this.setErtel((input as any).ertel);
  if(this.heroKit&&(input as any).kitTempo!==undefined)return this.setKitTempo((input as any).kitTempo);
  if(this.status!=='playing'||this.paused||input.paused||this.introStage!=='none'||this.bossDefeated)return false;
  if(input.potion){const k=input.potion;if(this.resources.potions[k]<=0||this.resources.potionCooldowns[k]>0)return false;this.resources.potions[k]--;this.resources.potionCooldowns[k]=5;if(k==='health')this.hero.hp=Math.min(this.hero.maxHP,this.hero.hp+potionHealAmount(this.hero.maxHP));else this.resources.mana=this.resources.maxMana;return true;}
  if(this.heroKit){const kit=iaiCommand(this.kitHost(),this.heroKit,input);if(kit!==undefined)return kit;}
  const cancelled=cancelAttack(this.hero,input,this.elapsed,()=>this.command(input));if(cancelled!==undefined)return cancelled;
  if(dashInput(input))return this.dash(input);
  if(input.jump||input.slide||input.dodge){
   if(input.jump?this.elapsed<this.jumpAt:this.elapsed<this.dodgeAt)return false;
   const inputDir=this.inputDirection(input),dir=Math.hypot(inputDir.x,inputDir.y)>.1?normalized(inputDir.x,inputDir.y):this.room===1?this.hero.direction:{x:this.hero.facing,y:0};const kind=input.jump?'jump':input.slide?'slide':'dodge',duration=input.jump ? (this.traversal?jumpDuration(this.traversal):.86) : .65;
   const b=this.bounds(),distance=this.traversal?actionDistance(this.traversal,kind,duration):input.jump?150:input.slide?200:120;
   this.hero.motion={kind,attackId:++this.attackSerial,definitionId:'hero-'+kind,timeline:{active:[],cancelFrom:1},start:this.elapsed,duration,hitAt:0,from:point(this.hero.x,this.hero.y),to:point(clamp(this.hero.x+dir.x*distance,b.minX,b.maxX),clamp(this.hero.y+dir.y*distance,b.minY,b.maxY))};if(input.jump&&this.traversal){this.hero.motion.jump=beginJump(this.hero.elevation);this.hero.motion.flightDuration=duration;this.hero.motion.duration+=JUMP_LANDING_SECONDS;}this.faceHero(dir.x,dir.y);this.hero.action=input.jump?'jump1':input.slide?'sliding1':'avoid1';this.hero.serial++;
   if(input.jump)this.jumpAt=this.elapsed+1.05;else this.dodgeAt=this.elapsed+1.2;if(input.dodge)this.rollRecoveryUntil=this.elapsed+.72;return true;
  }
  if(input.skill!==undefined){const slot=input.skill,spec=this.castSpec(slot);if(!spec)return false;
   const targets=this.skillTargets;const center=skillAim(this.hero,targets,spec,this.heroKit?(spec as {ahead?:number}).ahead:undefined,this.sees,this.map.obstacles,this.arena?this.outsideArenaPoint:undefined);this.faceHero(center.x-this.hero.x,this.room===1?center.y-this.hero.y:0);this.resources.mana-=spec.mana;this.cooldowns[slot]=this.cooldownTotals[slot]=spec.cooldown;this.hero.motion={kind:'skill',slot,skillId:spec.id,variant:elementalVariant(this.skillIds[slot]),linkedSupports:this.skillSupportCounts[slot],target:center,radius:spec.radius,damage:spec.damage,attackId:++this.attackSerial,definitionId:spec.id,start:this.elapsed,duration:spec.duration,hitAt:spec.hitAt,from:point(this.hero.x,this.hero.y),to:point(this.hero.x,this.hero.y),done:0,...(this.heroKit?{kit:this.heroKit.id}:{})};this.hero.action=this.heroKit?this.heroKit.skill.action:spec.id==='sun-cleave'?'skill1':'skill2';this.hero.serial++;return true;}
  if(input.attack&&this.heroKit)return iaiPress(this.kitHost(),this.heroKit,input.x,this.room===1?input.y:0);
  if(input.attack&&this.elapsed>=this.attackAt){this.attackAt=this.elapsed+.55;this.hero.motion={kind:'attack',start:this.elapsed,duration:.55,hitAt:.22,from:point(this.hero.x,this.hero.y),to:point(this.hero.x,this.hero.y),done:0};this.hero.action=swordAction(++this.heroComboStep);this.hero.motion.comboStep=(this.heroComboStep-1)%5+1;this.hero.motion.hitIds=[];this.hero.motion.attackId=++this.attackSerial;this.hero.motion.definitionId='hero-'+this.hero.action;const d=heroAttackDefinition(this.hero.action);this.hero.motion.timeline={active:[{strike:0,from:d.activeFrom,to:d.activeTo}],cancelFrom:d.cancelFrom,contactRevision:HERO_CONTACT.revision};const dir=this.inputDirection(input);if(Math.hypot(dir.x,dir.y)>.1)this.faceHero(dir.x,dir.y);this.hero.serial++;return true;}return false;
 }
 // The manual cast rule (slot 0-5, enabled, cooled down, mana >= 50 and >= the skill's); null = no. Targets as the manual aim.
 private castSpec(slot:number){if(!Number.isInteger(slot)||slot<0||slot>=6||!this.skillEnabled[slot]||this.cooldowns[slot]>0||this.resources.mana<50)return null;const base=referenceSkill(this.skillIds[slot]),spec=this.heroKit?iaiSkill(this.heroKit,base):base;return this.resources.mana>=spec.mana?spec:null;}
 private get skillTargets():any[]{return this.room===0?this.slimes:[this.boss];}
 // AUTO skill pick: the leftmost castable slot with a living target in its reach (skillTarget, the skillAim rule); -1 = none.
 autoSkillSlot(){for(let s=0;s<6;s++){const spec=this.castSpec(s);if(spec&&skillTarget(this.hero,this.skillTargets,spec,this.sees))return s;}return -1;}
 // The hero's sight line to a body (sword gate, skill aim): no obstacle between them (rpg-elemental-combat elementLineClear).
 private sees=(m:{x:number;y:number;elevation:number})=>elementLineClear({...this.hero,elevation:this.hero.elevation+35},{...m,elevation:m.elevation+35},this.map.obstacles);
 private damageHero(amount:number,kind:string,contact:any={}){if(this.hero.motion?.kind==='dodge'||this.hero.motion?.kind==='knockback')return false;this.hero.hp=Math.max(1,this.hero.hp-amount);this.effect('damage',this.hero.x,amount,{target:'hero',damageKind:kind,...contact});return true;}
 private heroHit(skill:boolean){
  const motion=this.hero.motion;if(!skill||!motion?.target)return;if(motion.skillId!=='sun-cleave'){this.elemental.cast(motion.skillId!,motion.variant??1,this.hero,{...motion.target,elevation:this.groundAt(motion.target.x,motion.target.y)},motion.start+motion.hitAt,motion.attackId!,motion.damage!,this.elementWorld(),motion.linkedSupports,(motion as any).kit?motion.radius:undefined);return;}
  this.effect('skill-impact',motion.target.x,undefined,{skillId:motion.skillId,attackId:motion.attackId,z:motion.target.y,elevation:this.groundAt(motion.target.x,motion.target.y),radius:motion.radius,born:motion.start+motion.hitAt});
  const candidates=this.room===0?this.slimes:this.boss.hp>0?[this.boss]:[];
  for(const target of candidates){if(target.hp<=0||!skillContains(target,motion.target,motion.radius!))continue;
   const damage=motion.damage!;target.hp=Math.max(0,target.hp-damage);this.effect('damage',target.x,damage,{target:target.unityBoss?'boss':'mob'+target.id,damageKind:'skill',attackId:motion.attackId,strike:0,contactAt:motion.start+motion.hitAt,point:{x:target.x,y:target.elevation+30,z:target.y}});
   if(target.hp<=0){this.kills++;target.state='death';if(target.unityBoss){this.defeatBoss();}else if(this.slimeCleared){this.phase='bridge';this.effect('slime-clear',this.hero.x);}}
  }
 }
 private stepWeapon(dt:number){
  const m=this.hero.motion!;if(this.hero.hp<=0)return;const d=heroAttackDefinition(this.hero.action),end=Math.min(d.activeTo,(this.elapsed-m.start)/m.duration),start=Math.max(d.activeFrom,(this.elapsed-dt-m.start)/m.duration);if(end<start)return;
  const candidates=this.room===0?this.slimes:this.boss.hp>0?[this.boss]:[];const samples=Math.max(1,Math.ceil((end-start)*d.segments*2));
  for(let i=0;i<=samples;i++){const phase=start+(end-start)*i/samples;for(const target of candidates){if(target.hp<=0||(m.hitIds??=[]).includes(target.id))continue;const hit=weaponContact(this.hero.action,phase,{...this.hero,sideView:this.room===0},target);if(!hit||!this.sees(target))continue;
   const contactAt=m.start+phase*m.duration;m.hitIds!.push(target.id);target.hp=Math.max(0,target.hp-this.rules.attackDamage);
   this.effect('damage',hit.point.x,this.rules.attackDamage,{target:target.unityBoss?'boss':'mob'+target.id,damageKind:'attack',attackId:m.attackId,definitionId:m.definitionId,strike:0,contactAt,contactRevision:HERO_CONTACT.revision,point:hit.point,part:'blade',...this.attackElement(target)});
   if(target.hp<=0){this.kills++;target.state='death';if(target.unityBoss){this.defeatBoss();}else if(this.slimeCleared){this.phase='bridge';this.effect('slime-clear',this.hero.x);}}
  }}
 }
 private stepHero(dt:number,input:UnityInput){
  if(stepAttackCancel(this.hero,this.elapsed))return;
  // Kit rows / recover / skill hitstop run in rpg-hero-kit-iai first (as in MountSundayEngine).
  if(this.heroKit&&iaiStep(this.kitHost(),this.heroKit,dt,input))return;const m=this.hero.motion;
  if(m){const age=this.elapsed-m.start,t=clamp(age/m.duration,0,1);
   if(m.kind==='jump'&&m.jump&&this.traversal){sampleJump(this.hero,m,this.traversal,age);if(m.jump.landedAt===null){const u=clamp(age/m.flightDuration!,0,1);this.moveHero(m.from.x+(m.to.x-m.from.x)*u,m.from.y+(m.to.y-m.from.y)*u);}const wasLanded=m.jump.landedAt!==null;const done=landJump(this.hero,m,age,this.groundAt(this.hero.x,this.hero.y));if(!wasLanded&&m.jump.landedAt!==null)settleLanding(this.hero,m.from,this.room===1?[this.boss]:this.slimes,this.map.obstacles,this.bounds(),(x,y)=>this.groundAt(x,y),this.room===1);if(done){this.hero.motion=null;this.hero.action='stay1';}return;}
   if(['jump','slide','dodge'].includes(m.kind)){this.hero.airHeight=m.kind==='jump'?(this.traversal?jumpHeight(this.traversal,age):400*t*(1-t)):0;this.moveHero(m.from.x+(m.to.x-m.from.x)*t,m.from.y+(m.to.y-m.from.y)*t);if(m.kind==='slide')this.hero.action=t<.7?'sliding1':'sliding2';}
   else if(m.kind==='knockback'){const flight=clamp(age/.45,0,1);this.moveHero(m.from.x+(m.to.x-m.from.x)*flight,m.from.y+(m.to.y-m.from.y)*flight);this.hero.airHeight=age<.45?4*210*flight*(1-flight):0;this.hero.action=age<.45?'knockback':age<1.2?'knockdown':'getup';}
   else if(m.kind==='attack')this.stepWeapon(dt);
   else if(m.kind==='rush'){const u=t*t*(3-2*t);this.moveHero(m.from.x+(m.to.x-m.from.x)*u,m.from.y+(m.to.y-m.from.y)*u);}
   else if(age>=m.hitAt&&!m.done){m.done=1;this.heroHit(m.kind==='skill');}
   if(t>=1){if(m.kind==='dodge'||m.kind==='jump'){settleLanding(this.hero,m.from,this.room===1?[this.boss]:this.slimes,this.map.obstacles,this.bounds(),(x,y)=>this.groundAt(x,y),this.room===1);}this.hero.motion=null;this.hero.airHeight=0;this.hero.action='stay1';}return;
  }
  let direction=this.inputDirection(input);
  if(this.auto&&Math.hypot(direction.x,direction.y)<.1&&this.elapsed<this.rollRecoveryUntil){this.hero.action='stay1';return;}
  if(this.auto&&this.autoSkills&&Math.hypot(direction.x,direction.y)<.1){const s=this.autoSkillSlot();if(s>=0&&this.command({...input,skill:s}))return;}
  if(this.auto&&Math.hypot(direction.x,direction.y)<.1){const target=this.room===0?this.slimes.filter(m=>m.hp>0).sort((a,b)=>distance(a,this.hero)-distance(b,this.hero))[0]:this.boss.hp>0?this.boss:null;
   // Kit: press when the row a press starts now would reach (iaiCanReach), facing the target first; else walk to it.
   if(target&&this.heroKit){if(iaiCanReach(this.kitHost(),this.heroKit,target)){this.faceHero(target.x-this.hero.x,this.room===1?target.y-this.hero.y:0);this.command({...input,attack:true});return;}}
   else if(target){if(distance(target,this.hero)<(target.unityBoss?185:95)){this.command({...input,attack:true});return;}}
   if(target){direction=this.arena&&this.room===1?this.detour(this.hero,target,BOSS_CONTACT.heroRadius,this.heroDetour):normalized(target.x-this.hero.x,this.room===1?target.y-this.hero.y:0);}else if(this.room===0&&this.slimeCleared)direction={x:1,y:0};}
  if(Math.hypot(direction.x,direction.y)>.1){this.moveHero(this.hero.x+direction.x*(this.traversal?.run??210)*dt,this.hero.y+direction.y*(this.traversal?.run??210)*dt);this.faceHero(direction.x,direction.y);this.hero.action='run1';}else this.hero.action='stay1';

 }
 private stepIntro(dt:number){
  if(this.introStage==='approach'){this.phase='boss-approach';this.hero.x=Math.min(this.introStartX+300,this.hero.x+150*dt);this.hero.action='walk';this.hero.direction={x:1,y:0};this.hero.elevation=this.groundAt(this.hero.x,this.hero.y);
   if(this.hero.x>=this.introStartX+300-.001){this.introStage='reveal';this.introAt=this.elapsed;this.phase='boss-reveal';this.hero.action='stay1';this.effect('boss-arrival',this.boss.x,undefined,{z:this.boss.y,elevation:this.boss.elevation,radius:200});}
  }else{this.phase='boss-reveal';this.hero.action='stay1';if(this.elapsed-this.introAt>=1.25){this.introStage='none';this.phase='boss';this.bossIdleUntil=this.elapsed+.25;this.bossChaseUntil=this.elapsed+2.4;this.bossAt=this.elapsed+2.65;}}
 }
 private elementWorld(){return {targets:this.room===0?this.slimes:[this.boss],obstacles:this.map.obstacles,ground:(x:number,y:number)=>this.groundAt(x,y),
  emit:(f:any)=>this.effect(f.kind,f.x,undefined,f),
  damage:(t:any,damage:number,attackId:number,at:number,element:string,p:any)=>{t.hp=Math.max(0,t.hp-damage);const k=t.hp?undefined:killElementOf(element);if(k)t.killElement=k;this.effect('damage',p.x,damage,{target:t.unityBoss?'boss':'mob'+t.id,damageKind:'skill',element,attackId,contactAt:at,point:{x:p.x,y:p.elevation,z:p.y},...(k?{killElement:k}:{})});if(!t.hp){this.kills++;t.state='death';if(t.unityBoss){this.defeatBoss();}else if(this.slimeCleared)this.phase='bridge';}},
  impulse:(t:any,dx:number,dy:number)=>{const b=this.bounds(),x=clamp(t.x+dx,b.minX+t.radius,b.maxX-t.radius),y=this.room===0?LANE_Y:clamp(t.y+dy,b.minY+t.radius,b.maxY-t.radius);if(!this.blocked(x,y,t.radius)){t.x=x;t.y=y;t.elevation=this.groundAt(x,y);}}};}
 private stepSlimes(dt:number){if(this.room!==0)return;for(const m of this.slimes){if(m.hp<=0)continue;const delta=this.hero.x-m.x;if(Math.abs(delta)>70){m.x=clamp(m.x+Math.sign(delta)*75*dt,1150,2120);m.state='walk';}else{m.state='attack';if(this.elapsed>=m.nextAttack){m.nextAttack=this.elapsed+1.5;this.damageHero(50,'attack');}}m.facing=Math.sign(delta)||-1;m.elevation=this.groundAt(m.x,m.y);}}
 private stepBoss(dt:number){
  if(this.room!==1||this.boss.hp<=0||this.hero.hp<=0)return;const m=this.boss.motion;
  if(m){const age=this.elapsed-m.start;if(m.kind==='boss-combo'){
    const start=Math.max(0,(age-dt)/m.duration),end=Math.min(1,age/m.duration);m.hitMask??=0;
    for(const w of BOSS_CONTACT.windows){if((m.hitMask&(1<<w.strike))!==0||end<w.from||start>w.to)continue;
     const lo=Math.max(start,w.from),hi=Math.min(end,w.to),samples=Math.max(1,Math.ceil((hi-lo)*BOSS_CONTACT.segments*2));
     for(let i=0;i<=samples;i++){const phase=lo+(hi-lo)*i/samples,t=dt>0?clamp((m.start+phase*m.duration-(this.elapsed-dt))/dt,0,1):1,from=this.previousHero;
      const hero={...this.hero,x:from.x+(this.hero.x-from.x)*t,y:from.y+(this.hero.y-from.y)*t,elevation:from.elevation+(this.hero.elevation-from.elevation)*t,airHeight:from.airHeight+(this.hero.airHeight-from.airHeight)*t};
      const hit=hookContact(phase,w.hand,this.boss,hero,this.bossScale);if(!hit)continue;
      const contactAt=m.start+phase*m.duration,contact={attackId:m.attackId,strike:w.strike,contactAt,contactRevision:BOSS_CONTACT.revision,point:hit.point,part:hit.part};
      if(this.damageHero(this.rules.hookDamage,'hook',contact)){m.hitMask|=1<<w.strike;this.effect('boss-hook',hit.point.x,w.strike+1,{...contact,z:hit.point.z-LANE_Y,elevation:hit.point.y,damageKind:'attack'});}break;
     }
    }
   }
   if(m.kind==='boss-beam'&&m.definitionId==='boss-beam-ring'){const lead=this.beams.find(b=>b.attackId===m.attackId&&b.index===0);if(lead){const a=beamAngle(lead,this.elapsed);this.boss.direction={x:Math.cos(a),y:Math.sin(a)};if(Math.abs(this.boss.direction.x)>.01)this.boss.facing=Math.sign(this.boss.direction.x);}}
   if(age>=m.duration){this.boss.motion=null;this.boss.action='idle';this.bossIdleUntil=this.elapsed+(m.kind==='boss-combo'?1.25:m.kind==='boss-beam'?BOSS_BEAM_RULES.rest:1.6);this.bossChaseUntil=this.bossIdleUntil+1.35;this.bossAt=this.bossChaseUntil+.3;}return;
  }
  if(this.heroKit&&!this.ringDone&&this.boss.hp<=this.boss.maxHP*BOSS_BEAM_RULES.ring.hpFraction){this.startBeams('ring');return;}
  if(this.elapsed<this.bossIdleUntil){this.boss.action='idle';return;}
  this.boss.direction=normalized(this.hero.x-this.boss.x,this.hero.y-this.boss.y);this.boss.facing=this.hero.x<this.boss.x?-1:1;
  const s=this.bossScale,cycle=this.heroKit?BOSS_BEAM_RULES.cycle:2,goal=this.leashGoal(),out=this.heroBeyondLeash();
  if(distance(this.hero,this.boss)>190*s&&(this.elapsed<this.bossChaseUntil||this.bossTurn%cycle===0&&distance(this.hero,this.boss)>360*s)&&(goal===this.hero||distance(goal,this.boss)>.5)){
   const d=this.arena?this.detour(this.boss,goal,100*s,this.bossDetour):goal===this.hero?this.boss.direction:normalized(goal.x-this.boss.x,goal.y-this.boss.y),f=goal===this.hero?1:Math.min(1,distance(goal,this.boss)/(110*dt));
   if(this.bossDetour.group>=0){this.boss.direction={x:d.x,y:d.y};if(Math.abs(d.x)>.01)this.boss.facing=Math.sign(d.x);}
   const b=this.bounds(),{x:nx,y:ny}=this.inLeash(clamp(this.boss.x+d.x*110*dt*f,b.minX+150*s,b.maxX-150*s),clamp(this.boss.y+d.y*110*dt*f,b.minY+150*s,b.maxY-150*s)),from=point(this.boss.x,this.boss.y);
   if(!this.blocked(nx,ny,100*s)){this.boss.x=nx;this.boss.y=ny;}else if(!this.blocked(nx,this.boss.y,100*s))this.boss.x=nx;else if(!this.blocked(this.boss.x,ny,100*s))this.boss.y=ny;
   // Arena: a boss that cannot move (pressed on a rock it cannot pass) stands and keeps its attack clock instead of walking in place.
   if(this.arena&&distance(from,this.boss)<.2*110*dt*f)this.boss.action='idle';
   else{this.bossAt=Math.max(this.bossAt,this.elapsed+.55);this.boss.action='walk';this.boss.elevation=this.groundAt(this.boss.x,this.boss.y);if(distance(this.hero,this.boss)>450*s)return;}
  }else this.boss.action='idle';
  if(this.elapsed<this.bossAt)return;
  let turn=this.bossTurn++%cycle;if(turn===0&&out)turn=this.bossTurn++%cycle;if(turn===2){this.startBeams('line');return;}
  if(turn===0){this.boss.motion={kind:'boss-combo',definitionId:'boss-hook-pair',timeline:{active:BOSS_CONTACT.windows,cancelFrom:1,contactRevision:BOSS_CONTACT.revision},attackId:++this.attackSerial,hitMask:0,start:this.elapsed,duration:this.rules.comboDuration,hitAt:this.rules.comboHitTimes[0],hits:[...this.rules.comboHitTimes],done:0,from:point(this.boss.x,this.boss.y),to:point(this.boss.x,this.boss.y)};this.boss.action='combo';}
  else {this.boss.motion={kind:'boss-throw',definitionId:'boss-throw',timeline:{active:[{strike:0,from:1/1.65,to:1/1.65}],cancelFrom:1},attackId:++this.attackSerial,start:this.elapsed,duration:1.65,hitAt:1,from:point(this.boss.x,this.boss.y),to:point(this.boss.x,this.boss.y)};this.boss.action='throw';this.warning={id:++this.effectSerial,attackId:this.boss.motion.attackId!,x:this.hero.x,z:this.hero.y-LANE_Y,radius:this.rules.blastRadius,born:this.elapsed,explodeAt:this.elapsed+this.rules.warningSeconds};}
 }
 // Zone-10 arena walkers go round the inner rock groups (rpg-obstacle-detour); one side memo per walker (boss, AUTO hero).
 private bossDetour:DetourMemo={group:-1,side:1};private heroDetour:DetourMemo={group:-1,side:1};
 private detour(a:{x:number;y:number},goal:{x:number;y:number},radius:number,memo:DetourMemo){return detourDirection(a,goal,detourGroups(this.map.obstacles,radius),memo);}
 // Kit boss leash: where the boss walks to (the hero, or the point of the leash circle nearest the hero) and the one place that
 // decides "hero out of the boss's range" (beyond hook start range from that edge: the hook turn is skipped, throw and beam still come).
 // A later ranged attack for this case belongs here (heroBeyondLeash).
 private leashGoal():{x:number;y:number}{if(!this.heroKit||!this.arena)return this.hero;const c=this.arena.center,R=KIT_BOSS_LEASH.radius,dx=this.hero.x-c.x,dy=this.hero.y-c.y,d=Math.hypot(dx,dy);
  return d<=R?this.hero:point(c.x+dx/d*R,c.y+dy/d*R);}
 // A walk step that a detour would take past the leash circle stays on it (straight steps toward leashGoal never leave it).
 private inLeash(x:number,y:number){if(!this.heroKit||!this.arena)return {x,y};const c=this.arena.center,R=KIT_BOSS_LEASH.radius,dx=x-c.x,dy=y-c.y,d=Math.hypot(dx,dy);return d<=R+1e-9?{x,y}:{x:c.x+dx/d*R,y:c.y+dy/d*R};}
 heroBeyondLeash(){const g=this.leashGoal();return g!==this.hero&&distance(this.hero,g)>450*this.bossScale;}
 // Beam cast: the direction is fixed now (toward the hero), the boss stands still for the whole cast. Line = one beam from the
 // boss front; ring = count beams evenly around the boss that turn clockwise on screen after the fire (rpg-boss-beam.ts).
 private startBeams(kind:'line'|'ring'){
  const R=BOSS_BEAM_RULES,ring=kind==='ring',attackId=++this.attackSerial,base=Math.atan2(this.hero.y-this.boss.y,this.hero.x-this.boss.x),n=ring?R.ring.count:1;
  for(let i=0;i<n;i++)this.beams.push(makeBeam({id:++this.effectSerial,attackId,kind,index:i,x:this.boss.x,y:this.boss.y,elevation:this.boss.elevation,angle:base+i*Math.PI*2/n,at:this.elapsed,...(ring?{sustain:R.ring.sustain,turn:-R.ring.turnDegPerSecond*Math.PI/180}:{})}));
  const lead=this.beams[this.beams.length-n];if(ring)this.ringDone=true;
  this.boss.direction={x:Math.cos(base),y:Math.sin(base)};if(Math.abs(this.boss.direction.x)>.01)this.boss.facing=Math.sign(this.boss.direction.x);
  this.boss.motion={kind:'boss-beam',definitionId:ring?'boss-beam-ring':'boss-beam',timeline:{active:[],cancelFrom:1},attackId,start:this.elapsed,duration:lead.endAt-this.elapsed,hitAt:lead.fireAt-this.elapsed,from:point(this.boss.x,this.boss.y),to:point(this.boss.x,this.boss.y)};this.boss.action='beam';
 }
 // Beam judgement: only between fireAt and stopAt (the charge seals are the warning). While the hero touches a firing beam: one
 // damage tick (beamTickDamage) every BOSS_BEAM_RULES.tick seconds on one clock for all beams; no knockback, no stagger (2026-11-23,
 // boss-beam-dot-20261123). Dodge / knockdown (damageHero refuses) and a jump over jumpClear take nothing. Tick fx carry dotId (fx id
 // of the first tick of this touch) and dotTotal (damage of this touch so far) so the HUD can show one running number.
 // Rocks stop the beams (rpg-boss-beam beamCut): the map obstacles and, in the zone-10 arena, the boulder ring line.
 private beamBlockers():BeamBlockers{const a=this.arena;return {obstacles:this.map.obstacles,...(a?{wall:{x:a.center.x,y:a.center.y,radius:a.radius+BOSS_BEAM_RULES.block.arenaWall}}:{})};}
 private stepBeams(){
  if(!this.beams.length)return;this.beams=this.beams.filter(b=>this.elapsed<b.endAt);if(this.room!==1||this.boss.hp<=0||this.hero.airHeight>BOSS_BEAM_RULES.jumpClear)return;
  if(this.elapsed+1e-6<this.beamTickAt)return;
  const blockers=this.beamBlockers();
  for(const b of this.beams){const c=beamContact(b,this.elapsed,this.hero,BOSS_CONTACT.heroRadius,blockers);if(!c)continue;
   const R=BOSS_BEAM_RULES,damage=beamTickDamage(this.rules.blastDamage),s=this.beamStreak,go=s!==null&&this.elapsed-s.at<=R.tick*1.5+1e-6,id=this.effectSerial+1;
   const total=(go?s!.total:0)+damage,dotId=go?s!.id:id;
   if(!this.damageHero(damage,'skill',{attackId:b.attackId,definitionId:b.kind==='ring'?'boss-beam-ring':'boss-beam',beamId:b.id,contactAt:this.elapsed,point:{x:c.x,y:b.elevation+b.height,z:c.y},dotId,dotTotal:total}))break;
   b.hit=true;this.beamTickAt=this.elapsed+R.tick;this.beamStreak={id:dotId,total,at:this.elapsed};break;
  }
 }
 // Brief 3 (2026-11-22, user: "the boulders are the map edge: a hit still throws the hero, but never past them"). Knockback (blast,
 // line beam, ring beam; 260 cm and 1.8 s unchanged) ends at the last point of its straight path that the walking wall (arena circle
 // less the hero radius, boulder obstacles; the exit corridor once open) allows. The kernel already stopped the hero there, but motion.to
 // kept the unreachable point and the Unity knockback projection (NativeCombatPresentation, from -> to over .45 s) drew the hero flying
 // through the boulders, then snapping back. No arena (two rooms): the old bounds clamp only.
 private knockbackTo(dir:{x:number;y:number}){const b=this.bounds(),to=point(clamp(this.hero.x+dir.x*260,b.minX,b.maxX),clamp(this.hero.y+dir.y*260,b.minY,b.maxY));
  if(!this.arena)return to;const px=this.hero.x,py=this.hero.y,steps=Math.max(1,Math.ceil(Math.hypot(to.x-px,to.y-py)/8));let end=point(px,py);
  for(let i=1;i<=steps;i++){const x=px+(to.x-px)*i/steps,y=py+(to.y-py)*i/steps;if(this.outsideArena(x,y,20)||this.blocked(x,y))break;end=point(x,y);}return end;}
 private detonate(){const w=this.warning;if(!w||this.elapsed+1e-8<w.explodeAt)return;this.warning=null;this.effect('explosion',w.x,this.rules.blastDamage,{radius:w.radius,z:w.z,damageKind:'skill',warningId:w.id,attackId:w.attackId,contactAt:w.explodeAt});
  if(Math.hypot(this.hero.x-w.x,this.hero.y-LANE_Y-w.z)>w.radius||this.hero.airHeight>120||this.hero.motion?.kind==='dodge')return;
  if(this.damageHero(this.rules.blastDamage,'skill',{attackId:w.attackId,contactAt:w.explodeAt,warningId:w.id})){const dir=normalized(this.hero.x-this.boss.x,this.hero.y-this.boss.y);this.hero.motion={kind:'knockback',start:this.elapsed,duration:this.rules.knockbackSeconds,hitAt:0,from:point(this.hero.x,this.hero.y),to:this.knockbackTo(dir)};this.hero.action='knockback';this.hero.serial++;}
 }
 step(dt:number,input:UnityInput){this.boss.radius=this.bodyRadius;this.paused=!!input.paused;this.auto=input.auto;if(this.status!=='playing'||this.paused)return;dt=clamp(dt,0,.02);this.elapsed+=dt;
  for(let i=0;i<6;i++)this.cooldowns[i]=Math.max(0,this.cooldowns[i]-dt);for(const k of ['health','mana'] as const)this.resources.potionCooldowns[k]=Math.max(0,this.resources.potionCooldowns[k]-dt);
  if(this.introStage!=='none'){this.stepIntro(dt);return;}
  if(this.bossDefeated&&this.arena){this.stepVillageExit(dt,input);this.fx=this.fx.filter(f=>this.elapsed-f.born<2.5);return;}
  this.previousHero={x:this.hero.x,y:this.hero.y,elevation:this.hero.elevation,airHeight:this.hero.airHeight};this.stepHero(dt,input);this.separateBody();this.hero.elevation=this.groundAt(this.hero.x,this.hero.y);this.stepSlimes(dt);this.stepBoss(dt);this.elemental.step(this.elapsed,dt,this.elementWorld());this.separateBody();this.detonate();this.stepBeams();this.hero.elevation=this.groundAt(this.hero.x,this.hero.y);this.fx=this.fx.filter(f=>this.elapsed-f.born<2.5);
 }
 groundAt(x:number,y=LANE_Y){const t=this.map.terrain,z=(y-LANE_Y)/100,gx=clamp((x/100-t.originX)/t.step,0,t.width-1),gz=clamp((z-t.originZ)/t.step,0,t.height-1),ix=Math.min(t.width-2,Math.floor(gx)),iz=Math.min(t.height-2,Math.floor(gz)),a=t.heights;
  const low=a[iz*t.width+ix]+(a[iz*t.width+ix+1]-a[iz*t.width+ix])*(gx-ix),high=a[(iz+1)*t.width+ix]+(a[(iz+1)*t.width+ix+1]-a[(iz+1)*t.width+ix])*(gx-ix);let ground=(low+(high-low)*(gz-iz))*100;
  const b=this.map.bridge;if(b&&x>=b.from&&x<=b.to&&Math.abs(z)<=.65){const heights=b.heightCore as number[],i=(x-b.from)/(b.to-b.from)*(heights.length-1),n=Math.floor(i);ground=Math.max(ground,heights[n]+(heights[Math.min(n+1,heights.length-1)]-heights[n])*(i-n));}return ground;
 }
 // Storm-call wall rule (rpg-reference-skills stormGround, 2026-11-30 user: "the storm cannot pass a wall, boundary only"): the arena edge
 // (and the village-exit lane after the boss) is the wall the hero cannot cross, so the storm point stops in front of it too.
 private readonly outsideArenaPoint=(x:number,y:number)=>this.outsideArena(x,y,0);
 private outsideArena(x:number,y:number,radius:number){
  if(!this.arena)return false;const a=this.arena;if(Math.hypot(x-a.center.x,y-a.center.y)<=a.radius-radius)return false;
  if(this.villageExitProgress<1)return true;
  const path=[a.center,...a.exitWaypoints];for(let i=1;i<path.length;i++){const p=path[i-1],q=path[i],dx=q.x-p.x,dy=q.y-p.y,t=clamp(((x-p.x)*dx+(y-p.y)*dy)/(dx*dx+dy*dy),0,1);if(Math.hypot(x-p.x-dx*t,y-p.y-dy*t)<=220-radius)return false;}return true;
 }
 private defeatBoss(){
  if(this.bossDefeated)return;this.bossDefeated=true;this.defeatedAt=this.elapsed;this.warning=null;this.beams=[];this.boss.motion=null;this.boss.action='death';this.elemental.clear();this.effect('boss-defeated',this.boss.x,undefined,(this.boss as any).killElement?{killElement:(this.boss as any).killElement}:{});
  if(this.arena){this.phase='village-exit';this.exitWaypoint=0;}else{this.status='won';this.phase='complete';}
 }
 private get villageExitProgress(){return this.bossDefeated?clamp((this.elapsed-this.defeatedAt)/VILLAGE_EXIT_OPEN_SECONDS,0,1):0;}
 private stepVillageExit(dt:number,input:UnityInput){
  this.hero.motion=null;this.hero.airHeight=0;let direction=this.inputDirection(input);const waypoints=this.arena.exitWaypoints;
  const autoRun=input.auto&&Math.hypot(direction.x,direction.y)<.1;
  if(autoRun){if(this.villageExitProgress<1)direction={x:0,y:0};else{while(this.exitWaypoint<waypoints.length-1&&distance(this.hero,waypoints[this.exitWaypoint])<70)this.exitWaypoint++;const p=waypoints[this.exitWaypoint];direction=this.detour(this.hero,p,BOSS_CONTACT.heroRadius,this.heroDetour);}}
  const speed=autoRun?(this.traversal?.run??210):180;
  if(Math.hypot(direction.x,direction.y)>.1){this.moveHero(this.hero.x+direction.x*speed*dt,this.hero.y+direction.y*speed*dt);this.faceHero(direction.x,direction.y);this.hero.action=autoRun?'run1':'walk';}else this.hero.action='stay1';
  this.hero.elevation=this.groundAt(this.hero.x,this.hero.y);
  if(distance(this.hero,waypoints[waypoints.length-1])<100){this.status='won';this.phase='complete';this.hero.action='stay1';this.effect('village-arrived',this.hero.x);}
 }

 // Ertel trial skill keys only while one is alive (none = the old view).
 private trialSkillView(){const balls=this.elemental.ballView(this.elapsed),mines=this.elemental.placedMines();return {...(balls.length?{lightningBalls:balls}:{}),...(mines.length?{arcMines:mines}:{})};}
 private beamViews(){const blockers=this.beamBlockers();return this.beams.map(b=>beamView(b,LANE_Y,beamCut(b,Math.min(this.elapsed,b.stopAt),blockers)));}
 view(){const b=this.bounds();return {...(this.arena?{zoneTenArena:true,bossDefeated:this.bossDefeated,bossDefeatedAt:this.defeatedAt,villageExitProgress:this.villageExitProgress,villageExitOpen:this.villageExitProgress>=1,villageEntered:this.status==='won',exitTarget:this.arena.exitWaypoints.at(-1)}:{}),...(this.traversal?{traversalProfile:this.traversal.id,movementSpeed:this.traversal.run}:{}),presentationRevision:'combat-view-v1',inputSpace:'world-xz',movementMode:this.room===1&&this.introStage!=='approach'?'plane':'lane',bossCadence:{idleUntil:this.bossIdleUntil,chaseUntil:this.bossChaseUntil,nextAttackAt:this.bossAt},contactRevision:BOSS_CONTACT.revision,bodyRadius:this.bodyRadius,heroRadius:BOSS_CONTACT.heroRadius,heroHeight:BOSS_CONTACT.heroHeight,unityBossMode:true,protocol:UNITY_BOSS_PROTOCOL,totalRooms:2,training:true,room:this.room,status:this.status,phase:this.phase,elapsed:this.elapsed,paused:this.paused,auto:this.auto,kills:this.kills,gold:0,hero:{...this.hero,direction:{...this.hero.direction},motion:this.hero.motion?JSON.parse(JSON.stringify(this.hero.motion)):null},mobs:[...this.slimes.map(m=>({...m})),{...this.boss,motion:this.boss.motion?JSON.parse(JSON.stringify(this.boss.motion)):null}],warning:this.warning?{...this.warning}:null,fx:this.fx.map(f=>({...f})),walkBounds:b,cleared:this.slimeCleared?[0]:[],visited:this.room===1?[0,1]:[0],cameraMode:this.room===1&&this.boss.hp>0&&this.introStage!=='approach'?'QuarterView':'Side25D',bossVisible:this.room===1&&this.introStage!=='approach'&&(!this.arena||!this.bossDefeated||this.elapsed-this.defeatedAt<3.5),bossIntroActive:this.introStage!=='none',bossIntroStage:this.introStage,bossRevealAt:this.introAt,elementalProjectiles:this.elemental.view(this.elapsed),resources:JSON.parse(JSON.stringify(this.resources)),cooldowns:[...this.cooldowns],cooldownTotals:[...this.cooldownTotals],...(this.ertel?{ertel:this.ertel}:{}),...this.trialSkillView(),...this.dashCooldown.view(this.elapsed,this.introStage==='none'&&!this.bossDefeated),jumpReady:this.elapsed>=this.jumpAt&&(!this.hero.motion||this.hero.motion.kind==='attack'||!!this.heroKit&&this.hero.motion.kind==='recover'),dodgeReady:this.elapsed>=this.dodgeAt&&(!this.hero.motion||this.hero.motion.kind==='attack'||!!this.heroKit&&this.hero.motion.kind==='recover'),slideReady:this.elapsed>=this.dodgeAt&&(!this.hero.motion||this.hero.motion.kind==='attack'||!!this.heroKit&&this.hero.motion.kind==='recover'),...(this.heroKit?{heroKit:this.heroKit.id,bossScale:this.bossScale,beams:this.beamViews()}:{})};}
}
