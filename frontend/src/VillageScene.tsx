import { useEffect, useRef } from 'react'
import type { Village } from './api/client'
import Asset from './Asset'
import { villageBackground } from './assets'
import { tr } from './i18n/tr'
import { spots, type Box } from './sceneLayout'

/** A box of the picture, restated in percent of another box of it. */
function within([x, y, w, h]: Box, [left, top, width, height]: Box) {
  return {
    left: `${((x - left) / width) * 100}%`,
    top: `${((y - top) / height) * 100}%`,
    width: `${(w / width) * 100}%`,
    height: `${(h / height) * 100}%`,
  }
}

interface Props {
  buildings: Village['buildings']
  onSelect: (id: number) => void
}

/** The village from above. A building opens its screen. */
export default function VillageScene({ buildings, onSelect }: Props) {
  const scene = useRef<HTMLDivElement>(null)

  // A narrow screen shows part of the picture: start from the middle, where the main building is.
  useEffect(() => {
    const view = scene.current!
    view.scrollLeft = (view.scrollWidth - view.clientWidth) / 2
  }, [])

  return (
    <div className="scene" ref={scene}>
      <div className="stage">
        <Asset picture={villageBackground} className="backdrop" />
        {buildings.map((building) => {
          const id = Number(building.id)
          const level = Number(building.level)
          const { hit, layer, smoke } = spots[id]
          const [left, top, width, height] = hit
          // Nearer things cover farther ones; the wall goes round them all, so it stays behind.
          const depth = id === 11 ? 1 : Math.round(top + height)
          return (
            <button
              key={id}
              type="button"
              className={level === 0 ? 'house plot' : 'house'}
              style={{ left: `${left}%`, top: `${top}%`, width: `${width}%`, height: `${height}%`, zIndex: depth }}
              aria-label={`${tr.buildingNames[id]} ${level}`}
              onClick={() => onSelect(id)}
            >
              {layer && <img className="layer" src={layer.src} style={within(layer.box, hit)} alt="" />}
              {level > 0 &&
                smoke?.map(([x, y]) => <i key={x} className="smoke" style={within([x, y, 1, 1.78], hit)} />)}
              <span className="tag">
                {tr.buildingNames[id]}
                <b>{level}</b>
              </span>
            </button>
          )
        })}
      </div>
    </div>
  )
}
