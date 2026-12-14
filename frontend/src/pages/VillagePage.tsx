import { useState } from 'react'
import { errorText } from '../errorText'
import { tr } from '../i18n/tr'
import Reports from '../Reports'
import { useVillages } from '../useVillages'
import VillageView from '../VillageView'

export default function VillagePage({ onLogout }: { onLogout: () => Promise<void> }) {
  const { villages, loadedAt, elapsed, error, reload } = useVillages()
  const [logoutError, setLogoutError] = useState('')
  const message = logoutError || error

  return (
    <main>
      <header>
        <h1>{tr.title}</h1>
        <button type="button" onClick={() => onLogout().catch((caught: unknown) => setLogoutError(errorText(caught)))}>
          {tr.logout}
        </button>
      </header>
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
      {!villages && !message && <p>{tr.loading}</p>}
      {villages?.map((village) => (
        <VillageView key={village.id} village={village} elapsed={elapsed} reload={reload} />
      ))}
      {villages && <Reports loadedAt={loadedAt} />}
    </main>
  )
}
