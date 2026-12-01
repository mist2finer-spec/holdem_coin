// RegionFieldEngine (TECH_PLAN_KO.md 3-2): plane field combat on one chapter tile. QuarterView, 360-degree stick.
// Walkable ground = region-walk.ts. Movement is the boss engine's (8 cm substeps, axis slide). The hero is the Pink Glass kit
// only (user decision 2026-11-30); its rows, recover and AUTO reach run planar as in the boss room. Mob AI, damage and spacing
// are the plain's (MOUNT_RULES). Dash = planDashPlanar, the instant cut = rpg-action-cancel. Packs and the event: region-packs.ts.
// No random here: packs are authored and the fork stream lives in ChapterRoute.
import {ElementalCombat,elementalVariant,elementLineClear,killElementOf,ertelOf,type Ertel} from '../rpg-elemental-combat';
import {HERO_VITALS,potionHealAmount} from '../rpg-hero-vitals';
import {referenceSkill,skillAim,skillTarget,skillContains} from '../rpg-reference-skills';
import {cancelAttack,stepAttackCancel} from '../rpg-action-cancel';
import {DashCooldown,dashInput,dashMotionTo,planDashPlanar} from '../rpg-hero-dash';
import {type TraversalProfile,jumpDuration,jumpHeight,actionDistance,beginJump,sampleJump,landJump,JUMP_LANDING_SECONDS} from '../rpg-traversal-profile';
import {settleLanding} from '../rpg-traversal';
import {PINK_IAI,type HeroKit,type IaiHost,iaiCommand,iaiPress,iaiStep,iaiCanReach,iaiSkill} from '../rpg-hero-kit-iai';
import {MOUNT_RULES} from '../rpg-mount-sunday-engine';
import type {UnityInput} from '../rpg-unity-boss-engine';
import type {CompiledChapter,Pt,RegionId} from './chapter-types';
import type {ChapterRoute} from './chapter-route';
import {tileGround} from './chapter-data';
import {RegionWalk,pointAt,polylineLength,project} from './region-walk';
import {type FieldMob,spawnRegionPacks,stepRegionPacks,pendingEvent} from './region-packs';

const clamp=(v:number,a:number,b:number)=>Math.max(a,Math.min(b,v));
// AUTO walk (cm): the hero aims `lookahead` ahead of its projection on the region centerline (so a push in a fight never
// sends it the wrong way) and stops within `arrive` of the end or of a pending event mark (design: arrival radius 0.5 m).
export const FIELD_RULES=Object.freeze({lookahead:100,arrive:50});

