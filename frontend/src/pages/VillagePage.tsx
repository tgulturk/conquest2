import { lazy, Suspense, useState } from 'react'
import { NavLink, useLocation, useNavigate, useSearchParams } from 'react-router'
import { getNotices } from '../api/client'
import { errorText } from '../errorText'
import { tr } from '../i18n/tr'
import Messages from '../Messages'
import Overview from '../Overview'
import Rankings from '../Rankings'
import Reports from '../Reports'
import Settings from '../Settings'
import { useData } from '../useData'
import { useVillages } from '../useVillages'
import VillageView from '../VillageView'

// PixiJS is large, and only the map needs it.
const MapView = lazy(() => import('../MapView'))

export default function VillagePage({ onLogout }: { onLogout: () => Promise<void> }) {
  const { villages, loadedAt, elapsed, error, reload } = useVillages()
  const [logoutError, setLogoutError] = useState('')
  const message = logoutError || error
  const page = useLocation().pathname
  const [params] = useSearchParams()
  const navigate = useNavigate()
  const notices = useData(getNotices, 'notices', loadedAt).data
  const village = villages?.find((v) => v.id === params.get('koy')) ?? villages?.[0]
  const badge = (count: number | string | undefined) => Number(count) > 0 && <b> ({count})</b>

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
        <NavLink to="/genel-bakis">{tr.overview}</NavLink>
        <NavLink to="/raporlar">
          {tr.reports}
          {badge(notices?.reports)}
        </NavLink>
        <NavLink to="/mesajlar">
          {tr.messages}
          {badge(notices?.messages)}
        </NavLink>
        <NavLink to="/siralama">{tr.rankings}</NavLink>
        <NavLink to="/ayarlar">{tr.settings}</NavLink>
      </nav>
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
      {!villages && !message && <p>{tr.loading}</p>}
      {villages && page === '/harita' && (
        <Suspense fallback={<p>{tr.loading}</p>}>
          <MapView villages={villages} loadedAt={loadedAt} reload={reload} />
        </Suspense>
      )}
      {villages && page === '/genel-bakis' && <Overview villages={villages} elapsed={elapsed} />}
      {villages && page === '/raporlar' && <Reports loadedAt={loadedAt} reload={reload} />}
      {villages && page === '/mesajlar' && <Messages loadedAt={loadedAt} reload={reload} />}
      {villages && page === '/siralama' && <Rankings loadedAt={loadedAt} />}
      {villages && page === '/ayarlar' && <Settings loadedAt={loadedAt} reload={reload} />}
      {village && page === '/' && (
        <>
          {villages && villages.length > 1 && (
            <label>
              {tr.village}
              <select value={village.id} onChange={(event) => navigate(`/?koy=${event.target.value}`)}>
                {villages.map((v) => (
                  <option key={v.id} value={v.id}>
                    {v.name} ({v.x}|{v.y})
                  </option>
                ))}
              </select>
            </label>
          )}
          <VillageView
            key={village.id}
            village={village}
            others={villages?.filter((other) => other.id !== village.id) ?? []}
            elapsed={elapsed}
            reload={reload}
          />
        </>
      )}
    </main>
  )
}
