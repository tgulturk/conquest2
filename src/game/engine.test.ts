import { test } from "node:test";
import assert from "node:assert/strict";
import { BUILDING, RESOURCE, hourlyProduction, storageCapacity } from "./static";
import { enqueueBuild, newVillage, settle, checkBuild, MAX_QUEUE_LENGTH, START_RESOURCES } from "./engine";

const HOUR = 3_600_000;
const START_LEVELS = {
  [BUILDING.MAIN]: 1,
  [BUILDING.TIMBER]: 1,
  [BUILDING.CLAY]: 1,
  [BUILDING.IRON]: 1,
  [BUILDING.FARM]: 1,
  [BUILDING.WAREHOUSE]: 1,
  [BUILDING.COMMAND]: 0,
  [BUILDING.BARRACKS]: 0,
  [BUILDING.STABLE]: 0,
  [BUILDING.SMITHY]: 0,
  [BUILDING.WALL]: 0,
  [BUILDING.MARKET]: 0,
  [BUILDING.PALACE]: 0,
  [BUILDING.WORKSHOP]: 0,
  [BUILDING.HIDDEN_STORE]: 0,
};

const now = 1_700_000_000_000;

function fresh() {
  return newVillage(now, START_LEVELS);
}

test("production adds hourly output per resource, capped by warehouse", () => {
  const s = settle(fresh(), now + HOUR);
  const expected = START_RESOURCES + hourlyProduction(1);
  assert.ok(Math.abs(s.stock[RESOURCE.WOOD] - expected) < 1e-6);
  assert.ok(Math.abs(s.stock[RESOURCE.CLAY] - expected) < 1e-6);
  assert.ok(Math.abs(s.stock[RESOURCE.IRON] - expected) < 1e-6);
});

test("stock never exceeds warehouse capacity", () => {
  const s = settle(fresh(), now + 1000 * HOUR);
  const cap = storageCapacity(1);
  for (const rid of [RESOURCE.WOOD, RESOURCE.CLAY, RESOURCE.IRON] as const) {
    assert.ok(s.stock[rid] <= cap + 1e-9, `resource ${rid} over cap`);
  }
});

test("enqueue pays the cost and schedules completion", () => {
  const base = fresh();
  const check = checkBuild(base, BUILDING.TIMBER);
  assert.ok(check.ok);
  const r = enqueueBuild(base, BUILDING.TIMBER, now);
  assert.ok(r.ok);
  assert.equal(r.value.queue.length, 1);
  assert.equal(r.value.queue[0].targetLevel, 2);
  assert.equal(r.value.queue[0].finishesAt - now, check.value.seconds * 1000);
  assert.equal(r.value.stock[RESOURCE.WOOD], START_RESOURCES - check.value.cost[RESOURCE.WOOD]);
});

test("completed construction raises the building level on settle", () => {
  const r = enqueueBuild(fresh(), BUILDING.TIMBER, now);
  assert.ok(r.ok);
  const finish = r.value.queue[0].finishesAt;
  const after = settle(r.value, finish + 1);
  assert.equal(after.levels[BUILDING.TIMBER], 2);
  assert.equal(after.queue.length, 0);
});

test("queue is limited and second item starts after the first finishes", () => {
  let s = fresh();
  const a = enqueueBuild(s, BUILDING.CLAY, now);
  assert.ok(a.ok);
  s = a.value;
  const b = enqueueBuild(s, BUILDING.IRON, now);
  assert.ok(b.ok);
  s = b.value;
  assert.equal(s.queue.length, MAX_QUEUE_LENGTH);
  assert.equal(s.queue[1].startsAt, s.queue[0].finishesAt);

  const c = enqueueBuild(s, BUILDING.TIMBER, now);
  assert.equal(c.ok, false);
});

test("building requirements are enforced", () => {
  // Barracks (8) needs main building level 3; village starts at main level 1.
  const r = checkBuild(fresh(), BUILDING.BARRACKS);
  assert.equal(r.ok, false);
});

test("insufficient resources are rejected", () => {
  const s = { ...fresh(), stock: { [RESOURCE.WOOD]: 0, [RESOURCE.CLAY]: 0, [RESOURCE.IRON]: 0 } };
  const r = enqueueBuild(s, BUILDING.TIMBER, now);
  assert.equal(r.ok, false);
});

test("main building shortens later construction", () => {
  const slow = checkBuild({ ...fresh(), levels: { ...START_LEVELS, [BUILDING.MAIN]: 1 } }, BUILDING.TIMBER);
  const fast = checkBuild({ ...fresh(), levels: { ...START_LEVELS, [BUILDING.MAIN]: 10 } }, BUILDING.TIMBER);
  assert.ok(slow.ok && fast.ok);
  assert.ok(fast.value.seconds < slow.value.seconds);
});
