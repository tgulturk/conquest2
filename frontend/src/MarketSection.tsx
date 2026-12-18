import { useState } from 'react'
import { recallTrade, type Village } from './api/client'
import { duration, resources } from './format'
import { tr } from './i18n/tr'
import ExchangeForm from './ExchangeForm'
import TradeForm from './TradeForm'
import TradeOffers from './TradeOffers'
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

/** What the merchants carry, one picture and number for each resource that is on board. */
function Cargo({ cargo }: { cargo: Village['trades'][number]['cargo'] }) {
  const loaded = resources.filter(([key]) => Math.floor(Number(cargo[key])) > 0)
  if (loaded.length === 0) return null
  return (
    <small className="trip-cargo">
      {loaded.map(([key, label]) => (
        <span key={key}>
          <img src={`/assets/hud/icon-${key}.webp`} alt={label} title={label} />
          <b>{Math.floor(Number(cargo[key]))}</b>
        </span>
      ))}
    </small>
  )
}

export default function MarketSection({ village, others, elapsed, reload }: Props) {
  const { error, busy, run } = useAction(reload)
  const total = Number(village.merchants.total)
  const [tab, setTab] = useState<'send' | 'offers' | 'offer' | 'ministry'>('send')
  const tabs = [
    ['send', tr.sendTab],
    ['offers', tr.offersTab],
    ['offer', tr.offerTab],
    ['ministry', tr.ministryTab],
  ] as const

  return (
    <>
      <h3>{tr.merchantsTitle}</h3>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <div className="merchant-card">
        {total > 0 && (
          <>
            <div className="merchant-count">
              <span>
                <b>{village.merchants.free}</b> / {total} {tr.merchantsFree}
              </span>
              {village.trades.length === 0 && <small>{tr.noTrades}</small>}
            </div>
            <div className="merchant-bar" aria-hidden="true">
              <i style={{ width: `${(Number(village.merchants.free) / total) * 100}%` }} />
            </div>
          </>
        )}
        {village.trades.length > 0 && (
          <ul className="merchant-trips">
            {village.trades.map((trip) => (
              <li key={trip.id}>
                <span>
                  {kinds[trip.kind]} · {trip.exchange ? tr.ministry : `${trip.villageName} (${trip.x}|${trip.y})`}
                  <Cargo cargo={trip.cargo} />
                </span>
                <time>{duration(Math.max(0, Number(trip.secondsLeft) - elapsed))}</time>
                {Number(trip.recallSecondsLeft) > elapsed && (
                  <button type="button" disabled={busy} onClick={() => run(() => recallTrade(village.id, Number(trip.id)))}>
                    {tr.recall}
                  </button>
                )}
              </li>
            ))}
          </ul>
        )}
      </div>

      {total === 0 ? (
        <p>{tr.noMarket}</p>
      ) : (
        <>
          <div className="subtabs">
            {tabs.map(([value, label]) => (
              <button key={value} type="button" aria-pressed={tab === value} onClick={() => setTab(value)}>
                {label}
              </button>
            ))}
          </div>
          {tab === 'send' ? (
            <TradeForm village={village} others={others} reload={reload} />
          ) : tab === 'ministry' ? (
            <ExchangeForm village={village} reload={reload} />
          ) : (
            <TradeOffers key={tab} village={village} reload={reload} making={tab === 'offer'} onMake={() => setTab('offer')} />
          )}
        </>
      )}
    </>
  )
}