export class RegionFieldEngine {
 readonly walk:RegionWalk;
 elapsed=0;kills=0;dead=false;
 // Set by the run engine while a fork waits: the hero stands (motions still finish).
 hold=false;
 hero={x:0,y:0,elevation:0,airHeight:0,facing:1,direction:{x:1,y:0},hp:HERO_VITALS.chapterHP,maxHP:HERO_VITALS.chapterHP,action:'stay1',serial:0,motion:null as any};
 mobs:FieldMob[]=[];fx:any[]=[];
 resources={mana:1000,maxMana:1000,potions:{health:3,mana:3},potionCooldowns:{health:0,mana:0}};
 skillSupportCounts=Array<number>(6).fill(0);skillIds=Array<string>(6).fill('');skillEnabled=Array<boolean>(6).fill(false);cooldowns=Array<number>(6).fill(0);cooldownTotals=Array<number>(6).fill(4);
 heroKit:HeroKit=PINK_IAI;kitTempo?:number;autoSkills=false;ertel:Ertel=null;traversal?:TraversalProfile;
 // AUTO walk metrics (tests): ticks AUTO walked toward the path and ticks it moved less than 30% of a run step there.
 autoWalkTicks=0;walkStuckTicks=0;
 private elemental=new ElementalCombat();private dashCooldown=new DashCooldown();
 private attackSerial=0;private effectSerial=0;private mobSerial=0;private nextDodge=0;
 constructor(readonly chapter:CompiledChapter,readonly route:ChapterRoute,readonly room:number){
  const tile=chapter.tiles[route.tile];
  this.walk=new RegionWalk(chapter.corridors,tile.obstacles,()=>route.openRegions(),{tile:tile.id,cuts:tile.marginCuts,bounds:tile.bounds});
  const pts=chapter.corridors[route.region].points,h=this.hero;h.x=pts[0].x;h.y=pts[0].y;if(pts.length>1)this.face(pts[1].x-pts[0].x,pts[1].y-pts[0].y);
  h.elevation=this.groundAt(h.x,h.y);this.enterRegion(route.region);
 }
 get tile(){return this.chapter.tiles[this.route.tile];}
 // The chapter's one hero radius (heroRadius_m); test-chapter-run binds it to MOUNT_RULES.heroRadius (kit and dash tuning).
 get heroRadius(){return this.chapter.heroRadius;}
 groundAt(x:number,y:number){return tileGround(this.tile,x,y);}
 // The packs of a region appear dormant when it is entered (never for a branch that was not taken).
 enterRegion(region:RegionId){this.mobs.push(...spawnRegionPacks(this.chapter,region,this.room,()=>++this.mobSerial,(x,y)=>this.groundAt(x,y)));}
 activeMobs(){return this.mobs.filter(m=>!m.dormant);}
 setKitTempo(v:unknown){if(!Number.isInteger(v)||(v as number)<0||(v as number)>=this.heroKit.tempo.stages.length)return false;this.kitTempo=v as number;return true;}
 setErtel(v:unknown){const e=ertelOf(v);if(e===undefined)return false;this.ertel=e;return true;}

 // ---- movement ----
 private face(x:number,y:number){const d=Math.hypot(x,y);if(d<.001)return;this.hero.direction={x:x/d,y:y/d};if(Math.abs(x)>.001)this.hero.facing=Math.sign(x);}
 // Bodies block the hero only while it closes in (MountSundayEngine.walk); a roll passes them, a jump clears the low ones.
 private heroBody(x:number,y:number){const h=this.hero,kind=h.motion?.kind;if(kind==='dodge')return false;const feet=h.motion?.jump?.worldY??this.groundAt(x,y)+h.airHeight;
  return this.mobs.some(m=>!m.dormant&&m.hp>0&&(kind!=='jump'||feet<m.elevation+m.bodyHeight)&&Math.hypot(x-m.x,y-m.y)<this.heroRadius+m.radius&&Math.hypot(x-m.x,y-m.y)<Math.hypot(h.x-m.x,h.y-m.y));}
 moveHero(dx:number,dy:number){this.walk.moveBody(this.hero,dx,dy,this.heroRadius,(x,y)=>this.heroBody(x,y));}
 private moveMob(m:FieldMob,dx:number,dy:number){const h=this.hero;
  this.walk.moveBody(m,dx,dy,m.radius,(x,y)=>[h,...this.mobs].some((o:any)=>o!==m&&o.hp>0&&!o.dormant&&Math.hypot(x-o.x,y-o.y)<m.radius+(o===h?this.heroRadius:o.radius)&&Math.hypot(x-o.x,y-o.y)<Math.hypot(m.x-o.x,m.y-o.y)));}
 private bounds(){return this.tile.bounds??{minX:-1e9,maxX:1e9,minY:-1e9,maxY:1e9};}

