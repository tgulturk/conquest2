import {
  BUILDING,
  RESOURCE,
  type BuildingId,
  type ResourceId,
  baseBuildSeconds,
  hourlyProduction,
  mainTimeReductionPercent,
  maxBuildingLevel,
  priceFor,
  requirements,
  storageCapacity,
} from "./static";

export const MAX_QUEUE_LENGTH = 2;
export const START_RESOURCES = 800;

export type Stock = Record<ResourceId, number>;
export type Levels = Record<number, number>;

export interface QueueItem {
  bID: BuildingId;
  targetLevel: number;
  /** Epoch ms when this item started. */
  startsAt: number;
  /** Epoch ms when this item completes. */
  finishesAt: number;
}

/**
 * Pure snapshot of one village. Times are epoch milliseconds.
 * The engine never reads the clock itself: callers pass `now`, which keeps it deterministic.
 */
export interface VillageState {
  stock: Stock;
  levels: Levels;
  queue: QueueItem[];
  settledAt: number;
}

export type Result<T> = { ok: true; value: T } | { ok: false; error: string };

export function newVillage(now: number, startLevels: Levels): VillageState {
  return {
    stock: { [RESOURCE.WOOD]: START_RESOURCES, [RESOURCE.CLAY]: START_RESOURCES, [RESOURCE.IRON]: START_RESOURCES },
    levels: { ...startLevels },
    queue: [],
    settledAt: now,
  };
}

const RESOURCE_BUILDING: Record<ResourceId, BuildingId> = {
  [RESOURCE.WOOD]: BUILDING.TIMBER,
  [RESOURCE.CLAY]: BUILDING.CLAY,
  [RESOURCE.IRON]: BUILDING.IRON,
};

const RESOURCE_IDS: ResourceId[] = [RESOURCE.WOOD, RESOURCE.CLAY, RESOURCE.IRON];

/** Produce resources between `state.settledAt` and `t` with current levels. Does not touch the queue. */
function produceUntil(state: VillageState, t: number): VillageState {
  if (t <= state.settledAt) return state;
  const elapsedHours = (t - state.settledAt) / 3_600_000;
  const cap = storageCapacity(state.levels[BUILDING.WAREHOUSE] ?? 0);
  const stock = { ...state.stock };
  for (const rid of RESOURCE_IDS) {
    const rate = hourlyProduction(state.levels[RESOURCE_BUILDING[rid]] ?? 0);
    stock[rid] = Math.min(cap, stock[rid] + rate * elapsedHours);
  }
  return { ...state, stock, settledAt: t };
}

/**
 * Bring a village up to `now`: finish every queued construction that is due (in order,
 * producing resources up to each completion), then produce up to `now`.
 */
export function settle(state: VillageState, now: number): VillageState {
  let s = state;
  while (s.queue.length > 0 && s.queue[0].finishesAt <= now) {
    const done = s.queue[0];
    s = produceUntil(s, done.finishesAt);
    s = {
      ...s,
      levels: { ...s.levels, [done.bID]: done.targetLevel },
      queue: s.queue.slice(1),
    };
  }
  return produceUntil(s, now);
}

export interface BuildCheck {
  targetLevel: number;
  cost: Stock;
  seconds: number;
}

/** Validate and price the next level of `bID`, counting levels already queued. */
export function checkBuild(state: VillageState, bID: BuildingId): Result<BuildCheck> {
  if (state.queue.length >= MAX_QUEUE_LENGTH) {
    return { ok: false, error: "Construction queue is full." };
  }

  const queuedForThis = state.queue.filter((q) => q.bID === bID).length;
  const targetLevel = (state.levels[bID] ?? 0) + queuedForThis + 1;

  if (targetLevel > maxBuildingLevel(bID)) {
    return { ok: false, error: "This building is already at its maximum level." };
  }

  for (const req of requirements.filter((r) => r.bID === bID)) {
    const have = state.levels[req.RequireID] ?? 0;
    if (have < req.RequireLevel) {
      return { ok: false, error: `Requires building #${req.RequireID} at level ${req.RequireLevel}.` };
    }
  }

  const cost = { [RESOURCE.WOOD]: 0, [RESOURCE.CLAY]: 0, [RESOURCE.IRON]: 0 } as Stock;
  for (const rid of RESOURCE_IDS) {
    cost[rid] = priceFor(bID, targetLevel, rid) ?? 0;
  }

  const base = baseBuildSeconds(bID, targetLevel);
  if (base === undefined) {
    return { ok: false, error: "No build time defined for this level." };
  }
  const mainLevel = state.levels[BUILDING.MAIN] ?? 0;
  const seconds = Math.max(1, Math.round((base * mainTimeReductionPercent(mainLevel)) / 100));

  return { ok: true, value: { targetLevel, cost, seconds } };
}

/**
 * Queue the next level of a building. Expects `state` to be already settled to `now`.
 * Resources are paid up front; the item starts when the previous queue item finishes.
 */
export function enqueueBuild(state: VillageState, bID: BuildingId, now: number): Result<VillageState> {
  const check = checkBuild(state, bID);
  if (!check.ok) return check;
  const { targetLevel, cost, seconds } = check.value;

  for (const rid of RESOURCE_IDS) {
    if (state.stock[rid] < cost[rid]) {
      return { ok: false, error: "Not enough resources." };
    }
  }

  const last = state.queue[state.queue.length - 1];
  const startsAt = last ? last.finishesAt : now;
  const finishesAt = startsAt + seconds * 1000;

  const stock = { ...state.stock };
  for (const rid of RESOURCE_IDS) stock[rid] -= cost[rid];

  return {
    ok: true,
    value: {
      ...state,
      stock,
      queue: [...state.queue, { bID, targetLevel, startsAt, finishesAt }],
    },
  };
}

/** Hourly production and storage limit, for display. */
export function summary(state: VillageState) {
  const cap = storageCapacity(state.levels[BUILDING.WAREHOUSE] ?? 0);
  return {
    capacity: cap,
    production: RESOURCE_IDS.map((rid) => ({
      resource: rid,
      perHour: hourlyProduction(state.levels[RESOURCE_BUILDING[rid]] ?? 0),
    })),
  };
}
