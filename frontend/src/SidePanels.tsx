import { useEffect, useState, type ReactNode } from 'react'
import { cancelConstruction, recall, sendAway, type Village } from './api/client'
import Asset from './Asset'
import Empty from './Empty'
import { buildingPictures } from './assets'
import { duration, unitBuilding } from './format'
import { tr } from './i18n/tr'
import { useAction } from './useAction'
import Notice from './Notice'

interface Props {
  village: Village
  elapsed: number
  reload: () => Promise<void>
  onSelect: (id: number) => void
}

/** Cut from docs/art/yanpaneller.jpeg by scripts/cut-panel-icons.py; the other buildings keep their own pictures. */
const panelBuildings = new Set([1, 5, 8, 10, 12, 14])

const movementKinds: Record<string, string> = {
  Outgoing: tr.outgoing,
  Returning: tr.returning,
  Incoming: tr.incoming,
}

const supportKinds: Record<string, string> = {
  ...movementKinds,
  Outgoing: tr.outgoingSupport,
  Incoming: tr.incomingSupport,
}

const unitIds = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]

/** A panel that slides out of the screen's edge; its brass tab on the inner side opens and closes it. */
function Drawer({ side, className = '', title, tip, badge, counts = [], open, onToggle, children }: { side: 'left' | 'right'; className?: string; title: string; tip: string; badge: ReactNode; counts?: { count: number; label: string; tone?: string }[]; open: boolean; onToggle: () => void; children: ReactNode }) {
  return (
    <aside className={`drawer ${side} ${className}${open ? '' : ' shut'}`} aria-label={title}>
      <button type="button" className="drawer-tab" data-tip={tip} aria-expanded={open} aria-label={`${title}: ${open ? tr.close : tr.open}`} onClick={onToggle}>
        {!open && (
          <span className="drawer-badge">
            {badge}
            <span className="drawer-counts">
              {counts.map(
                ({ count, label, tone }) =>
                  count > 0 && (
                    <b key={label} className={tone} title={label} aria-label={`${label}: ${count}`}>
                      {count}
                    </b>
                  ),
              )}
            </span>
          </span>
        )}
        <i />
      </button>
      <h3 className="drawer-title">{title}</h3>
      {side === 'right' ? <div className="drawer-scroll">{children}</div> : children}
    </aside>
  )
}

