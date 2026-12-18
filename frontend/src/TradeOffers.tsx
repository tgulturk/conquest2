import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import {
  acceptTradeOffer,
  createTradeOffer,
  getTradeOffers,
  withdrawTradeOffer,
  type TradeOffer,
  type Village,
} from './api/client'
import { errorText } from './errorText'
import { duration } from './format'
import { tr } from './i18n/tr'
import Notice from './Notice'
import { useAction } from './useAction'

export type Kind = 'Wood' | 'Clay' | 'Iron'

const names: Record<string, string> = { Wood: tr.wood, Clay: tr.clay, Iron: tr.iron }

const part = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 2 })

/** The two amounts against each other, in the order they are shown, with the smaller one as 1. */
function ratioOf(left: number | string, right: number | string) {
  const smaller = Math.min(Number(left), Number(right))
  return smaller > 0 ? `${part.format(Number(left) / smaller)} : ${part.format(Number(right) / smaller)}` : '—'
}

function Ratio({ left, right }: { left: number | string; right: number | string }) {
  return (
    <span className="offer-ratio">
      <i aria-hidden="true">⇄</i>
      {ratioOf(left, right)}
    </span>
  )
}

function Goods({ label, kind, amount }: { label: string; kind: string; amount: number | string }) {
  return (
    <span className="offer-goods">
      <small>{label}</small>
      <span>
        <img src={`/assets/hud/icon-${kind.toLowerCase()}.webp`} alt={names[kind]} title={names[kind]} />
        <b>{amount}</b>
      </span>
    </span>
  )
}

type Sort = 'newest' | 'ratio' | 'time'

const sorts: Record<Sort, { label: string; compare: (a: TradeOffer, b: TradeOffer) => number }> = {
  // The server lists the newest first, and sorting keeps the order of equals.
  newest: { label: tr.sortNewest, compare: () => 0 },
  // Most received for each unit paid.
  ratio: {
    label: tr.sortRatio,
    compare: (a, b) => Number(b.giveAmount) / Number(b.wantAmount) - Number(a.giveAmount) / Number(a.wantAmount),
  },
  time: { label: tr.sortTime, compare: (a, b) => Number(a.travelSeconds) - Number(b.travelSeconds) },
}

/** One resource to filter by, or none: pressing the chosen one again lets everything through. */
export function Filter({ label, value, onChange }: { label: string; value: Kind | null; onChange: (kind: Kind | null) => void }) {
  return (
    <div className="offer-filter" role="group" aria-label={label}>
      <small>{label}</small>
      <span>
        {(Object.keys(names) as Kind[]).map((key) => (
          <button
            key={key}
            type="button"
            title={names[key]}
            aria-label={names[key]}
            aria-pressed={key === value}
            onClick={() => onChange(key === value ? null : key)}
          >
            <img src={`/assets/hud/icon-${key.toLowerCase()}.webp`} alt="" />
          </button>
        ))}
      </span>
    </div>
  )
}

interface Props {
  village: Village
  reload: () => Promise<void>
  /** The village's own offers and the form for a new one, rather than other players' offers. */
  making: boolean
  onMake: () => void
}

