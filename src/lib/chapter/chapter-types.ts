// Chapter (장) data types (TECH_PLAN_KO.md 2-2, maintenance/chapter1-design-20261129).
// ChapterDef = the JSON as written by scripts/rpg/import-chapter-design.mjs (tile-local metres).
// CompiledChapter = the same after chapter-data.ts converted it to kernel cm (x = world X x 100, y = 5000 + world Z x 100).
export type RegionId=string;
export type TileId=string;
export type MarkerId=string;
export type PackId=string;
export type EventId=string;
export type ForkId=string;
export type Choice=1|2|3;
export type XZ=[number,number];

export type CameraHint={mode:'QuarterView'|'Side25D';fixed:boolean};
export type TileDef={id:TileId;status:'built'|'planned';source:string|null;origin_m:XZ|null;extent_m:XZ;camera:CameraHint;
 markers:Array<{id:MarkerId;xz_m:XZ}>;
 // Props placed for the chapter on top of the source terrain (tile-local m, radius m); they block like terrain obstacles.
 // height_m (optional): the prop's height (kept on the obstacle; projectiles and sight lines stop at every prop whatever its height).
 props:Array<{id:string;kind?:string;xz_m:XZ;radius_m:number;height_m?:number}>;
 // Walk band past the dirt (map collision plan 2): an open region is walkable to its hw + margin_m[region] (clearings too).
 // clip: the region's margin only where the tile axis >= min_m. cuts: no margin within radius_m of the point (inclusive).
 walk?:TileWalk;
 // Display edits of the source scenery for the chapter (Unity only; the kernel passes them to the tile map).
 dressing?:TileDressing};
export type TileWalk={margin_m:Record<RegionId,number>;clip:Array<{region:RegionId;axis:'x'|'z';min_m:number}>;cuts:Array<{marker:MarkerId;xz_m:XZ;radius_m:number}>};
export type DressingPiece={id:string;kind:string;name:string;xz_m:XZ};
export type TileDressing={hide:DressingPiece[];move:Array<DressingPiece&{to_xz_m:XZ;yaw_deg:number}>;
 groundDecor:Array<{kind:string;xz_m:XZ;tolerance_m:number}>;
 gates:Array<{at:RegionId;a_xz_m:XZ;b_xz_m:XZ;posts:Array<{source:string;end:'a'|'b';xz_m:XZ}>}>;
 // Visible walk boundary: one more placement of a plain source prop at the pivot (ground height from the terrain), yaw and uniform scale.
 boundary?:Array<{id:string;source:string;xz_m:XZ;yaw_deg:number;scale:number}>};
export type RegionExit=
 |{kind:'fork';fork:ForkId}
 |{kind:'region';to:RegionId;marker:MarkerId;radius_m:number}
 |{kind:'tile';to:RegionId;marker:MarkerId;radius_m:number}
 |{kind:'boss';to:RegionId;marker:MarkerId;radius_m:number}
 |{kind:'hub';to:RegionId;marker:MarkerId;radius_m:number}
 |{kind:'terminal'};
export type RegionReward={xp:number;gold:number;rolls:number;itemP:number;rareP:number};
export type RegionDef={id:RegionId;name:string;tile:TileId;role:'common'|'branch'|'merge'|'boss'|'hub';shape:string;mobLevel:number|null;baseMobHP?:number;
 choice:Choice|null;via:MarkerId[];halfWidth_m:number;clearings:Array<{marker:MarkerId;halfWidth_m:number}>;sidePaths_m?:XZ[][];
 packs:PackId[];event:EventId|null;exit:RegionExit;
 // Common regions: the region card's own table. Branch regions: the fork base x the branch rule (chapter-rewards.ts).
 reward:RegionReward|{fromBranch:ForkId};
 // Alignment (성향) slot: always null for now; the kernel only carries it.
 alignmentSlot:null};
export type ForkDef={id:ForkId;entry:RegionId;at:MarkerId;radius_m:number;choices:[RegionId,RegionId,RegionId];merge:RegionId;
 base:{mobLevel:number;xp:number;gold:number}};
export type BranchRule={choice:Choice;icon:'stone'|'leaf'|'stakes';mobLevelDelta:number;xpMult:number;goldMult:number;itemMult:number;rareMult:number;alignmentSlot:null};
export type MobKind='small'|'large'|'elite';
export type PackDef={id:PackId;region:RegionId;center:MarkerId;activation_m:number;after:Array<PackId|EventId>;mobLevel:number;
 members:Array<{kind:MobKind;contact_m:XZ;approach_m:XZ}>};
