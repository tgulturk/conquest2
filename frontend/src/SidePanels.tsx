import { useState, type ReactNode } from 'react'
import { cancelConstruction, type Village } from './api/client'
import Asset from './Asset'
import { buildingPictures } from './assets'
import { duration } from './format'
import { tr } from './i18n/tr'
import { useAction } from './useAction'

interface Props {
  village: Village
  elapsed: number
  reload: () => Promise<void>
  onSelect: (id: number) => void
}

/** Cut from docs/art/yanpaneller.jpeg by scripts/cut-panel-icons.py; the other buildings keep their own pictures. */
const panelBuildings = new Set([1, 5, 8, 10, 12, 14])

const unitIds = [1, 2, 3, 4, 5, 6, 7, 8, 9]

/** A panel that slides out of the screen's edge; its brass tab on the inner side opens and closes it. */
function Drawer({ side, title, tip, badge, count, open, onToggle, children }: { side: 'left' | 'right'; title: string; tip: string; badge: string; count?: number; open: boolean; onToggle: () => void; children: ReactNode }) {
  return (
    <aside className={`drawer ${side}${open ? '' : ' shut'}`} aria-label={title}>
      <button type="button" className="drawer-tab" data-tip={tip} aria-expanded={open} aria-label={`${title}: ${open ? tr.close : tr.open}`} onClick={onToggle}>
        {!open && (
          <span className="drawer-badge">
            <img src={`/assets/panel/icon-${badge}.png`} alt="" />
            {count !== undefined && count > 0 && <b aria-label={`${count}`}>{count}</b>}
          </span>
        )}
        <i />
      </button>
      <h3 className="drawer-title">{title}</h3>
      {children}
    </aside>
  )
}

/** The construction list on the left and the troops at home on the right, over the village. */
export default function SidePanels({ village, elapsed, reload, onSelect }: Props) {
  // A narrow screen starts with both shut so that the village shows.
  const wide = typeof window === 'undefined' || window.matchMedia('(min-width: 900px)').matches
  const [left, setLeft] = useState(wide)
  const [right, setRight] = useState(wide)
  const { error, busy, run } = useAction(reload)
  // Only the kinds there are any of.
  const atHome = unitIds
    .map((id) => [id, Number(village.units.find((unit) => Number(unit.id) === id)?.home ?? 0)] as const)
    .filter(([, count]) => count > 0)

  return (
    <>
      <Drawer side="left" title={tr.constructionList} tip={tr.constructionList} badge="construction" count={village.queue.length} open={left} onToggle={() => setLeft(!left)}>
        {village.queue.length === 0 ? (
          <p className="drawer-empty">{tr.queueEmpty}</p>
        ) : (
          <ul className="drawer-list">
            {village.queue.map((order, index) => {
              const id = Number(order.buildingId)
              // Only the first order is being built; the time of a later one does not run yet.
              const ahead = index === 0 ? 0 : Number(village.queue[index - 1].secondsLeft)
              return (
                <li key={order.id} className="drawer-row queue">
                  {panelBuildings.has(id) ? (
                    <img className="drawer-icon" src={`/assets/panel/building-${id}.png`} alt="" />
                  ) : (
                    <Asset picture={buildingPictures[id]} className="drawer-icon" />
                  )}
                  <button type="button" className="drawer-name" onClick={() => onSelect(id)}>
                    {tr.buildingNames[id]}
                    <small>
                      {tr.level} {order.level}
                    </small>
                  </button>
                  <span className="drawer-time">{duration(Math.max(0, Number(order.secondsLeft) - Math.max(elapsed, ahead)))}</span>
                  <button
                    type="button"
                    className="drawer-cancel"
                    title={tr.cancelHint}
                    aria-label={`${tr.buildingNames[id]}: ${tr.cancel}`}
                    disabled={busy || !order.cancellable}
                    onClick={() => run(() => cancelConstruction(village.id, Number(order.id)))}
                  >
                    ×
                  </button>
                </li>
              )
            })}
          </ul>
        )}
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
      </Drawer>

      <Drawer side="right" title={tr.troopsAtHome} tip={tr.troops} badge="troops" open={right} onToggle={() => setRight(!right)}>
        {atHome.length === 0 ? (
          <p className="drawer-empty">{tr.noUnitsHome}</p>
        ) : (
          <ul className="drawer-list">
            {atHome.map(([id, count]) => (
              <li key={id} className="drawer-row troop">
                <img className="drawer-icon" src={`/assets/panel/unit-${id}.png`} alt="" />
                <span className="drawer-name">{tr.unitNames[id]}</span>
                <b className="drawer-count">{count.toLocaleString('tr-TR')}</b>
              </li>
            ))}
          </ul>
        )}
      </Drawer>
    </>
  )
}
