// Same combat engines as the server; no economy or network access in this bundle.
// TrainingCombatKernel.js.txt: the tutorial stage (boot {mode:'mount', tutorial}) on the mount engine, and the plain mount / boss boots
// the engine and EditMode tests use. The 1-10 zone practice that started those boots in the game left with the MountZone scenes
// (2026-12-07 cleanup 4); the chapter run has its own bundle (chapter-client-kernel.ts -> ChapterCombatKernel.js.txt).
import {ertelOf} from './rpg-elemental-combat';
import {MountSundayEngine} from './rpg-mount-sunday-engine';
import {UnityBossEngine} from './rpg-unity-boss-engine';
import {SOURCE_TRAVERSAL} from './rpg-traversal-profile';
import {heroKitFor} from './rpg-hero-kit-iai';
import {TutorialStage,tutorialSpecOf} from './rpg-tutorial-stage';
import {installLocalKernel,type LocalGame} from './kernel-client-host';
function trainingBoot(boot:any){
 if(boot.mode!=='mount'&&boot.mode!=='boss')throw Error('Unknown local training mode');
 const game=boot.mode==='mount'?new MountSundayEngine(boot.seed??111,undefined,boot.referencePreview===true?boot.previewZone??0:0):new UnityBossEngine(boot.seed??111);if(boot.traversalProfile===SOURCE_TRAVERSAL.id)game.traversal=SOURCE_TRAVERSAL;if(game instanceof MountSundayEngine)game.heroKit=heroKitFor(boot.heroKit);if(game instanceof MountSundayEngine&&boot.kitTempo!==undefined)game.setKitTempo(boot.kitTempo);if(boot.bossHero==='legacy'&&game instanceof MountSundayEngine)game.bossHeroLegacy=true;if(game instanceof UnityBossEngine&&boot.bossHero!=='legacy'){game.heroKit=heroKitFor(boot.heroKit);if(boot.kitTempo!==undefined)game.setKitTempo(boot.kitTempo);}if(game instanceof MountSundayEngine)game.syncBoss();if(typeof boot.bossStartHP==='number'){if(game instanceof MountSundayEngine)game.setBossStartHP(boot.bossStartHP);else game.setStartHP(boot.bossStartHP);}if(boot.autoSkills===true)game.autoSkills=true;if(boot.forks?.enabled===true&&game instanceof MountSundayEngine)game.enableForks(boot.forks.seed);if(boot.referencePreview===true&&boot.previewArena===true&&game instanceof UnityBossEngine)game.enterArena();
 const tutorial=tutorialSpecOf(boot.tutorial);if(tutorial&&game instanceof MountSundayEngine)game.enterTutorial(new TutorialStage(tutorial));
 // Ertel (maintenance/ertel-electric-20261123): boot `ertel` ('electric' | null) wins; else the practice boot (referencePreview) equips 'electric'.
 game.setErtel(ertelOf(boot.ertel)!==undefined?boot.ertel:boot.referencePreview===true?'electric':null);
 return game as unknown as LocalGame;
}
export const trainingKernel=installLocalKernel(trainingBoot);