/** The construction list with the marches under it on the left and the troops at home on the right, over the village. */
export default function SidePanels({ village, elapsed, reload, onSelect }: Props) {
  // A narrow screen starts with all shut so that the village shows.
  const wide = typeof window === 'undefined' || window.matchMedia('(min-width: 900px)').matches
  const [open, setOpen] = useState({ construction: wide, movements: wide, troops: wide })
  // On a narrow screen they would cover the village (and each other): opening one shuts the others.
  const toggle = (which: keyof typeof open) => () => {
    const alone = !open[which] && window.matchMedia('(max-width: 600px)').matches
    setOpen((now) => ({ ...(alone ? { construction: false, movements: false, troops: false } : now), [which]: !now[which] }))
  }
  // All may be open from when the screen was wide.
  useEffect(() => {
    const query = window.matchMedia('(max-width: 600px)')
    const shut = () => query.matches && setOpen((now) => ({ ...now, movements: false, troops: false }))
    query.addEventListener('change', shut)
    return () => query.removeEventListener('change', shut)
  }, [])
  const { error, busy, run, clear } = useAction(reload)
  const recalling = useAction(reload)
  const sending = useAction(reload)
  // Only the kinds there are any of.
  const atHome = unitIds
    .map((id) => [id, Number(village.units.find((unit) => Number(unit.id) === id)?.home ?? 0)] as const)
    .filter(([, count]) => count > 0)

  // Support on its way here is friendly, so it is counted with the armies coming home and not with the attacks.
  const count = (test: (march: Village['movements'][number]) => boolean) => village.movements.filter(test).length
  const marchCounts = [
    { tone: 'outgoing', label: tr.outgoing, count: count((march) => march.kind === 'Outgoing') },
    { tone: 'incoming', label: tr.incoming, count: count((march) => march.kind === 'Incoming' && !march.support) },
    { tone: 'returning', label: tr.returning, count: count((march) => march.kind === 'Returning' || (march.kind === 'Incoming' && march.support)) },
  ]

  return (
    <>
      <Drawer side="left" title={tr.constructionList} tip={tr.constructionList} badge={<img src="/assets/panel/icon-construction.webp" alt="" />} counts={[{ count: village.queue.length, label: tr.constructionList }]} open={open.construction} onToggle={toggle('construction')}>
        {village.queue.length === 0 ? (
          <Empty text={tr.queueEmpty} />
        ) : (
          <ul className="drawer-list">
            {village.queue.map((order, index) => {
              const id = Number(order.buildingId)
              // Only the first order is being built; the time of a later one does not run yet.
              const ahead = index === 0 ? 0 : Number(village.queue[index - 1].secondsLeft)
              return (
                <li key={order.id} className="drawer-row queue">
                  {panelBuildings.has(id) ? (
                    <img className="drawer-icon" src={`/assets/panel/building-${id}.webp`} alt="" />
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
          <Notice message={error} onClose={clear} />
        )}
      </Drawer>

      <Drawer side="left" className="moves" title={tr.movements} tip={tr.movements} badge={<img src="/assets/panel/icon-movements.webp" alt="" />} counts={marchCounts} open={open.movements} onToggle={toggle('movements')}>
        {village.movements.length === 0 ? (
          <Empty text={tr.noMovements} />
        ) : (
          <ul className="drawer-list">
            {village.movements.map((march) => (
              <li key={march.id} data-tone={march.kind === 'Incoming' ? (march.support ? 'returning' : 'incoming') : march.kind.toLowerCase()} className={`drawer-row march${march.kind === 'Incoming' && !march.support ? ' alarm' : ''}`}>
                <img className="drawer-icon" src={`/assets/panel/movement-${march.kind.toLowerCase()}.webp`} alt={(march.support ? supportKinds : movementKinds)[march.kind]} title={(march.support ? supportKinds : movementKinds)[march.kind]} />
                <div className="drawer-name">
                  <span>{march.founding ? tr.foundingTo : march.villageName}</span>
                  <small>
                    {march.x} | {march.y}{march.support && ` · ${supportKinds[march.kind]}`}
                  </small>
                </div>
                <span className="drawer-time">{duration(Math.max(0, Number(march.secondsLeft) - elapsed))}</span>
                {Number(march.recallSecondsLeft) > elapsed && (
                  <button
                    type="button"
                    className="drawer-cancel"
                    title={tr.recall}
                    aria-label={`${march.founding ? tr.foundingTo : march.villageName}: ${tr.recall}`}
                    disabled={recalling.busy}
                    onClick={() => recalling.run(() => recall(village.id, Number(march.id)))}
                  >
                    ×
                  </button>
                )}
              </li>
            ))}
          </ul>
        )}
        {recalling.error && (
          <Notice message={recalling.error} onClose={recalling.clear} />
        )}
      </Drawer>

      <Drawer side="right" title={tr.troopsAtHome} tip={tr.troops} badge={<img src="/assets/panel/icon-troops.webp" alt="" />} open={open.troops} onToggle={toggle('troops')}>
        {atHome.length === 0 ? (
          <Empty text={tr.noUnitsHome} />
        ) : (
          <ul className="drawer-list">
            {atHome.map(([id, count]) => (
              <li key={id} className="drawer-row troop">
                <img className="drawer-icon" src={`/assets/panel/unit-${id}.webp`} alt="" />
                <span className="drawer-name">{tr.unitNames[id]}</span>
                <b className="drawer-count">{count.toLocaleString('tr-TR')}</b>
              </li>
            ))}
          </ul>
        )}
        {village.hosting.length > 0 && (
          <>
            <h4 className="drawer-sub">{tr.troopsHosted}</h4>
            {village.hosting.map((guest) => (
              <div key={guest.id} className="drawer-guest">
                <div className="drawer-guest-head">
                  <button type="button" className="drawer-name" onClick={() => onSelect(6)}>
                    {guest.villageName}
                    <small>
                      {guest.x} | {guest.y}
                    </small>
                  </button>
                  <button
                    type="button"
                    className="drawer-send"
                    aria-label={`${guest.villageName}: ${tr.sendAway}`}
                    disabled={sending.busy}
                    onClick={() => sending.run(() => sendAway(village.id, Number(guest.id)))}
                  >
                    {tr.sendAway}
                  </button>
                </div>
                <ul className="drawer-list">
                  {guest.units.map(
                    (count, i) =>
                      Number(count) > 0 && (
                        <li key={i} className="drawer-row troop">
                          <img className="drawer-icon" src={`/assets/panel/unit-${i + 1}.webp`} alt="" />
                          <span className="drawer-name">{tr.unitNames[i + 1]}</span>
                          <b className="drawer-count">{Number(count).toLocaleString('tr-TR')}</b>
                        </li>
                      ),
                  )}
                </ul>
              </div>
            ))}
          </>
        )}
        {sending.error && (
          <Notice message={sending.error} onClose={sending.clear} />
        )}
        {village.training.length > 0 && (
          <>
            <h4 className="drawer-sub">{tr.trainingTitle}</h4>
            <ul className="drawer-list">
              {village.training.map((order) => (
                <li key={order.id} className="drawer-row troop training">
                  <img className="drawer-icon" src={`/assets/panel/unit-${Number(order.unitId)}.webp`} alt="" />
                  <button type="button" className="drawer-name" onClick={() => onSelect(unitBuilding[Number(order.unitId)])}>
                    {tr.unitNames[Number(order.unitId)]}
                    <small>{tr.trainingLeft.replace('{count}', Number(order.remaining).toLocaleString('tr-TR'))}</small>
                  </button>
                  <span className="drawer-time">{duration(Math.max(0, Number(order.secondsLeft) - elapsed))}</span>
                </li>
              ))}
            </ul>
          </>
        )}
      </Drawer>
    </>
  )
}
