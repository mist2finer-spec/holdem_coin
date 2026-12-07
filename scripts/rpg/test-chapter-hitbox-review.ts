import test from 'node:test';
import assert from 'node:assert/strict';
import {PINK_IAI, iaiContact, iaiCanReach, iaiPress, iaiStep, type IaiHost, type HitboxReviewMode} from '../../src/lib/rpg-hero-kit-iai';
import {ChapterRunEngine} from '../../src/lib/chapter/chapter-run-engine';

const hero={x:0,y:0,elevation:0,airHeight:0,facing:1,dir:{x:1,y:0}};
const body=(x:number,y=0,radius=0)=>({x,y,radius,elevation:0,bodyHeight:31});
const point=(r:number,a:number)=>body(r*Math.cos(a*Math.PI/180),r*Math.sin(a*Math.PI/180));
const idle={x:0,y:0,auto:false};
function host(mode?:HitboxReviewMode):IaiHost {
 const h:any={...hero,direction:{x:1,y:0},serial:0};let serial=0;
 return {hero:h,mobs:[],elapsed:0,heroRadius:20,planar:true,hitboxReview:mode,tempo:0,
  face(){},advance(dx,dy=0){h.x+=dx;h.y+=dy;},clear:m=>!m.blocked,skillReady:()=>false,command:()=>false,
  nextAttackId:()=>++serial,strike(m,damage){m.hp-=damage;}};
}
test('sector checks radial ends, width, rounded corners, body height and every row sweep',()=>{
 for(const r of Object.values(PINK_IAI.rows)){
  const c=r.contact,far=c.reach[1],w=c.width,hit=(target:any,h=hero)=>!!iaiContact(c,0,h,target,-40,true);
  assert.ok(hit(body(far+w-.001)));assert.ok(!hit(body(far+w+.001)));
  assert.ok(!hit(body(c.reach[0]-w-.001)));assert.ok(hit(body(c.reach[0]-w+.001)));
  assert.ok(hit(body(far+w+14.49,0,14.5)));assert.ok(!hit(body(far+w+14.51,0,14.5)));
  const angle=Math.max(...c.sweep),a=angle*Math.PI/180;
  const corner=(d:number)=>body(far*Math.cos(a)+d*Math.cos(a+Math.PI/4),far*Math.sin(a)+d*Math.sin(a+Math.PI/4));
  assert.ok(hit(corner(w-.01)));assert.ok(!hit(corner(w+.01)));
  assert.ok(hit(point(75,angle)));assert.ok(!hit(point(75,180)));
  assert.ok(!hit({...body(80),elevation:c.height[1]+.01}));assert.ok(!hit({...body(80),elevation:-72}));
  assert.ok(hit(body(0,-80),{...hero,dir:{x:0,y:-1}}));assert.ok(hit(body(-80),{...hero,facing:-1,dir:{x:-1,y:0}}));
  assert.ok(!iaiContact(c,0,hero,body(75)));assert.ok(iaiContact(c,.5,hero,body(75)));
 }
 assert.ok(iaiContact(PINK_IAI.rows.iai6.contact,0,hero,point(80,97),-40,true));
});

test('A matches baseline contacts; sectors hit both flanks immediately, never twice, and respect blockers',()=>{
 const first=PINK_IAI.rows.iai1;
 function run(mode?:HitboxReviewMode){
  const h=host(mode);h.advance=()=>{};
  h.mobs=[point(90,50),point(90,-50),body(160),body(78)].map((m,i)=>({...m,id:i+1,hp:1000,blocked:i===3}));
  iaiPress(h,PINK_IAI,1);
  h.elapsed=first.activeFrom+.0001;iaiStep(h,PINK_IAI,.0001,idle);
  const opening=h.mobs.map(m=>m.hp);
  for(let i=0;i<25;i++){h.elapsed+=.01;iaiStep(h,PINK_IAI,.01,idle);}
  return {opening,end:h.mobs.map(m=>m.hp)};
 }
 assert.deepEqual(run('line'),run());
 assert.deepEqual(run('sector'),{opening:[940,940,1000,1000],end:[940,940,1000,1000]});
 assert.deepEqual(run('long-sector'),{opening:[940,940,940,1000],end:[940,940,940,1000]});
 assert.deepEqual(run('line').end,[940,940,1000,1000]);
});

