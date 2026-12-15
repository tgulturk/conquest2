// Original drawings for this game. All icons are decoration: the name is always written beside them.
import type { ReactNode } from 'react'
import { dark, gold, House, Icon, metal, roof, stone, timber, wall } from './iconParts'

export const resourceIcons = {
  wood: (
    <Icon>
      <path d="M8 12h28v11H8zM12 26h28v11H12z" fill="#16a34a" />
      <circle cx="36" cy="17.5" r="5.5" fill={wall} />
      <circle cx="40" cy="31.5" r="5.5" fill={wall} />
    </Icon>
  ),
  clay: (
    <Icon>
      <path d="M5 30h18v11H5zM25 30h18v11H25zM15 18h18v11H15z" fill="#f43f5e" />
    </Icon>
  ),
  iron: (
    <Icon>
      <path d="M13 20h22l7 18H6z" fill={metal} />
      <path d="m13 20 4-7h14l4 7z" fill="#e8ecef" />
    </Icon>
  ),
  population: (
    <Icon>
      <circle cx="24" cy="15" r="9" fill={wall} />
      <path d="M8 43c0-22 32-22 32 0z" fill={roof} />
    </Icon>
  ),
  capacity: (
    <Icon>
      <path d="M8 16h32v25H8z" fill={timber} />
      <path d="M8 16c2-12 30-12 32 0z" fill="#475569" />
      <path d="M20 22h8v9h-8z" fill={gold} />
    </Icon>
  ),
}

/** Stands in for any unit's portrait. */
export const unitIcon = (
  <Icon>
    <path d="M10 8h28v16c0 10-8 15-14 18-6-3-14-8-14-18z" fill={metal} />
    <path d="M24 8v34M10 20h28" fill="none" stroke={gold} strokeWidth="3" />
  </Icon>
)

/** By building number, as in tr.buildingNames. */
export const buildingIcons: Record<number, ReactNode> = {
  // Headquarters
  1: (
    <Icon>
      <House />
      <path d="M24 8V2" />
      <path d="M24 2h11l-3 3 3 3H24z" fill={gold} />
    </Icon>
  ),
  // Woodcutter
  2: (
    <Icon>
      <path d="M8 34h24v8H8z" fill={timber} />
      <circle cx="32" cy="38" r="4" fill={wall} />
      <path d="m17 34 15-24 4 3-15 23z" fill={timber} />
      <path d="M28 8c6-5 14 1 14 9l-11-1z" fill={metal} />
    </Icon>
  ),
  // Clay pit
  3: (
    <Icon>
      <path d="M4 40c4-18 14-22 20-14 6-9 17-3 20 14z" fill="#f43f5e" />
      <path d="M14 34h8M27 31h9M20 38h12" fill="none" />
    </Icon>
  ),
  // Iron mine
  4: (
    <Icon>
      <path d="m3 42 14-26 7 8 9-14 12 32z" fill={stone} />
      <path d="M17 42V32c0-9 14-9 14 0v10z" fill={dark} />
      <path d="M17 32h14M17 32v10M31 32v10" fill="none" stroke={timber} strokeWidth="3" />
    </Icon>
  ),
  // Farm
  5: (
    <Icon>
      <path d="M12 44V14M24 44V8M36 44V14" fill="none" />
      <path d="M12 16c-6-2-6-9 0-13 6 4 6 11 0 13zM24 11C18 9 18 3 24 1c6 2 6 8 0 10zM36 16c-6-2-6-9 0-13 6 4 6 11 0 13z" fill={gold} />
      <path d="M5 36h38M5 43h38" fill="none" stroke={timber} strokeWidth="3" />
    </Icon>
  ),
  // Rally point
  6: (
    <Icon>
      <path d="M8 41h32l-4-7H12z" fill={stone} />
      <path d="M17 34V4" />
      <path d="M17 6h22l-6 7 6 7H17z" fill={roof} />
    </Icon>
  ),
  // Warehouse
  7: (
    <Icon>
      <House walls={timber} top="#334155" />
      <path d="M15 42V29h18v13zM15 29l18 13M33 29 15 42" fill={wall} />
    </Icon>
  ),
  // Barracks
  8: (
    <Icon>
      <path d="m10 8 28 28-4 4L6 12V8zM38 8 10 36l4 4 28-28V8z" fill={metal} />
      <path d="m7 34 9 9M41 34l-9 9" fill="none" stroke={gold} strokeWidth="4" />
    </Icon>
  ),
  // Stable
  9: (
    <Icon>
      <path d="M14 8c-12 12-9 34 2 34l3-8c-6-2-7-14 0-20zM34 8c12 12 9 34-2 34l-3-8c6-2 7-14 0-20z" fill={metal} />
      <path d="M11 20h2M10 28h2M35 20h2M36 28h2" fill="none" strokeWidth="3" />
    </Icon>
  ),
  // Smithy
  10: (
    <Icon>
      <path d="M8 18h32c0 6-6 9-12 9v7h8v8H12v-8h8v-7c-6 0-12-3-12-9z" fill="#6f747a" />
      <path d="M22 4h16v8H22z" fill={metal} />
      <path d="M22 8H8" fill="none" stroke={timber} strokeWidth="4" />
    </Icon>
  ),
  // Wall
  11: (
    <Icon>
      <path d="M5 42V14h7v6h5v-6h6v6h5v-6h6v6h2v-6h7v28z" fill={stone} />
      <path d="M5 28h38M5 35h38M16 28v7M32 28v7M24 20v8M24 35v7" fill="none" />
    </Icon>
  ),
  // Market
  12: (
    <Icon>
      <path d="M9 18v24M39 18v24" />
      <path d="M5 18 10 7h28l5 11c-3 6-10 6-12.700 0-2.700 6-9.900 6-12.600 0C15 24 8 24 5 18z" fill={roof} />
      <path d="M7 32h34v10H7z" fill={timber} />
      <circle cx="17" cy="29" r="3.500" fill={gold} />
      <circle cx="26" cy="29" r="3.500" fill={gold} />
    </Icon>
  ),
  // Palace
  13: (
    <Icon>
      <path d="M6 18h10v24H6zM32 18h10v24H32zM16 26h16v16H16z" fill={wall} />
      <path d="M4 19 11 6l7 13zM30 19l7-13 7 13z" fill="#3f5a8a" />
      <path d="M16 26v-9l4 4 4-7 4 7 4-4v9z" fill={gold} />
      <path d="M21 42v-6c0-4 6-4 6 0v6z" fill={dark} />
    </Icon>
  ),
  // Workshop
  14: (
    <Icon>
      <path d="M6 42h36v-18L24 12 6 24z" fill={wall} />
      <circle cx="24" cy="31" r="7" fill={metal} />
      <circle cx="24" cy="31" r="2.500" fill={dark} />
      <path d="M24 21v3M24 38v3M14 31h3M31 31h3" strokeWidth="3" />
    </Icon>
  ),
  // Hidden stash
  15: (
    <Icon>
      <path d="M17 14h14l-3 6c10 5 15 22 2 22H18C5 42 10 25 20 20z" fill="#64748b" />
      <path d="M19 20h10" fill="none" strokeWidth="3" />
      <circle cx="24" cy="31" r="5" fill={gold} />
    </Icon>
  ),
}
