import { recall, type Village } from './api/client'
import Asset from './Asset'
import { resourcePictures } from './assets'
import Empty from './Empty'
import { duration, resources } from './format'
import { tr } from './i18n/tr'
import { useAction } from './useAction'
import Notice from './Notice'

interface Props {
  village: Village
  elapsed: number
  reload: () => Promise<void>
}

const kinds: Record<string, string> = { Outgoing: tr.outgoing, Returning: tr.returning, Incoming: tr.incoming }
const supportKinds: Record<string, string> = { ...kinds, Outgoing: tr.outgoingSupport, Incoming: tr.incomingSupport }

export default function MarchSection({ village, elapsed, reload }: Props) {
  const { error, busy, run, clear } = useAction(reload)
  return (
    <>
      <h3>{tr.movements}</h3>
      {error && (
        <Notice message={error} onClose={clear} />
      )}
      {village.movements.length === 0 ? (
        <Empty icon="movements" text={tr.noMovements} />
      ) : (
        <ul className="marches">
          {village.movements.map((march) => {
            const kind = (march.support ? supportKinds : kinds)[march.kind]
            const loot = march.loot
            return (
              <li key={march.id} data-tone={march.kind === 'Incoming' ? (march.support ? 'returning' : 'incoming') : march.kind.toLowerCase()} className={march.kind === 'Incoming' && !march.support ? 'alarm' : undefined}>
                <img className="march-icon" src={`/assets/panel/movement-${march.kind.toLowerCase()}.webp`} alt={kind} title={kind} />
                <div className="march-body">
                  <span className="march-name">
                    {march.founding ? tr.foundingTo : march.villageName}
                    <small>
                      {march.x} | {march.y}{march.support && ` · ${kind}`}
                    </small>
                  </span>
                  {(march.units || loot) && (
                    <span className="march-chips">
                      {march.units?.map(
                        (count, i) =>
                          Number(count) > 0 && (
                            <span key={i} title={tr.unitNames[i + 1]}>
                              <img src={`/assets/panel/unit-${i + 1}.webp`} alt={tr.unitNames[i + 1]} />
                              {Number(count).toLocaleString('tr-TR')}
                            </span>
                          ),
                      )}
                      {loot &&
                        resources.map(
                          ([key, label]) =>
                            Math.floor(Number(loot[key])) > 0 && (
                              <span key={key} title={`${tr.loot}: ${label}`}>
                                <Asset picture={resourcePictures[key]} className="march-loot" />
                                {Math.floor(Number(loot[key])).toLocaleString('tr-TR')}
                              </span>
                            ),
                        )}
                    </span>
                  )}
                </div>
                <div className="march-side">
                  <time>{duration(Math.max(0, Number(march.secondsLeft) - elapsed))}</time>
                  {Number(march.recallSecondsLeft) > elapsed && (
                    <button type="button" className="march-recall" disabled={busy} onClick={() => run(() => recall(village.id, Number(march.id)))}>
                      {tr.recall}
                    </button>
                  )}
                </div>
              </li>
            )
          })}
        </ul>
      )}
    </>
  )
}
