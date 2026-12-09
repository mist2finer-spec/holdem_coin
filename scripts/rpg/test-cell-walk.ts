// CellWalk (src/lib/field/cell-walk.ts, maintenance/tutorial-yujin-20261209 K1): 2 m grid walking for story fields.
// Open cells, body fit, sight / walk lines (DDA with the corner rule), breadth-first routes (stop distance, sight, give-up),
// the first waypoint, array reuse, and the 900-cell search time.
import test from 'node:test';import assert from 'node:assert/strict';
import {CellWalk,CELL_PATH} from '../../src/lib/field/cell-walk';

const C=200;
// Full searches here (the Cinderwake rule as written); test 9 covers the default searchLimit.
const grid=(rows:string[],originX=0,originY=0,searchLimit=1e9)=>new CellWalk({cell:C,originX,originY,rows,searchLimit});
const centre=(w:CellWalk,cx:number,cy:number)=>({x:w.centreX(cx),y:w.centreY(cy)});
// A 30 x 30 dream-like field (rows[0] = south): far grass border, a river with a two-cell ford, rocks, a cliff with a cave mouth.
function dreamField(limit=1e9){
 const rows:string[]=[];
 for(let y=0;y<30;y++){let row='';
  for(let x=0;x<30;x++){
   let ch='.';
   if(x===0||x===29||y===0)ch='x';
   else if(y>=27)ch=x===15&&y===27?'C':'#';
   else if(y===14)ch=x===14||x===15?'_':'~';
   else if((x===8&&y===20)||(x===21&&y===22)||(x===12&&y===24)||(x===18&&y===18))ch='o';
   row+=ch;}
  rows.push(row);}
 return grid(rows,-3000,-3000,limit);
}

test('1. grid: size, legend flags, cell <-> world, bad data refused',()=>{
 const w=grid(['..~','xo#','=_C']);
 assert.equal(w.width,3);assert.equal(w.height,3);
 assert.equal(w.open(0,0),true);assert.equal(w.open(2,0),false);assert.equal(w.seeThrough(2,0),true);
 assert.equal(w.open(0,1),false);assert.equal(w.seeThrough(0,1),true);
 assert.equal(w.open(1,1),false);assert.equal(w.seeThrough(1,1),false);assert.equal(w.seeThrough(2,1),false);
 assert.equal(w.open(0,2)&&w.open(1,2)&&w.open(2,2),true);
 assert.equal(w.open(-1,0),false);assert.equal(w.open(0,3),false);assert.equal(w.seeThrough(3,0),false);
 assert.equal(w.cellX(399.999),1);assert.equal(w.cellX(400),2);assert.equal(w.cellY(-0.001),-1);
 assert.deepEqual(centre(w,1,2),{x:300,y:500});
 const o=grid(['..'],-1000,500);assert.equal(o.cellX(-1000),0);assert.equal(o.cellY(699),0);assert.equal(o.centreX(1),-700);
 assert.throws(()=>grid(['..','.']),/row 1/);assert.throws(()=>grid(['.?']),/unknown cell/);assert.throws(()=>grid([]),/empty/);
});

test('2. body fit: touching a blocked cell is not entering it; excess = depth into the deepest blocked cell',()=>{
 const w=grid(['...','.o.','...']);// rock cell [200,400) x [200,400)
 assert.equal(w.fits(100,100,30),true);
 assert.equal(w.fits(170,300,30),true,'square edge at x=200 touches the rock only');
 assert.equal(w.fits(171,300,30),false);assert.ok(Math.abs(w.excess(171,300,30)-1)<1e-9);
 assert.ok(Math.abs(w.excess(300,300,30)-130)<1e-9,'centre of the rock: 130 cm to push out');
 assert.equal(w.fits(30,30,30),true);assert.equal(w.fits(29,100,30),false,'the grid edge blocks');assert.ok(Math.abs(w.excess(29,100,30)-1)<1e-9);
 assert.equal(w.fits(300,100,99.9),true);assert.equal(w.fits(300,100,101),false);
 assert.equal(w.obstacleAt(300,300,10),true);assert.equal(w.obstacleAt(100,100,30),false);
 const water=grid(['.~.']);assert.equal(water.fits(300,100,10),false);assert.equal(water.obstacleAt(300,100,10),false,'water is not solid');
 // a body bigger than a cell checks every cell under its square
 const big=grid(['.....','.....','..o..','.....','.....']);assert.equal(big.fits(500,500,150),false);assert.equal(big.fits(500,150,150),true);
});