/** The exchanges open on the market: making one, withdrawing one's own and accepting another player's. */
export default function TradeOffers({ village, reload, making, onMake }: Props) {
  const [offers, setOffers] = useState<TradeOffer[]>()
  const [loadError, setLoadError] = useState('')
  const [give, setGive] = useState<Kind>('Iron')
  const [want, setWant] = useState<Kind>('Clay')
  const [giveAmount, setGiveAmount] = useState('')
  const [wantAmount, setWantAmount] = useState('')
  const { error, busy, run, clear } = useAction(reload)
  const [pay, setPay] = useState<Kind | null>(null)
  const [get, setGet] = useState<Kind | null>(null)
  const [sort, setSort] = useState<Sort>('newest')

  // Fetched again together with the village, which changes with every offer made or taken here.
  useEffect(() => {
    let cancelled = false
    getTradeOffers(village.id).then(
      (result) => {
        if (cancelled) return
        setOffers(result)
        setLoadError('')
      },
      (caught: unknown) => !cancelled && setLoadError(errorText(caught)),
    )
    return () => {
      cancelled = true
    }
  }, [village])

  const mine = offers?.filter((offer) => offer.here) ?? []
  const others = offers?.filter((offer) => !offer.own) ?? []
  const shown = others
    .filter((offer) => (!pay || offer.want === pay) && (!get || offer.give === get))
    .sort(sorts[sort].compare)
  const side = (
    label: string,
    kind: Kind,
    setKind: (kind: Kind) => void,
    amount: string,
    setAmount: (value: string) => void,
  ) => (
    <div className="offer-side">
      {/* One of the three is always chosen here, so pressing it again changes nothing. */}
      <Filter label={label} value={kind} onChange={(chosen) => chosen && setKind(chosen)} />
      <input
        type="number"
        min="1"
        step="1"
        required
        aria-label={`${label}: ${tr.offerAmount}`}
        placeholder={tr.offerAmount}
        value={amount}
        onChange={(event) => setAmount(event.target.value)}
      />
    </div>
  )

  return (
    <>
      {(error || loadError) && (
        <Notice
          message={error || loadError}
          onClose={() => {
            clear()
            setLoadError('')
          }}
        />
      )}
      {making ? (
        <div className="market">
          <form
            className="market-card offer-form"
            onSubmit={(event) => {
              event.preventDefault()
              void run(async () => {
                await createTradeOffer(village.id, {
                  give,
                  giveAmount: Number(giveAmount),
                  want,
                  wantAmount: Number(wantAmount),
                })
                setGiveAmount('')
                setWantAmount('')
              })
            }}
          >
            <div className="offer-fields">
              <div>
                {side(tr.offerGive, give, setGive, giveAmount, setGiveAmount)}
                {side(tr.offerWant, want, setWant, wantAmount, setWantAmount)}
              </div>
              <output className="offer-preview">
                <small>{tr.offerRatio}</small>
                <b>{ratioOf(giveAmount, wantAmount)}</b>
              </output>
            </div>
            {Number(giveAmount) > 0 && (
              <p className="market-summary">
                <span>
                  {tr.merchants}: <b>{Math.ceil(Number(giveAmount) / Number(village.merchants.capacity))}</b> /{' '}
                  {village.merchants.free}
                </span>
              </p>
            )}
            <button type="submit" className="primary" disabled={busy}>
              {tr.makeOffer}
            </button>
            <p className="market-hint">{tr.offerHint}</p>
          </form>
          <h4>{tr.myOffers}</h4>
          {offers && mine.length === 0 && <p className="market-hint">{tr.noMyOffers}</p>}
          {mine.length > 0 && (
            <ul className="offer-grid">
              {mine.map((offer) => (
                <li key={offer.id}>
                  <Goods label={tr.offerGive} kind={offer.give} amount={offer.giveAmount} />
                  <Goods label={tr.offerWant} kind={offer.want} amount={offer.wantAmount} />
                  <Ratio left={offer.giveAmount} right={offer.wantAmount} />
                  <button
                    type="button"
                    disabled={busy}
                    onClick={() => run(() => withdrawTradeOffer(village.id, Number(offer.id)))}
                  >
                    {tr.withdrawOffer}
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
      ) : (
        <div className="market">
          {offers && others.length === 0 && (
            <div className="offer-empty">
              <span aria-hidden="true">
                {['wood', 'clay', 'iron'].map((key) => (
                  <img key={key} src={`/assets/hud/icon-${key}.webp`} alt="" />
                ))}
              </span>
              <strong>{tr.noOtherOffers}</strong>
              <p>{tr.noOtherOffersHint}</p>
              <button type="button" onClick={onMake}>
                {tr.makeOffer}
              </button>
            </div>
          )}
          {others.length > 0 && (
            <div className="offer-filters">
              <Filter label={tr.filterPay} value={pay} onChange={setPay} />
              <Filter label={tr.filterGet} value={get} onChange={setGet} />
              <label className="offer-sort">
                <small>{tr.sortBy}</small>
                <select value={sort} onChange={(event) => setSort(event.target.value as Sort)}>
                  {(Object.keys(sorts) as Sort[]).map((key) => (
                    <option key={key} value={key}>
                      {sorts[key].label}
                    </option>
                  ))}
                </select>
              </label>
            </div>
          )}
          {others.length > 0 && shown.length === 0 && <p className="market-hint">{tr.noMatchingOffers}</p>}
          {shown.length > 0 && (
            <ul className="offer-list">
              {shown.map((offer) => (
                <li key={offer.id}>
                  <span className="offer-meta">
                    <Link to={`/oyuncu?ad=${encodeURIComponent(offer.player)}`}>{offer.player}</Link>
                    <small>
                      {offer.villageName} ({offer.x}|{offer.y})
                    </small>
                  </span>
                  <time className="offer-time">{duration(Number(offer.travelSeconds))}</time>
                  <Goods label={tr.offerGets} kind={offer.give} amount={offer.giveAmount} />
                  <Ratio left={offer.giveAmount} right={offer.wantAmount} />
                  <Goods label={tr.offerPays} kind={offer.want} amount={offer.wantAmount} />
                  <button
                    type="button"
                    className="primary"
                    disabled={busy}
                    onClick={() => run(() => acceptTradeOffer(village.id, Number(offer.id)))}
                  >
                    {tr.acceptOffer}
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </>
  )
}
