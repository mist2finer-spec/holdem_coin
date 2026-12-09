// Story field types (maintenance/tutorial-yujin-20261209/TECH_PLAN_KO.md 1-2, 1-4, 3-2, 3-3; K3).
// DreamDef = the JSON as written (metres, cells [column, row] with row 0 = the south edge). CompiledDream = the same in kernel cm
// (x = world X x 100, y = 5000 + world Z x 100), made by story-data.ts.
export type Cell=[number,number];
export type Range=[number,number];

export type DreamDef={id:string;revision:number;note?:string;cell_m:number;origin_m:[number,number];
 // North (largest row) first, as the map is drawn. story-data.ts reverses it: CompiledDream.rows[0] is the south edge.
 rows_north_first:string[];heroRadius_m:number;heroHP:number;
 markers:{start:Cell;riverCue:{cell:Cell;radius_m:number};dashTeach:{cell:Cell;radius_m:number};cave:{cell:Cell}};
 shadows:{species:number;spawn:Cell[];radius_m:number;hitRadius_m:number;bodyHeight_m:number;hp:number;speed_mps:number;turnRate_deg:number;
  rise:{stagger_s:number;emerge_s:number;minGap_m:number};orbit_m:Range;orbitSpeed_mps:number;touchEvery_s:Range;touchGap_m:number;
  touchGiveUp_s:number;touchSlow_s:number;leash_m:number;fleeGap_m:number;fleeHold_s:number;endure_s:number;endureNear_m:number;
  endureStay_m:number;fade_s:number;death_s:number};
 after:{wait_s:number;moved_m:number};
 skyfall:{every_s:Range;perWave:Range;warn_s:number;radius_m:number;damagePct:number;floorHP:number;maxLive:number;spread_m:Range;
  caveClear_m:number;teach:{radius_m:number;warn_s:number}};
 items:Record<string,{stats:Record<string,number>}>};

export type CompiledDream={def:DreamDef;cell:number;originX:number;originY:number;width:number;height:number;rows:string[];
 heroRadius:number;start:{x:number;y:number};riverCue:{x:number;y:number;radius:number};dashTeach:{x:number;y:number;radius:number};
 cave:{x:number;y:number};shadowSpawns:Array<{x:number;y:number}>};

export type StoryStage='arrive'|'walk'|'river'|'shadows'|'after'|'skyfall'|'cave'|'done';
// Cues the kernel raises; Unity plays the beat and answers {cueDone: serial}. The field stands still until then.
export type StoryCueId='dream.in'|'shadows.rise'|'shadows.end'|'dragon.roar';
export type ShadowOutcome='cut'|'fled'|'endured';
export type StoryAbilities={attack:boolean;dash:boolean;dodge:boolean};
export type StoryItem={id:string;stats:Record<string,number>};
// A falling fireball: the warning circle from warnAt, the blast at hitAt (kernel elapsed s). teach = the dash lesson's.
export type Fireball={id:number;x:number;y:number;radius:number;warnAt:number;hitAt:number;teach:boolean};