 // ---- kit host (planar, as UnityBossEngine room 1) ----
 private kitHost():IaiHost{const h=this.hero;return {hero:h,mobs:this.activeMobs(),elapsed:this.elapsed,planar:true,heroRadius:this.heroRadius,nextAttackId:()=>++this.attackSerial,
  face:(x,y)=>this.face(x,y),advance:(dx,dy=0)=>this.moveHero(dx,dy),strike:(m,d,p,at)=>this.hit(m,d,p,at),
  clear:m=>this.sees(m),command:i=>this.command(i),
  skillReady:s=>this.castSpec(s)!==null,...(this.autoSkills?{autoSkill:()=>this.autoSkillSlot()}:{}),tempo:this.kitTempo};}
 private castSpec(s:number){if(!Number.isInteger(s)||s<0||s>5||!this.skillEnabled[s]||this.cooldowns[s]>0||this.resources.mana<50)return null;const spec=iaiSkill(this.heroKit,referenceSkill(this.skillIds[s]));return this.resources.mana>=spec.mana?spec:null;}
 // The hero's sight line to a body (sword gate, skill aim): no obstacle between them (rpg-elemental-combat elementLineClear).
 private sees=(m:{x:number;y:number;elevation:number})=>elementLineClear({...this.hero,elevation:this.hero.elevation+30},{...m,elevation:m.elevation+30},this.tile.obstacles);
 // Past the walk area (its visible boundary): the storm-call point stops in front of it (stormGround).
 private readonly outsideWalk=(x:number,y:number)=>this.walk.excess(x,y,0)>1e-9;
 autoSkillSlot(){const targets=this.activeMobs();for(let s=0;s<6;s++){const spec=this.castSpec(s);if(spec&&skillTarget(this.hero,targets,spec,this.sees))return s;}return -1;}

 // ---- commands (the run engine has already refused loading / fork / pause) ----
 command(input:UnityInput):boolean{const h=this.hero;
  if(input.potion){const k=input.potion;if(this.resources.potions[k]<=0||this.resources.potionCooldowns[k]>0)return false;this.resources.potions[k]--;this.resources.potionCooldowns[k]=5;if(k==='health')h.hp=Math.min(h.maxHP,h.hp+potionHealAmount(h.maxHP));else this.resources.mana=1000;return true;}
  const kit=iaiCommand(this.kitHost(),this.heroKit,input);if(kit!==undefined)return kit;
  const cancelled=cancelAttack(h,input,this.elapsed,()=>this.command(input));if(cancelled!==undefined)return cancelled;
  if(dashInput(input))return this.dash(input);
  if(input.dodge||input.slide||input.jump){if(this.elapsed<this.nextDodge)return false;this.nextDodge=this.elapsed+1;
   const x=clamp(input.x,-1,1),y=clamp(input.y,-1,1),d=Math.hypot(x,y),dir=d>.1?{x:x/d,y:y/d}:h.direction;this.face(dir.x,dir.y);
   const kind=input.jump?'jump':input.slide?'slide':'dodge',roll=kind==='dodge'?this.heroKit.dodge:undefined,duration=input.jump?(this.traversal?jumpDuration(this.traversal):.7):roll?.duration??.45,distance=roll?.distance??(this.traversal?actionDistance(this.traversal,kind,duration):220);
   h.motion={kind,start:this.elapsed,duration,hitAt:0,from:{x:h.x,y:h.y},to:{x:h.x+dir.x*distance,y:h.y+dir.y*distance},attackId:++this.attackSerial};
   if(input.jump&&this.traversal){h.motion.jump=beginJump(h.elevation);h.motion.flightDuration=duration;h.motion.duration+=JUMP_LANDING_SECONDS;}
   h.action=input.jump?'jump1':input.slide?'sliding1':'avoid1';h.serial++;return true;}
  if(input.skill!==undefined){const s=input.skill,spec=this.castSpec(s);if(!spec)return false;const center=skillAim(h,this.activeMobs(),spec,(spec as {ahead?:number}).ahead,this.sees,this.tile.obstacles,this.outsideWalk);this.face(center.x-h.x,center.y-h.y);
   this.cooldowns[s]=this.cooldownTotals[s]=spec.cooldown;this.resources.mana-=spec.mana;
   h.motion={kind:'skill',slot:s,skillId:spec.id,variant:elementalVariant(this.skillIds[s]),linkedSupports:this.skillSupportCounts[s],target:center,radius:spec.radius,damage:spec.damage,start:this.elapsed,duration:spec.duration,hitAt:spec.hitAt,done:0,attackId:++this.attackSerial,definitionId:spec.id,kit:this.heroKit.id,from:{x:h.x,y:h.y},to:{x:h.x,y:h.y}};
   h.action=this.heroKit.skill.action;h.serial++;return true;}
  if(input.attack)return iaiPress(this.kitHost(),this.heroKit,clamp(input.x,-1,1),clamp(input.y,-1,1));
  return false;
 }
 private dash(input:UnityInput){if(!this.dashCooldown.ready(this.elapsed))return false;const h=this.hero,plan=planDashPlanar(h,{x:clamp(input.x,-1,1),y:clamp(input.y,-1,1)},this.activeMobs(),this.heroRadius);
  this.dashCooldown.start(this.elapsed);this.face(plan.dir.x,plan.dir.y);
  h.motion=dashMotionTo(h,{x:h.x+plan.dir.x*plan.travel,y:h.y+plan.dir.y*plan.travel},this.elapsed,++this.attackSerial);h.action='dash';h.serial++;return true;}
 // A kit row's contact or a sun-cleave hit. A normal attack (kind 'attack') with an ertel carries its element (display only).
 private hit(m:any,damage:number,point:any,contactAt:number){m.hp=Math.max(0,m.hp-damage);const motion=this.hero.motion,element=motion?.kind==='attack'&&this.ertel?this.ertel:undefined;
  this.fx.push({id:++this.effectSerial,kind:'damage',room:this.room,born:this.elapsed,x:point.x,value:damage,target:'mob'+m.id,damageKind:motion?.kind??'attack',attackId:motion?.attackId,definitionId:motion?.definitionId,strike:0,contactAt,point,...(motion?.kind==='attack'?{contactRevision:this.heroKit.revision,part:'iai-edge'}:{}),...(element?{element}:{}),...(element&&!m.hp?{killElement:element}:{})});
  if(!m.hp)this.kill(m,element);}
 private kill(m:FieldMob,element?:string){m.state='death';m.until=this.elapsed;this.kills++;if(element)m.killElement=element;}
 private elementWorld(){return {targets:this.activeMobs(),obstacles:this.tile.obstacles,ground:(x:number,y:number)=>this.groundAt(x,y),
  emit:(f:any)=>this.fx.push({...f,id:++this.effectSerial,room:this.room}),
  damage:(m:any,damage:number,attackId:number,at:number,element:string,p:any)=>{m.hp=Math.max(0,m.hp-damage);const k=m.hp?undefined:killElementOf(element);this.fx.push({id:++this.effectSerial,kind:'damage',room:this.room,born:at,x:p.x,value:damage,target:'mob'+m.id,damageKind:'skill',element,attackId,definitionId:element,contactAt:at,point:{x:p.x,y:p.elevation,z:p.y},...(k?{killElement:k}:{})});if(!m.hp)this.kill(m,k);},
  impulse:(m:any,dx:number,dy:number)=>{this.moveMob(m,dx,dy);m.elevation=this.groundAt(m.x,m.y);}};}

