// Hero life in the Unity trial and practice modes (2026-11-30, maintenance/phone-feedback-20261130/BRIEF_HP_BEAM_KO.md, user:
// "lower the trial hero HP": at 100,000 the HUD HP orb hardly moved). One table for every mode; the AUTO runs behind the values
// are in that folder (work-hp-beam/sim.ts).
export const HERO_VITALS=Object.freeze({
 // Chapter 1 A trial (ChapterRunEngine / RegionFieldEngine). Slime hits of 35: the AUTO run loses 280 (seed 111, lowest 44 %),
 // 210-350 over the fork seeds (lowest 58-30 %).
 chapterHP:500,
 // Practice zones 1-10 (MountSundayEngine) and the zone-10 boss it hands the hero to (UnityBossEngine playerHP). Zones 1-9 AUTO
 // lose about 2,700 (27 %); the boss hits below scale with this value (same share of HP as the 100,000 practice hero had).
 practiceHP:10000,
 // Health potion: this share of max HP (was 30,000 of 100,000 in the practice and chapter engines, .3 x max in the boss engine).
 potionHeal:.3,
});
// Health potion heal for a hero of maxHP.
export const potionHealAmount=(maxHP:number)=>Math.round(maxHP*HERO_VITALS.potionHeal);
