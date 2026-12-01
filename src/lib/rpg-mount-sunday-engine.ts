import zoneTenArena from './generated/zone-ten-arena.json';
import {HERO_VITALS,potionHealAmount} from './rpg-hero-vitals';
import {ElementalCombat,elementalVariant,swordAction,elementLineClear,killElementOf,ertelOf,type Ertel} from './rpg-elemental-combat';
import {referenceSkill,skillAim,skillTarget,skillContains,packSwordContact} from './rpg-reference-skills';
import zones from './generated/mount-sunday-zones.json';
import {heroAttackDefinition,weaponContact,HERO_CONTACT} from './rpg-hero-contact';
import {UnityBossEngine} from './rpg-unity-boss-engine';
import {blocksAt,clearLanding,settleLanding} from './rpg-traversal';
import type {UnityInput} from './rpg-unity-boss-engine';
import {cancelAttack,stepAttackCancel} from './rpg-action-cancel';
import {type TraversalProfile,jumpDuration,jumpHeight,actionDistance,beginJump,sampleJump,landJump,JUMP_LANDING_SECONDS} from './rpg-traversal-profile';
import {type HeroKit,type IaiHost,iaiCommand,iaiPress,iaiStep,iaiCanReach,iaiSkill} from './rpg-hero-kit-iai';
import {TutorialStage} from './rpg-tutorial-stage';
import {DashCooldown,dashInput,dashMotion,planDash} from './rpg-hero-dash';
import {type Segment,type ForkId,type BranchId,BRANCH_IDS,forkAfter,forkById,nextSegment,sceneOf,forkRandom,forkSeedState,branchPoints} from './rpg-mount-forks';
const clamp=(v:number,a:number,b:number)=>Math.max(a,Math.min(b,v));
const LANE=5000;
export const MOUNT_RULES=Object.freeze({speed:600,slimeSpeed:115,slimeRadius:12.5,heroRadius:20,totalPerZone:30,activeCap:12,spawnInterval:3.4,packSize:6,slimeHP:90,damage:60});
export class MountSundayEngine {
 private elemental=new ElementalCombat();
 private bossEncounter:UnityBossEngine|null=null;private bossReady=false;
 map:any;room=0;elapsed=0;status='playing';phase='combat';auto=true;paused=false;kills=0;spawned=0;zoneKills=0;readyZone=-1;
 skillSupportCounts=Array<number>(6).fill(0);skillIds=Array<string>(6).fill('');skillEnabled=Array<boolean>(6).fill(false);cooldowns=Array<number>(6).fill(0);cooldownTotals=Array<number>(6).fill(4);
 hero={x:0,y:LANE,elevation:0,airHeight:0,facing:1,direction:{x:1,y:0},hp:HERO_VITALS.practiceHP,maxHP:HERO_VITALS.practiceHP,action:'stay1',serial:0,motion:null as any};
 mobs:any[]=[];fx:any[]=[];resources={mana:1000,maxMana:1000,potions:{health:3,mana:3},potionCooldowns:{health:0,mana:0}};
 private dashCooldown=new DashCooldown();private rng:number;private nextSpawn=0;private attackSerial=0;private comboStep=0;private effectSerial=0;private nextAttack=0;private nextDodge=0;private mobSerial=0;
 // Opt-in hero kit (boot `heroKit`, like `traversalProfile`). Undefined = the engine's own attack rules, unchanged.
 heroKit?:HeroKit;
 // K6: kit tempo stage override (boot `kitTempo`, command {kitTempo}); undefined = the kit's switches.tempo. Read when a kit
 // row or recover starts, so a change applies from the next one.
 kitTempo?:number;
 setKitTempo(v:unknown){if(!this.heroKit||!Number.isInteger(v)||(v as number)<0||(v as number)>=this.heroKit.tempo.stages.length)return false;this.kitTempo=v as number;return true;}
 // Opt-in AUTO skills (boot `autoSkills:true`, K1). On: AUTO casts the leftmost slot that castSpec allows and that has a
 // living target in its reach (skillTarget, the skillAim rule), through command() like a button. Off = unchanged.
 autoSkills=false;
 // Zone-10 boss hero (boot `bossHero`): default = the kit hero (heroKit/kitTempo handed to the boss engine). true (`bossHero:'legacy'`)
 // = the boss engine's own hero, the pre-kit zone-10 fight kept for event maps. Without a kit both are the same.
 bossHeroLegacy=false;
 // Development boss start HP (boot `bossStartHP`): handed to the kit boss at entry (UnityBossEngine.setStartHP; no kit = ignored).
 bossStartHP?:number;
 setBossStartHP(v:number){this.bossStartHP=v;this.bossEncounter?.setStartHP(v);}
 // Equipped ertel (2026-11-23, maintenance/ertel-electric-20261123): 'electric' tags the hero's normal-attack damage events with
 // element 'electric' and their kills with killElement (display only: no damage, timing or contact change). null = none (default;
 // the practice boot turns it on). Command {ertel:'electric'|null} (also while paused); handed to the zone-10 boss engine.
 ertel:Ertel=null;
 setErtel(v:unknown){const e=ertelOf(v);if(e===undefined)return false;this.ertel=e;this.bossEncounter?.setErtel(e);return true;}
 // Hands the kit to the boss engine (enterBoss, every boss step, and the boot after it sets heroKit). No kit = no write.
 syncBoss(){const b=this.bossEncounter;if(!b)return;const kit=this.bossHeroLegacy?undefined:this.heroKit;if(b.heroKit!==kit)b.heroKit=kit;if(kit)b.kitTempo=this.kitTempo;}
 // Opt-in three-way forks (boot `forks:{enabled:true,seed}`, K2-K4, rpg-mount-forks.ts). null = the 10-zone route, unchanged.
 route:null|{seed:number;rng:number;segment:Segment;picks:Partial<Record<ForkId,BranchId>>;taken:Array<{fork:ForkId;id:BranchId;scene:number}>;holdX:number|null}=null;
 // Tutorial stage (boot `tutorial`, rpg-tutorial-stage.ts): a flat walk-only zone with no mobs and no attack/skill/potion input.
 // null = the 10-zone route, unchanged.
 tutorial:TutorialStage|null=null;
 enterTutorial(stage:TutorialStage){this.tutorial=stage;this.enter(0);this.map=stage.map(LANE);this.hero.x=stage.startX();this.hero.y=LANE;this.hero.elevation=this.groundAt(this.hero.x,this.hero.y);this.readyZone=0;}
 constructor(seed=111,public traversal?:TraversalProfile,previewZone=0){this.rng=seed>>>0;this.enter(clamp(Math.floor(previewZone),0,9));}
 private random(){this.rng=(Math.imul(this.rng,1664525)+1013904223)>>>0;return this.rng/4294967296;}
 private enterBoss(){const boss=new UnityBossEngine(111,{slimeCount:0,bossHP:2000,playerHP:this.hero.maxHP},zoneTenArena);boss.traversal=this.traversal;boss.enterArena(true);boss.hero.hp=this.hero.hp;boss.resources=JSON.parse(JSON.stringify(this.resources));boss.cooldowns=[...this.cooldowns];boss.skillEnabled=[...this.skillEnabled];boss.skillIds=[...this.skillIds];boss.skillSupportCounts=[...this.skillSupportCounts];boss.autoSkills=this.autoSkills;boss.setErtel(this.ertel);this.bossEncounter=boss;this.syncBoss();if(this.bossStartHP!==undefined)boss.setStartHP(this.bossStartHP);this.map={...boss.map,zone:9,routeStage:'boss',sceneKey:'MountZone10'};this.room=9;this.phase='boss-loading';}
 get zone(){return this.tutorial?this.tutorial.zone:zones[this.room];}get planar(){return false; /* Only the separate boss arena uses planar movement. */}
 private enter(index:number){if(index===9){this.enterBoss();return;}this.elemental.clear();this.room=index;const z=this.zone;this.map={zone:index,mountSunday:true,unityBossMode:true,environment:'mount-sunday-stream-v1',laneY:LANE,terrain:z.terrain,path:z.path,halfWidth:z.halfWidth,obstacles:z.obstacles,rooms:zones.map((v:any)=>({id:v.id,x1:v.minX/48,x2:v.maxX/48-1,elevation:v.path[0].y*100,kind:'slime',branch:'main'})),gates:[],tiles:[],width:0,height:0};this.hero.x=z.minX+80;this.hero.y=LANE+this.centerZ(this.hero.x)*100;this.hero.elevation=this.groundAt(this.hero.x,this.hero.y);this.hero.motion=null;this.hero.action='stay1';this.hero.airHeight=0;this.hero.serial++;this.mobs=[];this.fx=[];this.spawned=this.zoneKills=0;this.nextSpawn=this.elapsed+1;this.phase='combat';if(this.route){this.route.holdX=null;this.map.forks=this.forkMap();}}
 // ---- forks (only with this.route) ----
 enableForks(seed:unknown){const s=Number.isInteger(seed)?(seed as number)>>>0:111;this.route={seed:s,rng:forkSeedState(s),segment:{kind:'zone',zone:this.bossEncounter?9:this.room},picks:{},taken:[],holdX:null};if(!this.bossEncounter)this.map={...this.map,forks:this.forkMap()};}
 // Fork shape for Unity (map.forks): the fork at the end of this segment, absolute kernel coordinates (y includes the lane).
 private forkMap(){const r=this.route!,s=r.segment,f=s.kind==='zone'?forkAfter(s.zone):undefined;if(!f)return [];const start=this.forkStart(f.back);
  return [{id:f.id,x:start.x,y:start.y,elevation:this.groundAt(start.x,start.y),rejoin:f.rejoin,branches:BRANCH_IDS.map(id=>({id,name:f.branches[id].name,scene:f.branches[id].scene,event:f.branches[id].event,points:branchPoints(f,id,start).map(p=>({...p,elevation:this.groundAt(p.x,p.y)}))}))}];}
 private forkStart(back:number){const x=this.zone.maxX-back;return {x,y:LANE+this.centerZ(x)*100};}
 private nextScene(){const r=this.route;if(!r)return this.room+1;const n=nextSegment(r.segment,r.picks);return n?sceneOf(n):null;}
 private sceneReady(){if(!this.route)return this.readyZone>=this.room;const n=this.nextScene();return this.readyZone===this.room||n!==null&&this.readyZone===n;}
 private go(s:Segment){const r=this.route!;r.segment=s;if(s.kind==='branch')r.taken.push({fork:s.fork,id:s.id,scene:s.scene});if(s.kind==='zone'&&s.zone===9)this.enterBoss();else this.enter(sceneOf(s));}
 private pickFork(f:ForkId,id:BranchId){this.route!.picks[f]=id;this.phase='exit';}
 // Zone end with forks: walk to the fork point and wait (AUTO picks at once from the fork stream), then walk the branch,
 // then enter its scene; elsewhere the old exit (right edge, next scene from the route table, zone 8 -> boss).
 private stepRoute(input:UnityInput){const r=this.route!,s=r.segment,f=s.kind==='zone'?forkAfter(s.zone):undefined,h=this.hero;
  const hold=()=>{if(r.holdX!==null&&h.x>r.holdX){h.x=r.holdX;h.y=LANE+this.centerZ(h.x)*100;h.elevation=this.groundAt(h.x,h.y);}};
  if(f&&!r.picks[f.id]){if(this.phase!=='fork'){this.phase='exit';if(h.x>=this.forkStart(f.back).x-1e-9){this.phase='fork';r.holdX=h.x;}}
   if(this.phase==='fork'){hold();if(input.auto){const n=forkRandom(r.rng);r.rng=n.state;this.pickFork(f.id,BRANCH_IDS[Math.min(2,Math.floor(n.value*3))]);}}return;}
  if(f){const m=h.motion;if(m?.kind!=='fork-walk'){hold();this.phase='exit';return;}
   if(this.elapsed-m.start<m.duration-1e-9){this.phase='exit';return;}
   if(this.readyZone===m.scene)this.go({kind:'branch',fork:f.id,id:m.id,scene:m.scene,after:f.after});else this.phase='waiting-next';return;}
  this.phase='exit';if(h.x>=this.zone.maxX-70){const n=nextSegment(s,r.picks)!;if(s.kind==='zone'&&s.zone===8)this.go(n);else if(this.readyZone===sceneOf(n))this.go(n);else this.phase='waiting-next';}}
 // Starts the branch walk once the hero is free (a kit sheathe finishes first). The walk ignores obstacles: the paths are checked.
 private startForkWalk(){const r=this.route;if(!r||this.zoneKills!==30)return false;const s=r.segment,f=s.kind==='zone'?forkAfter(s.zone):undefined,id=f&&r.picks[f.id];if(!f||!id)return false;
  const h=this.hero,line=branchPoints(f,id,this.forkStart(f.back)),rest=line.filter(p=>p.x>h.x+1),points=[{x:h.x,y:h.y},...(rest.length?rest:[line.at(-1)!])];
  let length=0;for(let i=1;i<points.length;i++)length+=Math.hypot(points[i].x-points[i-1].x,points[i].y-points[i-1].y);
  const speed=this.heroKit?.runSpeed??this.traversal?.run??MOUNT_RULES.speed;
  h.motion={kind:'fork-walk',fork:f.id,id,scene:f.branches[id].scene,start:this.elapsed,duration:length/speed,hitAt:0,speed,length,points,from:{...points[0]},to:{...points.at(-1)!}};h.action='run1';h.serial++;return true;}
 private stepForkWalk(m:any){const h=this.hero;let d=Math.min(m.length,(this.elapsed-m.start)*m.speed);
  for(let i=1;i<m.points.length;i++){const a=m.points[i-1],b=m.points[i],l=Math.hypot(b.x-a.x,b.y-a.y);if(d<=l||i===m.points.length-1){const t=l>0?Math.min(1,d/l):1;h.x=a.x+(b.x-a.x)*t;h.y=a.y+(b.y-a.y)*t;this.face(b.x-a.x,b.y-a.y);break;}d-=l;}
  h.airHeight=0;h.action=this.elapsed-m.start<m.duration-1e-9?'run1':'stay1';}
 centerZ(x:number){const p=this.zone.path,m=x/100;for(let i=1;i<p.length;i++)if(p[i].x>=m){const t=clamp((m-p[i-1].x)/Math.max(.0001,p[i].x-p[i-1].x),0,1);return p[i-1].z+(p[i].z-p[i-1].z)*t;}return p.at(-1)!.z;}
 groundAt(x:number,y:number){const t=this.zone.terrain,gx=clamp((x/100-t.originX)/t.step,0,t.width-1),gz=clamp(((y-LANE)/100-t.originZ)/t.step,0,t.height-1),ix=Math.min(t.width-2,Math.floor(gx)),iz=Math.min(t.height-2,Math.floor(gz)),a=t.heights,u=gx-ix,v=gz-iz;return 100*((a[iz*t.width+ix]*(1-u)+a[iz*t.width+ix+1]*u)*(1-v)+(a[(iz+1)*t.width+ix]*(1-u)+a[(iz+1)*t.width+ix+1]*u)*v);}
 private bounds(){return {minX:this.zone.minX+35,maxX:this.zone.maxX-35,minY:LANE+Math.min(...this.zone.path.map(p=>p.z))*100-this.zone.halfWidth*100,maxY:LANE+Math.max(...this.zone.path.map(p=>p.z))*100+this.zone.halfWidth*100};}
 private walk(actor:{x:number;y:number},dx:number,dy:number){const b=this.bounds(),steps=Math.max(1,Math.ceil(Math.hypot(dx,dy)/6));for(let i=0;i<steps;i++){let x=clamp(actor.x+dx/steps,b.minX,b.maxX),center=LANE+this.centerZ(x)*100,y=actor!==this.hero?clamp(actor.y+dy/steps,center-Math.min(140,this.zone.halfWidth*100-18),center+Math.min(140,this.zone.halfWidth*100-18)):center;const radius=actor===this.hero?MOUNT_RULES.heroRadius:MOUNT_RULES.slimeRadius;
 const kind=actor===this.hero?this.hero.motion?.kind:null,feet=this.hero.motion?.jump?.worldY??this.groundAt(x,y)+this.hero.airHeight;
 if((kind!=='dodge'||this.traversal)&&this.zone.obstacles.some(o=>kind==='jump'?blocksAt(x,y,feet,o,(a,b)=>this.groundAt(a,b)):Math.hypot(x-o.x,y-o.y)<o.radius+radius))break;
 const bodies=actor===this.hero?this.mobs:[this.hero,...this.mobs];
 if(kind!=='dodge'&&bodies.some(other=>other!==actor&&other.hp>0&&(kind!=='jump'||feet<(other.elevation??0)+(other.bodyHeight??31))&&Math.hypot(x-other.x,y-other.y)<radius+(other===this.hero?MOUNT_RULES.heroRadius:other.radius)&&Math.hypot(x-other.x,y-other.y)<Math.hypot(actor.x-other.x,actor.y-other.y)))break;actor.x=x;actor.y=y;}}
 private kitHost():IaiHost{const h=this.hero;return {hero:h,mobs:this.mobs,elapsed:this.elapsed,planar:this.planar,heroRadius:MOUNT_RULES.heroRadius,nextAttackId:()=>++this.attackSerial,face:(x,y)=>this.face(x,y),advance:dx=>this.walk(h,dx,0),strike:(m,d,p,at)=>this.hit(m,d,p,at),
  clear:m=>this.sees(m),command:i=>this.command(i),
  skillReady:s=>this.castSpec(s)!==null,...(this.autoSkills?{autoSkill:()=>this.autoSkillSlot()}:{}),tempo:this.kitTempo};}
 // The manual cast rule: slot 0-5, enabled (trigger slots are off), cooled down, mana >= 50 and >= the skill's. null = no.
 private castSpec(s:number){if(!Number.isInteger(s)||s<0||s>5||!this.skillEnabled[s]||this.cooldowns[s]>0||this.resources.mana<50)return null;const base=referenceSkill(this.skillIds[s]),spec=this.heroKit?iaiSkill(this.heroKit,base):base;return this.resources.mana>=spec.mana?spec:null;}
 // AUTO skill pick: the leftmost castable slot with a living target in its reach; -1 = none.
 // The hero's sight line to a body (sword gate, skill aim): no obstacle between them (rpg-elemental-combat elementLineClear).
 private sees=(m:{x:number;y:number;elevation:number})=>elementLineClear({...this.hero,elevation:this.hero.elevation+30},{...m,elevation:m.elevation+30},this.zone.obstacles);
 autoSkillSlot(){for(let s=0;s<6;s++){const spec=this.castSpec(s);if(spec&&skillTarget(this.hero,this.mobs,spec,this.sees))return s;}return -1;}
 private face(x:number,y:number){const d=Math.hypot(x,y);if(d<.001)return;this.hero.direction={x:x/d,y:y/d};if(Math.abs(x)>.001)this.hero.facing=Math.sign(x);}
 acceptClientHints(raw:unknown){if(!raw||typeof raw!=='object')return;if(this.bossEncounter){if((raw as any).readyBoss===true)this.bossReady=true;return;}const n=(raw as any).readyZone;if(this.route){if(Number.isInteger(n)&&(n===this.room||n===this.nextScene()))this.readyZone=n;return;}if(Number.isInteger(n)&&n>=this.room&&n<=Math.min(9,this.room+1))this.readyZone=n;}
 command(input:UnityInput){if((input as any).ertel!==undefined)return this.setErtel((input as any).ertel);if((input as any).kitTempo!==undefined)return this.setKitTempo((input as any).kitTempo);if(this.bossEncounter){this.bossEncounter.skillEnabled=[...this.skillEnabled];this.bossEncounter.skillIds=[...this.skillIds];this.bossEncounter.skillSupportCounts=[...this.skillSupportCounts];return this.bossReady&&this.bossEncounter.command(input);}if(this.status!=='playing'||this.paused||input.paused||(this.route?!this.sceneReady():this.readyZone<this.room)||this.phase==='loading')return false;
  if(this.tutorial&&this.tutorial.refuses(input))return false;
  // forks: the branch walk takes no other command; {fork:'inner'|'middle'|'outer'} picks while the fork waits.
  if(this.route){if(this.hero.motion?.kind==='fork-walk')return false;const id=(input as any).fork;if(id!==undefined){const s=this.route.segment,f=s.kind==='zone'?forkAfter(s.zone):undefined;if(this.phase!=='fork'||!f||this.route.picks[f.id]||!BRANCH_IDS.includes(id))return false;this.pickFork(f.id,id);return true;}}
  if(input.potion){const k=input.potion;if(this.resources.potions[k]<=0||this.resources.potionCooldowns[k]>0)return false;this.resources.potions[k]--;this.resources.potionCooldowns[k]=5;if(k==='health')this.hero.hp=Math.min(this.hero.maxHP,this.hero.hp+potionHealAmount(this.hero.maxHP));else this.resources.mana=1000;return true;}
  if(this.heroKit){const kit=iaiCommand(this.kitHost(),this.heroKit,input);if(kit!==undefined)return kit;}
  const cancelled=cancelAttack(this.hero,input,this.elapsed,()=>this.command(input));if(cancelled!==undefined)return cancelled;
  if(dashInput(input))return this.dash(input);
  if(input.dodge||input.slide||input.jump){if(this.elapsed<this.nextDodge)return false;this.nextDodge=this.elapsed+1;const d=Math.hypot(input.x,this.planar?input.y:0);let dir=d>.1?{x:input.x/d,y:this.planar?input.y/d:0}:this.hero.direction;this.face(dir.x,dir.y);const kind=input.jump?'jump':input.slide?'slide':'dodge',roll=kind==='dodge'?this.heroKit?.dodge:undefined,duration=input.jump?(this.traversal?jumpDuration(this.traversal):.7):roll?.duration??.45,distance=roll?.distance??(this.traversal?actionDistance(this.traversal,kind,duration):220);this.hero.motion={kind,start:this.elapsed,duration,hitAt:0,from:{x:this.hero.x,y:this.hero.y},to:{x:this.hero.x+dir.x*distance,y:this.hero.y+dir.y*distance},attackId:++this.attackSerial};if(input.jump&&this.traversal){this.hero.motion.jump=beginJump(this.hero.elevation);this.hero.motion.flightDuration=duration;this.hero.motion.duration+=JUMP_LANDING_SECONDS;}this.hero.action=input.jump?'jump1':input.slide?'sliding1':'avoid1';this.hero.serial++;return true;}
  if(input.skill!==undefined){const s=input.skill,spec=this.castSpec(s);if(!spec)return false;const center=skillAim(this.hero,this.mobs,spec,(spec as {ahead?:number}).ahead,this.sees,this.zone.obstacles);this.face(center.x-this.hero.x,0);this.cooldowns[s]=this.cooldownTotals[s]=spec.cooldown;this.resources.mana-=spec.mana;this.hero.motion={kind:'skill',slot:s,skillId:spec.id,variant:elementalVariant(this.skillIds[s]),linkedSupports:this.skillSupportCounts[s],target:center,radius:spec.radius,damage:spec.damage,start:this.elapsed,duration:spec.duration,hitAt:spec.hitAt,done:0,attackId:++this.attackSerial,definitionId:spec.id,...(this.heroKit?{kit:this.heroKit.id}:{})};this.hero.action=this.heroKit?this.heroKit.skill.action:spec.id==='sun-cleave'?'skill1':'skill2';this.hero.serial++;return true;}
  if(input.attack&&this.heroKit)return iaiPress(this.kitHost(),this.heroKit,input.x);
  if(input.attack&&this.elapsed>=this.nextAttack){this.nextAttack=this.elapsed+.55;this.face(input.x,this.planar?input.y:0);this.hero.action=swordAction(++this.comboStep);const a=heroAttackDefinition(this.hero.action);this.hero.motion={kind:'attack',start:this.elapsed,duration:.55,hitAt:.22,attackId:++this.attackSerial,definitionId:'hero-'+this.hero.action,comboStep:(this.comboStep-1)%5+1,hitIds:[],timeline:{active:[{strike:0,from:a.activeFrom,to:a.activeTo}],cancelFrom:a.cancelFrom,contactRevision:HERO_CONTACT.revision}};this.hero.serial++;return true;}return false;
 }
 // Dash button (rpg-hero-dash): its own cooldown, not the roll's. Reached with no motion, or from cancelAttack / the kit's cut.
 private dash(input:UnityInput){if(!this.dashCooldown.ready(this.elapsed))return false;const h=this.hero,plan=planDash(h,input.x,this.mobs);
  this.dashCooldown.start(this.elapsed);this.face(plan.dir,0);
  h.motion=dashMotion(h,plan,this.elapsed,++this.attackSerial);h.action='dash';h.serial++;return true;}
 // A normal attack (kind 'attack') with an ertel equipped carries its element (and killElement on the kill); skills here are physical.
 private hit(m:any,damage:number,point:any,contactAt:number){m.hp=Math.max(0,m.hp-damage);const motion=this.hero.motion,element=motion.kind==='attack'&&this.ertel?this.ertel:undefined;this.fx.push({id:++this.effectSerial,kind:'damage',room:this.room,born:this.elapsed,x:point.x,value:damage,target:'mob'+m.id,damageKind:motion.kind,attackId:motion.attackId,definitionId:motion.definitionId,strike:0,contactAt,point,...(element?{element}:{}),...(element&&!m.hp?{killElement:element}:{})});if(!m.hp){m.state='death';m.until=this.elapsed;this.kills++;this.zoneKills++;if(element)m.killElement=element;}}
 private stepHero(dt:number,input:UnityInput){const h=this.hero;if(stepAttackCancel(h,this.elapsed))return;
  // REV2-PORT-HOOK(HITSTOP): kit rows/recover/skill hitstop are stepped in rpg-hero-kit-iai (iaiStep) before the engine's own motion code.
  if(this.heroKit&&iaiStep(this.kitHost(),this.heroKit,dt,input))return;const m=h.motion;if(m?.kind==='fork-walk'){this.stepForkWalk(m);return;}if(m){const age=this.elapsed-m.start;if(m.kind==='attack'){const a=heroAttackDefinition(h.action),lo=Math.max(a.activeFrom,(age-dt)/m.duration),hi=Math.min(a.activeTo,age/m.duration);if(hi>=lo){const n=Math.max(1,Math.ceil((hi-lo)*a.segments*2));for(let i=0;i<=n;i++){const phase=lo+(hi-lo)*i/n;for(const mob of this.mobs){if(mob.hp<=0||m.hitIds.includes(mob.id))continue;const hit=weaponContact(h.action,phase,{...h,sideView:true,lowTarget:true},mob)??packSwordContact(phase,a.activeFrom,a.activeTo,h,mob);if(hit&&this.sees(mob)){m.hitIds.push(mob.id);this.hit(mob,MOUNT_RULES.damage,hit.point,m.start+phase*m.duration);}}}}}
   else if(m.kind==='skill'&&!m.done&&age>=m.hitAt){m.done=1;if(m.skillId!=='sun-cleave'){this.elemental.cast(m.skillId,m.variant,h,{...m.target,elevation:this.groundAt(m.target.x,m.target.y)},m.start+m.hitAt,m.attackId,m.damage,this.elementWorld(),m.linkedSupports,m.kit?m.radius:undefined);}else{this.fx.push({id:++this.effectSerial,kind:'skill-impact',skillId:m.skillId,attackId:m.attackId,born:m.start+m.hitAt,x:m.target.x,z:m.target.y,elevation:this.groundAt(m.target.x,m.target.y),radius:m.radius});for(const mob of this.mobs)if(mob.hp>0&&skillContains(mob,m.target,m.radius))this.hit(mob,m.damage,{x:mob.x,y:mob.elevation+30,z:mob.y},m.start+m.hitAt);}}
   else if(m.kind==='rush'){const t=clamp(age/m.duration,0,1),u=t*t*(3-2*t);this.walk(h,m.from.x+(m.to.x-m.from.x)*u-h.x,0);}
   else if(m.kind==='jump'&&m.jump&&this.traversal){sampleJump(h,m,this.traversal,age);if(m.jump.landedAt===null){const t=clamp(age/m.flightDuration,0,1);this.walk(h,m.from.x+(m.to.x-m.from.x)*t-h.x,m.from.y+(m.to.y-m.from.y)*t-h.y);}const wasLanded=m.jump.landedAt!==null;const done=landJump(h,m,age,this.groundAt(h.x,h.y));if(!wasLanded&&m.jump.landedAt!==null)settleLanding(h,m.from,this.mobs,this.zone.obstacles,this.bounds(),(x,y)=>this.groundAt(x,y),this.planar);if(done){h.motion=null;h.action='stay1';}return;}
   else if(['dodge','slide','jump'].includes(m.kind)){const t=clamp(age/m.duration,0,1);h.airHeight=m.kind==='jump'?(this.traversal?jumpHeight(this.traversal,age):400*t*(1-t)):0;if(m.kind==='jump'&&t>.8){const landing={x:m.from.x+(m.to.x-m.from.x)*t,y:5000+this.centerZ(m.from.x+(m.to.x-m.from.x)*t)*100};clearLanding(landing,this.mobs,this.zone.obstacles,this.bounds(),(x,y)=>this.groundAt(x,y),this.planar);}this.walk(h,m.from.x+(m.to.x-m.from.x)*t-h.x,m.from.y+(m.to.y-m.from.y)*t-h.y);}
   if(age>=m.duration){if(m.kind==='dodge'||m.kind==='jump'){settleLanding(h,m.from,this.mobs,this.zone.obstacles,this.bounds(),(x,y)=>this.groundAt(x,y),this.planar);}h.motion=null;h.airHeight=0;h.action='stay1';}return;}
  if(this.route&&this.startForkWalk())return;
  let x=clamp(input.x,-1,1),y=this.planar?clamp(input.y,-1,1):0,n=Math.hypot(x,y);if(n>1){x/=n;y/=n;}
  if(input.auto&&n<.1&&this.autoSkills){const s=this.autoSkillSlot();if(s>=0&&this.command({...input,skill:s}))return;}
  if(input.auto&&n<.1){let target:any=null,d=Infinity;for(const mob of this.mobs)if(mob.hp>0){const dist=Math.hypot(mob.x-h.x,mob.y-h.y);if(dist<d){d=dist;target=mob;}}if(target){const kit=this.heroKit,host=kit?this.kitHost():undefined,reachable=this.mobs.filter(m=>m.hp>0&&(kit&&host?iaiCanReach(host,kit,m):Math.hypot(m.x-h.x,m.y-h.y)<135&&this.canReach(m))).sort((a,b)=>Math.abs(a.x-h.x)-Math.abs(b.x-h.x))[0];if(reachable){this.face(reachable.x-h.x,0);this.command({...input,attack:true});return;}this.face(target.x-h.x,0);x=Math.sign(target.x-h.x);y=this.planar?(target.y-h.y)/d:0;}else{x=this.zoneKills===30?1:0;y=0;}}
  if(Math.hypot(x,y)>.1){const run=this.heroKit?.runSpeed??this.traversal?.run??MOUNT_RULES.speed;this.walk(h,x*run*dt,y*run*dt);this.face(x,y);h.action='run1';}else h.action='stay1';
 }
 private canReach(target:any){const action=swordAction(this.comboStep+1),d=heroAttackDefinition(action);for(let i=Math.ceil(d.activeFrom*d.segments);i<=Math.floor(d.activeTo*d.segments);i++)if(weaponContact(action,i/d.segments,{...this.hero,direction:{x:Math.sign(target.x-this.hero.x)||1,y:0},sideView:true,lowTarget:true},target)||packSwordContact(i/d.segments,d.activeFrom,d.activeTo,{...this.hero,facing:Math.sign(target.x-this.hero.x)||1},target))return true;return false;}
 private elementWorld(){return {targets:this.mobs,obstacles:this.zone.obstacles,ground:(x:number,y:number)=>this.groundAt(x,y),
  emit:(f:any)=>this.fx.push({...f,id:++this.effectSerial,room:this.room}),
  damage:(m:any,damage:number,attackId:number,at:number,element:string,p:any)=>{m.hp=Math.max(0,m.hp-damage);const k=m.hp?undefined:killElementOf(element);this.fx.push({id:++this.effectSerial,kind:'damage',room:this.room,born:at,x:p.x,value:damage,target:'mob'+m.id,damageKind:'skill',element,attackId,definitionId:element,contactAt:at,point:{x:p.x,y:p.elevation,z:p.y},...(k?{killElement:k}:{})});if(!m.hp){m.state='death';m.until=this.elapsed;this.kills++;this.zoneKills++;if(k)m.killElement=k;}},
  impulse:(m:any,dx:number,dy:number)=>{this.walk(m,dx,dy);m.elevation=this.groundAt(m.x,m.y);}};}
 private blocked(x:number,y:number){return this.zone.obstacles.some(o=>Math.hypot(x-o.x,y-o.y)<o.radius+25);}
 private separate(){for(let i=0;i<this.mobs.length;i++)for(let j=i+1;j<this.mobs.length;j++){const a=this.mobs[i],b=this.mobs[j];if(a.hp<=0||b.hp<=0)continue;const dx=b.x-a.x,dy=b.y-a.y,d=Math.hypot(dx,dy);if(d>=MOUNT_RULES.slimeRadius*2)continue;const nx=d>.001?dx/d:(a.id<b.id?1:-1),ny=d>.001?dy/d:0,push=Math.min(4,(MOUNT_RULES.slimeRadius*2-d)*.5);this.walk(a,-nx*push,-ny*push);this.walk(b,nx*push,ny*push);}}
 private spawn(){
  if(this.tutorial)return;
  const living=this.mobs.filter(m=>m.hp>0).length;if(this.spawned>=30||this.elapsed<this.nextSpawn||living>=MOUNT_RULES.activeCap)return;
  this.nextSpawn=this.elapsed+MOUNT_RULES.spawnInterval;const b=this.bounds();let sign=this.random()<.35?-1:1;
  if(this.hero.x+sign*700<b.minX+80||this.hero.x+sign*700>b.maxX-80)sign=-sign;
  const anchor=clamp(this.hero.x+sign*(660+this.random()*150),b.minX+120,b.maxX-120),band=Math.min(105,this.zone.halfWidth*100-25);
  const count=Math.min(MOUNT_RULES.packSize,MOUNT_RULES.activeCap-living,30-this.spawned);
  for(let i=0;i<count;i++)for(let attempt=0;attempt<16;attempt++){
   const x=clamp(anchor+sign*(Math.floor(i/3)*65+(this.random()-.5)*20)+attempt*sign*22,b.minX+15,b.maxX-15);
   const y=LANE+this.centerZ(x)*100+clamp(((i%3)-1)*band*.8+(this.random()-.5)*18,-band,band);
   if(Math.hypot(x-this.hero.x,y-this.hero.y)<200||this.blocked(x,y)||this.mobs.some(m=>m.hp>0&&Math.hypot(m.x-x,m.y-y)<30))continue;
   this.mobs.push({id:++this.mobSerial,species:1003,room:this.room,x,y,elevation:this.groundAt(x,y),hp:90,maxHP:90,radius:MOUNT_RULES.slimeRadius,bodyHeight:31,state:'walk',facing:-sign,nextAttack:0,spawnSide:sign,spawnedAt:this.elapsed,pack:this.spawned/6|0});this.spawned++;break;
  }
 }
 step(dt:number,input:UnityInput){if(this.bossEncounter){const b=this.bossEncounter;b.traversal=this.traversal;b.autoSkills=this.autoSkills;b.paused=this.paused||!!input.paused;b.skillEnabled=[...this.skillEnabled];b.skillIds=[...this.skillIds];b.skillSupportCounts=[...this.skillSupportCounts];this.syncBoss();if(this.bossReady)b.step(dt,input);this.status=b.status;this.phase=this.bossReady?b.phase:'boss-loading';return;}if(this.tutorial)input=this.tutorial.filter(input);this.auto=input.auto;this.paused=!!input.paused;if(this.status!=='playing'||this.paused)return;dt=clamp(dt,0,.02);this.elapsed+=dt;if(this.route?!this.sceneReady():this.readyZone<this.room){this.phase='loading';return;}if(this.phase==='loading')this.phase='combat';this.spawn();this.stepHero(dt,input);this.hero.elevation=this.groundAt(this.hero.x,this.hero.y);
  for(const m of this.mobs){if(m.hp<=0||m.frozenUntil>this.elapsed+1e-9)continue;const dx=this.hero.x-m.x,dy=this.hero.y-m.y,d=Math.hypot(dx,dy);if(d>65){this.walk(m,dx/d*MOUNT_RULES.slimeSpeed*dt,dy/d*MOUNT_RULES.slimeSpeed*dt);m.state='walk';}else{m.state='attack';if(this.elapsed>=m.nextAttack){m.nextAttack=this.elapsed+1.4;if(this.hero.motion?.kind!=='dodge'&&this.hero.airHeight<40){this.hero.hp=Math.max(0,this.hero.hp-35);if(!this.hero.hp)this.status='dead';}}}m.facing=dx<0?-1:1;m.elevation=this.groundAt(m.x,m.y);}
  this.elemental.step(this.elapsed,dt,this.elementWorld());this.separate();for(const m of this.mobs)if(m.hp>0)m.elevation=this.groundAt(m.x,m.y);
  this.mobs=this.mobs.filter(m=>m.hp>0||this.elapsed-m.until<.6);this.fx=this.fx.filter(f=>this.elapsed-f.born<1.5).slice(-48);this.cooldowns=this.cooldowns.map(v=>Math.max(0,v-dt));for(const k of ['health','mana'] as const)this.resources.potionCooldowns[k]=Math.max(0,this.resources.potionCooldowns[k]-dt);
  if(this.zoneKills===30&&this.route)this.stepRoute(input);else if(this.zoneKills===30){this.phase='exit';if(this.hero.x>=this.zone.maxX-70){if(this.room===8){this.enterBoss();}else if(this.readyZone===this.room+1)this.enter(this.room+1);else this.phase='waiting-next';}}
 }
 view(){const v=this.baseView();return this.route?{...v,...this.routeView()}:v;}
 // forks only: the route keys. routeZone = the common zone just passed (a branch shows the one before its fork).
 private routeView(){const r=this.route!,s=r.segment,extra:any={segment:{...s},nextZone:this.bossEncounter?null:this.nextScene(),forkRoute:r.taken.map(t=>({...t})),forkSeed:r.seed};
  if(!this.bossEncounter){const common=s.kind==='zone'?s.zone:s.after;extra.routeZone=common;if(s.kind==='branch')extra.zoneName=forkById(s.fork).branches[s.id].name;extra.cleared=Array.from({length:s.kind==='zone'?common:common+1},(_,i)=>i);extra.visited=Array.from({length:common+1},(_,i)=>i);}
  return extra;}
 private baseView(){if(this.bossEncounter){const v=this.bossEncounter.view();return {...v,cameraMode:v.bossIntroStage==='approach'?'Side25D':'QuarterView',mountSunday:false,zoneName:'10구역 · 초원 수호자의 마당',mountCampaign:true,routeStage:'boss',roomKind:'boss',routeZone:9,totalRooms:10,kills:this.kills+v.kills,phase:this.bossReady?v.phase:'boss-loading',readyBoss:this.bossReady};}return {roomKind:'combat',routeStage:'mount',mountCampaign:true,routeZone:this.room,mountSunday:true,unityBossMode:true,protocol:'island-mount-sunday-v1',training:true,presentationRevision:'combat-view-v1',inputSpace:'world-xz',movementMode:this.planar?'plane':'lane',...(this.traversal?{traversalProfile:this.traversal.id}:{}),...(this.heroKit?{heroKit:this.heroKit.id}:{}),movementSpeed:this.heroKit?.runSpeed??this.traversal?.run??MOUNT_RULES.speed,totalRooms:10,room:this.room,zoneName:this.zone.name,status:this.status,phase:this.phase,elapsed:this.elapsed,paused:this.paused,auto:this.auto,kills:this.kills,gold:0,zoneKills:this.zoneKills,spawned:this.spawned,totalPerZone:30,activeLimit:MOUNT_RULES.activeCap,elementalProjectiles:this.elemental.view(this.elapsed),hero:JSON.parse(JSON.stringify(this.hero)),mobs:this.mobs.map(m=>({...m})),fx:this.fx.map(f=>({...f})),walkBounds:this.bounds(),cameraMode:this.planar?'QuarterView':'Side25D',bossVisible:false,warning:null,cleared:Array.from({length:this.room},(_,i)=>i),visited:Array.from({length:this.room+1},(_,i)=>i),resources:JSON.parse(JSON.stringify(this.resources)),cooldowns:[...this.cooldowns],cooldownTotals:[...this.cooldownTotals],jumpReady:this.elapsed>=this.nextDodge,dodgeReady:this.elapsed>=this.nextDodge,slideReady:this.elapsed>=this.nextDodge,...this.dashCooldown.view(this.elapsed),...this.ertelView()};}
 // New view keys only when set (no ertel / no ball / no mine = the old view): ertel, lightningBalls, arcMines.
 private ertelView(){const balls=this.elemental.ballView(this.elapsed),mines=this.elemental.placedMines();return {...(this.ertel?{ertel:this.ertel}:{}),...(balls.length?{lightningBalls:balls}:{}),...(mines.length?{arcMines:mines}:{})};}
}
