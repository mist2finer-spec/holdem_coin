// Walkable ground of the chapter field (TECH_PLAN_KO.md 3-2): the corridors of the open regions (centerline within halfWidth,
// plus the clearing circles) minus obstacles minus closed regions. One test, `excess`, says how far a body centre is outside;
// <= 0 = inside. Movement (moveBody) is the boss engine's moveHero rule: 8 cm substeps, sliding along one axis when blocked.
// Units: kernel cm.
import type {Corridor,Obstacle,Pt} from './chapter-types';

const clamp=(v:number,a:number,b:number)=>Math.max(a,Math.min(b,v));
export function segmentDistance(p:Pt,a:Pt,b:Pt){const dx=b.x-a.x,dy=b.y-a.y,l=dx*dx+dy*dy,t=l>0?clamp(((p.x-a.x)*dx+(p.y-a.y)*dy)/l,0,1):0;return Math.hypot(p.x-a.x-dx*t,p.y-a.y-dy*t);}
// How far a body centre (radius r) is outside one corridor: <= 0 = the whole body is inside the corridor or a clearing.
export function corridorExcess(c:Corridor,x:number,y:number,r:number){
 let best=Infinity;const p={x,y};
 if(c.points.length===1)best=Math.hypot(x-c.points[0].x,y-c.points[0].y)-(c.halfWidth-r);
 for(let i=1;i<c.points.length;i++)best=Math.min(best,segmentDistance(p,c.points[i-1],c.points[i])-(c.halfWidth-r));
 if(c.sidePaths)for(const path of c.sidePaths)for(let i=1;i<path.length;i++)best=Math.min(best,segmentDistance(p,path[i-1],path[i])-(c.halfWidth-r));
 for(const k of c.clearings)best=Math.min(best,Math.hypot(x-k.x,y-k.y)-(k.halfWidth-r));
 return best;
}
// Arc-length position (cm from the first point) of the point of the polyline closest to p, and that distance.
export function project(points:ReadonlyArray<Pt>,p:Pt){
 let best={s:0,d:Infinity},s0=0;
 for(let i=1;i<points.length;i++){const a=points[i-1],b=points[i],dx=b.x-a.x,dy=b.y-a.y,l2=dx*dx+dy*dy,l=Math.sqrt(l2),t=l2>0?clamp(((p.x-a.x)*dx+(p.y-a.y)*dy)/l2,0,1):0;
  const d=Math.hypot(p.x-a.x-dx*t,p.y-a.y-dy*t);if(d<best.d-1e-9)best={s:s0+t*l,d};s0+=l;}
 if(points.length===1)best={s:0,d:Math.hypot(p.x-points[0].x,p.y-points[0].y)};
 return best;
}
export function polylineLength(points:ReadonlyArray<Pt>){let s=0;for(let i=1;i<points.length;i++)s+=Math.hypot(points[i].x-points[i-1].x,points[i].y-points[i-1].y);return s;}
export function pointAt(points:ReadonlyArray<Pt>,s:number):Pt{
 if(points.length===1||s<=0)return {x:points[0].x,y:points[0].y};
 for(let i=1;i<points.length;i++){const a=points[i-1],b=points[i],l=Math.hypot(b.x-a.x,b.y-a.y);if(s<=l||i===points.length-1){const t=l>0?clamp(s/l,0,1):1;return {x:a.x+(b.x-a.x)*t,y:a.y+(b.y-a.y)*t};}s-=l;}
 return {x:points[points.length-1].x,y:points[points.length-1].y};
}

// Obstacles bucketed on a square grid (cm). A query looks at one cell: each obstacle is stored in every cell its circle reaches
// grown by PAD, so any body of radius <= PAD is found there; a larger body falls back to the full list. Same answer as a scan.
export class ObstacleGrid {
 static readonly CELL=200;static readonly PAD=50;
 private cells=new Map<number,Obstacle[]>();
 constructor(readonly obstacles:ReadonlyArray<Obstacle>){const C=ObstacleGrid.CELL;
  for(const o of obstacles){const g=o.radius+ObstacleGrid.PAD;
   for(let i=Math.floor((o.x-g)/C);i<=Math.floor((o.x+g)/C);i++)for(let j=Math.floor((o.y-g)/C);j<=Math.floor((o.y+g)/C);j++){
    const k=ObstacleGrid.key(i,j);let list=this.cells.get(k);if(!list)this.cells.set(k,list=[]);list.push(o);}}}
 private static key(i:number,j:number){return (i+32768)*65536+(j+32768);}
 // true when a body of radius r at (x, y) overlaps an obstacle
 hits(x:number,y:number,r:number){const list=r<=ObstacleGrid.PAD?this.cells.get(ObstacleGrid.key(Math.floor(x/ObstacleGrid.CELL),Math.floor(y/ObstacleGrid.CELL))):this.obstacles;
  if(!list)return false;for(let i=0;i<list.length;i++){const o=list[i];if(Math.hypot(x-o.x,y-o.y)<o.radius+r)return true;}return false;}
}

