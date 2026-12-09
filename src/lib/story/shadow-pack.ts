// Shadow pack (TECH_PLAN_KO.md 3-3, 4-2; K3): the five water shadows of the yujin dream and the three-way outcome.
// They mean no harm: they rise from the river, walk to a ring around the hero and circle it slowly; every 1.5-2.5 s one steps in
// and touches (no damage, a 'touch' fx only). They never go farther than the leash from where they rose.
// Outcomes (decided once, then the rest fade):
//  cut     = every shadow cut down
//  fled    = no shadow within fleeGap of the hero for fleeHold seconds in a row
//  endured = none cut, and the hero stood within endureStay of one spot with a shadow within endureNear for endure_s seconds
//            (an attack press, or leaving the spot, starts the count again)
// Movement is mob-steer (MobSteer.stepGoals: route, turn limit, push, bodies block). Kernel rules: seeded random, no **.
import {MobSteer,angleDelta,seededRandom,type SteerAgent} from '../field/mob-steer';
import type {FieldPoint} from '../field/field-walk';
import type {CellWalk} from '../field/cell-walk';
import {FIELD_ATTACKS} from '../chapter/region-packs';
import type {CompiledDream,ShadowOutcome} from './story-types';

const PI2=Math.PI*2;
// submerged: under the water (unseen, no body); emerge: rising (seen, no body); active: a body the hero can cut;
// fade: leaving after the outcome (no body); dead ones keep state 'death' for death_s.
export type ShadowPhase='submerged'|'emerge'|'active'|'fade';
export type Shadow=SteerAgent&{species:number;maxHP:number;hitRadius:number;bodyHeight:number;elevation:number;dormant:boolean;
 state:string;facing:number;shadow:ShadowPhase;shadowAt:number;until?:number;frozenUntil?:number;
 ring:number;slot:number;touching:boolean;touchStart:number;
 attack?:'drownedSweep';attackClip?:number;attackCount:number;attackStart?:number;hitAt?:number;clipHit?:number;aimX?:number;aimY?:number;touched:boolean};
type Hero={x:number;y:number};
// A touch (to the engine's fx list): which shadow, when.
export type ShadowTouch={mob:number;at:number};

export class ShadowPack {
 shadows:Shadow[]=[];outcome:ShadowOutcome|null=null;cut=0;
 // endured: seconds counted at the current spot; fled: seconds with nobody near.
 endure=0;farFor=0;touches=0;noteFrom:number|null=null;
 private readonly steer:MobSteer;private readonly random:()=>number;
 private readonly list:Shadow[]=[];private readonly anchor:FieldPoint={x:0,y:0};private nextTouch=Infinity;
 private readonly target={x:0,y:0,radius:0};
 private readonly rule:CompiledDream['def']['shadows'];
 constructor(readonly dream:CompiledDream,readonly walk:CellWalk,seed:number){
  this.rule=dream.def.shadows;this.steer=new MobSteer(walk,seed);this.random=seededRandom(seed^0x5eed5);this.target.radius=dream.heroRadius;}
 private between(r:readonly [number,number]){return r[0]+(r[1]-r[0])*this.random();}

 // The rise cue: five shadows under the water at their spawns, facing the hero. A spawn nearer the hero than minGap moves along
 // the bank (x) away from the hero, 50 cm at a time, to the first spot the body fits. They start rising at emerge(now).
 place(hero:Hero,nextId:()=>number){const R=this.rule,r=R.radius_m*100,gap=R.rise.minGap_m*100;
  for(const s of this.dream.shadowSpawns){let x=s.x;const away=x>=hero.x?1:-1;
   for(let k=0;k<20;k++){const dx=x-hero.x,dy=s.y-hero.y;if(dx*dx+dy*dy>=gap*gap&&this.walk.fits(x,s.y,r))break;x+=away*50;}
   const a=this.steer.spawn(nextId(),x,s.y,{radius:r,hp:R.hp,speed:R.speed_mps*100,turnRate:R.turnRate_deg,reach:0,
    heading:Math.atan2(hero.y-s.y,hero.x-x)}) as Shadow;
   Object.assign(a,{species:R.species,maxHP:R.hp,hitRadius:R.hitRadius_m*100,bodyHeight:R.bodyHeight_m*100,elevation:0,dormant:true,
    state:'idle',facing:hero.x<x?-1:1,shadow:'submerged',shadowAt:Infinity,ring:this.between(R.orbit_m)*100,slot:0,touching:false,touchStart:0,attackCount:0,touched:false});
   this.shadows.push(a);}
 }
 // The cue is done: shadow i starts rising at now + i x stagger. The endure spot is where the hero stands now.
 emerge(now:number,hero:Hero){const R=this.rule;
  this.shadows.forEach((s,i)=>{s.shadowAt=now+R.rise.stagger_s*i;});
  this.anchor.x=hero.x;this.anchor.y=hero.y;this.nextTouch=now+R.rise.stagger_s*(this.shadows.length-1)+R.rise.emerge_s+this.between(R.touchEvery_s);}

