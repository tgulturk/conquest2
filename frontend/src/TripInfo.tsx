import type { ReactNode } from 'react'
import { duration } from './format'
import { tr } from './i18n/tr'

interface Props {
  /** Seconds the way takes; nothing is drawn for a way that has none. */
  seconds: number
  children?: ReactNode
}

/** What a march or a delivery will take, as a small card in the style of the market's merchant card. */
export default function TripInfo({ seconds, children }: Props) {
  return (
    <div className="trip-info">
      {children}
      <span className="trip-time">
        <svg viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
          <circle cx="12" cy="12" r="9" />
          <path d="M12 7v5l3 2" />
        </svg>
        <small>{tr.travelTime}</small>
        <b>{duration(seconds)}</b>
      </span>
    </div>
  )
}
