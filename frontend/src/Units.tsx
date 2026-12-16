import { useState } from 'react'
import { cancelResearch, cancelTraining, startResearch, train, type Village } from './api/client'
import Cost from './Cost'
import { duration, resources, stockAt } from './format'
import { tr } from './i18n/tr'
import { useAction } from './useAction'

interface Props {
  village: Village
  elapsed: number
  reload: () => Promise<void>
}

const needs = (missing: Village['units'][number]['missing']) =>
  `${tr.requires}: ${missing.map((r) => `${tr.buildingNames[Number(r.buildingId)]} ${r.level}`).join(', ')}`

/** Pictures cut from docs/art/yanpaneller.jpeg by scripts/cut-panel-icons.py. */
const face = (id: number) => <img className="face" src={`/assets/panel/unit-${id}.webp`} alt="" />

export function Garrison({ village }: { village: Village }) {
  const home = village.units.filter((unit) => Number(unit.home) > 0)
  return (
    <>
      <h3>{tr.garrison}</h3>
      {home.length === 0 ? (
        <p>{tr.noUnitsHome}</p>
      ) : (
        <ul className="garrison">
          {home.map((unit) => (
            <li key={unit.id}>
              {face(Number(unit.id))}
              <b>{unit.home}</b> {tr.unitNames[Number(unit.id)]}
            </li>
          ))}
        </ul>
      )}
    </>
  )
}

export function Training({ village, elapsed, reload, ids }: Props & { ids: number[] }) {
  const { error, busy, run } = useAction(reload)
  const [counts, setCounts] = useState<Record<number, string>>({})
  const orders = village.training.filter((order) => ids.includes(Number(order.unitId)))
  const stock = (key: (typeof resources)[number][0]) => stockAt(village, key, elapsed)
  // As many as the warehouse pays for and the farm feeds. For filling the field only; the server decides.
  const most = (unit: Village['units'][number]) =>
    Math.max(
      0,
      Math.min(
        ...resources.map(([key]) => (Number(unit.cost[key]) > 0 ? Math.floor(stock(key) / Number(unit.cost[key])) : Infinity)),
        Number(unit.population) > 0
          ? Math.floor((Number(village.populationCapacity) - Number(village.population)) / Number(unit.population))
          : Infinity,
      ),
    )

  return (
    <>
      <h3>{tr.trainTitle}</h3>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <ul className="rows">
        {village.units
          .filter((unit) => ids.includes(Number(unit.id)))
          .map((unit) => {
            const id = Number(unit.id)
            const name = tr.unitNames[id]
            return (
              <li key={id} className={unit.research ? 'locked' : undefined}>
                {face(id)}
                <span>
                  <b>{name}</b> · {tr.home}: {unit.home}
                  <br />
                  <Cost cost={unit.cost} seconds={unit.trainSeconds} population={unit.population} stock={stock} />
                </span>
                {unit.research ? (
                  <em className="bad">{tr.researchFirst}</em>
                ) : unit.missing.length > 0 ? (
                  <em>{needs(unit.missing)}</em>
                ) : (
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
                    <span className="train-count">
                      <input
                        type="number"
                        min="1"
                        required
                        placeholder="0"
                        aria-label={`${name}: ${tr.count}`}
                        value={counts[id] ?? ''}
                        onChange={(event) => setCounts((old) => ({ ...old, [id]: event.target.value }))}
                      />
                      <button
                        type="button"
                        disabled={most(unit) === 0}
                        onClick={() => setCounts((old) => ({ ...old, [id]: String(most(unit)) }))}
                      >
                        {tr.max}
                      </button>
                    </span>
                    <button type="submit" aria-label={`${name}: ${tr.train}`} disabled={busy}>
                      {tr.train}
                    </button>
                  </form>
                )}
              </li>
            )
          })}
      </ul>

      <h3>{tr.trainingQueue}</h3>
      {orders.length === 0 ? (
        <p>{tr.trainingEmpty}</p>
      ) : (
        <ul className="rows">
          {orders.map((order) => (
            <li key={order.id}>
              <span>
                {tr.unitNames[Number(order.unitId)]} · {order.remaining} {tr.remaining}
              </span>
              <time>{duration(Math.max(0, Number(order.secondsLeft) - elapsed))}</time>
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

export function Research({ village, elapsed, reload }: Props) {
  const { error, busy, run } = useAction(reload)
  const open = village.units.filter((unit) => unit.research)

  return (
    <>
      <h3>{tr.research}</h3>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {open.length === 0 ? (
        <p>{tr.allResearched}</p>
      ) : (
        <ul className="rows">
          {open.map((unit) => {
            const id = Number(unit.id)
            const name = tr.unitNames[id]
            const research = unit.research!
            const order = village.research && Number(village.research.unitId) === id ? village.research : null
            return (
              <li key={id}>
                {face(id)}
                <span>
                  <b>{name}</b>
                  <br />
                  {order ? (
                    <>
                      {tr.researching}: <time>{duration(Math.max(0, Number(order.secondsLeft) - elapsed))}</time>
                    </>
                  ) : (
                    <Cost cost={research.cost} seconds={research.seconds} stock={(key) => stockAt(village, key, elapsed)} />
                  )}
                </span>
                {order ? (
                  <button
                    type="button"
                    title={tr.cancelHint}
                    aria-label={`${name}: ${tr.cancel}`}
                    disabled={busy}
                    onClick={() => run(() => cancelResearch(village.id, Number(order.id)))}
                  >
                    {tr.cancel}
                  </button>
                ) : research.missing.length > 0 ? (
                  <em>{needs(research.missing)}</em>
                ) : (
                  <button
                    type="button"
                    className="primary"
                    aria-label={`${name}: ${tr.research}`}
                    disabled={busy || village.research !== null}
                    onClick={() => run(() => startResearch(village.id, id))}
                  >
                    {tr.research}
                  </button>
                )}
              </li>
            )
          })}
        </ul>
      )}
    </>
  )
}