 // ---- AUTO path ----
 // Where AUTO walks when no active mob is alive: along the current region's centerline, to a pending event mark (and stand
 // there), else to the region end (the exit / fork point; standing there while the gate is shut). null = stand.
 autoGoal():Pt|null{const h=this.hero,pts=this.chapter.corridors[this.route.region]?.points;if(!pts?.length)return null;
  const s=project(pts,h).s,ev=pendingEvent(this.chapter,this.route);
  if(ev){if(Math.hypot(h.x-ev.at.x,h.y-ev.at.y)<=FIELD_RULES.arrive)return null;const es=project(pts,ev.at).s;return s+FIELD_RULES.lookahead>=es?{...ev.at}:pointAt(pts,s+FIELD_RULES.lookahead);}
  const end=polylineLength(pts),goal=s+FIELD_RULES.lookahead>=end?{...pts[pts.length-1]}:pointAt(pts,s+FIELD_RULES.lookahead);
  return Math.hypot(h.x-goal.x,h.y-goal.y)<=FIELD_RULES.arrive?null:goal;}

 private stepHero(dt:number,input:UnityInput){const h=this.hero;if(stepAttackCancel(h,this.elapsed))return;
  if(iaiStep(this.kitHost(),this.heroKit,dt,input))return;const m=h.motion;
  if(m){const age=this.elapsed-m.start;
   if(m.kind==='skill'){if(!m.done&&age>=m.hitAt){m.done=1;
     if(m.skillId!=='sun-cleave')this.elemental.cast(m.skillId,m.variant,h,{...m.target,elevation:this.groundAt(m.target.x,m.target.y)},m.start+m.hitAt,m.attackId,m.damage,this.elementWorld(),m.linkedSupports,m.radius);
     else{this.fx.push({id:++this.effectSerial,kind:'skill-impact',skillId:m.skillId,attackId:m.attackId,born:m.start+m.hitAt,x:m.target.x,z:m.target.y,elevation:this.groundAt(m.target.x,m.target.y),radius:m.radius,room:this.room});
      for(const mob of this.activeMobs())if(mob.hp>0&&skillContains(mob,m.target,m.radius))this.hit(mob,m.damage,{x:mob.x,y:mob.elevation+30,z:mob.y},m.start+m.hitAt);}}}
   else if(m.kind==='rush'){const t=clamp(age/m.duration,0,1),u=t*t*(3-2*t);this.moveHero(m.from.x+(m.to.x-m.from.x)*u-h.x,m.from.y+(m.to.y-m.from.y)*u-h.y);}
   else if(m.kind==='jump'&&m.jump&&this.traversal){sampleJump(h,m,this.traversal,age);if(m.jump.landedAt===null){const t=clamp(age/m.flightDuration,0,1);this.moveHero(m.from.x+(m.to.x-m.from.x)*t-h.x,m.from.y+(m.to.y-m.from.y)*t-h.y);}
    const wasLanded=m.jump.landedAt!==null,done=landJump(h,m,age,this.groundAt(h.x,h.y));if(!wasLanded&&m.jump.landedAt!==null)this.settle(m);if(done){h.motion=null;h.action='stay1';}return;}
   else if(m.kind==='dodge'||m.kind==='slide'||m.kind==='jump'){const t=clamp(age/m.duration,0,1);h.airHeight=m.kind==='jump'?(this.traversal?jumpHeight(this.traversal,age):400*t*(1-t)):0;this.moveHero(m.from.x+(m.to.x-m.from.x)*t-h.x,m.from.y+(m.to.y-m.from.y)*t-h.y);}
   if(age>=m.duration){if(m.kind==='dodge'||m.kind==='jump')this.settle(m);h.motion=null;h.airHeight=0;h.action='stay1';}return;}
  if(this.hold){h.action='stay1';return;}
  let x=clamp(input.x,-1,1),y=clamp(input.y,-1,1);const n=Math.hypot(x,y);if(n>1){x/=n;y/=n;}
  const autoMove=input.auto&&n<.1;let walking=false;
  if(autoMove&&this.autoSkills){const s=this.autoSkillSlot();if(s>=0&&this.command({...input,skill:s}))return;}
  if(autoMove){let target:FieldMob|null=null,best=Infinity;for(const mob of this.mobs)if(!mob.dormant&&mob.hp>0){const d=Math.hypot(mob.x-h.x,mob.y-h.y);if(d<best){best=d;target=mob;}}
   if(target){if(iaiCanReach(this.kitHost(),this.heroKit,target)){this.face(target.x-h.x,target.y-h.y);this.command({...input,attack:true});return;}x=(target.x-h.x)/best;y=(target.y-h.y)/best;}
   else{const goal=this.autoGoal();x=y=0;if(goal){const d=Math.hypot(goal.x-h.x,goal.y-h.y);if(d>1e-6){x=(goal.x-h.x)/d;y=(goal.y-h.y)/d;walking=true;}}}}
  if(Math.hypot(x,y)>.1){const run=this.heroKit.runSpeed??this.traversal?.run??MOUNT_RULES.speed,bx=h.x,by=h.y;this.moveHero(x*run*dt,y*run*dt);this.face(x,y);h.action='run1';
   if(walking){this.autoWalkTicks++;if(Math.hypot(h.x-bx,h.y-by)<run*dt*.3)this.walkStuckTicks++;}}
  else h.action='stay1';
 }
 private settle(m:any){settleLanding(this.hero,m.from,this.activeMobs() as any,this.tile.obstacles,this.bounds(),(x,y)=>this.groundAt(x,y),true);}
 // The plain slime rules (MountSundayEngine.step): chase beyond 65 cm, else hit the hero (35) every 1.4 s.
 private stepMobs(dt:number){const h=this.hero;
  for(const m of this.mobs){if(m.dormant||m.hp<=0||(m.frozenUntil??-1)>this.elapsed+1e-9)continue;const dx=h.x-m.x,dy=h.y-m.y,d=Math.hypot(dx,dy);
   if(d>65){this.moveMob(m,dx/d*MOUNT_RULES.slimeSpeed*dt,dy/d*MOUNT_RULES.slimeSpeed*dt);m.state='walk';}
   else{m.state='attack';if(this.elapsed>=m.nextAttack){m.nextAttack=this.elapsed+1.4;if(h.motion?.kind!=='dodge'&&h.airHeight<40){h.hp=Math.max(0,h.hp-35);if(!h.hp)this.dead=true;}}}
   m.facing=dx<0?-1:1;m.elevation=this.groundAt(m.x,m.y);}}
 private separate(){const list=this.mobs;for(let i=0;i<list.length;i++)for(let j=i+1;j<list.length;j++){const a=list[i],b=list[j];if(a.hp<=0||b.hp<=0||a.dormant||b.dormant)continue;
  const dx=b.x-a.x,dy=b.y-a.y,d=Math.hypot(dx,dy),r=a.radius+b.radius;if(d>=r)continue;const nx=d>.001?dx/d:(a.id<b.id?1:-1),ny=d>.001?dy/d:0,push=Math.min(4,(r-d)*.5);
  this.moveMob(a,-nx*push,-ny*push);this.moveMob(b,nx*push,ny*push);}}