test('3. moveBody: stops at a wall, slides along it, a body pushed in walks back out, extra blockers stop it',()=>{
 const w=grid(['.....','..o..','.....']);// rock [400,600) x [200,400)
 const a={x:100,y:300};w.moveBody(a,400,0,30);assert.ok(a.x<=370+1e-9&&a.x>360,'stopped in front of the rock: '+a.x);assert.equal(a.y,300);
 const wall=grid(['..o..','..o..','..o..']),b={x:300,y:300};wall.moveBody(b,200,200,30);assert.ok(b.x<=370+1e-9,'x blocked by the wall');assert.ok(Math.abs(b.y-500)<1e-9,'slid along y');
 const over={x:300,y:300};w.moveBody(over,200,200,30);assert.ok(over.y>=430&&Math.abs(over.x-500)<1e-9,'past the one-cell rock it goes on along x');
 const c={x:420,y:300};assert.equal(w.fits(c.x,c.y,30),false);w.moveBody(c,-100,0,30);assert.ok(w.fits(c.x,c.y,30),'walked out of the rock');
 const d={x:100,y:100};w.moveBody(d,300,0,30,(x)=>x>250);assert.ok(d.x<=250&&d.x>240);
 const e={x:100,y:100};w.moveBody(e,-500,0,30);assert.ok(e.x>=30&&e.x<38,'stopped by the grid edge within one 8 cm substep: '+e.x);
});

test('4. lines: sight crosses water but not rock; walk lines stop at water; a diagonal corner needs both side cells',()=>{
 const w=grid(['.....','.~~~.','.....','..o..','.....']);
 assert.equal(w.lineClear(100,100,900,900),false,'exact diagonal: the corner (2,2)->(3,3) has the rock (2,3) at its side');
 assert.equal(w.lineClear(100,500,900,500),true,'along the open row 2');
 assert.equal(w.lineClear(500,100,500,900),false,'up column 2 through the rock');
 assert.equal(w.lineClear(100,100,100,900),true);
 assert.equal(w.lineClear(300,100,300,500),true,'across the water');assert.equal(w.walkClear(300,100,300,500),false,'water stops a walk line');
 const corner=grid(['.o','..']);// rock at (1,0)
 assert.equal(corner.lineClear(100,300,300,100),false,'end in the rock');
 const pinch=grid(['.o','o.']);
 assert.equal(pinch.lineClear(100,100,300,300),false,'exact diagonal between two rocks is closed');
 const half=grid(['..','o.']);
 assert.equal(half.lineClear(100,100,300,300),false,'exact corner with one side blocked');
 assert.equal(half.lineClear(150,100,300,300),true,'off the corner, it goes through (1,0) only');
 assert.equal(w.lineClear(-50,100,100,100),false,'off the grid');
 const f=dreamField();
 assert.equal(f.lineClear(f.centreX(14),f.centreY(10),f.centreX(14),f.centreY(18)),true,'across the river');
 assert.equal(f.walkClear(f.centreX(10),f.centreY(10),f.centreX(10),f.centreY(18)),false);
});

const adjacent=(a:{x:number;y:number},b:{x:number;y:number})=>Math.abs(a.x-b.x)+Math.abs(a.y-b.y)===C;
test('5. routes: around walls by shortest steps, through the ford, stop and sight conditions, give-up',()=>{
 const w=grid(['.......','.#####.','.......']);
 const p=w.path(w.centreX(3),w.centreY(0),w.centreX(3),w.centreY(2),20,0)!;
 assert.ok(p,'route found');assert.equal(p.length,8,'3 sideways + 2 up + 3 back (the goal is a centre: no extra point)');
 for(let i=1;i<p.length;i++)assert.ok(adjacent(p[i-1],p[i]),'4-neighbour steps');
 for(const q of p)assert.ok(w.open(w.cellX(q.x),w.cellY(q.y)));
 assert.deepEqual(p[p.length-1],centre(w,3,2));
 const f=dreamField(),from=centre(f,5,3),to=centre(f,22,20);
 const r=f.path(from.x,from.y,to.x,to.y,27,0)!;
 assert.ok(r.some(q=>f.cellY(q.y)===14&&(f.cellX(q.x)===14||f.cellX(q.x)===15)),'crosses at the ford');
 assert.equal(r.length,Math.abs(14-5)+Math.abs(22-14)+Math.abs(20-3),'shortest 4-neighbour length (Manhattan here)');
 // stop: ends at the first cell within 3 m
 const s=f.path(from.x,from.y,to.x,to.y,27,300)!;const end=s[s.length-1];assert.ok(Math.hypot(end.x-to.x,end.y-to.y)<=300);
 // sight: the best cell must see the goal; a goal behind the rock (18,18) seen from the south
 const goal=centre(f,18,19),seen=f.path(centre(f,18,15).x,centre(f,18,15).y,goal.x,goal.y,27,150,true)!;
 const last=seen[seen.length-1];assert.ok(f.lineClear(last.x,last.y,goal.x,goal.y));
 // give-up: a goal across deep water with no ford reachable
 const moat=grid(['.....','~~~~~','.....']);
 assert.equal(moat.path(100,100,500,500,27,0),null,'goal 4 m across the water, nearest reachable cell is 3.2 m+ away');
 assert.ok(moat.path(100,100,500,500,27,400),'a 4 m stop accepts the bank');
 assert.equal(CELL_PATH.giveUp,320);
});

