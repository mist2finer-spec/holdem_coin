// CellWalk (maintenance/tutorial-yujin-20261209/TECH_PLAN_KO.md 2-1, K1): walking on a square cell grid (story fields, 2 m cells).
// The rules follow the Cinderwake study's ChapterAtlas (read only, rewritten here): a cell is open or not, a body fits when every
// cell its square touches is open, a sight line steps cell by cell (DDA, a diagonal corner needs both side cells), and a route is
// a breadth-first search to the cell nearest the goal (within `stop`, optionally in sight of the goal).
// Two cell flags: WALK (bodies stand there) and SEE (sight passes). Deep water and the far grass block walking but not sight;
// rocks and cliffs block both. Units: kernel cm. rows[0] is the row with the smallest y (y grows with the row index).
// Kernel rules: only + - * /, floor, ceil, abs, min, max, sqrt (no hypot in the hot loops); the search arrays are allocated once.
import type {FieldPoint,FieldWalk} from './field-walk';

export const CELL_WALK=1,CELL_SEE=2;
// The default legend (TECH_PLAN 2-1): . grass, = dirt path, _ ford, C cave mouth walk and see; ~ deep water, x far grass are
// seen across; o rock, # cliff block both.
export const CELL_LEGEND:Readonly<Record<string,number>>=Object.freeze({'.':3,'=':3,'_':3,'C':3,'~':CELL_SEE,'x':CELL_SEE,'o':0,'#':0});
export type CellGridSpec={cell:number;originX:number;originY:number;rows:ReadonlyArray<string>;legend?:Readonly<Record<string,number>>;searchLimit?:number};

// Route search tuning (Cinderwake ChapterAtlas.Path): give up when the best reachable cell is farther than
// max(giveUp, stop + giveUpPad) from the goal; a body this close to its start cell centre is already there.
// searchLimit: cells one search may take from its queue. Jint pays about 3 us of desktop time per cell (a full 30 x 30 search is
// about 2.6 ms, 7.8 ms with the sight condition; K0-K2 report), so the default stops after 320 cells (a walk of about 13 cells) and
// answers with the visited cell nearest the goal (no give-up then: the body keeps closing in and searches again later).
export const CELL_PATH=Object.freeze({giveUp:320,giveUpPad:65,atCentre:5,exactStop:20,searchLimit:320});

export class CellWalk implements FieldWalk {
 readonly width:number;readonly height:number;readonly cell:number;readonly originX:number;readonly originY:number;
 private readonly flags:number[];
 // Per cell: its column and centre (cm), so the search loop calls no function (Jint pays per call and per block scope).
 private readonly col:number[];private readonly midX:number[];private readonly midY:number[];
 // Breadth-first search arrays, reused by every call (seen[k]===stamp marks a visited cell).
 private readonly prev:number[];private readonly queue:number[];private readonly seen:number[];private stamp=0;
 readonly searchLimit:number;
 constructor(spec:CellGridSpec){
  const rows=spec.rows,legend=spec.legend??CELL_LEGEND;
  if(!(spec.cell>0))throw Error('CellWalk: cell must be > 0');
  if(!rows.length||!rows[0].length)throw Error('CellWalk: empty grid');
  this.width=rows[0].length;this.height=rows.length;this.cell=spec.cell;this.originX=spec.originX;this.originY=spec.originY;
  const n=this.width*this.height;this.flags=new Array<number>(n);
  for(let y=0;y<this.height;y++){const row=rows[y];
   if(row.length!==this.width)throw Error('CellWalk: row '+y+' has '+row.length+' cells, expected '+this.width);
   for(let x=0;x<this.width;x++){const f=legend[row[x]];if(f===undefined)throw Error('CellWalk: unknown cell "'+row[x]+'" at '+x+','+y);this.flags[y*this.width+x]=f;}}
  this.prev=new Array<number>(n).fill(0);this.queue=new Array<number>(n).fill(0);this.seen=new Array<number>(n).fill(0);
  this.searchLimit=Math.max(1,Math.min(n,Math.floor(spec.searchLimit??CELL_PATH.searchLimit)));
  this.col=new Array<number>(n);this.midX=new Array<number>(n);this.midY=new Array<number>(n);
  for(let k=0;k<n;k++){const x=k%this.width,y=(k-x)/this.width;this.col[k]=x;this.midX[k]=this.centreX(x);this.midY[k]=this.centreY(y);}
 }

