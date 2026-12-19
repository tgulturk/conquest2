import { useEffect, useState } from 'react'
import type { Village } from './api/client'
import { resources } from './format'
import { tr } from './i18n/tr'

type Key = (typeof resources)[number][0]

interface Props {
  village: Village
}

/** Pictures cut from docs/art/bilgilendirme.jpeg by scripts/cut-hud-icons.py. */
const icon = (name: string) => `/assets/hud/icon-${name}.webp`

const number = (value: number) => value.toLocaleString('tr-TR')

/** Fullness decides the colour of the amount: calm, nearly full, full. */
const fill = (share: number) => (share >= 1 ? 'full' : share >= 0.8 ? 'near' : 'calm')

/**
 * What the village holds, counted up on the screen's own clock from the amounts the server last sent.
 * The fraction is kept, the whole number is shown, and nothing goes past the store.
 */
function useStock(village: Village) {
  const read = (): Record<Key, number> => ({ wood: 0, clay: 0, iron: 0, ...Object.fromEntries(resources.map(([key]) => [key, Number(village.resources[key])])) })
  const [amounts, setAmounts] = useState(read)

  useEffect(() => {
    const capacity = Number(village.capacity)
    const start = performance.now()
    const base = Object.fromEntries(resources.map(([key]) => [key, Number(village.resources[key])])) as Record<Key, number>
    let frame = 0
    const tick = (now: number) => {
      const hours = (now - start) / 3_600_000
      setAmounts((old) => {
        const next = { ...old }
        let changed = false
        for (const [key] of resources) {
          // The server may already hold more than the store: never lower what it sent.
          const grown = Math.floor(Math.max(base[key], Math.min(capacity, base[key] + Number(village.perHour[key]) * hours)))
          if (grown !== old[key]) {
            next[key] = grown
            changed = true
          }
        }
        return changed ? next : old
      })
      frame = requestAnimationFrame(tick)
    }
    frame = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(frame)
  }, [village])

  return amounts
}

/** A resource: what is in store, what it gains an hour and how much of the room it takes. */
function Cell({ kind, label, value, perHour, capacity, bonus }: { kind: Key; label: string; value: number; perHour: number; capacity: number; bonus: number }) {
  const share = capacity > 0 ? Math.min(1, value / capacity) : 0
  return (
    <li
      className="hud-cell"
      title={`${label}: ${number(value)} / ${number(capacity)}` + (bonus > 0 ? `\n${tr.obelisk.hudTitle.replace('{percent}', String(bonus))}` : '')}
    >
      <img className="hud-icon" src={icon(kind)} alt="" />
      <span className="hud-text">
        <b className={`hud-value res ${fill(share)}`}>{number(value)}</b>
        <span className={bonus > 0 ? 'hud-note hud-boosted' : 'hud-note'}>
          +{number(Math.round(perHour))}
          {tr.perHour}
        </span>
      </span>
    </li>
  )
}

/** The bar over the top of the village: wood, clay, iron, room in the store and the people. */
export default function ResourceHud({ village }: Props) {
  const amounts = useStock(village)
  const capacity = Number(village.capacity)
  const people = Number(village.population)
  const room = Number(village.populationCapacity)
  const crowded = room > 0 && people / room > 0.9
  return (
    <ul className="hud">
      {resources.map(([key, label]) => (
        <Cell key={key} kind={key} label={label} value={amounts[key]} perHour={Number(village.perHour[key])} capacity={capacity} bonus={Number(village.productionBonus)} />
      ))}
      <li className="hud-cell" title={tr.depot}>
        <img className="hud-icon" src={icon('storage')} alt="" />
        <span className="hud-text">
          <b className="hud-value res">{number(capacity)}</b>
          <span className="hud-note hud-plain">{tr.capacityShort}</span>
        </span>
      </li>
      <li className="hud-cell" title={tr.population}>
        <img className="hud-icon" src={icon('population')} alt="" />
        <span className="hud-text">
          <b className={crowded ? 'hud-value hud-crowded' : 'hud-value'}>
            {number(people)} / {number(room)}
          </b>
        </span>
      </li>
    </ul>
  )
}
