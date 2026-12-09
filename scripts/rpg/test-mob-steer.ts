// MobSteer (src/lib/field/mob-steer.ts, maintenance/tutorial-yujin-20261209 K2): wander inside the home ring, notice (5 m / 15 m in
// sight, 0.3 s polls), the 7 m wake chain, push apart, route around rocks (grid) or turned probes (corridor), the turn-rate limit,
// the seeded PRNG and determinism.
import test from 'node:test';import assert from 'node:assert/strict';
import {CellWalk} from '../../src/lib/field/cell-walk';
import {MobSteer,STEER_RULES,angleDelta,seededRandom,type SteerAgent} from '../../src/lib/field/mob-steer';
import type {FieldWalk} from '../../src/lib/field/field-walk';

const DT=1/60,C=200;
const open=(w=30,h=30)=>new CellWalk({cell:C,originX:0,originY:0,rows:Array.from({length:h},()=>'.'.repeat(w))});
const field=(rows:string[])=>new CellWalk({cell:C,originX:0,originY:0,rows});
const DROWNED={radius:30,hp:40,speed:160,turnRate:120,reach:120};
const dist=(a:{x:number;y:number},b:{x:number;y:number})=>Math.sqrt((a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y));
const run=(s:MobSteer,agents:SteerAgent[],target:{x:number;y:number;radius:number}|null,seconds:number,each?:(t:number)=>void)=>{
 const n=Math.round(seconds/DT);for(let i=0;i<n;i++){s.step(DT,agents,target);each?.(i*DT);}};

test('1. seeded PRNG: mulberry32, same seed same stream, values in [0, 1)',()=>{
 // reference mulberry32 written out independently
 const ref=(seed:number)=>()=>{seed=(seed+0x6D2B79F5)|0;let t=Math.imul(seed^(seed>>>15),1|seed);t=(t+Math.imul(t^(t>>>7),61|t))^t;return ((t^(t>>>14))>>>0)/4294967296;};
 const a=seededRandom(20261209),b=seededRandom(20261209),r=ref(20261209),c=seededRandom(20261210);let same=0;
 for(let i=0;i<5000;i++){const v=a();assert.equal(v,b());assert.equal(v,r());assert.ok(v>=0&&v<1);if(v===c())same++;}
 assert.ok(same<5);
});

test('2. determinism: the same seed and inputs give the same states; another seed differs',()=>{
 const sim=(seed:number)=>{const w=open(),s=new MobSteer(w,seed),agents=[0,1,2,3,4].map(i=>s.spawn(i,1000+i*150,1000+(i%2)*120,DROWNED)),hero={x:1500,y:2600,radius:30};
  run(s,agents,null,10);run(s,agents,hero,10,t=>{hero.x=1500+Math.round(t*30);});return JSON.stringify(agents);};
 assert.equal(sim(7),sim(7));assert.notEqual(sim(7),sim(8));
});

test('3. wander: calm mobs walk at 40% pace inside their home ring and rest between walks',()=>{
 const w=open(),s=new MobSteer(w,11),agents=[0,1,2,3,4,5].map(i=>s.spawn(i,800+(i%3)*1500,900+Math.floor(i/3)*2500,DROWNED));
 let worst=0,fastest=0,rest=0,walk=0;const path=agents.map(()=>0);
 run(s,agents,null,120,()=>{for(const a of agents){worst=Math.max(worst,dist(a,{x:a.homeX,y:a.homeY})-a.homeRadius);fastest=Math.max(fastest,a.moved/DT);
  if(a.mode==='rest')rest++;else if(a.mode==='wander')walk++;path[a.id]+=a.moved;}});
 for(const a of agents)assert.ok(a.homeRadius>=STEER_RULES.homeRing[0]&&a.homeRadius<=STEER_RULES.homeRing[1]);
 assert.ok(worst<=a0(agents).radius,'stays inside the home ring (body radius slack): '+worst.toFixed(1));
 assert.ok(fastest<=DROWNED.speed*STEER_RULES.wanderSpeed+1e-6,'40% pace: '+fastest.toFixed(1));
 assert.ok(rest>0&&walk>0);for(const p of path)assert.ok(p>500,'each one walks: '+p.toFixed(0));
});
const a0=(a:SteerAgent[])=>a[0];

test('4. notice: 5 m always, 15 m only in sight; polls every 0.3 s; alert runs down 6 s after the target is gone',()=>{
 // a rock wall (column 10) between x = 2000 and 2200
 const rows=Array.from({length:20},()=>'..........o.........');
 const w=field(rows);
 const one=(x:number,y:number,tx:number,ty:number)=>{const s=new MobSteer(w,3),a=s.spawn(0,x,y,DROWNED);a.poll=STEER_RULES.sensePoll;
  let at=-1;run(s,[a],{x:tx,y:ty,radius:30},1,t=>{if(at<0&&a.alert>0)at=t;});return at;};
 const near=one(1800,2000,2250,2000);assert.ok(near>=0&&near<=STEER_RULES.sensePoll+DT,'4.5 m apart behind the wall: '+near);
 assert.equal(one(1300,2000,2400,2000),-1,'11 m behind the wall: not seen');
 assert.ok(one(300,2000,1300,2000)>=0,'10 m in sight');
 assert.equal(one(300,1000,1900,1000),-1,'16 m in sight: too far');
 assert.ok(one(2600,1000,2600+490,1000)>=0);
 // run down
 const s=new MobSteer(open(),5),a=s.spawn(0,1000,1000,DROWNED),hero={x:1300,y:1000,radius:30};
 run(s,[a],hero,1);assert.ok(a.alert>0);assert.notEqual(a.mode,'rest');
 run(s,[a],null,STEER_RULES.alertSeconds-.2);assert.ok(a.alert>0,'still alert');
 run(s,[a],null,.4);assert.equal(a.alert,0);run(s,[a],null,DT*2);assert.ok(a.mode==='rest'||a.mode==='wander','back to calm');
});

