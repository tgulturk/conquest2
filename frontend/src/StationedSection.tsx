import { callBack, sendAway, type Village } from './api/client'
import Empty from './Empty'
import { tr } from './i18n/tr'
import { useAction } from './useAction'
import Notice from './Notice'

interface Props {
  village: Village
  reload: () => Promise<void>
}

/** Troops of this village standing in other villages, and other villages' troops standing in this one. */
export default function StationedSection({ village, reload }: Props) {
  const { error, busy, run, clear } = useAction(reload)
  const list = (rows: Village['abroad'], action: string, act: (id: number) => Promise<void>) => (
    <ul className="marches">
      {rows.map((row) => (
        <li key={row.id}>
          <img className="march-picture" src="/assets/panel/icon-troops.webp" alt="" />
          <div className="march-body">
            <span className="march-name">
              {row.villageName}
              <small>
                ({row.x}|{row.y})
              </small>
            </span>
            <span className="march-chips">
              {row.units.map(
                (count, i) =>
                  Number(count) > 0 && (
                    <span key={i} title={tr.unitNames[i + 1]}>
                      <img src={`/assets/panel/unit-${i + 1}.webp`} alt={tr.unitNames[i + 1]} />
                      {Number(count).toLocaleString('tr-TR')}
                    </span>
                  ),
              )}
            </span>
          </div>
          <div className="march-side">
            <button type="button" className="march-recall" disabled={busy} onClick={() => run(() => act(Number(row.id)))}>
              {action}
            </button>
          </div>
        </li>
      ))}
    </ul>
  )
  return (
    <>
      <h3>{tr.troopsAbroad}</h3>
      {error && (
        <Notice message={error} onClose={clear} />
      )}
      {village.abroad.length === 0 ? (
        <Empty text={tr.nothingAbroad} />
      ) : (
        list(village.abroad, tr.callBack, (id) => callBack(village.id, id))
      )}
      <h3>{tr.troopsHosted}</h3>
      {village.hosting.length === 0 ? (
        <Empty text={tr.nobodyHosted} />
      ) : (
        list(village.hosting, tr.sendAway, (id) => sendAway(village.id, id))
      )}
    </>
  )
}
