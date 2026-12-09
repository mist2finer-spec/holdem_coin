// StoryCombatKernel.js.txt (maintenance/tutorial-yujin-20261209/TECH_PLAN_KO.md 1-1, 1-2; K3): the story fields. No economy or
// network access in this bundle. Boot {mode:'story', scene:'yujin-dream', seed?, flags?, kitTempo?}: scene must be one the kernel
// knows (story-data.ts STORY_SCENES); flags = the StoryLedger's earlier flags (namespaced keys only, carried in story.flags);
// kitTempo = the kit tempo stage. Any other mode or scene is a boot error. Snapshot protocol island-story-v1 (story.cue, cueDone hint).
import {DreamFieldEngine} from './story/dream-field-engine';
import {STORY_SCENES} from './story/story-data';
import {installLocalKernel,type LocalGame} from './kernel-client-host';
function storyBoot(boot:any){
 if(boot.mode!=='story')throw Error('Unknown local story mode');
 const scene=typeof boot.scene==='string'&&Object.prototype.hasOwnProperty.call(STORY_SCENES,boot.scene)?STORY_SCENES[boot.scene]:null;
 if(!scene)throw Error('Unknown story scene');
 const g=new DreamFieldEngine(scene(),Number.isInteger(boot.seed)?boot.seed:111,boot.flags);
 if(boot.kitTempo!==undefined&&!g.setKitTempo(boot.kitTempo))throw Error('Unknown kit tempo');
 return g as unknown as LocalGame;
}
export const storyKernel=installLocalKernel(storyBoot);
