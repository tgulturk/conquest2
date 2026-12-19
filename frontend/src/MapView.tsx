import { useEffect, useRef, useState, type CSSProperties, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router'
import ObeliskPopup from './ObeliskPopup'
import { foundVillage, getMap, type MapState, type MapVillage, type Village } from './api/client'
import AttackForm from './AttackForm'
import Empty from './Empty'
import { errorText } from './errorText'
import { duration } from './format'
import { tr } from './i18n/tr'
import { createMapScene, RELATION_COLORS, type MapScene, type Relation } from './mapScene'
import Popup from './Popup'
import Notice from './Notice'
import TradeForm from './TradeForm'
import { useAction } from './useAction'

/** Goes only to an empty clearing, never in an attack. */
const SETTLER = 10

const INTRO_KEY = 'conquest.obeliskIntro'

const icon = { fill: 'none', stroke: 'currentColor', strokeWidth: 2, strokeLinecap: 'round', strokeLinejoin: 'round' } as const

const LEGEND: [Relation, string][] = [
  ['active', tr.mapKeyActive],
  ['own', tr.mapKeyOwn],
  ['clan', tr.mapKeyClan],
  ['ally', tr.mapKeyAlly],
  ['enemy', tr.mapKeyEnemy],
  ['bandit', tr.mapKeyBandit],
]

interface Props {
  villages: Village[]
  loadedAt: number | undefined
  reload: () => Promise<void>
  onBack: () => void
}

export default function MapView({ villages, loadedAt, reload, onBack }: Props) {
  const host = useRef<HTMLDivElement>(null)
  const [scene, setScene] = useState<MapScene>()
  const [map, setMap] = useState<MapState>()
  const [error, setError] = useState('')
  const [currentId, setCurrentId] = useState(villages[0]?.id)
  // A village picked on a player's profile.
  const [params] = useSearchParams()
  const [linked] = useState(() =>
    params.has('x') && params.has('y') ? { x: Number(params.get('x')), y: Number(params.get('y')) } : null,
  )
  const [tile, setTile] = useState<{ x: number; y: number } | null>(linked)
  const centred = useRef(false)
  const [legendOpen, setLegendOpen] = useState(false)
  const [tip, setTip] = useState<{ village: MapVillage; x: number; y: number } | null>(null)
  // The first time the map opens, the obelisk is announced; whoever has read it once is not shown it again.
  const [intro, setIntro] = useState(() => {
    try {
      return localStorage.getItem(INTRO_KEY) === null
    } catch {
      return false
    }
  })
  const closeIntro = () => {
    setIntro(false)
    try {
      localStorage.setItem(INTRO_KEY, '1')
    } catch {
      // Without storage it shows again next time, which is harmless.
    }
  }

  const current = villages.find((village) => village.id === currentId) ?? villages[0]
  const selected = map?.villages.find((village) => Number(village.x) === tile?.x && Number(village.y) === tile?.y)
  // An empty clearing has something to offer only to a village that holds its settler.
  const settlerHome = Number(current?.units.find((unit) => Number(unit.id) === SETTLER)?.home ?? 0) > 0
  const obelisk = map?.villages.find((village) => village.obelisk)
  const clearing = tile && map && !selected && settlerHome && !current?.founded ? tile : null

  useEffect(() => {
    let cancelled = false
    let made: MapScene | undefined
    createMapScene(host.current!, setTile, (village, x, y) => setTip(village && { village, x, y })).then(
      (result) => {
        // Unmounted while PixiJS was still starting.
        if (cancelled) return result.destroy()
        made = result
        setScene(result)
      },
      (caught: unknown) => setError(errorText(caught)),
    )
    return () => {
      cancelled = true
      made?.destroy()
      centred.current = false
      setScene(undefined)
    }
  }, [])

  // Fetched again together with the villages, which change whenever something happens to them.
  useEffect(() => {
    let cancelled = false
    getMap().then(
      (result) => {
        if (cancelled) return
        setMap(result)
        setError('')
      },
      (caught: unknown) => !cancelled && setError(errorText(caught)),
    )
    return () => {
      cancelled = true
    }
  }, [loadedAt])

  useEffect(() => {
    if (!scene || !map || !current) return
    scene.show(map.villages, Number(map.size))
    if (!centred.current) {
      scene.centreOn(linked?.x ?? Number(current.x), linked?.y ?? Number(current.y))
      centred.current = true
    }
  }, [scene, map, current, linked])

  useEffect(() => {
    scene?.setActive(current?.id)
  }, [scene, current?.id, map])

  useEffect(() => {
    scene?.select(selected ? tile : null)
  }, [scene, tile, selected])

  useEffect(() => {
    // With a popup open, Escape closes the popup, not the map.
    const onKey = (event: KeyboardEvent) => event.key === 'Escape' && !selected && onBack()
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onBack, selected])

  return (
    <section className="map-screen" aria-label={tr.map}>
      <div ref={host} className="map" />
      {error && (
        <div className="map-error">
          <Notice message={error} onClose={() => setError('')} />
        </div>
      )}
      {tip && !selected && <VillageTip {...tip} />}
      {intro && map && obelisk && (
        <Popup title={tr.obelisk.introTitle} narrow onClose={closeIntro}>
          <div className="obelisk-hero" role="img" aria-label={tr.obelisk.title} />
          <div className="obelisk-intro">
            {tr.obelisk.introText.map((paragraph) => (
              <p key={paragraph}>{paragraph}</p>
            ))}
            <div className="obelisk-intro-actions">
              <button
                type="button"
                onClick={() => {
                  closeIntro()
                  scene?.centreOn(Number(obelisk.x), Number(obelisk.y))
                }}
              >
                {tr.obelisk.introGo}
              </button>
              <button type="button" className="primary" onClick={closeIntro}>
                {tr.obelisk.introClose}
              </button>
            </div>
          </div>
        </Popup>
      )}
      {selected && current ? (
        selected.obelisk ? (
          <ObeliskPopup
            key={`${current.id}:${selected.id}`}
            village={selected}
            current={current}
            reload={reload}
            onClose={() => setTile(null)}
          />
        ) : (
          <Selected
            key={`${current.id}:${selected.id}`}
            village={selected}
            current={current}
            reload={reload}
            onClose={() => setTile(null)}
          />
        )
      ) : null}
      {clearing && current ? (
        <Clearing key={`${current.id}:${clearing.x}:${clearing.y}`} current={current} tile={clearing} reload={reload} onClose={() => setTile(null)} />
      ) : null}
      <div className="map-tools">
        {villages.length > 1 && (
          <label className="map-pick">
            {tr.fromVillage}
            <select value={current?.id} onChange={(event) => setCurrentId(event.target.value)}>
              {villages.map((village) => (
                <option key={village.id} value={village.id}>
                  {village.name}
                </option>
              ))}
            </select>
          </label>
        )}
        <button type="button" className="map-square" aria-label={tr.zoomIn} onClick={() => scene?.zoomBy(1.5)}>
          +
        </button>
        <button type="button" className="map-square" aria-label={tr.zoomOut} onClick={() => scene?.zoomBy(1 / 1.5)}>
          −
        </button>
        <button
          type="button"
          className="map-square"
          aria-label={tr.goHome}
          title={tr.goHome}
          onClick={() => current && scene?.centreOn(Number(current.x), Number(current.y))}
        >
          <svg viewBox="0 0 24 24" aria-hidden="true" {...icon}>
            <circle cx="12" cy="12" r="7" />
            <circle cx="12" cy="12" r="2" />
            <path d="M12 2v3M12 19v3M2 12h3M19 12h3" />
          </svg>
        </button>
        {obelisk && (
          <button
            type="button"
            className="map-square"
            aria-label={tr.obelisk.shortcut}
            title={tr.obelisk.shortcut}
            onClick={() => scene?.centreOn(Number(obelisk.x), Number(obelisk.y))}
          >
            <svg viewBox="0 0 24 24" aria-hidden="true" {...icon}>
              <path d="M12 2.5l2.4 3.5-1 11h-2.8l-1-11z" />
              <path d="M6 21h12M8 17.5h8" />
            </svg>
          </button>
        )}
        <button
          type="button"
          className="map-square"
          aria-label={tr.map}
          aria-expanded={legendOpen}
          onClick={() => setLegendOpen((open) => !open)}
        >
          <svg viewBox="0 0 24 24" aria-hidden="true" {...icon} style={{ rotate: legendOpen ? '180deg' : undefined }}>
            <path d="M6 9l6 6 6-6" />
          </svg>
        </button>
        {legendOpen && (
          <ul className="map-legend" aria-label={tr.map}>
            {LEGEND.map(([relation, label]) => {
              const color = RELATION_COLORS[relation]
              return (
                <li key={relation}>
                  <i
                    className={color === null ? 'grey' : undefined}
                    style={{ '--swatch': color === null ? '#8c8c8c' : `#${color.toString(16).padStart(6, '0')}` } as CSSProperties}
                  />
                  {label}
                </li>
              )
            })}
          </ul>
        )}
      </div>
      <button type="button" className="scene-zoom" onClick={onBack}>
        <svg viewBox="0 0 24 24" aria-hidden="true" {...icon}>
          <path d="M3 11.5L12 4l9 7.5" />
          <path d="M5.5 10v9.5h13V10" />
          <path d="M10 19.5v-5h4v5" />
        </svg>
        {tr.backToVillage}
      </button>
    </section>
  )
}

/** What shows beside the mouse over a village. */
function VillageTip({ village, x, y }: { village: MapVillage; x: number; y: number }) {
  // Beside the mouse, and on the other side of it near the edge of the screen.
  const left = Math.min(x + 16, window.innerWidth - 300)
  const top = y + 150 > window.innerHeight ? y - 120 : y + 16
  return (
    <aside className="map-tip" style={{ left, top }}>
      <h3>
        {village.name} ({String(village.x)}|{String(village.y)})
      </h3>
      <dl>
        <dt>{tr.points}</dt>
        <dd>{String(village.points)}</dd>
        <dt>{tr.owner}</dt>
        <dd>
          {village.owner === null
            ? village.obelisk
              ? tr.obeliskBandits
              : tr.bandit
            : `${village.owner} (${village.ownerPoints} ${tr.points} | ${village.ownerVillages} ${tr.villagesShort})`}
        </dd>
        {village.clanTag && (
          <>
            <dt>{tr.clan}</dt>
            <dd>
              [{village.clanTag}] {village.clanName}
            </dd>
          </>
        )}
      </dl>
    </aside>
  )
}

/** An empty clearing: where the village's settler can be sent to found a new village. */
function Clearing({ current, tile, reload, onClose }: { current: Village; tile: { x: number; y: number }; reload: () => Promise<void>; onClose: () => void }) {
  const { error, busy, run, clear } = useAction(reload)
  const distance = Math.hypot(tile.x - Number(current.x), tile.y - Number(current.y))
  const settler = current.units.find((unit) => Number(unit.id) === SETTLER)
  // For display only; the server counts the real time.
  const seconds = Math.ceil(distance * Number(settler?.secondsPerField ?? 0))
  const rallyPoint = current.buildings.some((building) => Number(building.id) === 6 && Number(building.level) > 0)

  return (
    <Popup title={tr.foundTitle} narrow onClose={onClose}>
      <dl className="village-facts">
        {(
          [
            [tr.coordinates, `(${tile.x} | ${tile.y})`],
            [tr.distance, distance.toFixed(1)],
            [tr.foundTravel, duration(seconds)],
          ] as [string, string][]
        ).map(([label, value]) => (
          <div key={label}>
            <dt>{label}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
      {error && <Notice message={error} onClose={clear} />}
      <p>{tr.foundHint}</p>
      {rallyPoint ? (
        <button
          type="button"
          className="primary"
          disabled={busy}
          onClick={() =>
            void run(async () => {
              await foundVillage(current.id, { x: tile.x, y: tile.y })
              onClose()
            })
          }
        >
          {tr.foundButton}
        </button>
      ) : (
        <Empty text={tr.noRallyPoint} />
      )}
    </Popup>
  )
}

interface SelectedProps {
  village: MapVillage
  current: Village
  reload: () => Promise<void>
  onClose: () => void
}

type Tab = 'attack' | 'support' | 'trade'

function Selected({ village, current, reload, onClose }: SelectedProps) {
  const target = { x: Number(village.x), y: Number(village.y) }
  const distance = Math.hypot(target.x - Number(current.x), target.y - Number(current.y))
  const tabs: [Tab, string][] = []
  // Clan mates cannot be attacked.
  if (!village.own && village.relation !== 'Clan') tabs.push(['attack', tr.attack])
  if (village.id !== current.id) tabs.push(['support', tr.support])
  if (village.id !== current.id) tabs.push(['trade', tr.sendResources])
  const [tab, setTab] = useState<Tab | undefined>(tabs[0]?.[0])
  // Without a rally point the server sends no troops anywhere.
  const rallyPoint = current.buildings.some((building) => Number(building.id) === 6 && Number(building.level) > 0)

  const facts: [string, ReactNode][] = [
    [tr.villageName, village.name],
    [
      tr.owner,
      village.owner === null ? (
        tr.bandit
      ) : (
        <Link to={`/oyuncu?ad=${encodeURIComponent(village.owner)}`}>{village.owner}</Link>
      ),
    ],
    ...(village.clanTag ? [[tr.clan, `[${village.clanTag}] ${village.clanName}`] as [string, ReactNode]] : []),
    [tr.points, String(village.points)],
    [tr.coordinates, `(${target.x} | ${target.y})`],
    [tr.distance, distance.toFixed(1)],
  ]

  return (
    <Popup title={tr.villageInfo} narrow onClose={onClose}>
      <dl className="village-facts">
        {facts.map(([label, value]) => (
          <div key={label}>
            <dt>{label}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
      {tabs.length > 0 && (
        <div className="village-tabs" role="tablist">
          {tabs.map(([key, label]) => (
            <button key={key} type="button" role="tab" aria-selected={tab === key} onClick={() => setTab(key)}>
              {label}
            </button>
          ))}
        </div>
      )}
      {/* The player's own village has no tabs, and an empty panel would draw as an empty box. */}
      <div className="village-tab-body" role="tabpanel" hidden={tabs.length === 0}>
      {(tab === 'attack' || tab === 'support') && !rallyPoint && <Empty text={tr.noRallyPoint} />}
      {tab === 'attack' &&
        rallyPoint &&
        (current.units.some((unit) => Number(unit.home) > 0 && Number(unit.id) !== SETTLER) ? (
          <AttackForm village={current} target={target} reload={reload} submitLabel={tr.sendTroops} />
        ) : (
          <Empty text={tr.noUnitsHome} />
        ))}
      {tab === 'support' &&
        rallyPoint &&
        (current.units.some((unit) => Number(unit.home) > 0 && Number(unit.id) !== 7 && Number(unit.id) !== SETTLER) ? (
          <AttackForm village={current} target={target} reload={reload} submitLabel={tr.sendTroops} stand />
        ) : (
          <Empty text={tr.noUnitsHome} />
        ))}
      {tab === 'trade' &&
        (Number(current.merchants.total) > 0 ? (
          <>
            <div className="merchant-card popup-merchants">
              <div className="merchant-count">
                <span>
                  <b>{current.merchants.free}</b> / {current.merchants.total} {tr.merchantsFree}
                </span>
              </div>
              <div className="merchant-bar" aria-hidden="true">
                <i style={{ width: `${(Number(current.merchants.free) / Number(current.merchants.total)) * 100}%` }} />
              </div>
            </div>
            <TradeForm village={current} target={target} reload={reload} submitLabel={tr.sendLoad} />
          </>
        ) : (
          <p>{tr.noMarket}</p>
        ))}
      </div>
    </Popup>
  )
}
