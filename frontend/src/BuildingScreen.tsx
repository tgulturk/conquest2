import { useState } from 'react'
import { build, cancelConstruction, type Village } from './api/client'
import Asset from './Asset'
import { buildingPictures } from './assets'
import AttackForm from './AttackForm'
import Cost from './Cost'
import { dateTime, duration, resources, stockAt, unitBuilding } from './format'
import { buildingIcons } from './icons'
import { tr } from './i18n/tr'
import Empty from './Empty'
import MarchSection from './MarchSection'
import MarketSection from './MarketSection'
import Simulator from './Simulator'
import StationedSection from './StationedSection'
import { Garrison, Research, Settler, Training } from './Units'
import { useAction } from './useAction'
import Notice from './Notice'

type Building = Village['buildings'][number]

interface Props {
  village: Village
  others: Village[]
  building: Building
  elapsed: number
  reload: () => Promise<void>
  show: (id: number | null) => void
}

/** The headquarters: the buildings, and the settler, one tab each. */
function Headquarters({ buildings, settler }: { buildings: React.ReactNode; settler: React.ReactNode }) {
  const [tab, setTab] = useState<'buildings' | 'settler'>('buildings')
  const tabs = [
    ['buildings', tr.buildings],
    ['settler', tr.unitNames[10]],
  ] as const
  return (
    <>
      <div className="subtabs">
        {tabs.map(([value, label]) => (
          <button key={value} type="button" aria-pressed={tab === value} onClick={() => setTab(value)}>
            {label}
          </button>
        ))}
      </div>
      {tab === 'buildings' ? buildings : settler}
    </>
  )
}

/** The rally point: what the village has and where, the two ways of sending it out, and the battle simulator, one tab each. */
function Command({
  village,
  others,
  elapsed,
  reload,
}: {
  village: Village
  others: Village[]
  elapsed: number
  reload: () => Promise<void>
}) {
  const [tab, setTab] = useState<'units' | 'attack' | 'support' | 'simulator'>('units')
  const tabs = [
    ['units', tr.statusTab],
    ['attack', tr.attack],
    ['support', tr.supportTab],
    ['simulator', tr.simulatorTab],
  ] as const
  // The settler goes from the map, not in an army.
  const home = village.units.some((unit) => Number(unit.home) > 0 && Number(unit.id) !== 10)
  return (
    <>
      <div className="subtabs">
        {tabs.map(([value, label]) => (
          <button key={value} type="button" aria-pressed={tab === value} onClick={() => setTab(value)}>
            {label}
          </button>
        ))}
      </div>
      {tab === 'units' && (
        <>
          <Garrison village={village} />
          <MarchSection village={village} elapsed={elapsed} reload={reload} />
          <StationedSection village={village} reload={reload} />
        </>
      )}
      {tab === 'attack' && (home ? <AttackForm key="attack" village={village} reload={reload} /> : <Empty text={tr.noUnitsHome} />)}
      {tab === 'simulator' && <Simulator village={village} />}
      {tab === 'support' && (
        <>
          <aside className="hint-card">
            <img src="/assets/panel/icon-troops.webp" alt="" />
            <p>{tr.supportHint}</p>
          </aside>
          {home ? <AttackForm key="support" village={village} others={others} reload={reload} stand /> : <Empty text={tr.noUnitsHome} />}
        </>
      )}
    </>
  )
}

