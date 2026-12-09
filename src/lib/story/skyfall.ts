// Skyfall (TECH_PLAN_KO.md 3-2 beats 9-10; K3): fireballs from the dragon over the north bank. Each one shows a warning circle for
// warn_s, then blasts; a hero within radius + body radius is hit. Waves every every_s, perWave balls each (the first aimed at
// where the hero stands, the others spread_m around it), never more than maxLive at once and none near the cave mouth.
// The dash lesson's ball (teach) lands under the hero with a short warning: running cannot clear it, the dash (1.8 m) can.
// The dash is not invulnerable (user 2026-12-09): the lesson is distance only. Kernel rules: seeded random, no **.
import {seededRandom} from '../field/mob-steer';
import type {CellWalk} from '../field/cell-walk';
import type {CompiledDream,Fireball} from './story-types';

export class Skyfall {
 balls:Fireball[]=[];
 private readonly random:()=>number;private nextWave=Infinity;private serial=0;
 private readonly rule:CompiledDream['def']['skyfall'];
 constructor(readonly dream:CompiledDream,readonly walk:CellWalk,seed:number){this.rule=dream.def.skyfall;this.random=seededRandom(seed^0x51f0);}
 private between(r:readonly [number,number]){return r[0]+(r[1]-r[0])*this.random();}
 // The first wave falls a moment after the roar cue (one wave interval).
 start(now:number){this.nextWave=now+this.between(this.rule.every_s);}
 stop(){this.nextWave=Infinity;}
 // The lesson's ball, centred on the hero.
 teach(now:number,hero:{x:number;y:number}){const t=this.rule.teach,b:Fireball={id:++this.serial,x:hero.x,y:hero.y,radius:t.radius_m*100,warnAt:now,hitAt:now+t.warn_s,teach:true};
  this.balls.push(b);return b;}
 // Lands the balls due (blast(ball) for each, in order) and starts the next wave when it is due.
 step(now:number,hero:{x:number;y:number},blast:(b:Fireball)=>void){
  let kept=0;for(const b of this.balls){if(now+1e-9>=b.hitAt)blast(b);else this.balls[kept++]=b;}this.balls.length=kept;
  if(now+1e-9<this.nextWave)return;
  const R=this.rule;this.nextWave=now+this.between(R.every_s);
  const n=Math.min(Math.floor(R.perWave[0]+(R.perWave[1]-R.perWave[0]+1)*this.random()),R.perWave[1],R.maxLive-this.liveRegular());
  for(let i=0;i<n;i++){
   for(let tries=0;tries<4;tries++){let x=hero.x,y=hero.y;
    if(i>0||tries>0){const a=this.random()*Math.PI*2,d=this.between(R.spread_m)*100;x+=Math.cos(a)*d;y+=Math.sin(a)*d;}
    if(this.allowed(x,y)){this.balls.push({id:++this.serial,x,y,radius:R.radius_m*100,warnAt:now,hitAt:now+R.warn_s,teach:false});break;}}}
 }
 private liveRegular(){let n=0;for(const b of this.balls)if(!b.teach)n++;return n;}
 // On walkable ground and clear of the cave mouth.
 private allowed(x:number,y:number){const c=this.dream.cave,clear=this.rule.caveClear_m*100,dx=x-c.x,dy=y-c.y;
  return this.walk.excess(x,y,0)<=1e-9&&dx*dx+dy*dy>clear*clear;}
 view(){return this.balls.map(b=>({...b}));}
}
