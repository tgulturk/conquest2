import { useCallback, useEffect, useState } from 'react'
import { errorText } from '../errorText'
import { useData } from '../useData'

/** Data that is fetched again every few seconds, and on demand. */
export function useLive<T>(fetch: () => Promise<T>, key: string) {
  const [version, setVersion] = useState(0)
  const reload = useCallback(() => setVersion((v) => v + 1), [])
  useEffect(() => {
    const timer = setInterval(reload, 5000)
    return () => clearInterval(timer)
  }, [reload])
  return { ...useData(fetch, key, version), reload }
}

export function useCommand(reload: () => void) {
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  /** True when the command went through. */
  async function run(command: () => Promise<void>): Promise<boolean> {
    setBusy(true)
    setError('')
    let succeeded = true
    try {
      await command()
    } catch (caught) {
      succeeded = false
      setError(errorText(caught))
    }
    reload()
    // What was only made due now is applied by the worker, which looks once a second.
    setTimeout(reload, 1500)
    setBusy(false)
    return succeeded
  }

  return { error, busy, run }
}

export const dateTime = (value: string) => new Date(value).toLocaleString('tr-TR')
