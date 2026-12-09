// FieldWalk (maintenance/tutorial-yujin-20261209/TECH_PLAN_KO.md 1-2, K0): the walk test a plane field gives its bodies.
// The chapter's RegionWalk (corridors) and the story's CellWalk (2 m grid) both satisfy it. Units: kernel cm.
// Only excess / moveBody / obstacleAt are required. lineClear and nextStep exist on a grid; mob-steer falls back to probing
// turned directions when they are missing (a corridor has no path search).
export type FieldPoint={x:number;y:number};
export interface FieldWalk {
 // <= 0: a body of radius r centred at (x, y) stands on walkable ground. Larger = farther out.
 excess(x:number,y:number,r:number):number;
 // Moves a body by (dx, dy); blocked ground (and extra(x, y) = true) stops or slides it.
 moveBody(actor:FieldPoint,dx:number,dy:number,r:number,extra?:(x:number,y:number)=>boolean):void;
 // true when a body of radius r at (x, y) overlaps something solid.
 obstacleAt(x:number,y:number,r:number):boolean;
 // true when nothing solid lies on the segment a -> b (sight line).
 lineClear?(ax:number,ay:number,bx:number,by:number):boolean;
 // The first waypoint of a walkable route from `from` toward `to` that ends within `stop` (and in sight of `to` if sight),
 // for a body of radius r. Writes it into out and returns true; false = no route (stand).
 nextStep?(fromX:number,fromY:number,toX:number,toY:number,r:number,stop:number,sight:boolean,out:FieldPoint):boolean;
}
// A body the hero can bump into on the field (mobs). Dormant or dead bodies never block.
export type FieldBody={x:number;y:number;radius:number;hp:number;elevation:number;bodyHeight:number;dormant?:boolean};
