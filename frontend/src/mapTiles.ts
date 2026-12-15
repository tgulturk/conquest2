import slotData from './mapSlots.json'

/** A place on the map where a village can stand: its grid cell and where it is drawn in the map picture. */
export interface Slot {
  id: number
  x: number
  y: number
  px: number
  py: number
}

export type Tier = 1 | 2 | 3 | 4

/** Cells along one side of the map. */
export const MAP_CELLS = slotData.size
/** Side of the map picture in pixels. */
export const MAP_PIXELS = slotData.image
export const slots: Slot[] = slotData.slots

/** Points at which a village grows into the next picture. */
export const TIER_POINTS = [300, 1000, 2500] as const

export const tierOf = (points: number): Tier => {
  const tier = TIER_POINTS.filter((limit) => points >= limit).length + 1
  return tier as Tier
}

const byCell = new Map(slots.map((slot) => [`${slot.x},${slot.y}`, slot]))

/** The slot of a grid cell, if the cell has one. */
export const slotAt = (x: number, y: number) => byCell.get(`${x},${y}`)

/** The slot nearest to a point of the map picture, if one lies within `reach` pixels. */
export function slotNear(px: number, py: number, reach: number) {
  let best: Slot | undefined
  let bestDistance = reach
  for (const slot of slots) {
    const distance = Math.hypot(slot.px - px, slot.py - py)
    if (distance <= bestDistance) {
      best = slot
      bestDistance = distance
    }
  }
  return best
}
