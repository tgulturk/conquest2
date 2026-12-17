import { Fragment, useEffect, useRef, useState, type MouseEvent, type PointerEvent } from 'react'
import { useNavigate } from 'react-router'
import type { Village } from './api/client'
import Asset from './Asset'
import { villageBackground, wallStage } from './assets'
import { pictureSrc } from './quality'
import FeedbackButton from './FeedbackButton'
import { tr } from './i18n/tr'
import ResourceHud from './ResourceHud'
import SidePanels from './SidePanels'
import VillagePicker from './VillagePicker'
import { extras, spots, wallLayers, type Box } from './sceneLayout'

/** A box of the picture, restated in percent of another box of it. */
function within([x, y, w, h]: Box, [left, top, width, height]: Box) {
  return {
    left: `${((x - left) / width) * 100}%`,
    top: `${((y - top) / height) * 100}%`,
    width: `${(w / width) * 100}%`,
    height: `${(h / height) * 100}%`,
  }
}

/** The main gate of each wall stage, in percent of the picture: where the name shows. */
const gates: [number, number][] = [
  [41.7, 85.2],
  [42.1, 86],
  [44.3, 82.1],
]

/** From here down (percent of the picture's height) the wall is in front of what stands by it: the storehouse, the market. */
const frontFrom = 66

/** Buildings that stand behind the wall, whatever their depth says: the woodcutter's logs and the clay pit's edge lie against it. */
const behindWall = new Set([2, 3])

/** The storehouse's whole corner (left, top, right, bottom in percent of the picture): the wall is in front of it, however high the ground it stands on reaches. */
const overStorehouse: [number, number, number, number] = [50, 60.5, 70, 80]

/** Clip a picture at [left, top, right, bottom] of the village, as a CSS inset on its own box. */
const insetOf = ([x, y, w, h]: Box, [left, top, right, bottom]: [number, number, number, number]) => {
  const pct = (v: number) => `${Math.max(0, v)}%`
  return `inset(${pct(((top - y) / h) * 100)} ${pct(100 - ((right - x) / w) * 100)} ${pct(100 - ((bottom - y) / h) * 100)} ${pct(((left - x) / w) * 100)})`
}

const boxStyle = ([left, top, width, height]: Box) => ({
  left: `${left}%`,
  top: `${top}%`,
  width: `${width}%`,
  height: `${height}%`,
})

export type Unread = Record<'reports' | 'messages' | 'clan', number | string>

const shortcuts = [
  ['rankings', 'siralama', tr.rankings, 'M8 21V11H3v10zM14 21V3h-4v18zM21 21v-6h-5v6z'],
  ['reports', 'raporlar', tr.reports, 'M15 12h-5M15 8h-5M19 17V5a2 2 0 0 0-2-2H4M8 21h12a2 2 0 0 0 2-2v-1a1 1 0 0 0-1-1H11a1 1 0 0 0-1 1v1a2 2 0 1 1-4 0V5a2 2 0 1 0-4 0v2a1 1 0 0 0 1 1h3'],
  ['messages', 'mesajlar', tr.messages, 'M3 6h18v12H3zM3 7l9 7 9-7'],
] as const

interface Props {
  notices: Unread | undefined
  village: Village
  villages: Village[]
  elapsed: number
  reload: () => Promise<void>
  onSelect: (id: number) => void
}

/** The pieces of the village that are not buildings, and where each leads. */
const places = [
  { key: 'board', name: tr.rankings, to: '/siralama' },
  { key: 'post', name: tr.messages, to: '/mesajlar' },
  { key: 'clan', name: tr.clan, to: '/klan' },
] as const

const icon = { fill: 'none', stroke: 'currentColor', strokeWidth: 2, strokeLinecap: 'round', strokeLinejoin: 'round' } as const