test('6. nextStep: the first waypoint of the route, exact goal inside the start cell, stand when there is nothing to do',()=>{
 const f=dreamField(),out={x:0,y:0};
 const from=centre(f,5,3),to=centre(f,22,20);
 assert.equal(f.nextStep(from.x,from.y,to.x,to.y,27,0,false,out),true);
 assert.deepEqual(out,f.path(from.x,from.y,to.x,to.y,27,0)![0]);
 // inside the goal's cell, off-centre: walk straight to the exact goal
 assert.equal(f.nextStep(from.x+30,from.y+30,from.x-40,from.y,27,0,false,out),true);assert.deepEqual(out,{x:from.x-40,y:from.y});
 // already within stop: stand
 assert.equal(f.nextStep(from.x,from.y,from.x+50,from.y,27,120,false,out),false);
 // start off-centre with the route's first cell not reachable on a straight walk line: go to the start centre first
 const g=grid(['...','.o.','...']),o2={x:0,y:0};
 assert.equal(g.nextStep(190,190,500,500,27,0,false,o2),true);assert.ok(adjacent(o2,{x:100,y:100})||(o2.x===100&&o2.y===100));
 // a body standing in a blocked cell starts from the nearest open cell
 const w=grid(['.o.']),o3={x:0,y:0};assert.equal(w.nextStep(300,100,500,100,27,0,false,o3),false,'starts from (0,0), the nearest open cell; (2,0) is cut off and 4 m away: give up');
});

test('7. the search arrays are reused: repeated and interleaved queries give the same answers',()=>{
 const f=dreamField(),out={x:0,y:0},a=centre(f,3,2),b=centre(f,20,25),c=centre(f,27,5);
 const first=f.path(a.x,a.y,b.x,b.y,27,0),second=f.path(a.x,a.y,c.x,c.y,27,0);
 for(let i=0;i<500;i++){f.nextStep(a.x,a.y,i%2?b.x:c.x,i%2?b.y:c.y,27,0,i%3===0,out);}
 assert.deepEqual(f.path(a.x,a.y,b.x,b.y,27,0),first);assert.deepEqual(f.path(a.x,a.y,c.x,c.y,27,0),second);
 assert.equal((f as any).prev.length,900);assert.equal((f as any).queue.length,900);assert.equal((f as any).seen.length,900);
});

test('8. time: a full 900-cell search (goal unreachable) on a 30 x 30 field',()=>{
 const rows:string[]=[];for(let y=0;y<30;y++)rows.push(y===29?'~'.repeat(30):'.'.repeat(30));
 const w=grid(rows),out={x:0,y:0},from=centre(w,0,0),to=centre(w,15,29);
 for(let i=0;i<200;i++)w.nextStep(from.x,from.y,to.x,to.y,27,0,false,out);
 const n=3000,t0=process.hrtime.bigint();for(let i=0;i<n;i++)w.nextStep(from.x,from.y,to.x,to.y,27,0,false,out);
 const us=Number(process.hrtime.bigint()-t0)/1000/n;
 console.log(`  900-cell BFS (870 open cells visited): ${us.toFixed(1)} us per search (Node)`);
 assert.ok(us<500,'generous bound');
 // with sight: every improving cell runs a sight line
 const t1=process.hrtime.bigint();for(let i=0;i<n;i++)w.nextStep(from.x,from.y,to.x,to.y,27,0,true,out);
 console.log(`  same with the sight condition: ${(Number(process.hrtime.bigint()-t1)/1000/n).toFixed(1)} us per search (Node)`);
});