/** Inside one building: its upgrade, and whatever only it can do. */
export default function BuildingScreen({ village, others, building, elapsed, reload, show }: Props) {
  const { error, busy, run, clear } = useAction(reload)
  const id = Number(building.id)
  const level = Number(building.level)
  const built = level > 0
  const units = { village, elapsed, reload }

  const stock = (key: (typeof resources)[number][0]) => stockAt(village, key, elapsed)

  /** When production will have paid for a level, or why it never will. */
  const affordable = (next: NonNullable<Building['next']>) =>
    next.affordableAt ? `${tr.affordableAt}: ${dateTime(next.affordableAt)}` : (tr.affordableNever[next.blocker ?? ''] ?? '')

  /** The price of the next level, what stands in the way of it, and the button. */
  const upgrade = (target: Building) => {
    const next = target.next
    if (!next) return <span className="note">{tr.topLevel}</span>
    const targetId = Number(target.id)
    // From the level on offer, not the built one: orders already in the queue count.
    const verb = Number(next.level) === 1 ? tr.construct : tr.upgrade
    const blocked =
      target.missing.length > 0
        ? `${tr.requires}: ${target.missing.map((r) => `${tr.buildingNames[Number(r.buildingId)]} ${r.level}`).join(', ')}`
        : village.queue.length >= Number(village.queueSize)
          ? tr.queueFull
          : resources.some(([key]) => stock(key) < Number(next.cost[key]))
            ? `${tr.notEnough} · ${affordable(next)}`
            : ''
    return (
      <span className="upgrade">
        <Cost cost={next.cost} seconds={next.seconds} stock={stock} />
        {blocked && <em>{blocked}</em>}
        <button
          type="button"
          className="primary"
          aria-label={`${tr.buildingNames[targetId]}: ${verb}`}
          disabled={busy || blocked !== ''}
          onClick={() => run(() => build(village.id, targetId))}
        >
          {verb} ({tr.levelBadge} {next.level})
        </button>
      </span>
    )
  }

  const effect = building.effect && (
    <dl className="stats building-stats">
      <div>
        <dt>{tr.effects[id]}</dt>
        <dd>{Math.round(Number(building.effect.current))}</dd>
      </div>
      {building.effect.next !== null && (
        <div>
          <dt>{tr.nextLevelTitle}</dt>
          <dd>{Math.round(Number(building.effect.next))}</dd>
        </div>
      )}
    </dl>
  )

  const room = () => {
    switch (id) {
      case 1:
        return (
          <Headquarters
            settler={<Settler {...units} />}
            buildings={
              <>
                {village.capital && <p className="note">{tr.capitalVillage}</p>}
                <h3>{tr.construction}</h3>
                {village.queue.length === 0 ? (
                  <Empty text={tr.queueEmpty} />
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
                          </span>
                          <time>{duration(Math.max(0, left))}</time>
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
                <ul className="rows buildings">
                  {village.buildings.map((other) => (
                    <li key={other.id}>
                      <Asset picture={buildingPictures[Number(other.id)]} className="thumb">
                        {buildingIcons[Number(other.id)]}
                      </Asset>
                      <span>
                        <button type="button" className="link" onClick={() => show(Number(other.id))}>
                          {tr.buildingNames[Number(other.id)]}
                        </button>{' '}
                        · {tr.level} {other.level}
                      </span>
                      {upgrade(other)}
                    </li>
                  ))}
                </ul>
              </>
            }
          />
        )
      case 6:
        return <Command {...units} others={others} />
      case 10:
        return <Research {...units} />
      case 12:
        return <MarketSection village={village} others={others} elapsed={elapsed} reload={reload} />
      case 2:
      case 3:
      case 4: {
        const key = resources[id - 2][0]
        const full = (Number(village.capacity) - stock(key)) / Number(village.perHour[key])
        return (
          <div className="report-line">
            <span>{tr.fullIn}</span>
            <time>{duration(Math.max(0, full * 3600))}</time>
          </div>
        )
      }
      case 5:
        return (
          <div className="report-line">
            <span>{tr.population}</span>
            <span>
              <b>{village.population}</b> / {village.populationCapacity}
            </span>
          </div>
        )
      default: {
        const trained = Object.keys(unitBuilding)
          .map(Number)
          .filter((unit) => unitBuilding[unit] === id)
        return trained.length > 0 ? <Training {...units} ids={trained} /> : null
      }
    }
  }

  return (
    <article className="building sheet">
      <header>
        <Asset picture={buildingPictures[id]} className="portrait">
          {buildingIcons[id]}
        </Asset>
        <div>
          <span className="level-badge">{built ? `${tr.level} ${level}` : tr.notBuilt}</span>
          <p>{tr.buildingAbout[id]}</p>
          {effect}
        </div>
      </header>
      {/* The headquarters lists every building below, itself included. */}
      {(id !== 1 || !built) && <div className="upgrade-card">{upgrade(building)}</div>}
      {error && <Notice message={error} onClose={clear} />}
      {built && room()}
    </article>
  )
}
