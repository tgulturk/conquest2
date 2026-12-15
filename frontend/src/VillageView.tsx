import { useEffect, type ReactNode } from 'react'
import { useSearchParams } from 'react-router'
import type { Village } from './api/client'
import Asset from './Asset'
import { unitPictures } from './assets'
import BuildingScreen from './BuildingScreen'
import { duration, unitBuilding } from './format'
import { unitIcon } from './icons'
import { tr } from './i18n/tr'
import VillageScene from './VillageScene'

interface Props {
  village: Village
  /** The player's other villages. */
  others: Village[]
  elapsed: number
  reload: () => Promise<void>
}

const movementKinds: Record<string, string> = {
  Outgoing: tr.outgoing,
  Returning: tr.returning,
  Incoming: tr.incoming,
}

/** One line of a side panel. It is read only, and leads to the building that handles it. */
function Line({ onClick, value, alarm, children }: { onClick: () => void; value: ReactNode; alarm?: boolean; children: ReactNode }) {
  return (
    <li className="border-b border-line last:border-0">
      <button
        type="button"
        onClick={onClick}
        className="flex w-full items-center justify-between gap-2 rounded-none border-0 bg-transparent px-0 py-1.5 text-left font-normal"
      >
        <span className={`flex items-center gap-2 ${alarm ? 'text-bad' : ''}`}>{children}</span>
        <b className="text-gold">{value}</b>
      </button>
    </li>
  )
}

/** The village from above; a building opens its own screen. */
export default function VillageView({ village, others, elapsed, reload }: Props) {
  const [params, setParams] = useSearchParams()
  const open = village.buildings.find((building) => Number(building.id) === Number(params.get('bina')))
  const openId = open ? Number(open.id) : null

  const show = (id: number | null) =>
    setParams((old) => {
      if (id === null) old.delete('bina')
      else old.set('bina', String(id))
      return old
    })

  // In braces: scrollTo returns a promise in newer browsers, which an effect must not.
  useEffect(() => {
    window.scrollTo(0, 0)
  }, [openId])

  if (open) {
    return (
      <BuildingScreen
        key={openId}
        village={village}
        others={others}
        building={open}
        elapsed={elapsed}
        reload={reload}
        show={show}
      />
    )
  }

  const left = (seconds: number | string) => duration(Math.max(0, Number(seconds) - elapsed))
  const home = village.units.filter((unit) => Number(unit.home) > 0)

  return (
    <section className="grid items-start gap-2 lg:grid-cols-[minmax(0,1fr)_19rem]">
      <div>
        <VillageScene buildings={village.buildings} onSelect={show} />
        <p className="text-xs text-muted">
          {tr.points}: {village.points} · {tr.loyalty}: {village.loyalty}
        </p>
      </div>

      <aside className="grid gap-2">
        {village.movements.length > 0 && (
          <div className="sheet">
            <h3>{tr.movements}</h3>
            <ul>
              {village.movements.map((march) => (
                <Line key={march.id} onClick={() => show(6)} value={left(march.secondsLeft)} alarm={march.kind === 'Incoming'}>
                  {movementKinds[march.kind]} · {march.villageName}
                </Line>
              ))}
            </ul>
          </div>
        )}

        <div className="sheet">
          <h3>{tr.construction}</h3>
          {village.queue.length === 0 ? (
            <p className="text-muted">{tr.queueEmpty}</p>
          ) : (
            <ul>
              {village.queue.map((order, index) => {
                // Only the first order is being built; the time of a later one does not run yet.
                const ahead = index === 0 ? 0 : Number(village.queue[index - 1].secondsLeft)
                return (
                  <Line
                    key={order.id}
                    onClick={() => show(1)}
                    value={duration(Math.max(0, Number(order.secondsLeft) - Math.max(elapsed, ahead)))}
                  >
                    {tr.buildingNames[Number(order.buildingId)]} → {order.level}
                  </Line>
                )
              })}
            </ul>
          )}
        </div>

        <div className="sheet">
          <h3>{tr.troops}</h3>
          {home.length === 0 && <p className="text-muted">{tr.noUnitsHome}</p>}
          <ul>
            {home.map((unit) => (
              <Line key={unit.id} onClick={() => show(6)} value={unit.home}>
                <Asset picture={unitPictures[Number(unit.id)]} className="size-7">
                  {unitIcon}
                </Asset>
                {tr.unitNames[Number(unit.id)]}
              </Line>
            ))}
            {village.training.map((order) => (
              <Line key={`t${order.id}`} onClick={() => show(unitBuilding[Number(order.unitId)])} value={left(order.secondsLeft)}>
                <span className="text-muted">
                  {order.remaining} {tr.unitNames[Number(order.unitId)]} · {tr.inTraining}
                </span>
              </Line>
            ))}
          </ul>
        </div>
      </aside>
    </section>
  )
}
