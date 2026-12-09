// Story field data: JSON (metres, cells) -> kernel cm, frozen, and its validation (TECH_PLAN_KO.md 2-1, K3).
// The only place that converts the dream map to kernel units: x = world X x 100, y = 5000 + world Z x 100, the grid origin at
// origin_m (world X, Z of the south-west corner). Cells are [column, row] with row 0 = the south edge.
import yujinDreamJson from './data/yujin-dream.json';
import {CellWalk,CELL_LEGEND} from '../field/cell-walk';
import type {Cell,CompiledDream,DreamDef} from './story-types';

export const STORY_LANE_Y=5000;
const deepFreeze=<T>(o:T):T=>{if(o&&typeof o==='object'&&!Object.isFrozen(o)){for(const v of Object.values(o as any))deepFreeze(v);Object.freeze(o);}return o;};

export function compileDream(def:DreamDef):CompiledDream{
 const cell=def.cell_m*100,originX=def.origin_m[0]*100,originY=STORY_LANE_Y+def.origin_m[1]*100,rows=[...def.rows_north_first].reverse();
 const width=rows[0]?.length??0,height=rows.length;
 const centre=(c:Cell)=>({x:originX+(c[0]+.5)*cell,y:originY+(c[1]+.5)*cell});
 const m=def.markers;
 return deepFreeze({def,cell,originX,originY,width,height,rows,heroRadius:def.heroRadius_m*100,start:centre(m.start),
  riverCue:{...centre(m.riverCue.cell),radius:m.riverCue.radius_m*100},dashTeach:{...centre(m.dashTeach.cell),radius:m.dashTeach.radius_m*100},
  cave:centre(m.cave.cell),shadowSpawns:def.shadows.spawn.map(centre)});
}

let yujin:CompiledDream|null=null;
export function yujinDream(){return yujin??=compileDream(yujinDreamJson as unknown as DreamDef);}
// The scenes the story boot knows (boot.scene). Any other value is a boot error.
export const STORY_SCENES:Readonly<Record<string,()=>CompiledDream>>=Object.freeze({'yujin-dream':yujinDream});

// Data checks (tests and tools; the boot does not run them): grid shape and legend, markers on the right cells, shadow spawns apart
// and walkable, and a walkable route start -> river cue -> ford -> dash lesson -> cave for the hero's body.
export function validateDream(d:CompiledDream):string[]{
 const e:string[]=[],def=d.def;
 if(d.width<1||d.rows.some(r=>r.length!==d.width))e.push('rows differ in length');
 for(const r of d.rows)for(const ch of r)if(CELL_LEGEND[ch]===undefined){e.push('unknown cell '+ch);break;}
 if(e.length)return e;
 const walk=new CellWalk({cell:d.cell,originX:d.originX,originY:d.originY,rows:d.rows,searchLimit:d.width*d.height});
 const at=(c:Cell)=>d.rows[c[1]]?.[c[0]];
 if(!walk.fits(d.start.x,d.start.y,d.heroRadius))e.push('start not walkable');
 if(at(def.markers.cave.cell)!=='C')e.push('cave marker not on a C cell');
 if(!walk.fits(d.dashTeach.x,d.dashTeach.y,d.heroRadius))e.push('dash lesson not walkable');
 const r=def.shadows.radius_m*100;
 d.shadowSpawns.forEach((s,i)=>{if(!walk.fits(s.x,s.y,r))e.push('shadow spawn '+i+' not walkable');
  d.shadowSpawns.forEach((o,j)=>{if(j>i&&Math.sqrt((s.x-o.x)*(s.x-o.x)+(s.y-o.y)*(s.y-o.y))<2*r)e.push('shadow spawns '+i+','+j+' overlap');});});
 const legs:Array<[string,{x:number;y:number},{x:number;y:number}]>=[['start->river',d.start,d.riverCue],['river->lesson',d.riverCue,d.dashTeach],['lesson->cave',d.dashTeach,d.cave]];
 for(const [name,a,b] of legs){const p=walk.path(a.x,a.y,b.x,b.y,d.heroRadius,10);const end=p?.[p.length-1]??a;
  if(!p||Math.sqrt((end.x-b.x)*(end.x-b.x)+(end.y-b.y)*(end.y-b.y))>d.cell)e.push('no walkable route '+name);}
 return e;
}
