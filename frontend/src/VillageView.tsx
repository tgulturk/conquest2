import { useState } from 'react'
import { build, cancelConstruction, type Village } from './api/client'
import { errorText } from './errorText'
import { tr } from './i18n/tr'

const resources = [
  ['wood', tr.wood],
  ['clay', tr.clay],
  ['iron', tr.iron],
] as const

function duration(seconds: number): string {
  const total = Math.ceil(seconds)
  const part = (value: number) => String(value).padStart(2, '0')
  return `${part(Math.floor(total / 3600))}:${part(Math.floor(total / 60) % 60)}:${part(total % 60)}`
}

interface Props {
  village: Village
  elapsed: number
  reload: () => Promise<void>
}

export default function VillageView({ village, elapsed, reload }: Props) {
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const capacity = Number(village.capacity)

  // The same arithmetic as the server, for display only. The server decides what can be spent.
  const stock = (key: (typeof resources)[number][0]) => {
    const amount = Number(village.resources[key])
    const produced = amount + (Number(village.perHour[key]) * elapsed) / 3600
    return Math.floor(Math.max(amount, Math.min(capacity, produced)))
  }

  async function run(action: () => Promise<void>) {
    setBusy(true)
    setError('')
    try {
      await action()
    } catch (caught) {
      setError(errorText(caught))
    }
    await reload()
    setBusy(false)
  }

  const queueFull = village.queue.length >= Number(village.queueSize)

  return (
    <section>
      <h2>{village.name}</h2>
      <p>
        {tr.coordinates}: {village.x}|{village.y} · {tr.points}: {village.points} · {tr.loyalty}: {village.loyalty}
      </p>
      <dl className="resources">
        {resources.map(([key, label]) => (
          <div key={key}>
            <dt>{label}</dt>
            <dd>{stock(key)}</dd>
            <small>
              {Math.round(Number(village.perHour[key]))}
              {tr.perHour}
            </small>
          </div>
        ))}
        <div>
          <dt>{tr.capacity}</dt>
          <dd>{capacity}</dd>
        </div>
      </dl>

      <h3>{tr.construction}</h3>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {village.queue.length === 0 ? (
        <p>{tr.queueEmpty}</p>
      ) : (
        <ul className="rows">
          {village.queue.map((order, index) => {
            // Only the first order is being built; the rest wait, so their own time does not run yet.
            const ahead = index === 0 ? 0 : Number(village.queue[index - 1].secondsLeft)
            const left = Number(order.secondsLeft) - Math.max(elapsed, ahead)
            return (
              <li key={order.id}>
                <span>
                  {tr.buildingNames[Number(order.buildingId)]} · {tr.level} {order.level}
                  <br />
                  <time>{duration(Math.max(0, left))}</time>
                </span>
                <button
                  type="button"
                  title={tr.cancelHint}
                  disabled={busy || !order.cancellable}
                  onClick={() => run(() => cancelConstruction(village.id, Number(order.id)))}
                >
                  {tr.cancel}
                </button>
              </li>
            )
          })}
        </ul>
      )}

      <h3>{tr.buildings}</h3>
      <ul className="rows">
        {village.buildings.map((building) => {
          const next = building.next
          const short = next !== null && resources.some(([key]) => stock(key) < Number(next.cost[key]))
          const blocked =
            building.missing.length > 0
              ? `${tr.requires}: ${building.missing
                  .map((r) => `${tr.buildingNames[Number(r.buildingId)]} ${r.level}`)
                  .join(', ')}`
              : queueFull
                ? tr.queueFull
                : short
                  ? tr.notEnough
                  : ''
          return (
            <li key={building.id}>
              <span>
                {tr.buildingNames[Number(building.id)]} · {tr.level} {building.level}
                <br />
                <small>
                  {next ? (
                    <>
                      {resources.map(([key, label]) => `${label} ${next.cost[key]}`).join(' · ')} ·{' '}
                      {duration(Number(next.seconds))}
                      {blocked && <em> · {blocked}</em>}
                    </>
                  ) : (
                    tr.topLevel
                  )}
                </small>
              </span>
              {next && (
                <button
                  type="button"
                  aria-label={`${tr.buildingNames[Number(building.id)]}: ${tr.build}`}
                  disabled={busy || blocked !== ''}
                  onClick={() => run(() => build(village.id, Number(building.id)))}
                >
                  {tr.build}
                </button>
              )}
            </li>
          )
        })}
      </ul>
    </section>
  )
}
