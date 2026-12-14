import { recall, type Village } from './api/client'
import AttackForm from './AttackForm'
import { amounts, army, duration } from './format'
import { tr } from './i18n/tr'
import { useAction } from './useAction'

interface Props {
  village: Village
  elapsed: number
  reload: () => Promise<void>
}

const kinds: Record<string, string> = { Outgoing: tr.outgoing, Returning: tr.returning, Incoming: tr.incoming }

export default function MarchSection({ village, elapsed, reload }: Props) {
  const { error, busy, run } = useAction(reload)
  return (
    <>
      <h3>{tr.movements}</h3>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {village.movements.length === 0 ? (
        <p>{tr.noMovements}</p>
      ) : (
        <ul className="rows">
          {village.movements.map((march) => (
            <li key={march.id}>
              <span>
                {kinds[march.kind]} · {march.villageName} ({march.x}|{march.y})
                <br />
                <time>{duration(Math.max(0, Number(march.secondsLeft) - elapsed))}</time>
                {march.units && <small> · {army(march.units)}</small>}
                {march.loot && (
                  <small>
                    {' '}
                    · {tr.loot}: {amounts(march.loot)}
                  </small>
                )}
              </span>
              {Number(march.recallSecondsLeft) > elapsed && (
                <button type="button" disabled={busy} onClick={() => run(() => recall(village.id, Number(march.id)))}>
                  {tr.recall}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}

      {village.units.some((unit) => Number(unit.home) > 0) && (
        <>
          <h3>{tr.attack}</h3>
          <AttackForm village={village} reload={reload} />
        </>
      )}
    </>
  )
}
