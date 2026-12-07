// The plain's movement and slime rules (speed, slime chase speed, radii, spawn pacing). Shared by the mount engine
// (rpg-mount-sunday-engine.ts, which re-exports it) and the chapter field (chapter/region-field-engine.ts).
// Kept in its own module (2026-12-07 cleanup 4) so the chapter kernel bundle does not pull in the mount engine, its zone data
// and the zone-10 boss engine.
export const MOUNT_RULES=Object.freeze({speed:600,slimeSpeed:115,slimeRadius:12.5,heroRadius:20,totalPerZone:30,activeCap:12,spawnInterval:3.4,packSize:6,slimeHP:90,damage:60});