test('5. the one that notices stops 0.4 s and turns to look; then it closes in and holds at its reach',()=>{
 const s=new MobSteer(open(),9),a=s.spawn(0,1000,1000,{...DROWNED,heading:Math.PI/2}),hero={x:1350,y:1000,radius:30};a.poll=0;
 s.step(DT,[a],hero);assert.equal(a.mode,'notice');const start={x:a.x,y:a.y};
 run(s,[a],hero,STEER_RULES.noticePause-2*DT);assert.ok(dist(a,start)<1e-9,'stands while noticing');assert.ok(Math.abs(a.heading)<Math.PI/2-.3,'turned toward the hero');
 run(s,[a],hero,3);assert.equal(a.mode,'hold');assert.ok(dist(a,hero)<=DROWNED.reach+1e-6&&dist(a,hero)>DROWNED.reach-10);
});

test('6. wake chain: a mob that notices wakes calm mobs within 7 m, and they wake theirs; 7.5 m is out',()=>{
 const s=new MobSteer(open(60,10),13),xs=[1000,1600,2200,2950],agents=xs.map((x,i)=>s.spawn(i,x,1000,DROWNED)),hero={x:600,y:1000,radius:30};
 for(const a of agents)a.poll=1;agents[0].poll=0;
 s.step(DT,agents,hero);
 assert.equal(agents[0].mode,'notice');assert.equal(agents[1].mode,'react');assert.equal(agents[2].mode,'react');
 assert.equal(agents[3].alert,0,'7.5 m from the last woken one');
 for(const a of agents.slice(1,3)){assert.ok(a.timer>=STEER_RULES.react[0]&&a.timer<=STEER_RULES.react[1]);}
});

test('7. push apart: overlapping bodies separate, coincident ones too, without leaving walkable ground',()=>{
 const w=open(),s=new MobSteer(w,17),a=s.spawn(0,1000,1000,DROWNED),b=s.spawn(1,1010,1000,DROWNED),c=s.spawn(2,1500,1500,DROWNED),d=s.spawn(3,1500,1500,DROWNED),e=s.spawn(4,1500,1500,DROWNED);
 const all=[a,b,c,d,e];for(const m of all)m.timer=5;
 run(s,all,null,1.5);
 assert.ok(dist(a,b)>=a.radius+b.radius-1,'pair: '+dist(a,b).toFixed(1));
 for(const [p,q] of [[c,d],[c,e],[d,e]])assert.ok(dist(p,q)>=p.radius+q.radius-2,'stack: '+dist(p,q).toFixed(1));
 for(const m of all)assert.ok(w.fits(m.x,m.y,m.radius));
});

test('8. around a rock wall on the grid: route waypoints, never inside rock, repath every 0.8 s or on arrival',()=>{
 // wall at row 10 from column 2 to 27, gap at columns 0-1 and 28-29
 const rows=Array.from({length:20},(_,y)=>y===10?'..'+'o'.repeat(26)+'..':'.'.repeat(30));
 const w=field(rows);let calls=0;const spy:FieldWalk={excess:(x,y,r)=>w.excess(x,y,r),moveBody:(a,dx,dy,r,e)=>w.moveBody(a,dx,dy,r,e),obstacleAt:(x,y,r)=>w.obstacleAt(x,y,r),
  lineClear:(a,b,c,d)=>w.lineClear(a,b,c,d),nextStep:(...p)=>{calls++;return w.nextStep(...p);}};
 const s=new MobSteer(spy,21),a=s.spawn(0,1500,1500,DROWNED),hero={x:1500,y:2900,radius:30};a.alert=60;a.mode='chase';
 let t=0,inRock=0,maxGap=0,last=0;const arrivals:number[]=[];let prevWay='';
 for(;t<30&&dist(a,hero)>DROWNED.reach+5;t+=DT){const before=calls;s.step(DT,[a],hero);if(!w.fits(a.x,a.y,a.radius))inRock++;
  if(calls>before){const way=a.wayX+','+a.wayY;if(last>0)maxGap=Math.max(maxGap,t-last);last=t;if(way!==prevWay)arrivals.push(t);prevWay=way;}
  else if(!a.hasWaypoint)last=0;}// straight walking in sight: no route, the next search starts a new count
 assert.ok(dist(a,hero)<=DROWNED.reach+5,'reached the hero around the wall in '+t.toFixed(1)+' s');assert.ok(t<25,'about 26 m around the wall at 1.6 m/s');
 assert.equal(inRock,0);assert.ok(calls>3,'used routes: '+calls);
 assert.ok(maxGap<=STEER_RULES.repath+DT+1e-9,'repath gap '+maxGap.toFixed(3));
 // in the open, in sight: no route search at all
 calls=0;const s2=new MobSteer(spy,22),b=s2.spawn(0,1500,500,DROWNED),h2={x:3500,y:1500,radius:30};b.alert=60;b.mode='chase';
 run(s2,[b],h2,16);assert.equal(calls,0);assert.ok(dist(b,h2)<=DROWNED.reach+1);
});