 // ---- cells ----
 cellX(x:number){return Math.floor((x-this.originX)/this.cell);}
 cellY(y:number){return Math.floor((y-this.originY)/this.cell);}
 centreX(cx:number){return this.originX+(cx+.5)*this.cell;}
 centreY(cy:number){return this.originY+(cy+.5)*this.cell;}
 private has(cx:number,cy:number,flag:number){return cx>=0&&cy>=0&&cx<this.width&&cy<this.height&&(this.flags[cy*this.width+cx]&flag)!==0;}
 // A body may stand in this cell.
 open(cx:number,cy:number){return this.has(cx,cy,CELL_WALK);}
 // Sight passes this cell.
 seeThrough(cx:number,cy:number){return this.has(cx,cy,CELL_SEE);}

 // ---- bodies ----
 // How deep (cm) a body of radius r at (x, y) reaches into the deepest blocked cell its square [x-r, x+r) x [y-r, y+r) touches
 // (cells off the grid are blocked). 0 = it fits. The square's far edges are open: touching a blocked cell is not entering it.
 excess(x:number,y:number,r:number){const c=this.cell,ox=this.originX,oy=this.originY;
  const x0=Math.floor((x-r-ox)/c),x1=Math.ceil((x+r-ox)/c)-1,y0=Math.floor((y-r-oy)/c),y1=Math.ceil((y+r-oy)/c)-1;let worst=0;
  for(let cy=y0;cy<=y1;cy++)for(let cx=x0;cx<=x1;cx++){if(this.has(cx,cy,CELL_WALK))continue;
   const left=ox+cx*c,bottom=oy+cy*c,d=Math.min(x+r-left,left+c-(x-r),y+r-bottom,bottom+c-(y-r));if(d>worst)worst=d;}
  return worst;}
 fits(x:number,y:number,r:number){return this.excess(x,y,r)<=0;}
 // Something solid (blocks sight) under the body's square.
 obstacleAt(x:number,y:number,r:number){const c=this.cell,ox=this.originX,oy=this.originY;
  const x0=Math.floor((x-r-ox)/c),x1=Math.ceil((x+r-ox)/c)-1,y0=Math.floor((y-r-oy)/c),y1=Math.ceil((y+r-oy)/c)-1;
  for(let cy=y0;cy<=y1;cy++)for(let cx=x0;cx<=x1;cx++)if(!this.has(cx,cy,CELL_SEE))return true;
  return false;}
 // A move is allowed when the body fits there, or when it comes back toward fitting (a body pushed in may walk out).
 allows(fx:number,fy:number,x:number,y:number,r:number){const e=this.excess(x,y,r);return e<=1e-9||e<this.excess(fx,fy,r)-1e-9;}
 // RegionWalk.moveBody's rule: 8 cm substeps; a blocked substep slides along x, then y, else stops. extra(x, y) = more blockers.
 moveBody(actor:FieldPoint,dx:number,dy:number,r:number,extra?:(x:number,y:number)=>boolean){
  const px=actor.x,py=actor.y,x=px+dx,y=py+dy,steps=Math.max(1,Math.ceil(Math.sqrt(dx*dx+dy*dy)/8));
  for(let i=1;i<=steps;i++){const nx=px+(x-px)*i/steps,ny=py+(y-py)*i/steps,cx=actor.x,cy=actor.y;
   if(this.allows(cx,cy,nx,ny,r)&&!(extra&&extra(nx,ny))){actor.x=nx;actor.y=ny;}
   else if(Math.abs(nx-cx)>.001&&this.allows(cx,cy,nx,cy,r)&&!(extra&&extra(nx,cy)))actor.x=nx;
   else if(Math.abs(ny-cy)>.001&&this.allows(cx,cy,cx,ny,r)&&!(extra&&extra(cx,ny)))actor.y=ny;
   else break;}
 }

