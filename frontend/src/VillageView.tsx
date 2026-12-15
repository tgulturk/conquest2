import { useEffect, type ReactNode } from 'react'
import { useSearchParams } from 'react-router'
import type { Village } from './api/client'
import BuildingScreen from './BuildingScreen'
import { duration, unitBuilding } from './format'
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
  // The construction list and the troops at home are drawers over the village; what is left here is what they do not show.
  const side = village.movements.length > 0 || village.training.length > 0

  return (
    <section className={side ? 'grid items-start gap-2 lg:grid-cols-[minmax(0,1fr)_19rem]' : 'grid gap-2'}>
      <div>
        <VillageScene village={village} elapsed={elapsed} reload={reload} onSelect={show} />
        <p className="text-xs text-muted">
          {tr.points}: {village.points} · {tr.loyalty}: {village.loyalty}
        </p>
      </div>

      {side && (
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

          {village.training.length > 0 && (
            <div className="sheet">
              <h3>{tr.troops}</h3>
              <ul>
                {village.training.map((order) => (
                  <Line key={`t${order.id}`} onClick={() => show(unitBuilding[Number(order.unitId)])} value={left(order.secondsLeft)}>
                    <span className="text-muted">
                      {order.remaining} {tr.unitNames[Number(order.unitId)]} · {tr.inTraining}
                    </span>
                  </Line>
                ))}
              </ul>
            </div>
          )}
        </aside>
      )}
    </section>
  )
}
