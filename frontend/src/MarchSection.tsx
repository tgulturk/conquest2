import { useState } from 'react'
import { attack, recall, type Village } from './api/client'
import { amounts, army, duration } from './format'
import { tr } from './i18n/tr'
import { useAction } from './useAction'

interface Props {
  village: Village
  elapsed: number
  reload: () => Promise<void>
}

const kinds: Record<string, string> = { Outgoing: tr.outgoing, Returning: tr.returning, Incoming: tr.incoming }

export default function MarchSection({ village, elapsed, reload }: Props) {
  const { error, busy, run } = useAction(reload)
  const [x, setX] = useState('')
  const [y, setY] = useState('')
  const [counts, setCounts] = useState<Record<number, string>>({})

  const available = village.units.filter((unit) => Number(unit.home) > 0)
  const chosen = village.units.map((unit) => Number(counts[Number(unit.id)] ?? 0))
  // The army walks with its slowest unit. For display only; the server computes the real time.
  const slowest = Math.max(0, ...village.units.map((unit, i) => (chosen[i] > 0 ? Number(unit.secondsPerField) : 0)))
  const distance = Math.hypot(Number(x) - Number(village.x), Number(y) - Number(village.y))

  return (
    <>
      <h3>{tr.movements}</h3>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {village.movements.length === 0 ? (
        <p>{tr.noMovements}</p>
      ) : (
        <ul className="rows">
          {village.movements.map((march) => (
            <li key={march.id}>
              <span>
                {kinds[march.kind]} · {march.villageName} ({march.x}|{march.y})
                <br />
                <time>{duration(Math.max(0, Number(march.secondsLeft) - elapsed))}</time>
                {march.units && <small> · {army(march.units)}</small>}
                {march.loot && (
                  <small>
                    {' '}
                    · {tr.loot}: {amounts(march.loot)}
                  </small>
                )}
              </span>
              {Number(march.recallSecondsLeft) > elapsed && (
                <button type="button" disabled={busy} onClick={() => run(() => recall(village.id, Number(march.id)))}>
                  {tr.recall}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}

      {available.length > 0 && (
        <>
          <h3>{tr.attack}</h3>
          <form
            onSubmit={(event) => {
              event.preventDefault()
              void run(async () => {
                await attack(village.id, { x: Number(x), y: Number(y), units: chosen })
                setCounts({})
              })
            }}
          >
            <div className="fields">
              <label>
                X
                <input type="number" min="0" max="49" required value={x} onChange={(e) => setX(e.target.value)} />
              </label>
              <label>
                Y
                <input type="number" min="0" max="49" required value={y} onChange={(e) => setY(e.target.value)} />
              </label>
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
            </div>
            {slowest > 0 && x !== '' && y !== '' && distance > 0 && (
              <p>
                {tr.travelTime}: {duration(Math.ceil(distance * slowest))}
              </p>
            )}
            <button type="submit" disabled={busy}>
              {tr.send}
            </button>
          </form>
        </>
      )}
    </>
  )
}
