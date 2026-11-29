// Tutorial stage (maintenance/haeeon-tutorial-map-20261124): a flat, walk-only stage for story and tutorial scenes.
// Boot key `tutorial: {id, startX, endX, halfWidth?}` in metres of the Unity scene (walk line z = 0, floor y = 0).
// The stage has no mobs and takes no attack, skill or potion input; move, jump and evade run the engine's own rules.
// Without the boot key the engine is unchanged.
import type {UnityInput} from './rpg-unity-boss-engine';
import type {ElementObstacle} from './rpg-elemental-combat';

export type TutorialSpec = {
  id: string;
  startX: number;
  endX: number;
  halfWidth: number;
};

export type TutorialZone = {
  id: string;
  name: string;
  mode: 'side';
  minX: number;
  maxX: number;
  halfWidth: number;
  path: Array<{x: number; y: number; z: number}>;
  terrain: {originX: number; originZ: number; step: number; width: number; height: number; heights: number[]; valid: number[]};
  obstacles: ElementObstacle[];
};

const NAMES: Record<string, string> = {school: '방과 후의 해온고'};

// Walk margin the engine keeps from the zone edges (bounds() trims 35 cm on each side).
const EDGE_CM = 35;

export function tutorialSpecOf(raw: unknown): TutorialSpec | undefined {
  if (!raw || typeof raw !== 'object') {
    return undefined;
  }
  const value = raw as Record<string, unknown>;
  const id = typeof value.id === 'string' ? value.id : '';
  const startX = Number(value.startX);
  const endX = Number(value.endX);
  const halfWidth = value.halfWidth === undefined ? 0.9 : Number(value.halfWidth);
  if (!id || !Number.isFinite(startX) || !Number.isFinite(endX) || endX - startX < 2) {
    return undefined;
  }
  if (!Number.isFinite(halfWidth) || halfWidth <= 0.2) {
    return undefined;
  }
  return {id, startX, endX, halfWidth};
}

export class TutorialStage {
  readonly zone: TutorialZone;

  constructor(readonly spec: TutorialSpec) {
    const minX = spec.startX * 100 - EDGE_CM;
    const maxX = spec.endX * 100 + EDGE_CM;
    const span = Math.max(1, spec.endX - spec.startX + 2);
    this.zone = {
      id: spec.id,
      name: NAMES[spec.id] ?? spec.id,
      mode: 'side',
      minX,
      maxX,
      halfWidth: spec.halfWidth,
      path: [
        {x: minX / 100, y: 0, z: 0},
        {x: maxX / 100, y: 0, z: 0},
      ],
      terrain: {
        originX: spec.startX - 1,
        originZ: -spec.halfWidth - 1,
        step: span,
        width: 2,
        height: 2,
        heights: [0, 0, 0, 0],
        valid: [1, 1, 1, 1],
      },
      obstacles: [],
    };
  }

  // The map Unity receives. `tutorialStage` tells the client not to stream the mount zone scenes.
  map(laneY: number) {
    const z = this.zone;
    return {
      zone: 0,
      tutorialStage: z.id,
      mountSunday: true,
      unityBossMode: true,
      environment: 'tutorial-' + z.id + '-v1',
      laneY,
      terrain: z.terrain,
      path: z.path,
      halfWidth: z.halfWidth,
      obstacles: z.obstacles,
      rooms: [{id: 0, x1: z.minX / 48, x2: z.maxX / 48 - 1, elevation: 0, kind: 'tutorial', branch: 'main'}],
      gates: [],
      tiles: [],
      width: 0,
      height: 0,
    };
  }

  // The hero starts on the start point (the kit's PlayerStart).
  startX() {
    return this.spec.startX * 100;
  }

  // Only movement, jump, slide and evade pass. Attack, skill and potion fields are dropped.
  filter(input: UnityInput): UnityInput {
    const result: UnityInput = {x: input.x, y: input.y, auto: false};
    if (input.paused !== undefined) {
      result.paused = input.paused;
    }
    if (input.jump) {
      result.jump = input.jump;
    }
    if (input.slide) {
      result.slide = input.slide;
    }
    if (input.dodge) {
      result.dodge = input.dodge;
    }
    const branch = (input as {branch?: unknown}).branch;
    if (branch !== undefined) {
      (result as {branch?: unknown}).branch = branch;
    }
    return result;
  }

  // True when the command carries anything the tutorial refuses.
  refuses(input: UnityInput) {
    return !!input.attack || input.skill !== undefined || input.potion !== undefined;
  }
}
