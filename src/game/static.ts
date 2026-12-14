import data from "./data/static-data.json";

/** Building ids as used by the original database (Buildings.bID). */
export const BUILDING = {
  MAIN: 1,
  TIMBER: 2,
  CLAY: 3,
  IRON: 4,
  FARM: 5,
  COMMAND: 6,
  WAREHOUSE: 7,
  BARRACKS: 8,
  STABLE: 9,
  SMITHY: 10,
  WALL: 11,
  MARKET: 12,
  PALACE: 13,
  WORKSHOP: 14,
  HIDDEN_STORE: 15,
} as const;

export type BuildingId = (typeof BUILDING)[keyof typeof BUILDING];

/** Resource ids (Resources.rID): wood, clay, iron. Production building bID - 1 maps to rID. */
export const RESOURCE = { WOOD: 1, CLAY: 2, IRON: 3 } as const;
export type ResourceId = (typeof RESOURCE)[keyof typeof RESOURCE];

export interface Requirement {
  bID: number;
  RequireID: number;
  RequireLevel: number;
}

export interface UnitRow {
  uID: number;
  uName: string;
  u1price: number;
  u2price: number;
  u3price: number;
  uPopulation: number;
  uAttack: number;
  uGDefense: number;
  uCDefense: number;
  uSpeed: number;
  uCarry: number;
  uTime: number;
  bId: number;
  unitType: number;
}

interface StaticData {
  Buildings: { bID: number; bName: string; StartingLevel: number }[];
  BuildingPrices: { bID: number; bLevel: number; rID: number; Price: number }[];
  BuildTime: { bID: number; bLevel: number; time: number }[];
  BuildingRequirement: Requirement[];
  BuildingPoints: { bID: number; bLevel: number; Point: number }[];
  Units: UnitRow[];
  UnitRequirement: { uID: number; bID: number; bLevel: number }[];
  ResourceIncrement: { bLevel: number; Increment: number }[];
  ResourceCapacity: { bLevel: number; Capacity: number }[];
  Population: { bLevel: number; Population: number }[];
  TimeReduce: { bID: number; bLevel: number; TimeReduce: number }[];
  WallDefense: { bLevel: number; wDefense: number }[];
  HiddenResources: { bLevel: number; hiddenResources: number }[];
  MarketMerchants: { bLevel: number; Merchants: number }[];
  Resources: { rID: number; rName: string }[];
}

const d = data as unknown as StaticData;

export const buildings = d.Buildings;
export const units = d.Units;
export const requirements = d.BuildingRequirement;
export const unitRequirements = d.UnitRequirement;

/** Cost of reaching `level` for a building, per resource id. Missing = not buildable. */
const priceIndex = new Map<string, number>();
const maxLevel = new Map<number, number>();
for (const p of d.BuildingPrices) {
  priceIndex.set(`${p.bID}:${p.bLevel}:${p.rID}`, p.Price);
  maxLevel.set(p.bID, Math.max(maxLevel.get(p.bID) ?? 0, p.bLevel));
}

const buildSecondsIndex = new Map<string, number>();
for (const t of d.BuildTime) buildSecondsIndex.set(`${t.bID}:${t.bLevel}`, t.time);

const timeReduceIndex = new Map<string, number>();
for (const t of d.TimeReduce) timeReduceIndex.set(`${t.bID}:${t.bLevel}`, t.TimeReduce);

const incrementIndex = new Map<number, number>();
for (const r of d.ResourceIncrement) incrementIndex.set(r.bLevel, r.Increment);

const capacityIndex = new Map<number, number>();
for (const c of d.ResourceCapacity) capacityIndex.set(c.bLevel, c.Capacity);

const populationIndex = new Map<number, number>();
for (const p of d.Population) populationIndex.set(p.bLevel, p.Population);

export function maxBuildingLevel(bID: number): number {
  return maxLevel.get(bID) ?? 0;
}

/** Price in resource `rID` for building `bID` to `targetLevel`, or undefined if none. */
export function priceFor(bID: number, targetLevel: number, rID: ResourceId): number | undefined {
  return priceIndex.get(`${bID}:${targetLevel}:${rID}`);
}

/** Base build seconds for reaching `targetLevel`, before main building reduction. */
export function baseBuildSeconds(bID: number, targetLevel: number): number | undefined {
  return buildSecondsIndex.get(`${bID}:${targetLevel}`);
}

/** Percent of build time left after the main building's reduction (TimeReduce is a percent). */
export function mainTimeReductionPercent(mainLevel: number): number {
  return timeReduceIndex.get(`${BUILDING.MAIN}:${mainLevel}`) ?? 100;
}

/** Hourly output of a wood/clay/iron mine at `level`. */
export function hourlyProduction(level: number): number {
  if (level <= 0) return 0;
  return (incrementIndex.get(level) ?? 0) * 360;
}

/** Storage capacity per resource, set by the warehouse level. */
export function storageCapacity(warehouseLevel: number): number {
  return capacityIndex.get(warehouseLevel) ?? 0;
}

/** Population capacity provided by the farm at `level`. */
export function populationCapacity(farmLevel: number): number {
  return populationIndex.get(farmLevel) ?? 0;
}

export function buildingName(bID: number): string {
  return buildings.find((b) => b.bID === bID)?.bName ?? `#${bID}`;
}