test('9. searchLimit: the default stops after 320 cells and answers with the visited cell nearest the goal',()=>{
 assert.equal(CELL_PATH.searchLimit,320);
 const full=dreamField(),cut=dreamField(CELL_PATH.searchLimit);assert.equal(cut.searchLimit,320);assert.equal(full.searchLimit,900);
 const from=centre(full,5,3),far=centre(full,22,25),near=centre(full,9,6),a={x:0,y:0},b={x:0,y:0};
 // a near goal is found before the limit: same first step
 assert.equal(full.nextStep(from.x,from.y,near.x,near.y,27,0,false,a),true);assert.equal(cut.nextStep(from.x,from.y,near.x,near.y,27,0,false,b),true);assert.deepEqual(a,b);
 // a far goal: the full search reaches it; the limited one still answers with a step that closes in
 const p=cut.path(from.x,from.y,far.x,far.y,27,0)!;assert.ok(p&&p.length>0,'partial route, not give-up');
 const end=p[p.length-1],d0=Math.hypot(from.x-far.x,from.y-far.y),d1=Math.hypot(end.x-far.x,end.y-far.y);assert.ok(d1<d0-1000,'the partial route ends much nearer: '+d0.toFixed(0)+' -> '+d1.toFixed(0));
 for(let i=1;i<p.length;i++)assert.ok(adjacent(p[i-1],p[i]));
 assert.equal(cut.nextStep(from.x,from.y,far.x,far.y,27,0,false,b),true);assert.ok(adjacent(b,from));
 // the moat give-up still holds when the search ends before the limit
 assert.equal(new CellWalk({cell:C,originX:0,originY:0,rows:['.....','~~~~~','.....']}).path(100,100,500,500,27,0),null);
 // time with the default limit (Node)
 const rows:string[]=[];for(let y=0;y<30;y++)rows.push(y===29?'~'.repeat(30):'.'.repeat(30));
 const w=new CellWalk({cell:C,originX:0,originY:0,rows}),o={x:0,y:0},n=3000,t0=process.hrtime.bigint();
 for(let i=0;i<n;i++)w.nextStep(100,100,3100,5900,27,0,false,o);
 console.log(`  default searchLimit 320: ${(Number(process.hrtime.bigint()-t0)/1000/n).toFixed(1)} us per search (Node)`);
});

// Reference: the Cinderwake search as written (fresh arrays, the sight test on every improving cell), same neighbour order.
function referenceBest(w:CellWalk,fromX:number,fromY:number,toX:number,toY:number,stop:number,sight:boolean){
 const W=w.width,H=w.height;let first=w.cellX(fromX)+w.cellY(fromY)*W;if(!w.open(w.cellX(fromX),w.cellY(fromY)))first=w.nearestOpen(fromX,fromY);if(first<0)return -1;
 const prev=new Array(W*H).fill(-1),queue=[first];prev[first]=first;let best=first,bestD=Infinity;
 for(let h=0;h<queue.length;h++){const a=queue[h],x=a%W,y=(a-x)/W,cx=w.centreX(x),cy=w.centreY(y),d=(cx-toX)**2+(cy-toY)**2;
  if(d<bestD&&(!sight||w.lineClear(cx,cy,toX,toY))){bestD=d;best=a;if(d<=stop*stop)break;}
  for(const [nx,ny] of [[x+1,y],[x,y+1],[x-1,y],[x,y-1]])if(w.open(nx,ny)&&prev[nx+ny*W]<0){prev[nx+ny*W]=a;queue.push(nx+ny*W);}}
 const g=Math.max(CELL_PATH.giveUp,stop+CELL_PATH.giveUpPad);return bestD>g*g?-1:best;
}
test('10. a full search equals the reference search on random grids (sight shortcut and array reuse change nothing)',()=>{
 let seed=12345;const rnd=()=>((seed=(Math.imul(seed,1664525)+1013904223)>>>0)/4294967296);
 const chars='......~xo#';let cases=0,routes=0;
 for(let g=0;g<40;g++){const W=6+Math.floor(rnd()*20),H=6+Math.floor(rnd()*20),rows:string[]=[];
  for(let y=0;y<H;y++){let row='';for(let x=0;x<W;x++)row+=chars[Math.floor(rnd()*chars.length)];rows.push(row);}
  const w=grid(rows);
  for(let i=0;i<30;i++){const fx=rnd()*W*C,fy=rnd()*H*C,tx=rnd()*W*C,ty=rnd()*H*C,stop=[0,120,300][i%3],sight=i%2===0;
   const ref=referenceBest(w,fx,fy,tx,ty,stop,sight),got=(w as any).search(fx,fy,tx,ty,stop,sight);
   assert.equal(got,ref,`grid ${g} case ${i}`);cases++;if(ref>=0)routes++;}}
 assert.ok(routes>200,'enough cases found a route: '+routes+'/'+cases);
});
