import { build, cancelConstruction, type Village } from './api/client'
import ArmySection from './ArmySection'
import { duration, resources, stockAt } from './format'
import { tr } from './i18n/tr'
import MarchSection from './MarchSection'
import MarketSection from './MarketSection'
import { useAction } from './useAction'

interface Props {
  village: Village
  /** The player's other villages. */
  others: Village[]
  elapsed: number
  reload: () => Promise<void>
}

export default function VillageView({ village, others, elapsed, reload }: Props) {
  const { error, busy, run } = useAction(reload)
  const capacity = Number(village.capacity)

  const stock = (key: (typeof resources)[number][0]) => stockAt(village, key, elapsed)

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

      <MarchSection village={village} elapsed={elapsed} reload={reload} />
      <ArmySection village={village} elapsed={elapsed} reload={reload} />
      <MarketSection village={village} others={others} elapsed={elapsed} reload={reload} />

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
                {building.effect && (
                  <>
                    {' '}
                    · {tr.effects[Number(building.id)]} {Math.round(Number(building.effect.current))}
                    {building.effect.next !== null && ` → ${Math.round(Number(building.effect.next))}`}
                  </>
                )}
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
