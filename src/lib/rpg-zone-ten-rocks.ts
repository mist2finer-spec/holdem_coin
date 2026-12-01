// Zone-10 boss arena inner rocks (2026-11-30, maintenance/phone-feedback-20261130/BRIEF_STORM_BOSSROCKS_KO.md B, user: "put rocks
// inside and make the boss walk around them"). Four groups of two or three rocks 2.5-2.65 m from the arena centre, so the hero can
// hide from a rune beam (rpg-boss-beam beamCut) and the boss walks round them (rpg-obstacle-detour). Spacing: every rock ends within
// 3.3 m of the centre, so the 4 m boss leash ring stays free of the boss-grown rocks; groups are 1.79 m apart or more (the boss,
// grown 59 cm each side, passes); the middle 1.84 m is open, and the boss start / the west entry line clear the rocks by 1.26 / 1.09 m.
// The one source: the kernel adds them to the arena obstacles (arenaObstacles, UnityBossEngine) and Unity places one source rock per
// entry from the map obstacles (ZoneTenInnerRocks: `source` prefix, prefab index, yaw). Kernel cm (x, y = 5000 + Unity z x 100).
// radius = 0.42 x the shown diameter, as the boundary boulders (ZoneTenArenaAuthoring: radius = diameter x 42). baseElevation =
// the flat arena floor (-128) less the 14 cm the boundary boulders are sunk; height = the shown rock height (sunk part included).
export const ZONE_TEN_INNER_ROCK_PREFIX='Arena inner rock';
export const ZONE_TEN_INNER_ROCKS=Object.freeze({
 arena:'zone10-grass-arena-south-v2',
 rocks:Object.freeze([
  // NE group (42 deg, 2.6 m)
  {x:3795,y:4675,radius:64,height:150,prefab:0,yaw:20},
  {x:3734,y:4725,radius:40,height:95,prefab:1,yaw:75},
  // NW group (138 deg, 2.55 m)
  {x:3410,y:4671,radius:62,height:145,prefab:2,yaw:140},
  {x:3454,y:4734,radius:38,height:90,prefab:0,yaw:210},
  // SW group (224 deg, 2.65 m)
  {x:3409,y:4316,radius:58,height:135,prefab:1,yaw:260},
  {x:3468,y:4275,radius:44,height:110,prefab:2,yaw:320},
  {x:3382,y:4359,radius:30,height:80,prefab:0,yaw:35},
  // SE group (316 deg, 2.5 m)
  {x:3780,y:4326,radius:66,height:155,prefab:1,yaw:110},
  {x:3729,y:4265,radius:38,height:90,prefab:2,yaw:185},
 ].map(r=>Object.freeze(r))),
 baseElevation:-142,
});
// The arena obstacles the kernel uses: the authored boundary boulders, then the inner rocks (only for the arena revision they were
// placed in; another arena keeps its own obstacles).
export function arenaObstacles(arena:{revision?:string;obstacles:ReadonlyArray<any>}){
 if(arena.revision!==ZONE_TEN_INNER_ROCKS.arena)return arena.obstacles as any[];
 return [...arena.obstacles,...ZONE_TEN_INNER_ROCKS.rocks.map((r,i)=>({x:r.x,y:r.y,radius:r.radius,baseElevation:ZONE_TEN_INNER_ROCKS.baseElevation,height:r.height,
  source:`${ZONE_TEN_INNER_ROCK_PREFIX} ${i}`,prefab:r.prefab,yaw:r.yaw}))];
}
