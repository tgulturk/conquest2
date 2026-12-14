import { useEffect, useState } from 'react'
import { getHealth } from './api/client'
import { tr } from './i18n/tr'

export default function App() {
  const [message, setMessage] = useState<string>(tr.checking)

  useEffect(() => {
    const controller = new AbortController()

    getHealth(controller.signal)
      .then((health) => setMessage(health.database === 'ok' ? tr.healthy : tr.databaseDown))
      .catch(() => {
        if (!controller.signal.aborted) setMessage(tr.serverDown)
      })

    return () => controller.abort()
  }, [])

  return (
    <main>
      <h1>{tr.title}</h1>
      <p>{message}</p>
    </main>
  )
}
