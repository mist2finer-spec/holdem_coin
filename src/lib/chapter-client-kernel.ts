// Same combat engines as the server; no economy or network access in this bundle.
// ChapterCombatKernel.js.txt (2026-12-07 cleanup 4): the chapter run only, so lobby 시작 / 보스 / 마을 no longer load the mount engine,
// its 1-10 zone data and the zone-10 boss engine (they stay in TrainingCombatKernel.js.txt for the tutorial).
import {ertelOf} from './rpg-elemental-combat';
import {SOURCE_TRAVERSAL} from './rpg-traversal-profile';
import {ChapterRunEngine} from './chapter/chapter-run-engine';
import {installLocalKernel,type LocalGame} from './kernel-client-host';
// Chapter run (TECH_PLAN_KO.md 3-3, maintenance/chapter1-design-20261129): boot {mode:'chapter', seed, forkSeed?, startRegion?, traversalProfile?, kitTempo?,
// autoSkills?, ertel?}. startRegion: 'boss' | 'hub' (start the run in that region; any other value is a boot error). Pink Glass kit hero only;
// forkSeed defaults to seed. Any other mode is a boot error.
function chapterBoot(boot:any){
 if(boot.mode!=='chapter')throw Error('Unknown local chapter mode');
 const seed=Number.isInteger(boot.seed)?boot.seed:111,g=new ChapterRunEngine(seed,Number.isInteger(boot.forkSeed)?boot.forkSeed:seed);
 if(boot.traversalProfile===SOURCE_TRAVERSAL.id)g.traversal=SOURCE_TRAVERSAL;
 if(boot.kitTempo!==undefined)g.setKitTempo(boot.kitTempo);if(boot.autoSkills===true)g.autoSkills=true;
 g.setErtel(ertelOf(boot.ertel)!==undefined?boot.ertel:null);
 // Lobby "보스" / "마을": start in the chapter's boss region or hub (ChapterRunEngine.startAt). Any other value is a boot error.
 if(boot.startRegion!==undefined&&!g.startAt(boot.startRegion))throw Error('Unknown chapter start region');
 return g as unknown as LocalGame;
}
export const chapterKernel=installLocalKernel(chapterBoot);
