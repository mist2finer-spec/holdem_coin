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

// The walkable set of the field: which corridors are open is the route's business (open()), the shape is here.
export class RegionWalk {
 constructor(readonly corridors:Readonly<Record<string,Corridor>>,readonly obstacles:ReadonlyArray<Obstacle>,private openRegions:()=>ReadonlyArray<string>){}
 // <= 0: inside an open corridor (body included). Larger = farther out.
 excess(x:number,y:number,r:number){let best=Infinity;for(const id of this.openRegions()){const c=this.corridors[id];if(c)best=Math.min(best,corridorExcess(c,x,y,r));}return best;}
 obstacleAt(x:number,y:number,r:number){return this.obstacles.some(o=>Math.hypot(x-o.x,y-o.y)<o.radius+r);}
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
