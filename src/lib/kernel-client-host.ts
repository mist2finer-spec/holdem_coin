// The Jint-facing host shared by the Unity kernel bundles (2026-12-07 cleanup 4 split the bundle in two):
// chapter-client-kernel.ts -> ChapterCombatKernel.js.txt (lobby 시작 / 보스 / 마을) and
// training-client-kernel.ts -> TrainingCombatKernel.js.txt (the tutorial stage on the mount engine, plus the mount/boss boots the tests use).
// Same globals, protocol and tick order as the single bundle had (profile, snapshot, advance).
import {linkedElementSupports} from './rpg-elemental-combat';
import type {UnityInput} from './rpg-unity-boss-engine';

export type LocalGame={
 skillSupportCounts:number[];skillIds:string[];skillEnabled:boolean[];
 map:any;paused:boolean;
 view():any;command(input:any):unknown;step(dt:number,input:UnityInput):unknown;
 acceptClientHints?(input:UnityInput):unknown;
};

export function installLocalKernel(boot:(boot:any)=>LocalGame){
 let game:LocalGame;
 let lastMap:any=null;
 let sequence=0;
 function profile(raw:string){const p=JSON.parse(raw);game.skillSupportCounts=Array.from({length:6},(_,i)=>linkedElementSupports(p.build?.skills?.[i]));game.skillIds=Array.from({length:6},(_,i)=>p.build?.skills?.[i]?.activeId??'');game.skillEnabled=Array.from({length:6},(_,i)=>!!p.build?.skills?.[i]?.enabled&&!!p.build.skills[i].activeId&&!p.build.skills[i].trigger);return '';}
 function snapshot(){const view:any=game.view();view.localCombat=true;view.training=true;view.sequence=++sequence;view.localProtocol='island-training-local-v1';if(game.map!==lastMap){lastMap=game.map;view.map=game.map;}return JSON.stringify(view);}
 function initialize(raw:string){game=boot(JSON.parse(raw));lastMap=null;sequence=0;profile(raw);return snapshot();}
 function advance(raw:string){const batch=JSON.parse(raw);const input:UnityInput=batch.input;const steps=Math.max(0,Math.min(5,batch.steps|0));game.acceptClientHints?.(input);
  game.paused=!!input.paused;
  // The ertel toggle (menu) is taken while paused too; every other command only when not paused (as before).
  for(const event of batch.commands??[])if(!input.paused||event?.ertel!==undefined)game.command({...input,...event});
  for(let i=0;i<steps;i++)game.step(.02,input);
  return batch.snapshot?snapshot():'';
 }
 const api={stageInitialize:initialize,stageAdvance:advance,stageProfile:profile,stageAcknowledge:profile};
 Object.assign(globalThis,api);
 // Also returned, so a Node test can hold one bundle's functions while another import owns the globals.
 return api;
}
