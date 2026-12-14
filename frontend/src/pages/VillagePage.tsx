import { lazy, Suspense, useState } from 'react'
import { NavLink, useLocation } from 'react-router'
import { errorText } from '../errorText'
import { tr } from '../i18n/tr'
import Reports from '../Reports'
import { useVillages } from '../useVillages'
import VillageView from '../VillageView'

// PixiJS is large, and only the map needs it.
const MapView = lazy(() => import('../MapView'))

export default function VillagePage({ onLogout }: { onLogout: () => Promise<void> }) {
  const { villages, loadedAt, elapsed, error, reload } = useVillages()
  const [logoutError, setLogoutError] = useState('')
  const message = logoutError || error
  const onMap = useLocation().pathname === '/harita'

  return (
    <main>
      <header>
        <h1>{tr.title}</h1>
        <button type="button" onClick={() => onLogout().catch((caught: unknown) => setLogoutError(errorText(caught)))}>
          {tr.logout}
        </button>
      </header>
      <nav className="tabs">
        <NavLink to="/" end>
          {tr.village}
        </NavLink>
        <NavLink to="/harita">{tr.map}</NavLink>
      </nav>
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
      {!villages && !message && <p>{tr.loading}</p>}
      {villages && onMap && (
        <Suspense fallback={<p>{tr.loading}</p>}>
          <MapView villages={villages} loadedAt={loadedAt} reload={reload} />
        </Suspense>
      )}
      {!onMap &&
        villages?.map((village) => (
          <VillageView
            key={village.id}
            village={village}
            others={villages.filter((other) => other.id !== village.id)}
            elapsed={elapsed}
            reload={reload}
          />
        ))}
      {villages && !onMap && <Reports loadedAt={loadedAt} />}
    </main>
  )
}
