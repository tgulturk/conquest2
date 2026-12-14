import { useState } from 'react'
import { cancelTraining, train, type Village } from './api/client'
import { amounts, duration } from './format'
import { tr } from './i18n/tr'
import { useAction } from './useAction'

interface Props {
  village: Village
  elapsed: number
  reload: () => Promise<void>
}

export default function ArmySection({ village, elapsed, reload }: Props) {
  const { error, busy, run } = useAction(reload)
  const [counts, setCounts] = useState<Record<number, string>>({})

  return (
    <>
      <h3>{tr.army}</h3>
      <p>
        {tr.population}: {village.population}/{village.populationCapacity}
      </p>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <ul className="rows">
        {village.units.map((unit) => {
          const id = Number(unit.id)
          const name = tr.unitNames[id]
          return (
            <li key={id}>
              <span>
                {name} · {tr.home}: {unit.home}
                <br />
                <small>
                  {amounts(unit.cost)} · {tr.population} {unit.population} · {duration(Number(unit.trainSeconds))}
                  {unit.missing.length > 0 && (
                    <em>
                      {' '}
                      · {tr.requires}:{' '}
                      {unit.missing.map((r) => `${tr.buildingNames[Number(r.buildingId)]} ${r.level}`).join(', ')}
                    </em>
                  )}
                </small>
              </span>
              {unit.missing.length === 0 && (
                <form
                  className="inline"
                  onSubmit={(event) => {
                    event.preventDefault()
                    void run(async () => {
                      await train(village.id, id, Number(counts[id]))
                      setCounts((old) => ({ ...old, [id]: '' }))
                    })
                  }}
                >
                  <input
                    type="number"
                    min="1"
                    required
                    aria-label={`${name}: ${tr.count}`}
                    value={counts[id] ?? ''}
                    onChange={(event) => setCounts((old) => ({ ...old, [id]: event.target.value }))}
                  />
                  <button type="submit" aria-label={`${name}: ${tr.train}`} disabled={busy}>
                    {tr.train}
                  </button>
                </form>
              )}
            </li>
          )
        })}
      </ul>

      <h4>{tr.trainingQueue}</h4>
      {village.training.length === 0 ? (
        <p>{tr.trainingEmpty}</p>
      ) : (
        <ul className="rows">
          {village.training.map((order) => (
            <li key={order.id}>
              <span>
                {tr.unitNames[Number(order.unitId)]} · {order.remaining} {tr.remaining}
                <br />
                <time>{duration(Math.max(0, Number(order.secondsLeft) - elapsed))}</time>
              </span>
              <button
                type="button"
                title={tr.cancelHint}
                disabled={busy}
                onClick={() => run(() => cancelTraining(village.id, Number(order.id)))}
              >
                {tr.cancel}
              </button>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}
