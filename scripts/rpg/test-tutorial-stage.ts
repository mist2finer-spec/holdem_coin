// Tutorial stage boot (maintenance/haeeon-tutorial-map-20261124): flat walk-only zone, no mobs, attack/skill/potion refused.
import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
import {MountSundayEngine} from '../../src/lib/rpg-mount-sunday-engine';
import {TutorialStage, tutorialSpecOf} from '../../src/lib/rpg-tutorial-stage';

const source = readFileSync('unity/IslandGame/Assets/Island/Resources/TrainingCombatKernel.js.txt', 'utf8');
const SPEC = {id: 'school', startX: 0.8, endX: 59.2, halfWidth: 0.9};

function kernel(boot: Record<string, unknown>) {
  const c: any = vm.createContext({});
  vm.runInContext(source, c);
  const initial = JSON.parse(c.stageInitialize(JSON.stringify(boot)));
  return {
    initial,
    // stageAdvance takes at most 5 steps (20 ms each) per call; commands go with the first call only.
    step(steps: number, input: any, commands: any[] = []) {
      let snapshot = JSON.parse(c.stageAdvance(JSON.stringify({steps: Math.min(5, steps), input, commands, snapshot: true})));
      for (let done = 5; done < steps; done += 5) {
        snapshot = JSON.parse(c.stageAdvance(JSON.stringify({steps: Math.min(5, steps - done), input, commands: [], snapshot: true})));
      }
      return snapshot;
    },
  };
}

test('spec parsing rejects missing or too-short stages', () => {
  assert.equal(tutorialSpecOf(undefined), undefined);
  assert.equal(tutorialSpecOf({id: 'school', startX: 0, endX: 1}), undefined);
  assert.deepEqual(tutorialSpecOf({id: 'school', startX: 0.8, endX: 59.2}), {id: 'school', startX: 0.8, endX: 59.2, halfWidth: 0.9});
});

test('bundle boots the tutorial stage: flat map, start point, no mobs, attack and skills refused, move/jump/evade work', () => {
  const k = kernel({mode: 'mount', seed: 111, traversalProfile: 'source-run-v2', autoSkills: true, tutorial: SPEC});
  const map = k.initial.map;
  assert.equal(map.tutorialStage, 'school');
  assert.equal(map.mountSunday, true);
  assert.equal(map.environment, 'tutorial-school-v1');
  assert.equal(k.initial.hero.x, 80);
  assert.equal(k.initial.hero.elevation, 0);
  assert.equal(k.initial.walkBounds.minX, 80);
  assert.equal(k.initial.walkBounds.maxX, 5920);

  const idle = {x: 0, y: 0, auto: true};
  let s = k.step(50, idle, [{attack: true}, {skill: 0}, {potion: 'health'}]);
  assert.equal(s.mobs.length, 0);
  assert.equal(s.hero.motion, null);
  assert.equal(s.auto, false);
  assert.equal(s.hero.x, 80);

  s = k.step(250, {x: 1, y: 0, auto: false});
  assert(s.hero.x > 300, 'walks right: ' + s.hero.x);
  assert.equal(s.hero.elevation, 0);
  assert.equal(s.hero.y, 5000);

  s = k.step(1, {x: 0, y: 0, auto: false}, [{jump: true}]);
  assert.equal(s.hero.motion?.kind, 'jump');
  let peak = 0;
  for (let i = 0; i < 60; i++) {
    s = k.step(5, {x: 0, y: 0, auto: false});
    peak = Math.max(peak, s.hero.airHeight ?? 0, (s.hero.motion?.jump?.worldY ?? 0) - s.hero.elevation);
  }
  assert(peak > 20, 'jump rises: ' + peak);
  assert.equal(s.hero.elevation, 0);

  s = k.step(1, {x: 0, y: 0, auto: false}, [{dodge: true, x: 1}]);
  assert.equal(s.hero.motion?.kind, 'dodge');

  for (let i = 0; i < 40; i++) {
    s = k.step(50, {x: 1, y: 0, auto: false});
  }
  assert.equal(s.hero.x, 5920);
  assert.equal(s.room, 0);
  assert.equal(s.status, 'playing');
  assert.equal(s.mobs.length, 0);
  assert.equal(s.spawned, 0);
});

test('engine without the tutorial boot is unchanged (spawns mobs in zone 1)', () => {
  const g = new MountSundayEngine(111);
  assert.equal(g.tutorial, null);
  g.acceptClientHints({readyZone: 0});
  for (let i = 0; i < 200; i++) {
    g.step(0.02, {x: 0, y: 0, auto: false});
  }
  assert(g.mobs.length > 0);
});

test('TutorialStage filter keeps only move/jump/slide/evade fields', () => {
  const stage = new TutorialStage(SPEC);
  const out = stage.filter({x: 1, y: 0, auto: true, attack: true, skill: 2, potion: 'mana', jump: true});
  assert.deepEqual(out, {x: 1, y: 0, auto: false, jump: true});
  assert.equal(stage.refuses({x: 0, y: 0, auto: false, attack: true}), true);
  assert.equal(stage.refuses({x: 0, y: 0, auto: false, dodge: true}), false);
});

test('kit hero (pink-iai) in the tutorial: attack press refused, run/jump/evade use the kit rules', () => {
  const k = kernel({mode: 'mount', seed: 111, traversalProfile: 'source-run-v2', heroKit: 'pink-iai', autoSkills: true, tutorial: SPEC});
  assert.equal(k.initial.heroKit, 'pink-iai');
  let s = k.step(25, {x: 0, y: 0, auto: false}, [{attack: true}]);
  assert.equal(s.hero.motion, null);
  s = k.step(5, {x: 0, y: 0, auto: false, attack: true});
  assert.equal(s.hero.motion, null);
  s = k.step(250, {x: 1, y: 0, auto: false});
  assert(s.hero.x > 300, 'kit walks right: ' + s.hero.x);
  s = k.step(1, {x: 0, y: 0, auto: false}, [{dodge: true, x: 1}]);
  assert.equal(s.hero.motion?.kind, 'dodge');
  s = k.step(100, {x: 0, y: 0, auto: false});
  s = k.step(1, {x: 0, y: 0, auto: false}, [{jump: true}]);
  assert.equal(s.hero.motion?.kind, 'jump');
  s = k.step(100, {x: 0, y: 0, auto: false});
  assert.equal(s.hero.elevation, 0);
  assert.equal(s.mobs.length, 0);
});
