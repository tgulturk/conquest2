import { useEffect, useRef } from 'react'
import { tr } from './i18n/tr'

interface Props {
  message: string
  /**
   * Called when the notice is closed, by hand or when it has been shown long enough. Without it the notice stays,
   * as one about a page that did not load does.
   */
  onClose?: () => void
  /** Milliseconds before it goes by itself; 0 keeps it until it is closed. */
  seconds?: number
  /** A refusal (default) or a good result, such as the confirmation that something was sent. */
  tone?: 'bad' | 'good'
}

/** Tells a player why a command was refused: a warning card, where the player is looking, that goes away. */
export default function Notice({ message, onClose, seconds = 7, tone = 'bad' }: Props) {
  // The page re-renders every second for its countdowns, so the latest callback is kept aside and does not
  // restart the timer.
  const close = useRef(onClose)
  useEffect(() => {
    close.current = onClose
  })
  useEffect(() => {
    if (seconds <= 0 || !close.current) return
    const timer = setTimeout(() => close.current?.(), seconds * 1000)
    return () => clearTimeout(timer)
  }, [message, seconds])

  return (
    <div className={tone === 'good' ? 'notice good' : 'notice'} role={tone === 'good' ? 'status' : 'alert'} key={message}>
      <svg viewBox="0 0 24 24" aria-hidden="true">
        {tone === 'good' ? <path d="M4.5 12.5l5 5 10-11" /> : <path d="M12 3.2 2.6 19.5h18.8zM12 9.5v4.6M12 16.6v.1" />}
      </svg>
      <span>{message}</span>
      {onClose && (
        <button type="button" aria-label={tr.close} onClick={onClose}>
          ×
        </button>
      )}
    </div>
  )
}
