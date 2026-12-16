import { useState } from 'react'
import { cancelResearch, cancelTraining, startResearch, train, type Village } from './api/client'
import Cost from './Cost'
import Empty from './Empty'
import { duration, resources, stockAt } from './format'
import { tr } from './i18n/tr'
import UnitStats from './UnitStats'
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
        <Empty text={tr.noUnitsHome} />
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

/** The units of a building as a row of portraits; the one chosen is shown in full below. */
function Picker({ units, selected, onSelect }: { units: Village['units']; selected: number; onSelect: (id: number) => void }) {
  return (
    <div className="unit-picker">
      {units.map((unit) => {
        const id = Number(unit.id)
        return (
          <button key={id} type="button" className={unit.research ? 'locked' : undefined} aria-pressed={id === selected} onClick={() => onSelect(id)}>
            {face(id)}
            <span>{tr.unitNames[id]}</span>
          </button>
        )
      })}
    </div>
  )
}

export function Training({ village, elapsed, reload, ids }: Props & { ids: number[] }) {
  const { error, busy, run } = useAction(reload)
  const [counts, setCounts] = useState<Record<number, string>>({})
  const orders = village.training.filter((order) => ids.includes(Number(order.unitId)))
  const [selected, setSelected] = useState(0)
  const units = village.units.filter((unit) => ids.includes(Number(unit.id)))
  const unit = units.find((u) => Number(u.id) === selected) ?? units[0]
  const id = Number(unit?.id)
  const name = tr.unitNames[id]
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
      {unit && (
        <>
          <Picker units={units} selected={id} onSelect={setSelected} />
          <div className="unit-detail">
            <div className="unit-title">
              <b>{name}</b>
              <small>
                {tr.home}: {unit.home}
              </small>
            </div>
            <UnitStats unit={unit} />
            <Cost cost={unit.cost} seconds={unit.trainSeconds} population={unit.population} stock={stock} />
            {unit.research ? (
              <em className="bad">{tr.researchFirst}</em>
            ) : unit.missing.length > 0 ? (
              <em>{needs(unit.missing)}</em>
            ) : (
              <form
                className="unit-action"
                onSubmit={(event) => {
                  event.preventDefault()
                  void run(async () => {
                    await train(village.id, id, Number(counts[id]))
                    setCounts((old) => ({ ...old, [id]: '' }))
                  })
                }}
              >
                <span className="unit-count">
                  <input
                    type="number"
                    min="1"
                    required
                    placeholder="0"
                    aria-label={`${name}: ${tr.count}`}
                    value={counts[id] ?? ''}
                    onChange={(event) => setCounts((old) => ({ ...old, [id]: event.target.value }))}
                  />
                  <button type="button" disabled={most(unit) === 0} onClick={() => setCounts((old) => ({ ...old, [id]: String(most(unit)) }))}>
                    {tr.max}
                  </button>
                </span>
                <button type="submit" className="primary" aria-label={`${name}: ${tr.train}`} disabled={busy}>
                  {tr.train}
                </button>
              </form>
            )}
          </div>
        </>
      )}

      <h3>{tr.trainingQueue}</h3>
      {orders.length === 0 ? (
        <Empty text={tr.trainingEmpty} />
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
  const [selected, setSelected] = useState(0)
  const unit = open.find((u) => Number(u.id) === selected) ?? open[0]
  const id = Number(unit?.id)
  const name = tr.unitNames[id]
  const research = unit?.research
  const order = village.research && Number(village.research.unitId) === id ? village.research : null
  const left = order ? Math.max(0, Number(order.secondsLeft) - elapsed) : 0

  return (
    <>
      <h3>{tr.research}</h3>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {open.length === 0 ? (
        <Empty icon="troops" text={tr.allResearched} />
      ) : (
        <>
          <Picker units={open.map((u) => ({ ...u, research: u.research && null }))} selected={id} onSelect={setSelected} />
          <div className="unit-detail">
            <div className="unit-title">
              <b>{name}</b>
            </div>
            <UnitStats unit={unit} />
            {order ? (
              <div className="research-progress">
                <div>
                  <span>{tr.researching}</span>
                  <time>{duration(left)}</time>
                </div>
                <progress max={Number(research!.seconds)} value={Math.max(0, Number(research!.seconds) - left)} aria-label={tr.researching} />
              </div>
            ) : (
              <Cost cost={research!.cost} seconds={research!.seconds} stock={(key) => stockAt(village, key, elapsed)} />
            )}
            {order ? (
              <button
                type="button"
                className="research-cancel"
                title={tr.cancelHint}
                aria-label={`${name}: ${tr.cancel}`}
                disabled={busy}
                onClick={() => run(() => cancelResearch(village.id, Number(order.id)))}
              >
                {tr.cancel}
              </button>
            ) : research!.missing.length > 0 ? (
              <em>{needs(research!.missing)}</em>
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
          </div>
        </>
      )}
    </>
  )
}
