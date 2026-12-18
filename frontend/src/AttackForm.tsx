import { useState } from 'react'
import { attack, support, type Village } from './api/client'
import { tr } from './i18n/tr'
import TargetFields, { type Target } from './TargetFields'
import { useAction } from './useAction'
import Notice from './Notice'
import TripInfo from './TripInfo'

interface Props {
  village: Village
  /** Already chosen on the map; without it the form asks for coordinates. */
  target?: Target
  /** The player's other villages, offered as places to send support to. */
  others?: Village[]
  reload: () => Promise<void>
  submitLabel?: string
  /** Troops go to stand in the village and defend it, not to fight it: no catapult aim and no missionary. */
  stand?: boolean
}

/** What catapults may aim at: everything but the main building, the workshop and the hidden store. */
const shootable = Object.keys(tr.buildingNames)
  .map(Number)
  .filter((id) => ![1, 14, 15].includes(id))

const catapult = 9
const missionary = 7
/** Goes only to an empty clearing, from the map. */
const settler = 10

export default function AttackForm({ village, target, others = [], reload, submitLabel = tr.send, stand = false }: Props) {
  const { error, busy, run, clear } = useAction(reload)
  const [x, setX] = useState('')
  const [y, setY] = useState('')
  const [counts, setCounts] = useState<Record<number, string>>({})
  const [aim, setAim] = useState(String(shootable[0]))
  const [sent, setSent] = useState(false)

  const to = target ?? { x: Number(x), y: Number(y) }
  const available = village.units.filter(
    (unit) => Number(unit.home) > 0 && Number(unit.id) !== settler && !(stand && Number(unit.id) === missionary),
  )
  const chosen = village.units.map((unit) => Number(counts[Number(unit.id)] ?? 0))
  // The army walks with its slowest unit. For display only; the server computes the real time.
  const slowest = Math.max(0, ...village.units.map((unit, i) => (chosen[i] > 0 ? Number(unit.secondsPerField) : 0)))
  const distance = Math.hypot(to.x - Number(village.x), to.y - Number(village.y))

  return (
    <form
      className="market"
      onSubmit={(event) => {
        event.preventDefault()
        setSent(false)
        void run(async () => {
          if (stand) {
            await support(village.id, { x: to.x, y: to.y, units: chosen })
          } else {
            await attack(village.id, {
              x: to.x,
              y: to.y,
              units: chosen,
              targetBuildingId: chosen[catapult - 1] > 0 ? Number(aim) : undefined,
            })
          }
          setCounts({})
          setSent(true)
        })
      }}
    >
      {error && (
        <Notice message={error} onClose={clear} />
      )}
      {!target && (
        <fieldset className="market-card">
          <legend>{tr.sendWhere}</legend>
          <div className="market-where">
            {stand && others.length > 0 && (
              <select
                aria-label={tr.ownVillages}
                // Follows the coordinates, so typing others by hand clears the choice.
                value={others.find((other) => x === String(other.x) && y === String(other.y))?.id ?? ''}
                onChange={(event) => {
                  const other = others.find((v) => v.id === event.target.value)
                  setX(other ? String(other.x) : '')
                  setY(other ? String(other.y) : '')
                }}
              >
                <option value="">{tr.ownVillages}</option>
                {others.map((other) => (
                  <option key={other.id} value={other.id}>
                    {other.name} ({other.x}|{other.y})
                  </option>
                ))}
              </select>
            )}
            <TargetFields x={x} y={y} onX={setX} onY={setY} />
          </div>
        </fieldset>
      )}
      <fieldset className="market-card">
        <legend>{tr.troops}</legend>
        <div className="fields">
        {available.map((unit) => {
          const id = Number(unit.id)
          return (
            <div key={id} className="amount-row">
              <label htmlFor={`${stand ? 'support' : 'attack'}-unit-${id}`}>
                <img className="amount-icon" src={`/assets/panel/unit-${id}.webp`} alt="" />
                <span>
                  {tr.unitNames[id]} ({unit.home})
                </span>
              </label>
              <span className="unit-count">
                <input
                  id={`${stand ? 'support' : 'attack'}-unit-${id}`}
                  type="number"
                  min="0"
                  max={Number(unit.home)}
                  value={counts[id] ?? ''}
                  onChange={(event) => setCounts((old) => ({ ...old, [id]: event.target.value }))}
                />
                <button type="button" onClick={() => setCounts((old) => ({ ...old, [id]: String(unit.home) }))}>
                  {tr.max}
                </button>
              </span>
            </div>
          )
        })}
        {!stand && chosen[catapult - 1] > 0 && (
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
      </fieldset>
      {slowest > 0 && (target || (x !== '' && y !== '')) && distance > 0 && (
        <TripInfo seconds={Math.ceil(distance * slowest)} />
      )}
      <button type="submit" disabled={busy}>
        {submitLabel}
      </button>
      {sent && <Notice tone="good" message={tr.sentOff} onClose={() => setSent(false)} seconds={5} />}
    </form>
  )
}
