import { beat } from './api/client'

const interval = 60_000
const events = ['pointerdown', 'pointermove', 'keydown', 'wheel', 'touchstart'] as const

/**
 * Tells the server that someone is using the page: at once on the first touch after a quiet minute, so a
 * command right after it is never seen without a sign of a person, then at most once a minute while the
 * mouse, keyboard or screen keeps being used. Returns what stops it.
 */
export function startHeartbeat(): () => void {
  let touched = false
  let lastSent = Number.NEGATIVE_INFINITY

  const send = () => {
    touched = false
    lastSent = Date.now()
    beat().catch(() => {})
  }

  const touch = () => {
    if (document.hidden) return
    if (Date.now() - lastSent >= interval) send()
    else touched = true
  }

  for (const name of events) window.addEventListener(name, touch, { passive: true })

  const timer = window.setInterval(() => {
    if (touched && !document.hidden) send()
  }, interval)

  return () => {
    window.clearInterval(timer)
    for (const name of events) window.removeEventListener(name, touch)
  }
}