// Event clock: 'inside' = active time runs only while the hero stands in the circle (default, current behaviour);
// 'started' = once the hero has entered, active time runs to the end wherever the hero is. Pause never counts.
export type EventClock='inside'|'started';
export type EventDef={id:EventId;region:RegionId;marker:MarkerId;radius_m:number;kind:'hold';clock:EventClock;seconds:number;after:Array<PackId|EventId>;bonusFlaskPoints:number};
export type ChapterDef={id:string;revision:number;name:string;number:number;entry:RegionId;boss:RegionId;hub:RegionId;
 source?:unknown;units?:unknown;heroRadius_m:number;
 // Mob ground-plane collision radius (m) by kind (design data.json mob_body_sizes).
 mobRadius_m:Record<MobKind,number>;
 tiles:TileDef[];regions:RegionDef[];edges:Array<{from:RegionId;to:RegionId}>;forks:ForkDef[];branchRules:BranchRule[];
 packs:PackDef[];events:EventDef[];rewards:{rollsPerBranch:number;itemP:number;rareGivenItemP:number}};

// ---- compiled (kernel cm) ----
export type Pt={x:number;y:number};
export type Terrain={originX:number;originZ:number;step:number;width:number;height:number;heights:number[]};
// height (cm, optional): the obstacle's top above its ground (rpg-traversal blocksAt reads it for jumps where a mode uses it).
// Projectiles and sight lines stop at every obstacle whatever its height (rpg-elemental-combat, 2026-11-30).
export type Obstacle={x:number;y:number;radius:number;height?:number};
export type CompiledTile={id:TileId;built:boolean;source:string|null;camera:CameraHint;markers:Record<MarkerId,Pt>;
 terrain:Terrain|null;bridge:any;obstacles:Obstacle[];bounds:{minX:number;maxX:number;minY:number;maxY:number}|null;
 // Points with no walk margin (fork_margin_cut) and the display edits in kernel cm (passed to Unity in the tile map).
 marginCuts:Array<{x:number;y:number;radius:number}>;dressing:CompiledDressing|null};
export type CompiledDressingPiece={id:string;kind:string;name:string;at:Pt};
export type CompiledDressing={hide:CompiledDressingPiece[];move:Array<CompiledDressingPiece&{to:Pt;yaw:number}>;
 groundDecor:Array<{kind:string;at:Pt;tolerance:number}>;gates:Array<{at:RegionId;a:Pt;b:Pt;posts:Array<{source:string;end:'a'|'b';at:Pt}>}>;
 boundary:Array<{id:string;source:string;at:Pt;yaw:number;scale:number}>};
// margin = extra walk width (cm) past halfWidth for the corridor and its clearings; marginClip = the margin only where the axis
// value >= min (x = kernel x, y = kernel y). The base band (halfWidth) is what AUTO walks, the road is painted on and validation uses.
export type Corridor={region:RegionId;tile:TileId;points:Pt[];sidePaths?:Pt[][];halfWidth:number;clearings:Array<{x:number;y:number;halfWidth:number}>;
 margin:number;marginClip:Array<{axis:'x'|'y';min:number}>};
export type CompiledPack={id:PackId;region:RegionId;center:Pt;activation:number;after:Array<PackId|EventId>;mobLevel:number;
 members:Array<{kind:MobKind;contact:Pt;approach:Pt}>};
export type CompiledEvent={id:EventId;region:RegionId;at:Pt;radius:number;kind:'hold';clock:EventClock;seconds:number;after:Array<PackId|EventId>;bonusFlaskPoints:number};
// Forks and region exits in kernel cm (the engine reads these, never the metre definitions).
export type CompiledFork={id:ForkId;entry:RegionId;marker:MarkerId;at:Pt;radius:number;choices:[RegionId,RegionId,RegionId];merge:RegionId;base:{mobLevel:number;xp:number;gold:number}};
export type CompiledExit=
 |{kind:'fork';fork:ForkId}
 |{kind:'region'|'tile'|'boss'|'hub';to:RegionId;marker:MarkerId;at:Pt;radius:number}
 |{kind:'terminal'};
// heroRadius = the one hero body radius (cm) of the chapter: validation clearances, the field hero, the kit and the dash.
// mobRadius = mob body radius (cm) by kind: spawn, pack-member validation, separation and hits.
export type CompiledChapter={def:ChapterDef;laneY:number;heroRadius:number;mobRadius:Record<MobKind,number>;tiles:Record<TileId,CompiledTile>;
 corridors:Record<RegionId,Corridor>;packs:Record<PackId,CompiledPack>;events:Record<EventId,CompiledEvent>;
 regions:Record<RegionId,RegionDef>;forks:Record<ForkId,CompiledFork>;exits:Record<RegionId,CompiledExit>};
export type ValidationResult={errors:string[];warnings:string[];paths:RegionId[][]};
