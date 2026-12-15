import { HubConnectionBuilder, HttpTransportType, LogLevel } from '@microsoft/signalr'
import { useCallback, useEffect, useRef, useState } from 'react'
import { getVillages, type Village } from './api/client'
import { errorText } from './errorText'

/**
 * The player's villages, fetched again whenever the server says one changed, and the seconds that
 * have passed since, so that the browser can run the counters itself.
 */
export function useVillages() {
  const [data, setData] = useState<{ villages: Village[]; at: number }>()
  const [now, setNow] = useState(() => performance.now())
  const [error, setError] = useState('')
  const latest = useRef(0)

  const reload = useCallback(() => {
    const request = ++latest.current
    return getVillages().then(
      (villages) => {
        // An older answer arriving late must not replace a newer one.
        if (request !== latest.current) return
        const at = performance.now()
        setData({ villages, at })
        setNow(at)
        setError('')
      },
      (caught: unknown) => setError(errorText(caught)),
    )
  }, [])

  useEffect(() => {
    void reload()

    // WebSockets only: negotiating first would be a POST, and the server checks the page's origin.
    const hub = new HubConnectionBuilder()
      .withUrl('/hubs/game', { transport: HttpTransportType.WebSockets, skipNegotiation: true })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()
    hub.on('villageChanged', () => void reload())
    hub.on('messageReceived', () => void reload())
    hub.on('clanChanged', () => void reload())
    hub.onreconnected(() => void reload())
    const started = hub.start().catch(() => {})

    const timer = setInterval(() => setNow(performance.now()), 1000)

    return () => {
      clearInterval(timer)
      void started.then(() => hub.stop())
    }
  }, [reload])

  const elapsed = data ? Math.max(0, (now - data.at) / 1000) : 0

  // A finished countdown is fetched again, in case the notification did not arrive.
  const finished =
    data?.villages.some((v) =>
      [
        ...v.queue.map((o) => o.secondsLeft),
        ...v.training.map((o) => o.nextSecondsLeft),
        ...v.movements.map((m) => m.secondsLeft),
        ...v.trades.map((t) => t.secondsLeft),
        ...(v.research ? [v.research.secondsLeft] : []),
      ].some((left) => Number(left) <= elapsed),
    ) ?? false
  useEffect(() => {
    if (!finished) return
    const retry = setTimeout(() => void reload(), 1500)
    return () => clearTimeout(retry)
  }, [finished, data, reload])

  return { villages: data?.villages, loadedAt: data?.at, elapsed, error, reload }
}