// The tile's walk-margin rules (map collision plan 2): the tile id (its corridors compete for each margin point), the points
// with no margin (fork cut, inclusive) and the tile bounds the margin never passes.
export type WalkMarginRules={tile:string;cuts:ReadonlyArray<{x:number;y:number;radius:number}>;bounds:{minX:number;maxX:number;minY:number;maxY:number}|null};

// The walkable set of the field: which corridors are open is the route's business (open()), the shape is here.
// Base band = halfWidth (and clearings). Margin band = base + corridor.margin, given only (1) outside the cuts and inside the tile
// bounds and the corridor's axis clip, and (2) where the nearest base band of the tile's regions belongs to an open region (a closed
// or not yet open region wins ties). So a margin never reaches into a branch that is closed or not picked yet.
export class RegionWalk {
 private grid:ObstacleGrid;private tileRegions:string[];
 constructor(readonly corridors:Readonly<Record<string,Corridor>>,readonly obstacles:ReadonlyArray<Obstacle>,private openRegions:()=>ReadonlyArray<string>,
  private margins?:WalkMarginRules){
  this.grid=new ObstacleGrid(obstacles);this.tileRegions=margins?Object.keys(corridors).filter(id=>corridors[id].tile===margins.tile):[];}
 // <= 0: inside an open corridor's base band (body included). The band AUTO walks and the road is painted on.
 baseExcess(x:number,y:number,r:number){let best=Infinity;for(const id of this.openRegions()){const c=this.corridors[id];if(c)best=Math.min(best,corridorExcess(c,x,y,r));}return best;}
 // <= 0: walkable (base band or an open region's margin band). Larger = farther out.
 excess(x:number,y:number,r:number){const base=this.baseExcess(x,y,r);if(base<=1e-9||!this.margins)return base;return Math.min(base,this.marginExcess(x,y,r));}
 private marginExcess(x:number,y:number,r:number){const m=this.margins!,b=m.bounds;
  if(b&&(x-r<b.minX||x+r>b.maxX||y-r<b.minY||y+r>b.maxY))return Infinity;
  for(const k of m.cuts)if(Math.hypot(x-k.x,y-k.y)<=k.radius)return Infinity;
  const open=this.openRegions();let best=Infinity;
  for(const id of open){const c=this.corridors[id];if(!c||c.margin<=0||c.tile!==m.tile)continue;let clipped=false;
   for(const k of c.marginClip)if((k.axis==='x'?x:y)<k.min){clipped=true;break;}
   if(!clipped)best=Math.min(best,corridorExcess(c,x,y,r)-c.margin);}
  if(best>1e-9)return best;
  let own=Infinity,openOwns=false;
  for(const id of this.tileRegions){const d=corridorExcess(this.corridors[id],x,y,0),isOpen=open.includes(id);
   if(d<own-1e-9){own=d;openOwns=isOpen;}else if(d<=own+1e-9&&!isOpen)openOwns=false;}
  return openOwns?best:Infinity;}
 obstacleAt(x:number,y:number,r:number){return this.grid.hits(x,y,r);}
 // A move to (x, y) is allowed when the body stays walkable, or when it comes back toward the walkable set (a body that is
 // outside, e.g. pushed by separation, may always walk back in). Obstacles always block.
 allows(fx:number,fy:number,x:number,y:number,r:number){if(this.obstacleAt(x,y,r))return false;const e=this.excess(x,y,r);return e<=1e-9||e<this.excess(fx,fy,r)-1e-9;}
 // Moves a body by (dx, dy) in 8 cm substeps; a blocked substep slides along x, then y, else stops (UnityBossEngine.moveHero).
 // extra(x, y) = more blockers (bodies, jump heights); true = blocked.
 moveBody(actor:{x:number;y:number},dx:number,dy:number,r:number,extra?:(x:number,y:number)=>boolean){
  const px=actor.x,py=actor.y,x=px+dx,y=py+dy,steps=Math.max(1,Math.ceil(Math.hypot(dx,dy)/8));
  const ok=(fx:number,fy:number,nx:number,ny:number)=>this.allows(fx,fy,nx,ny,r)&&!(extra&&extra(nx,ny));
  for(let i=1;i<=steps;i++){const nx=px+(x-px)*i/steps,ny=py+(y-py)*i/steps,cx=actor.x,cy=actor.y;
   if(ok(cx,cy,nx,ny)){actor.x=nx;actor.y=ny;}
   else if(Math.abs(nx-cx)>.001&&ok(cx,cy,nx,cy))actor.x=nx;
   else if(Math.abs(ny-cy)>.001&&ok(cx,cy,cx,ny))actor.y=ny;
   else break;}
 }
}
