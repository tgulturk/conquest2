import { useEffect, useState } from 'react'
import { getLaunch } from './api/client'
import { tr } from './i18n/tr'

/** The whole screen until the game opens. Reloads by itself once the server says it is open. */
export default function Countdown({ at }: { at: string }) {
  const target = new Date(at).getTime()
  const [now, setNow] = useState(Date.now())
  const left = Math.max(0, target - now)

  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(timer)
  }, [])

  // The server's clock decides, not this one: ask once the time is up, and again until it agrees.
  useEffect(() => {
    if (left > 0) return
    const timer = setInterval(() => {
      getLaunch().then(
        (state) => state.open && window.location.reload(),
        () => {},
      )
    }, 2000)
    return () => clearInterval(timer)
  }, [left])

  const total = Math.floor(left / 1000)
  const parts = [
    [Math.floor(total / 86400), tr.launch.days],
    [Math.floor((total % 86400) / 3600), tr.launch.hours],
    [Math.floor((total % 3600) / 60), tr.launch.minutes],
    [total % 60, tr.launch.seconds],
  ] as const

  return (
    <main className="card splash countdown">
      <img className="card-logo" src="/assets/logo-small.webp" alt="Conquest" />
      <h1>{tr.launch.title}</h1>
      <p className="countdown-subtitle">{tr.launch.subtitle}</p>
      <p className="countdown-date">
        <time dateTime={at}>{new Date(at).toLocaleString('tr-TR', { dateStyle: 'long', timeStyle: 'short', timeZone: 'Europe/Istanbul' })}</time>
        <small>{tr.launch.timeZone}</small>
      </p>
      <div className="countdown-parts" role="timer" aria-live="off">
        {parts.map(([value, label]) => (
          <div key={label}>
            <strong>{String(value).padStart(2, '0')}</strong>
            <span>{label}</span>
          </div>
        ))}
      </div>
    </main>
  )
}
