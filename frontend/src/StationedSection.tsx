import { callBack, sendAway, type Village } from './api/client'
import { army } from './format'
import { tr } from './i18n/tr'
import { useAction } from './useAction'

interface Props {
  village: Village
  reload: () => Promise<void>
}

/** Troops of this village standing in other villages, and other villages' troops standing in this one. */
export default function StationedSection({ village, reload }: Props) {
  const { error, busy, run } = useAction(reload)
  return (
    <>
      <h3>{tr.troopsAbroad}</h3>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {village.abroad.length === 0 ? (
        <p>{tr.nothingAbroad}</p>
      ) : (
        <ul className="rows">
          {village.abroad.map((standing) => (
            <li key={standing.id}>
              <span>
                {standing.villageName} ({standing.x}|{standing.y})
                <br />
                <small>{army(standing.units)}</small>
              </span>
              <button type="button" disabled={busy} onClick={() => run(() => callBack(village.id, Number(standing.id)))}>
                {tr.callBack}
              </button>
            </li>
          ))}
        </ul>
      )}
      <h3>{tr.troopsHosted}</h3>
      {village.hosting.length === 0 ? (
        <p>{tr.nobodyHosted}</p>
      ) : (
        <ul className="rows">
          {village.hosting.map((guest) => (
            <li key={guest.id}>
              <span>
                {guest.villageName} ({guest.x}|{guest.y})
                <br />
                <small>{army(guest.units)}</small>
              </span>
              <button type="button" disabled={busy} onClick={() => run(() => sendAway(village.id, Number(guest.id)))}>
                {tr.sendAway}
              </button>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}