 // Bodies the hero bumps into and cuts: active and alive.
 isTarget(s:Shadow){return s.shadow==='active'&&s.hp>0;}
 // A cut from the hero. true = this one died.
 strike(s:Shadow,damage:number,now:number){if(!this.isTarget(s))return false;s.hp=Math.max(0,s.hp-damage);if(s.hp>0)return false;
  s.state='death';s.until=now;s.touching=false;s.dormant=true;this.cut++;return true;}

 // One field step. attacked = an attack press reached the engine since the last step. Returns the touches that landed.
 step(dt:number,now:number,hero:Hero,attacked:boolean,touches:ShadowTouch[]){const R=this.rule;
  // phases and removals
  for(const s of this.shadows){
   if(s.shadow==='submerged'&&now+1e-9>=s.shadowAt){s.shadow='emerge';}
   if(s.shadow==='emerge'&&now+1e-9>=s.shadowAt+R.rise.emerge_s){s.shadow='active';s.dormant=false;s.shadowAt+=R.rise.emerge_s;s.slot=Math.atan2(s.y-hero.y,s.x-hero.x);}}
  this.shadows=this.shadows.filter(s=>!(s.shadow==='fade'&&now+1e-9>=s.shadowAt+R.fade_s)&&!(s.hp<=0&&now+1e-9>=(s.until??now)+R.death_s));
  if(this.outcome)return;
  this.target.x=hero.x;this.target.y=hero.y;
  const list=this.list;list.length=0;for(const s of this.shadows)if(this.isTarget(s))list.push(s);
  this.spread(dt,list);this.touch(now,hero,list,touches);
  const R2=this.rule.leash_m*100,touchAt=this.dream.heroRadius+R.radius_m*100+R.touchGap_m*100;
  this.steer.stepGoals(dt,list,this.target,(a,out)=>{const s=a as Shadow;
   if((s.frozenUntil??-1)>now+1e-9)return -1;
   if(s.attack&&s.until!==undefined&&now<s.until)return 0;
   const dx=s.x-hero.x,dy=s.y-hero.y,d=Math.sqrt(dx*dx+dy*dy);
   if(s.touching){const k=d>1e-6?touchAt/d:0;out.x=hero.x+dx*k;out.y=hero.y+dy*k;}
   else{out.x=hero.x+Math.cos(s.slot)*s.ring;out.y=hero.y+Math.sin(s.slot)*s.ring;}
   // the leash: the goal never lies farther than leash_m from where the shadow rose
   const hx=out.x-s.homeX,hy=out.y-s.homeY,h=Math.sqrt(hx*hx+hy*hy);if(h>R2){out.x=s.homeX+hx*R2/h;out.y=s.homeY+hy*R2/h;}
   return s.speed;},12);
  for(const s of list){s.facing=Math.cos(s.heading)<0?-1:1;if(!(s.attack&&s.until!==undefined&&now<s.until))s.state=s.moved>.015?'walk':'idle';}
  this.judge(dt,now,hero,attacked);
 }
 // Slots move round the ring (all the same way) and push apart from neighbours closer than an even share of the circle.
 private spread(dt:number,list:Shadow[]){const R=this.rule,even=PI2/Math.max(1,this.shadows.length);
  for(const s of list){s.slot+=R.orbitSpeed_mps*100/s.ring*dt;
   for(const o of list){if(o===s)continue;const d=angleDelta(o.slot,s.slot);if(Math.abs(d)<even)s.slot+=(d>=0?1:-1)*(even-Math.abs(d))*.8*dt;}
   if(s.slot>Math.PI)s.slot-=PI2;else if(s.slot<=-Math.PI)s.slot+=PI2;}
 }
 // The touch beat: every touchEvery_s the nearest free shadow that can reach the hero inside its leash steps in; it swings the
 // drowned sweep slowed by touchSlow_s, and the swing's hit lands as a touch if the hero is still at arm's length.
 private touch(now:number,hero:Hero,list:Shadow[],touches:ShadowTouch[]){const R=this.rule,sweep=FIELD_ATTACKS.drownedSweep,reach=this.dream.heroRadius+R.radius_m*100+R.touchGap_m*100;
  for(const s of list){const dx=hero.x-s.x,dy=hero.y-s.y,d=Math.sqrt(dx*dx+dy*dy);
   if(s.attack&&s.until!==undefined){
    if(!s.touched&&now+1e-9>=s.hitAt!){s.touched=true;s.state='attack';if(d<=reach+30){this.touches++;touches.push({mob:s.id,at:s.hitAt!});}}
    if(now+1e-9>=s.until){s.attack=undefined;s.until=undefined;s.touching=false;}
    continue;}
   if(!s.touching)continue;
   if(now-s.touchStart>R.touchGiveUp_s){s.touching=false;continue;}
   if(d<=reach+15){s.attack='drownedSweep';s.attackClip=3;s.attackCount++;s.attackStart=now;s.clipHit=sweep.clipHit;s.hitAt=now+sweep.hit+R.touchSlow_s;
    s.until=now+sweep.duration+R.touchSlow_s;s.touched=false;s.state='windup';s.aimX=d>1e-6?dx/d:1;s.aimY=d>1e-6?dy/d:0;}}
  if(now+1e-9<this.nextTouch)return;
  this.nextTouch=now+this.between(R.touchEvery_s);
  const leash=R.leash_m*100+reach;let pick:Shadow|null=null,best=Infinity;
  for(const s of list){if(s.touching||s.attack)continue;const dx=hero.x-s.x,dy=hero.y-s.y,d2=dx*dx+dy*dy,hx=hero.x-s.homeX,hy=hero.y-s.homeY;
   if(hx*hx+hy*hy>leash*leash||d2>=best)continue;best=d2;pick=s;}
  if(pick){pick.touching=true;pick.touchStart=now;}
 }
 // The three outcomes (cut first, then endured, then fled).
 private judge(dt:number,now:number,hero:Hero,attacked:boolean){const R=this.rule,n=this.dream.shadowSpawns.length;
  if(this.cut>=n){this.decide('cut',now,hero);return;}
  if(attacked){this.endure=0;this.anchor.x=hero.x;this.anchor.y=hero.y;}
  else{const ax=hero.x-this.anchor.x,ay=hero.y-this.anchor.y,stay=R.endureStay_m*100;
   if(ax*ax+ay*ay>stay*stay){this.endure=0;this.anchor.x=hero.x;this.anchor.y=hero.y;}
   else if(this.cut===0&&this.nearest(hero,R.endureNear_m*100,true)){this.endure+=dt;if(this.endure+1e-9>=R.endure_s){this.decide('endured',now,hero);return;}}}
  if(this.nearest(hero,R.fleeGap_m*100,false))this.farFor=0;
  else{this.farFor+=dt;if(this.farFor+1e-9>=R.fleeHold_s)this.decide('fled',now,hero);}
 }
 // A living shadow within `within` of the hero (activeOnly: emerged ones; else also those still under the water).
 private nearest(hero:Hero,within:number,activeOnly:boolean){
  for(const s of this.shadows){if(s.hp<=0||s.shadow==='fade'||(activeOnly&&s.shadow!=='active'))continue;
   const dx=hero.x-s.x,dy=hero.y-s.y;if(dx*dx+dy*dy<=within*within)return true;}
  return false;}
 private decide(outcome:ShadowOutcome,now:number,hero:Hero){this.outcome=outcome;
  // endured: the front one (nearest the hero) hands over the note.
  if(outcome==='endured'){let best=Infinity;for(const s of this.shadows){if(!this.isTarget(s))continue;const dx=hero.x-s.x,dy=hero.y-s.y,d2=dx*dx+dy*dy;if(d2<best){best=d2;this.noteFrom=s.id;}}}
  this.fadeAll(now);}
 fadeAll(now:number){for(const s of this.shadows)if(s.hp>0&&s.shadow!=='fade'){s.shadow='fade';s.shadowAt=now;s.dormant=true;s.touching=false;s.state='idle';s.attack=undefined;s.until=undefined;}}

 // Snapshot mobs (FieldMob keys the chapter display reads, plus the shadow phase).
 view(){return this.shadows.map(s=>({id:s.id,species:s.species,room:0,pack:'shadows',kind:'small',level:1,x:s.x,y:s.y,elevation:s.elevation,hp:s.hp,maxHP:s.maxHP,
  radius:s.radius,hitRadius:s.hitRadius,bodyHeight:s.bodyHeight,state:s.state,facing:s.facing,heading:s.heading,nextAttack:0,dormant:s.dormant,
  mode:s.mode,moved:s.moved,shadow:s.shadow,shadowAt:s.shadowAt===Infinity?null:s.shadowAt,touching:s.touching,attackCount:s.attackCount,
  ...(s.attack?{attack:s.attack,attackClip:s.attackClip,attackStart:s.attackStart,hitAt:s.hitAt,clipHit:s.clipHit,aimX:s.aimX,aimY:s.aimY}:{}),
  ...(s.until!==undefined?{until:s.until}:{}),...(s.frozenUntil!==undefined?{frozenUntil:s.frozenUntil}:{})}));}
}