 // ---- lines ----
 // Sight: every cell the segment a -> b crosses lets sight through (both ends included).
 lineClear(ax:number,ay:number,bx:number,by:number){return this.lineOn(CELL_SEE,ax,ay,bx,by);}
 // Walk line: every cell the segment crosses is open (a centre line, no body width).
 walkClear(ax:number,ay:number,bx:number,by:number){return this.lineOn(CELL_WALK,ax,ay,bx,by);}
 private lineOn(flag:number,ax:number,ay:number,bx:number,by:number){
  let cx=this.cellX(ax),cy=this.cellY(ay);const ex=this.cellX(bx),ey=this.cellY(by),c=this.cell;
  if(!this.has(cx,cy,flag)||!this.has(ex,ey,flag))return false;
  const dx=bx-ax,dy=by-ay,sx=dx>0?1:dx<0?-1:0,sy=dy>0?1:dy<0?-1:0;
  const stepX=sx===0?Infinity:c/Math.abs(dx),stepY=sy===0?Infinity:c/Math.abs(dy);
  let tx=sx===0?Infinity:(this.originX+(cx+(sx>0?1:0))*c-ax)/dx,ty=sy===0?Infinity:(this.originY+(cy+(sy>0?1:0))*c-ay)/dy;
  for(let guard=this.width+this.height+2;cx!==ex||cy!==ey;guard--){
   if(guard<=0)return false;
   if(cx===ex){cy+=sy;ty+=stepY;}
   else if(cy===ey){cx+=sx;tx+=stepX;}
   else if(Math.abs(tx-ty)<1e-9){if(!this.has(cx+sx,cy,flag)||!this.has(cx,cy+sy,flag))return false;cx+=sx;cy+=sy;tx+=stepX;ty+=stepY;}
   else if(tx<ty){cx+=sx;tx+=stepX;}else{cy+=sy;ty+=stepY;}
   if(!this.has(cx,cy,flag))return false;}
  return true;}

