// Walking round rock groups (2026-11-30, maintenance/phone-feedback-20261130/BRIEF_STORM_BOSSROCKS_KO.md B: the boss stood "walking"
// against an arena rock). No path finding: obstacle circles that touch once grown by the walker's radius form a group, a group is
// passed round its enclosing circle on one side, and the walker goes straight again as soon as the straight line is clear.
// Groups wider than maxRadius are walls (the zone-10 boulder ring): they are not walked round (the movement slides along them as before).
// Kernel cm. The caller keeps one DetourMemo per walker (the side it took), so the side does not flip while the goal moves.
import {sweepCircle} from './rpg-elemental-combat';
type P={x:number;y:number};
export type DetourGroup={x:number;y:number;radius:number;members:ReadonlyArray<{x:number;y:number;radius:number}>};
export type DetourMemo={group:number;side:number};
export const DETOUR_RULES=Object.freeze({pad:10,maxRadius:300,outward:.6});
const DETOUR_CACHE=new WeakMap<ReadonlyArray<any>,Map<number,DetourGroup[]>>();
// Groups of `obstacles` grown by grow (+ pad); cached per obstacle list and grow.
export function detourGroups(obstacles:ReadonlyArray<{x:number;y:number;radius:number}>,grow:number,R=DETOUR_RULES):DetourGroup[]{
 let byGrow=DETOUR_CACHE.get(obstacles);if(!byGrow)DETOUR_CACHE.set(obstacles,byGrow=new Map());const hit=byGrow.get(grow);if(hit)return hit;
 const g=grow+R.pad,n=obstacles.length,parent=Array.from({length:n},(_,i)=>i),find=(i:number):number=>parent[i]===i?i:(parent[i]=find(parent[i]));
 for(let i=0;i<n;i++)for(let j=i+1;j<n;j++){const a=obstacles[i],b=obstacles[j];if(Math.hypot(a.x-b.x,a.y-b.y)<a.radius+b.radius+2*g)parent[find(i)]=find(j);}
 const sets=new Map<number,number[]>();for(let i=0;i<n;i++){const k=find(i);sets.set(k,[...(sets.get(k)??[]),i]);}
 const groups:DetourGroup[]=[];
 for(const ids of sets.values()){const m=ids.map(i=>({x:obstacles[i].x,y:obstacles[i].y,radius:obstacles[i].radius+g}));
  const x=(Math.min(...m.map(o=>o.x-o.radius))+Math.max(...m.map(o=>o.x+o.radius)))/2,y=(Math.min(...m.map(o=>o.y-o.radius))+Math.max(...m.map(o=>o.y+o.radius)))/2;
  const radius=Math.max(...m.map(o=>Math.hypot(o.x-x,o.y-y)+o.radius));if(radius<=R.maxRadius)groups.push({x,y,radius,members:m});}
 byGrow.set(grow,groups);return groups;
}
// A goal inside a grown rock is moved out to its edge (radially): e.g. the boss leash point behind a rock.
function reachable(goal:P,groups:ReadonlyArray<DetourGroup>):P{
 for(const k of groups)for(const o of k.members){const dx=goal.x-o.x,dy=goal.y-o.y,d=Math.hypot(dx,dy);if(d<o.radius){const s=(o.radius+1)/(d>1e-6?d:1);return d>1e-6?{x:o.x+dx*s,y:o.y+dy*s}:{x:o.x+o.radius+1,y:o.y};}}
 return goal;
}
// Unit walking direction from `from` toward `goal` ({0,0} at the goal). Straight when no grown rock of a group crosses the line;
// else round that group: toward its tangent from outside, along it (and a little outward) from inside its enclosing circle.
export function detourDirection(from:P,goal:P,groups:ReadonlyArray<DetourGroup>,memo:DetourMemo,R=DETOUR_RULES):P{
 const to=reachable(goal,groups),gx=to.x-from.x,gy=to.y-from.y,L=Math.hypot(gx,gy);if(L<1e-6)return {x:0,y:0};
 let first=Infinity,which=-1;
 for(let i=0;i<groups.length;i++){const k=groups[i];if(sweepCircle(from,to,k,k.radius)===Infinity)continue;
  for(const o of k.members){if(Math.hypot(from.x-o.x,from.y-o.y)<o.radius)continue;const t=sweepCircle(from,to,o,o.radius);if(t<first){first=t;which=i;}}}
 if(which<0){memo.group=-1;return {x:gx/L,y:gy/L};}
 const k=groups[which],vx=k.x-from.x,vy=k.y-from.y,d=Math.hypot(vx,vy);
 if(memo.group!==which){memo.group=which;const cross=vx*gy-vy*gx;memo.side=cross<0?-1:1;}
 const s=memo.side,ux=d>1e-6?vx/d:gx/L,uy=d>1e-6?vy/d:gy/L;
 // Outside: rotate the line to the centre by the tangent angle toward the side. Inside: the tangent of the circle plus outward.
 if(d>k.radius){const a=Math.asin(k.radius/d)*s,c=Math.cos(a),n=Math.sin(a);return {x:ux*c-uy*n,y:ux*n+uy*c};}
 const x=-uy*s-ux*R.outward,y=ux*s-uy*R.outward,m=Math.hypot(x,y);return {x:x/m,y:y/m};
}
