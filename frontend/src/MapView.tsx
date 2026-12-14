import { useEffect, useRef, useState, type CSSProperties } from 'react'
import { useSearchParams } from 'react-router'
import { getMap, type MapState, type MapVillage, type Village } from './api/client'
import AttackForm from './AttackForm'
import { errorText } from './errorText'
import { tr } from './i18n/tr'
import { colours, createMapScene, type MapScene } from './mapScene'
import TradeForm from './TradeForm'

interface Props {
  villages: Village[]
  loadedAt: number | undefined
  reload: () => Promise<void>
}

const swatch = (colour: string) => ({ '--colour': colour }) as CSSProperties

export default function MapView({ villages, loadedAt, reload }: Props) {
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

  const current = villages.find((village) => village.id === currentId) ?? villages[0]
  const selected = map?.villages.find((village) => Number(village.x) === tile?.x && Number(village.y) === tile?.y)

  useEffect(() => {
    let cancelled = false
    let made: MapScene | undefined
    createMapScene(host.current!, (x, y) => setTile({ x, y })).then(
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
    scene.show(map.villages, Number(map.size), current.id)
    if (!centred.current) {
      scene.centreOn(linked?.x ?? Number(current.x), linked?.y ?? Number(current.y))
      centred.current = true
    }
  }, [scene, map, current, linked])

  useEffect(() => {
    scene?.select(selected ? tile : null)
  }, [scene, tile, selected])

  return (
    <section>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <div className="toolbar">
        {villages.length > 1 && (
          <label>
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
        <button type="button" aria-label={tr.zoomIn} onClick={() => scene?.zoomBy(1.5)}>
          +
        </button>
        <button type="button" aria-label={tr.zoomOut} onClick={() => scene?.zoomBy(1 / 1.5)}>
          −
        </button>
        <button type="button" onClick={() => current && scene?.centreOn(Number(current.x), Number(current.y))}>
          {tr.goHome}
        </button>
      </div>
      <div ref={host} className="map" />
      <p className="toolbar legend">
        <span style={swatch(colours.current)}>{tr.legendCurrent}</span>
        {villages.length > 1 && <span style={swatch(colours.own)}>{tr.legendOwn}</span>}
        <span style={swatch(colours.other)}>{tr.legendOther}</span>
        <span style={swatch(colours.bandit)}>{tr.bandit}</span>
      </p>
      {selected && current ? (
        <Selected
          key={`${current.id}:${selected.id}`}
          village={selected}
          current={current}
          reload={reload}
          onClose={() => setTile(null)}
        />
      ) : (
        <p>{tr.mapHint}</p>
      )}
    </section>
  )
}

interface SelectedProps {
  village: MapVillage
  current: Village
  reload: () => Promise<void>
  onClose: () => void
}

function Selected({ village, current, reload, onClose }: SelectedProps) {
  const [action, setAction] = useState<'attack' | 'trade'>()
  const target = { x: Number(village.x), y: Number(village.y) }
  const distance = Math.hypot(target.x - Number(current.x), target.y - Number(current.y))
  const panel = useRef<HTMLElement>(null)

  // The form opens below the map, which fills most of a phone screen.
  useEffect(() => {
    if (action) panel.current?.scrollIntoView({ block: 'nearest', behavior: 'smooth' })
  }, [action])

  return (
    <article ref={panel}>
      <h2>
        {village.name} ({target.x}|{target.y})
      </h2>
      <p>
        {tr.owner}: {village.owner ?? tr.bandit} · {tr.points}: {village.points} · {tr.distance}: {distance.toFixed(1)}
      </p>
      <div className="toolbar">
        {!village.own && (
          <button type="button" aria-pressed={action === 'attack'} onClick={() => setAction('attack')}>
            {tr.attack}
          </button>
        )}
        {village.id !== current.id && (
          <button type="button" aria-pressed={action === 'trade'} onClick={() => setAction('trade')}>
            {tr.sendResources}
          </button>
        )}
        <button type="button" onClick={onClose}>
          {tr.close}
        </button>
      </div>
      {action === 'attack' &&
        (current.units.some((unit) => Number(unit.home) > 0) ? (
          <AttackForm village={current} target={target} reload={reload} />
        ) : (
          <p>{tr.noUnitsHome}</p>
        ))}
      {action === 'trade' &&
        (Number(current.merchants.total) > 0 ? (
          <>
            <p>
              {tr.merchants}: {current.merchants.free}/{current.merchants.total}
            </p>
            <TradeForm village={current} target={target} reload={reload} />
          </>
        ) : (
          <p>{tr.noMarket}</p>
        ))}
    </article>
  )
}
