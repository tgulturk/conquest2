import { useState } from 'react'
import { cancelResearch, cancelTraining, startResearch, train, type Village } from './api/client'
import Cost from './Cost'
import Empty from './Empty'
import { duration, resources, stockAt } from './format'
import { tr } from './i18n/tr'
import UnitStats from './UnitStats'
import { useAction } from './useAction'
import Notice from './Notice'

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
      {!village.founded && village.units.some((unit) => Number(unit.id) === 10 && Number(unit.home) > 0) && (
        <p className="note">{tr.settlerHere}</p>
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
          <button
            key={id}
            type="button"
            className={unit.research ? 'locked' : undefined}
            aria-pressed={id === selected}
            onClick={() => onSelect(id)}
          >
            {face(id)}
            <span>{tr.unitNames[id]}</span>
          </button>
        )
      })}
    </div>
  )
}

const SETTLER = 10

/** The settler's limits, one small card each so they read at a glance. */
function SettlerRules() {
  return (
    <section className="settler-rules" aria-label={tr.settlerRulesTitle}>
      <h4>{tr.settlerRulesTitle}</h4>
      <ul>
        {tr.settlerRules.map(([title, text], index) => (
          <li key={title}>
            <span className="rule-number">{index + 1}</span>
            <div>
              <b>{title}</b>
              <p>{text}</p>
            </div>
          </li>
        ))}
      </ul>
    </section>
  )
}

/**
 * The settler's own tab: one per village for life, so no picker and no count, just where it stands and one button.
 * Spent, it is one full panel saying so.
 */
export function Settler({ village, elapsed, reload }: Props) {
  const { error, busy, run, clear } = useAction(reload)
  const unit = village.units.find((u) => Number(u.id) === SETTLER)
  const order = village.training.find((o) => Number(o.unitId) === SETTLER)
  const walking = village.movements.some((march) => march.founding)
  const stock = (key: (typeof resources)[number][0]) => stockAt(village, key, elapsed)
  if (!unit) return null

  // The panel icon is 71 px; this one is cut larger so it stays sharp at this size.
  const picture = <img className="settler-face" src={`/assets/panel/unit-${SETTLER}-large.webp`} alt="" />

  if (village.founded) {
    return (
      <div className="settler-panel used">
        {picture}
        <b className="settler-title">{tr.settlerUsedTitle}</b>
        <p className="settler-lead">{tr.settlerUsedText}</p>
        <SettlerRules />
      </div>
    )
  }

  const left = order ? Math.max(0, Number(order.secondsLeft) - elapsed) : 0
  const state = unit.research ? (
    <em className="bad">{tr.researchFirst}</em>
  ) : unit.missing.length > 0 ? (
    <em>{needs(unit.missing)}</em>
  ) : Number(unit.home) > 0 ? (
    <div className="settler-state">
      <b>{tr.settlerReadyTitle}</b>
      <span>{tr.settlerState.home}</span>
    </div>
  ) : walking ? (
    <div className="settler-state">
      <b>{tr.settlerWalkingTitle}</b>
      <span>{tr.settlerState.walking}</span>
    </div>
  ) : order ? (
    <div className="settler-state">
      <b>{tr.settlerTrainingTitle}</b>
      <span>{tr.settlerState.training}</span>
      <div className="settler-wait">
        <time>{duration(left)}</time>
        <button type="button" disabled={busy} title={tr.cancelHint} onClick={() => run(() => cancelTraining(village.id, Number(order.id)))}>
          {tr.cancel}
        </button>
      </div>
    </div>
  ) : (
    <div className="settler-buy">
      <Cost cost={unit.cost} seconds={unit.trainSeconds} population={unit.population} stock={stock} />
      <button type="button" className="primary" disabled={busy} onClick={() => run(() => train(village.id, SETTLER, 1))}>
        {tr.settlerTrain}
      </button>
    </div>
  )

  return (
    <div className="settler-panel">
      {error && <Notice message={error} onClose={clear} />}
      {picture}
      <b className="settler-title">{tr.unitNames[SETTLER]}</b>
      <p className="settler-lead">{tr.settlerLead}</p>
      <ul className="settler-facts">
        <li>
          <span>{tr.unitStats.speed}</span>
          <b>{duration(Math.round(Number(unit.secondsPerField))) + tr.perField}</b>
        </li>
        <li>
          <span>{tr.population}</span>
          <b>{unit.population}</b>
        </li>
        <li>
          <span>{tr.settlerTrainTime}</span>
          <b>{duration(Number(unit.trainSeconds))}</b>
        </li>
      </ul>
      {state}
      <SettlerRules />
    </div>
  )
}

export function Training({ village, elapsed, reload, ids }: Props & { ids: number[] }) {
  const { error, busy, run, clear } = useAction(reload)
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
      {error && <Notice message={error} onClose={clear} />}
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
                  <button
                    type="button"
                    disabled={most(unit) === 0}
                    onClick={() => setCounts((old) => ({ ...old, [id]: String(most(unit)) }))}
                  >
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
  const { error, busy, run, clear } = useAction(reload)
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
      {error && <Notice message={error} onClose={clear} />}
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
                <progress
                  max={Number(research!.seconds)}
                  value={Math.max(0, Number(research!.seconds) - left)}
                  aria-label={tr.researching}
                />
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
