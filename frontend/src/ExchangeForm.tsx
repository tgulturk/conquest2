import { useState } from 'react'
import { exchangeResources, type Village } from './api/client'
import { duration } from './format'
import { tr } from './i18n/tr'
import { Filter, type Kind } from './TradeOffers'
import { useAction } from './useAction'

interface Props {
  village: Village
  reload: () => Promise<void>
}

/** Swaps one resource for another with the trade ministry, at the rate the admin set. */
export default function ExchangeForm({ village, reload }: Props) {
  const { error, busy, run } = useAction(reload)
  const [give, setGive] = useState<Kind>('Wood')
  const [want, setWant] = useState<Kind>('Iron')
  const [amount, setAmount] = useState('')
  const exchange = village.merchants.exchange

  if (!exchange?.enabled) return <p className="market-hint">{tr.ministryClosed}</p>

  const minimum = Number(exchange.minimum)
  const rate = Number(exchange.rate)
  const asked = Math.floor(Number(amount)) || 0
  const cost = Math.ceil(asked * rate - 1e-9)
  const needed = Math.ceil(cost / Number(village.merchants.capacity))
  // Nothing to swap for itself: choosing the kind that is already on the other side turns the two around.
  const choose = (side: 'give' | 'want') => (kind: Kind | null) => {
    if (!kind) return
    if (side === 'give') {
      if (kind === want) setWant(give)
      setGive(kind)
    } else {
      if (kind === give) setGive(want)
      setWant(kind)
    }
  }

  return (
    <div className="market">
      <form
        className="market-card offer-form"
        onSubmit={(event) => {
          event.preventDefault()
          void run(async () => {
            await exchangeResources(village.id, { give, want, wantAmount: asked })
            setAmount('')
          })
        }}
      >
        <div className="offer-fields">
          <div>
            <div className="offer-side">
              <Filter label={tr.ministryGet} value={want} onChange={choose('want')} />
              <input
                type="number"
                min={minimum}
                step="1"
                required
                aria-label={`${tr.ministryGet}: ${tr.offerAmount}`}
                placeholder={`${tr.ministryMinimum} ${minimum}`}
                value={amount}
                onChange={(event) => setAmount(event.target.value)}
              />
            </div>
            <div className="offer-side">
              <Filter label={tr.ministryPay} value={give} onChange={choose('give')} />
              <output className="offer-computed" aria-label={`${tr.ministryPay}: ${tr.offerAmount}`}>
                {asked > 0 ? cost : '—'}
              </output>
            </div>
          </div>
          <output className="offer-preview">
            <small>{tr.offerRatio}</small>
            <b>{`${new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 2 }).format(rate)} : 1`}</b>
          </output>
        </div>
        {asked > 0 && (
          <p className="market-summary">
            <span>
              {tr.merchants}: <b>{needed}</b> / {village.merchants.free}
            </span>
            <span>
              {tr.ministryTime}: <b>{duration(Number(exchange.seconds) * 2)}</b>
            </span>
          </p>
        )}
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
        <button type="submit" className="primary" disabled={busy || asked < minimum}>
          {tr.ministryExchange}
        </button>
        <p className="market-hint">{tr.ministryHint}</p>
      </form>
    </div>
  )
}
