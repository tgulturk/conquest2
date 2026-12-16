import type { Village } from './api/client'
import { duration } from './format'
import { tr } from './i18n/tr'

/** Pictures cut from docs/art/unit_stats.jpeg by scripts/cut-unit-stat-icons.py. */
const icons = {
  attack: 'attack',
  infantryDefense: 'infantry-defense',
  cavalryDefense: 'cavalry-defense',
  carry: 'carry',
  speed: 'speed',
}

/** What a single unit is worth in battle and on the march. */
export default function UnitStats({ unit }: { unit: Village['units'][number] }) {
  const values = {
    attack: unit.attack,
    infantryDefense: unit.infantryDefense,
    cavalryDefense: unit.cavalryDefense,
    carry: unit.carry,
    speed: duration(Math.round(Number(unit.secondsPerField))) + tr.perField,
  }
  return (
    <span className="unit-stats">
      {(Object.keys(icons) as (keyof typeof icons)[]).map((key) => (
        <span key={key} title={tr.unitStats[key]}>
          <img src={`/assets/panel/stat-${icons[key]}.webp`} alt="" />
          <span className="label">{tr.unitStats[key]}</span>
          <b>{values[key]}</b>
        </span>
      ))}
    </span>
  )
}
