import { useState } from 'react'
import { attack, type Village } from './api/client'
import { duration } from './format'
import { tr } from './i18n/tr'
import TargetFields, { type Target } from './TargetFields'
import { useAction } from './useAction'

interface Props {
  village: Village
  /** Already chosen on the map; without it the form asks for coordinates. */
  target?: Target
  reload: () => Promise<void>
}

/** What catapults may aim at: everything but the main building, the workshop and the hidden store. */
const shootable = Object.keys(tr.buildingNames)
  .map(Number)
  .filter((id) => ![1, 14, 15].includes(id))

const catapult = 9

export default function AttackForm({ village, target, reload }: Props) {
  const { error, busy, run } = useAction(reload)
  const [x, setX] = useState('')
  const [y, setY] = useState('')
  const [counts, setCounts] = useState<Record<number, string>>({})
  const [aim, setAim] = useState(String(shootable[0]))
  const [sent, setSent] = useState(false)

  const to = target ?? { x: Number(x), y: Number(y) }
  const available = village.units.filter((unit) => Number(unit.home) > 0)
  const chosen = village.units.map((unit) => Number(counts[Number(unit.id)] ?? 0))
  // The army walks with its slowest unit. For display only; the server computes the real time.
  const slowest = Math.max(0, ...village.units.map((unit, i) => (chosen[i] > 0 ? Number(unit.secondsPerField) : 0)))
  const distance = Math.hypot(to.x - Number(village.x), to.y - Number(village.y))

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault()
        setSent(false)
        void run(async () => {
          await attack(village.id, {
            x: to.x,
            y: to.y,
            units: chosen,
            targetBuildingId: chosen[catapult - 1] > 0 ? Number(aim) : undefined,
          })
          setCounts({})
          setSent(true)
        })
      }}
    >
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <div className="fields">
        {!target && <TargetFields x={x} y={y} onX={setX} onY={setY} />}
        {available.map((unit) => {
          const id = Number(unit.id)
          return (
            <label key={id}>
              {tr.unitNames[id]} ({unit.home})
              <input
                type="number"
                min="0"
                max={Number(unit.home)}
                value={counts[id] ?? ''}
                onChange={(event) => setCounts((old) => ({ ...old, [id]: event.target.value }))}
              />
            </label>
          )
        })}
        {chosen[catapult - 1] > 0 && (
          <label>
            {tr.catapultTarget}
            <select value={aim} onChange={(event) => setAim(event.target.value)}>
              {shootable.map((id) => (
                <option key={id} value={id}>
                  {tr.buildingNames[id]}
                </option>
              ))}
            </select>
          </label>
        )}
      </div>
      {slowest > 0 && (target || (x !== '' && y !== '')) && distance > 0 && (
        <p>
          {tr.travelTime}: {duration(Math.ceil(distance * slowest))}
        </p>
      )}
      <button type="submit" disabled={busy}>
        {tr.send}
      </button>
      {sent && <p role="status">{tr.sentOff}</p>}
    </form>
  )
}
