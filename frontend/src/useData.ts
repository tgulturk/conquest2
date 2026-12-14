import { useEffect, useState } from 'react'
import { errorText } from './errorText'

/**
 * Fetches when the key or the version changes. The version is the time the villages were loaded, which
 * moves whenever the server says something happened, and after every action.
 */
export function useData<T>(fetch: () => Promise<T>, key: string, version: number | undefined) {
  const [result, setResult] = useState<{ key: string; data?: T; error: string }>()

  useEffect(() => {
    let current = true
    fetch().then(
      (data) => current && setResult({ key, data, error: '' }),
      (caught: unknown) => current && setResult({ key, error: errorText(caught) }),
    )
    return () => {
      current = false
    }
    // The fetcher is made anew on every render; the key says what it fetches.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key, version])

  // What was fetched for another key is not shown while the new one is on its way.
  return result?.key === key ? result : { key, data: undefined, error: '' }
}