/** The village from above. A building opens its screen; the board, the mailbox and the platform open the pages. */
export default function VillageScene({ village, villages, notices, elapsed, reload, onSelect }: Props) {
  const { buildings } = village
  const scene = useRef<HTMLDivElement>(null)
  const navigate = useNavigate()

  // A narrow screen shows part of the picture: start from the middle, where the main building is.
  useEffect(() => {
    const view = scene.current!
    view.scrollLeft = (view.scrollWidth - view.clientWidth) / 2
    view.scrollTop = (view.scrollHeight - view.clientHeight) / 2
  }, [])

  // The mouse drags the picture sideways, as a finger does on a touch screen (which scrolls by itself).
  const drag = useRef<{ x: number; y: number; left: number; top: number; moved: boolean } | null>(null)
  const [dragging, setDragging] = useState(false)
  const suppress = useRef(false)
  const startDrag = (event: PointerEvent<HTMLDivElement>) => {
    if (event.pointerType !== 'mouse' || event.button !== 0) return
    const view = event.currentTarget
    drag.current = { x: event.clientX, y: event.clientY, left: view.scrollLeft, top: view.scrollTop, moved: false }
  }
  const moveDrag = (event: PointerEvent<HTMLDivElement>) => {
    const from = drag.current
    if (!from) return
    const view = event.currentTarget
    const dx = event.clientX - from.x
    const dy = event.clientY - from.y
    if (!from.moved) {
      if (Math.hypot(dx, dy) < 6) return
      from.moved = true
      view.setPointerCapture(event.pointerId)
      setDragging(true)
    }
    view.scrollLeft = from.left - dx
  }
  const endDrag = () => {
    if (drag.current?.moved) setDragging(false)
    // The click that follows a drag is not a click on what lies under the mouse.
    const moved = drag.current?.moved
    drag.current = null
    if (moved) {
      suppress.current = true
      setTimeout(() => (suppress.current = false), 0)
    }
  }
  const wall = Number(buildings.find((building) => Number(building.id) === 11)?.level ?? 0)
  const stage = wallStage(wall)
  const shown = Math.max(stage, 1)
  // Without a wall yet, the first stage shows as a faint outline like the other empty plots.
  const ring = wallLayers[shown - 1]
  const ghost = stage === 0

  // The wall goes round everything, so a box would cover the village: it takes clicks only where it is drawn.
  const alpha = useRef<{ src: string; data: ImageData } | null>(null)
  const [onWall, setOnWall] = useState(false)
  useEffect(() => {
    alpha.current = null
    if (!ring) return
    const image = new Image()
    image.onload = () => {
      const canvas = document.createElement('canvas')
      canvas.width = image.naturalWidth
      canvas.height = image.naturalHeight
      const context = canvas.getContext('2d', { willReadFrequently: true })!
      context.drawImage(image, 0, 0)
      alpha.current = { src: ring.src, data: context.getImageData(0, 0, canvas.width, canvas.height) }
    }
    image.src = pictureSrc(ring.src)
  }, [ring])

  /** Is the pointer on the wall, and on nothing built in front of it? */
  const touchesWall = (event: MouseEvent<HTMLDivElement>) => {
    const loaded = alpha.current
    if (!ring || !loaded || (event.target as Element).closest('.house')) return false
    const stageBox = event.currentTarget.getBoundingClientRect()
    const [left, top, width, height] = ring.box
    const x = ((event.clientX - stageBox.left) / stageBox.width) * 100
    const y = ((event.clientY - stageBox.top) / stageBox.height) * 100
    if (x < left || y < top || x >= left + width || y >= top + height) return false
    const column = Math.floor(((x - left) / width) * loaded.data.width)
    const row = Math.floor(((y - top) / height) * loaded.data.height)
    return loaded.data.data[(row * loaded.data.width + column) * 4 + 3] > 40
  }

  // The command tent stands in front of the palace.
  const palaceDepth = Math.round(spots[13].hit[1] + spots[13].hit[3])

  return (
    <div className="scene-frame">
    <div className="top-bar">
      <img className="logo" src="/assets/logo-small.webp" alt="Conquest" />
      <ResourceHud village={village} />
      <VillagePicker village={village} villages={villages} />
      {shortcuts.map(([key, path, label, drawing]) => {
        const count = Number(notices?.[key] ?? 0)
        return (
          <button
            key={key}
            type="button"
            className="scene-gear"
            aria-label={count > 0 ? `${label} (${count})` : label}
            data-tip={label}
            onClick={() => navigate(`/${path}?koy=${village.id}`)}
          >
            <svg viewBox="0 0 24 24" aria-hidden="true" {...icon}>
              <path d={drawing} />
            </svg>
            {count > 0 && (
              <b className="scene-badge" aria-hidden="true">
                {count > 99 ? '99+' : count}
              </b>
            )}
          </button>
        )
      })}
      <button type="button" className="scene-gear" aria-label={tr.settings} data-tip={tr.settings} onClick={() => navigate(`/ayarlar?koy=${village.id}`)}>
        <svg viewBox="0 0 24 24" aria-hidden="true" {...icon}>
          <circle cx="12" cy="12" r="3" />
          <path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1 0 2.83 2 2 0 0 1-2.83 0l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-2 2 2 2 0 0 1-2-2v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83 0 2 2 0 0 1 0-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1-2-2 2 2 0 0 1 2-2h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 0-2.83 2 2 0 0 1 2.83 0l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 2-2 2 2 0 0 1 2 2v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 0 2 2 0 0 1 0 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 2 2 2 2 0 0 1-2 2h-.09a1.65 1.65 0 0 0-1.51 1z" />
        </svg>
      </button>
    </div>
    <SidePanels village={village} elapsed={elapsed} reload={reload} onSelect={onSelect} />
    <div
      className={dragging ? 'scene dragging' : 'scene'}
      ref={scene}
      onPointerDown={startDrag}
      onPointerMove={moveDrag}
      onPointerUp={endDrag}
      onPointerCancel={endDrag}
      onDragStart={(event) => event.preventDefault()}
      onClickCapture={(event) => {
        if (!suppress.current) return
        suppress.current = false
        event.stopPropagation()
        event.preventDefault()
      }}
    >
      <div className="stage-wide">
        <Asset picture={villageBackground} className="backdrop" />
      <div
        className={onWall ? 'stage on-wall' : 'stage'}
        onMouseMove={(event) => setOnWall(touchesWall(event))}
        onMouseLeave={() => setOnWall(false)}
        onClick={(event) => touchesWall(event) && onSelect(11)}
      >
        {ring && <img className={ghost ? 'wall-layer ghost' : 'wall-layer'} src={pictureSrc(ring.src)} style={boxStyle(ring.box)} alt="" />}
        {ring && (
          <img
            className={ghost ? 'wall-layer front ghost' : 'wall-layer front'}
            src={pictureSrc(ring.src)}
            style={{ ...boxStyle(ring.box), clipPath: `inset(${((frontFrom - ring.box[1]) / ring.box[3]) * 100}% 0 0 0)` }}
            alt=""
          />
        )}
        {ring && (
          <img
            className={ghost ? 'wall-layer front ghost' : 'wall-layer front'}
            src={pictureSrc(ring.src)}
            style={{ ...boxStyle(ring.box), clipPath: insetOf(ring.box, overStorehouse) }}
            alt=""
          />
        )}
        {ring && (
          <span className="tag wall-tag" style={{ left: `${gates[shown - 1][0]}%`, top: `${gates[shown - 1][1]}%` }}>
            {tr.buildingNames[11]}
            <small>
              {tr.levelShort} {wall}
            </small>
          </span>
        )}
        {ring && (
          <button type="button" className="sr-only" onClick={() => onSelect(11)}>
            {tr.buildingNames[11]} {wall}
          </button>
        )}
        {buildings.map((building) => {
          const id = Number(building.id)
          const level = Number(building.level)
          if (id === 11 && ring) return null
          const { hit, layer, smoke } = spots[id]
          const [left, top, width, height] = hit
          // Nearer things cover farther ones.
          const depth = ring && behindWall.has(id) ? 0 : id === 6 ? palaceDepth + 1 : Math.round(top + height)
          return (
            <Fragment key={id}>
            <button
              type="button"
              className={level === 0 ? 'house plot' : 'house'}
              style={{ left: `${left}%`, top: `${top}%`, width: `${width}%`, height: `${height}%`, zIndex: depth }}
              aria-label={`${tr.buildingNames[id]} ${level}`}
              onClick={() => onSelect(id)}
            >
              {layer && <img className="layer" src={pictureSrc(layer.src)} style={within(layer.box, hit)} alt="" />}
              {level > 0 &&
                smoke?.map(([x, y]) => <i key={x} className="smoke" style={within([x, y, 1, 1.78], hit)} />)}
            </button>
            <span className="tag top-tag" style={{ left: `${left + width / 2}%`, top: `${Math.min(top + height, 95)}%` }}>
              {tr.buildingNames[id]}
              <small>
                {tr.levelShort} {level}
              </small>
            </span>
            </Fragment>
          )
        })}
        {places.map(({ key, name, to }) => {
          const { hit, layer } = extras[key]
          const [left, top, width, height] = hit
          return (
            <Fragment key={key}>
            <button
              type="button"
              className="house"
              style={{ left: `${left}%`, top: `${top}%`, width: `${width}%`, height: `${height}%`, zIndex: Math.round(top + height) }}
              aria-label={to ? name : `${name} (${tr.soon})`}
              aria-disabled={to === null}
              onClick={() => to && navigate(to)}
            >
              {layer && <img className="layer" src={pictureSrc(layer.src)} style={within(layer.box, hit)} alt="" />}
            </button>
            <span className="tag top-tag" style={{ left: `${left + width / 2}%`, top: `${Math.min(top + height, 95)}%` }}>
              {to ? name : `${name} · ${tr.soon}`}
            </span>
            </Fragment>
          )
        })}
      </div>
      </div>
    </div>
    <button type="button" className="scene-zoom" onClick={() => navigate(`/harita?koy=${village.id}`)}>
      <svg viewBox="0 0 24 24" aria-hidden="true" {...icon}>
        <path d="M3 6.5l6-2.5 6 2.5 6-2.5v13.5l-6 2.5-6-2.5-6 2.5z" />
        <path d="M9 4v13.5M15 6.5V20" />
      </svg>
      {tr.map}
    </button>
    <FeedbackButton />
    </div>
  )
}