 step(dt:number,input:UnityInput){
  this.elapsed+=dt;this.stepHero(dt,input);this.hero.elevation=this.groundAt(this.hero.x,this.hero.y);this.stepMobs(dt);
  this.elemental.step(this.elapsed,dt,this.elementWorld());this.separate();for(const m of this.mobs)if(m.hp>0)m.elevation=this.groundAt(m.x,m.y);
  this.route.flaskBonus+=stepRegionPacks(this.chapter,this.route,this.hero,this.mobs,dt,this.elapsed);
  this.mobs=this.mobs.filter(m=>m.hp>0||this.elapsed-(m.until??this.elapsed)<.6);this.fx=this.fx.filter(f=>this.elapsed-f.born<1.5).slice(-48);
  this.cooldowns=this.cooldowns.map(v=>Math.max(0,v-dt));for(const k of ['health','mana'] as const)this.resources.potionCooldowns[k]=Math.max(0,this.resources.potionCooldowns[k]-dt);
 }
 // Snapshot parts the run engine puts in its view.
 view(){const h=this.hero;return {hero:JSON.parse(JSON.stringify(h)),mobs:this.mobs.map(m=>({...m})),fx:this.fx.map(f=>({...f})),
  elementalProjectiles:this.elemental.view(this.elapsed),resources:JSON.parse(JSON.stringify(this.resources)),cooldowns:[...this.cooldowns],cooldownTotals:[...this.cooldownTotals],
  jumpReady:this.elapsed>=this.nextDodge,dodgeReady:this.elapsed>=this.nextDodge,slideReady:this.elapsed>=this.nextDodge,...this.dashCooldown.view(this.elapsed,!this.hold),
  movementSpeed:this.heroKit.runSpeed??this.traversal?.run??MOUNT_RULES.speed,...this.ertelView()};}
 private ertelView(){const balls=this.elemental.ballView(this.elapsed),mines=this.elemental.placedMines();return {...(this.ertel?{ertel:this.ertel}:{}),...(balls.length?{lightningBalls:balls}:{}),...(mines.length?{arcMines:mines}:{})};}
}