 // ---- routes ----
 // The open cell nearest to (x, y) in growing square rings (its own cell first). -1 = no open cell.
 nearestOpen(x:number,y:number){const gx=this.cellX(x),gy=this.cellY(y),w=this.width,h=this.height,reach=Math.max(w,h)+Math.max(Math.abs(gx),Math.abs(gy));
  for(let k=0;k<=reach;k++)for(let cy=gy-k;cy<=gy+k;cy++)for(let cx=gx-k;cx<=gx+k;cx++)
   if((Math.abs(cx-gx)===k||Math.abs(cy-gy)===k)&&this.open(cx,cy))return cy*w+cx;
  return -1;}
 // Breadth-first search from the cell under `from` (or the nearest open one). Returns the reached cell nearest to `to`
 // (in sight of `to` when sight), stopping early within `stop`; -1 when nothing usable lies within the give-up distance.
 // After searchLimit cells it answers with the best cell so far.
 // this.prev holds the search tree; origin is written to this.origin.
 private origin=-1;
 private search(fromX:number,fromY:number,toX:number,toY:number,stop:number,sight:boolean){
  const w=this.width,n=w*this.height;let origin=this.cellX(fromX)+this.cellY(fromY)*w;
  if(!this.open(this.cellX(fromX),this.cellY(fromY)))origin=this.nearestOpen(fromX,fromY);
  this.origin=origin;if(origin<0)return -1;
  const prev=this.prev,queue=this.queue,seen=this.seen,flags=this.flags,col=this.col,midX=this.midX,midY=this.midY,stamp=++this.stamp,stop2=stop*stop;
  // Loop variables live outside the loop: no per-iteration scope in Jint.
  // Sight is tested only within the give-up distance: a farther best cell gives up anyway, so a full search answers the same.
  const g=Math.max(CELL_PATH.giveUp,stop+CELL_PATH.giveUpPad),g2=g*g;
  let head=0,tail=0,best=origin,bestD=Infinity,a=0,x=0,k=0,px=0,py=0,d=0;
  prev[origin]=origin;seen[origin]=stamp;queue[tail++]=origin;
  const limit=this.searchLimit;
  while(head<tail){if(head>=limit)return best;a=queue[head++];px=midX[a]-toX;py=midY[a]-toY;d=px*px+py*py;
   if(d<bestD&&(!sight||d>g2||this.lineOn(CELL_SEE,midX[a],midY[a],toX,toY))){bestD=d;best=a;if(d<=stop2)break;}
   x=col[a];
   k=a+1;if(x+1<w&&seen[k]!==stamp&&(flags[k]&CELL_WALK)){seen[k]=stamp;prev[k]=a;queue[tail++]=k;}
   k=a+w;if(k<n&&seen[k]!==stamp&&(flags[k]&CELL_WALK)){seen[k]=stamp;prev[k]=a;queue[tail++]=k;}
   k=a-1;if(x>0&&seen[k]!==stamp&&(flags[k]&CELL_WALK)){seen[k]=stamp;prev[k]=a;queue[tail++]=k;}
   k=a-w;if(k>=0&&seen[k]!==stamp&&(flags[k]&CELL_WALK)){seen[k]=stamp;prev[k]=a;queue[tail++]=k;}}
  return bestD>g2?-1:best;}
 // The first waypoint toward `to` (FieldWalk.nextStep). r: the body radius for the exact-goal case (the body already stands in
 // the goal's cell). false = stand.
 nextStep(fromX:number,fromY:number,toX:number,toY:number,r:number,stop:number,sight:boolean,out:FieldPoint){
  const best=this.search(fromX,fromY,toX,toY,stop,sight);if(best<0)return false;
  const w=this.width,origin=this.origin,ox=this.centreX(origin-Math.floor(origin/w)*w),oy=this.centreY(Math.floor(origin/w));
  const fdx=fromX-ox,fdy=fromY-oy,atCentre=fdx*fdx+fdy*fdy<=CELL_PATH.atCentre*CELL_PATH.atCentre;
  const goalCell=this.cellX(toX)+this.cellY(toY)*w;
  if(best===origin){
   if(stop<CELL_PATH.exactStop&&origin===goalCell&&this.fits(toX,toY,r)){out.x=toX;out.y=toY;return true;}
   const gx=fromX-toX,gy=fromY-toY;
   if(stop>10&&gx*gx+gy*gy>stop*stop&&!atCentre){out.x=ox;out.y=oy;return true;}
   return false;}
  let k=best;while(this.prev[k]!==origin)k=this.prev[k];
  const kx=this.centreX(k-Math.floor(k/w)*w),ky=this.centreY(Math.floor(k/w));
  if(!atCentre&&!this.walkClear(fromX,fromY,kx,ky)){out.x=ox;out.y=oy;return true;}
  out.x=kx;out.y=ky;return true;}
 // The whole route (cell centres, then `to` when stop is small, the search reached the goal's cell and the body fits there).
 // Allocates: tests and tools only.
 path(fromX:number,fromY:number,toX:number,toY:number,r:number,stop:number,sight=false):FieldPoint[]|null{
  const best=this.search(fromX,fromY,toX,toY,stop,sight);if(best<0)return null;
  const w=this.width,origin=this.origin,route:FieldPoint[]=[];
  for(let k=best;k!==origin;k=this.prev[k])route.push({x:this.centreX(k-Math.floor(k/w)*w),y:this.centreY(Math.floor(k/w))});
  route.reverse();
  const start={x:this.centreX(origin-Math.floor(origin/w)*w),y:this.centreY(Math.floor(origin/w))},sdx=fromX-start.x,sdy=fromY-start.y;
  const gx=fromX-toX,gy=fromY-toY,atCentre=sdx*sdx+sdy*sdy<=CELL_PATH.atCentre*CELL_PATH.atCentre;
  if(!route.length&&stop>10&&gx*gx+gy*gy>stop*stop&&!atCentre)route.push(start);
  else if(route.length&&!atCentre&&!this.walkClear(fromX,fromY,route[0].x,route[0].y))route.unshift(start);
  if(stop<CELL_PATH.exactStop&&best===this.cellX(toX)+this.cellY(toY)*w&&this.fits(toX,toY,r)){const last=route[route.length-1];if(!last||Math.abs(last.x-toX)+Math.abs(last.y-toY)>8)route.push({x:toX,y:toY});}
  return route;}
}
