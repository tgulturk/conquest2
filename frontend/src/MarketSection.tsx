import { recallTrade, type Village } from './api/client'
import { amounts, duration } from './format'
import { tr } from './i18n/tr'
import TradeForm from './TradeForm'
import { useAction } from './useAction'

interface Props {
  village: Village
  others: Village[]
  elapsed: number
  reload: () => Promise<void>
}

const kinds: Record<string, string> = {
  Outgoing: tr.tradeOutgoing,
  Returning: tr.tradeReturning,
  Incoming: tr.tradeIncoming,
}

export default function MarketSection({ village, others, elapsed, reload }: Props) {
  const { error, busy, run } = useAction(reload)
  const total = Number(village.merchants.total)

  return (
    <>
      <h3>{tr.merchantsTitle}</h3>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {village.trades.length === 0 ? (
        total > 0 && <p>{tr.noTrades}</p>
      ) : (
        <ul className="rows">
          {village.trades.map((trip) => (
            <li key={trip.id}>
              <span>
                {kinds[trip.kind]} · {trip.villageName} ({trip.x}|{trip.y})
                <br />
                <time>{duration(Math.max(0, Number(trip.secondsLeft) - elapsed))}</time>
                {Object.values(trip.cargo).some((amount) => Number(amount) > 0) && (
                  <small> · {amounts(trip.cargo)}</small>
                )}
              </span>
              {Number(trip.recallSecondsLeft) > elapsed && (
                <button type="button" disabled={busy} onClick={() => run(() => recallTrade(village.id, Number(trip.id)))}>
                  {tr.recall}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}

      {total === 0 ? (
        <p>{tr.noMarket}</p>
      ) : (
        <>
          <div className="report-line merchants">
            <span>{tr.merchants}</span>
            <span>
              <b>{village.merchants.free}</b> / {total}
            </span>
          </div>
          <TradeForm village={village} others={others} reload={reload} />
        </>
      )}
    </>
  )
}