test('9. corridor walk (no routes): turned probes go around a round obstacle',()=>{
 const rock={x:1000,y:0,r:150},walk:FieldWalk={
  excess:(x,y,r)=>Math.max(0,rock.r+r-Math.sqrt((x-rock.x)*(x-rock.x)+(y-rock.y)*(y-rock.y))),obstacleAt:(x,y,r)=>Math.sqrt((x-rock.x)*(x-rock.x)+(y-rock.y)*(y-rock.y))<rock.r+r,
  moveBody(a,dx,dy,r,extra){const n=Math.max(1,Math.ceil(Math.sqrt(dx*dx+dy*dy)/8)),px=a.x,py=a.y;for(let i=1;i<=n;i++){const x=px+dx*i/n,y=py+dy*i/n;if(this.obstacleAt(x,y,r)||(extra&&extra(x,y)))break;a.x=x;a.y=y;}}};
 const s=new MobSteer(walk,23),a=s.spawn(0,0,0,DROWNED),hero={x:2000,y:0,radius:30};a.alert=60;a.mode='chase';
 run(s,[a],hero,20);assert.ok(dist(a,hero)<=DROWNED.reach+1,'reached: '+dist(a,hero).toFixed(0));
});

test('10. turn rate: a mob turns at most turnRate (x1.5 standing) per second and does not walk sideways or backwards',()=>{
 const s=new MobSteer(open(),29),a=s.spawn(0,3000,3000,{...DROWNED,heading:0}),hero={x:2000,y:3000,radius:30};a.alert=60;a.mode='chase';
 let worstTurn=0,movedWhileBehind=0,prev=a.heading;
 run(s,[a],hero,8,()=>{const turn=Math.abs(angleDelta(prev,a.heading));worstTurn=Math.max(worstTurn,turn);prev=a.heading;
  const err=Math.abs(angleDelta(a.heading,Math.atan2(hero.y-a.y,hero.x-a.x)));if(err>Math.PI/2+.05)movedWhileBehind+=a.moved;});
 assert.ok(worstTurn<=DROWNED.turnRate*Math.PI/180*DT+1e-9,'chase turn per tick '+(worstTurn/DT*180/Math.PI).toFixed(1)+' deg/s');
 assert.ok(movedWhileBehind<1e-6,'no walking while the target is behind');
 assert.ok(dist(a,hero)<=DROWNED.reach+1,'then it walks there');
});

test('11. dead mobs neither move, push nor block',()=>{
 const s=new MobSteer(open(),31),a=s.spawn(0,1000,1000,DROWNED),b=s.spawn(1,1005,1000,DROWNED);b.hp=0;const bx=b.x;
 run(s,[a,b],null,2);assert.equal(b.x,bx);assert.equal(b.moved,0);assert.ok(dist(a,{x:1000,y:1000})<a.homeRadius+a.radius);
});

test('12. search budget: at most searchesPerStep route searches a step; the others wait and still get there',()=>{
 const rows=Array.from({length:20},(_,y)=>y===10?'..'+'o'.repeat(26)+'..':'.'.repeat(30));
 const w=field(rows);let calls=0,worst=0;const spy:FieldWalk={excess:(x,y,r)=>w.excess(x,y,r),moveBody:(a,dx,dy,r,e)=>w.moveBody(a,dx,dy,r,e),obstacleAt:(x,y,r)=>w.obstacleAt(x,y,r),
  lineClear:(a,b,c,d)=>w.lineClear(a,b,c,d),nextStep:(...p)=>{calls++;return w.nextStep(...p);}};
 const s=new MobSteer(spy,41),agents=[0,1,2,3,4].map(i=>{const a=s.spawn(i,900+i*300,1500,DROWNED);a.alert=60;a.mode='chase';return a;}),hero={x:1500,y:2900,radius:30};
 run(s,agents,hero,30,()=>{worst=Math.max(worst,calls);calls=0;});
 assert.equal(STEER_RULES.searchesPerStep,1);assert.equal(worst,1);
 console.log('  '+agents.map(a=>a.mode+' '+dist(a,hero).toFixed(0)+' y'+a.y.toFixed(0)).join(' | '));
 for(const a of agents)assert.ok(dist(a,hero)<=DROWNED.reach+2*DROWNED.radius+10,'reached (a crowd of five: within two bodies of the reach ring): '+dist(a,hero).toFixed(0));
});
