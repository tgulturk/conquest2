import { beat } from './api/client'

const interval = 60_000
const events = ['pointerdown', 'pointermove', 'keydown', 'wheel', 'touchstart'] as const

/**
 * Once a minute, if the mouse, keyboard or screen was used since the last time, tells the server.
 * Returns what stops it.
 */
export function startHeartbeat(): () => void {
  let touched = false
  const touch = () => {
    touched = true
  }

  for (const name of events) window.addEventListener(name, touch, { passive: true })

  const timer = window.setInterval(() => {
    if (!touched || document.hidden) return
    touched = false
    beat().catch(() => {})
  }, interval)

  return () => {
    window.clearInterval(timer)
    for (const name of events) window.removeEventListener(name, touch)
  }
}
