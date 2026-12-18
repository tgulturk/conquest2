import { useState } from 'react'
import { errorText } from './errorText'

/** Runs a command, fetches the village again, and keeps what went wrong for showing. */
export function useAction(reload: () => Promise<void>) {
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function run(action: () => Promise<void>) {
    setBusy(true)
    setError('')
    try {
      await action()
    } catch (caught) {
      setError(errorText(caught))
    }
    await reload()
    setBusy(false)
  }

  return { error, busy, run, clear: () => setError('') }
}