test('manual and AUTO agree at the extended first-hit distance; a change during windup is latched to the next row',()=>{
 function tryTarget(mode:HitboxReviewMode){
  const h=host(mode);const m={...body(205),hp:1000,id:1};h.mobs=[m];
  const auto=iaiCanReach(h,PINK_IAI,m);iaiPress(h,PINK_IAI,1);const r=h.hero.motion.review.reach[1];
  for(let i=0;i<60;i++){h.elapsed+=.01;iaiStep(h,PINK_IAI,.01,idle);}
  return [auto,m.hp,r];
 }
 assert.deepEqual(tryTarget('line'),[false,1000,137.2]);assert.deepEqual(tryTarget('sector'),[false,1000,137.2]);
 assert.deepEqual(tryTarget('long-sector'),[true,940,137.2*1.2]);
 const h=host('sector');iaiPress(h,PINK_IAI,1);h.hitboxReview='long-sector';assert.equal(h.hero.motion.review.mode,'sector');
 h.elapsed=PINK_IAI.rows.iai1.cancelAt!+.001;iaiPress(h,PINK_IAI,1);iaiStep(h,PINK_IAI,.02,idle);
 assert.equal(h.hero.motion.row,'iai2');assert.equal(h.hero.motion.review.reach[1],114.3*1.2);
});
test('only the chapter review accepts valid comparison selections',()=>{
 const g=new ChapterRunEngine(111,27);
 const switchTo=(hitboxReview:string)=>g.command({...idle,hitboxReview} as any);
 assert.equal(switchTo('sector'),false);assert.equal('hitboxReview' in g.view(),false);
 g.field.hitboxReview='line';assert.equal(switchTo('invalid'),false);assert.equal(switchTo('sector'),true);
 assert.equal(g.view().hitboxReview,'sector');
});

// The field shape 'wide' and the drawn body radius (hitRadius).
test('wide fills each row fan out to PINK_IAI.wide: far end, both sweep edges, outside angle, hitRadius',()=>{
 for(const [name,r] of Object.entries(PINK_IAI.rows)){
  const w=(PINK_IAI.wide as any)[name],h=host();h.hitShape='wide';h.hero.motion={kit:PINK_IAI.id,kind:'recover',next:name,start:0,grace:1};iaiPress(h,PINK_IAI,1);
  const c=h.hero.motion.shape;assert.equal(c.mode,'wide');assert.equal(h.hero.motion.review,undefined);
  assert.equal(c.reach[1],w.reach);assert.deepEqual(c.sweep,w.sweep);assert.equal(c.width,r.contact.width);
  assert.ok(w.reach>=r.contact.reach[1]*1.2,name+' wider than review C');
  const hit=(t:any)=>!!iaiContact(c,0,hero,t,-40,true),far=w.reach+c.width;
  for(const a of [0,...w.sweep]){
   assert.ok(hit(point(far-.01,a)),name+' far end at '+a);assert.ok(!hit(point(far+.01,a)),name+' past far end at '+a);
  }
  const edge=Math.max(...w.sweep),out=edge+(edge>=90?20:25);if(out<180)assert.ok(!hit(point(far*.5,out)),name+' outside the fan');
  const big={...body(far+70),hitRadius:70.01};assert.ok(hit(big));assert.ok(!hit({...big,hitRadius:69.99}));
  assert.ok(!hit(body(far+70,0,20)),'radius alone does not reach');
  const at=(t:any)=>iaiContact(c,0,hero,t,-40,true)!.point.y;
  assert.equal(at({...body(80),bodyHeight:205,hitRadius:90}),205*.45);assert.equal(at({...body(80),bodyHeight:53,hitRadius:50}),20);
  assert.equal(at({...body(80),bodyHeight:205}),20,'bodies without hitRadius (boss arena, mount) keep the old point');
 }
});
test('the chapter field cuts with the wide fan by default; the review selection still replaces it',()=>{
 const g=new ChapterRunEngine(111,27);assert.equal(g.field.hitShape,'wide');assert.equal('hitboxReview' in g.view(),false);
 const h=host();h.hitShape='wide';const m={...body(PINK_IAI.wide.iai1.reach-5),hp:1000,id:1};h.mobs=[m];
 assert.equal(iaiCanReach(h,PINK_IAI,m),true);iaiPress(h,PINK_IAI,1);
 for(let i=0;i<60;i++){h.elapsed+=.01;iaiStep(h,PINK_IAI,.01,idle);}assert.equal(m.hp,940);
 const r=host('line');r.hitShape='wide';iaiPress(r,PINK_IAI,1);assert.equal(r.hero.motion.shape.mode,'line');
 assert.equal(r.hero.motion.review.mode,'line');assert.equal(r.hero.motion.shape.reach[1],PINK_IAI.rows.iai1.contact.reach[1]);
});
test('chapter mobs carry a hitRadius at least their walking radius; the hillock is cut at its drawn size',async()=>{
 const {spawnRegionPacks,CHAPTER_SPECIES,CHAPTER_HIT_RADIUS}=await import('../../src/lib/chapter/region-packs');
 const g=new ChapterRunEngine(111,27),c=g.field.chapter;let n=0;
 for(const region of Object.keys(c.regions)){for(const m of spawnRegionPacks(c,region as any,0,()=>++n,()=>0)){
  assert.ok(m.hitRadius>=m.radius);assert.equal(m.hitRadius,Math.max(m.radius,CHAPTER_HIT_RADIUS[m.species]));
  if(m.species===CHAPTER_SPECIES.hillock)assert.ok(m.hitRadius>m.radius,'hillock drawn wider than its walking body');}}
});
