import { lazy, Suspense, useEffect, useState } from 'react'
import { NavLink, useLocation, useNavigate, useSearchParams } from 'react-router'
import { getNotices } from '../api/client'
import Asset from '../Asset'
import { navPictures } from '../assets'
import { errorText } from '../errorText'
import { tr } from '../i18n/tr'
import TopBar from '../TopBar'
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

/** Shown inside a menu slot until its picture is there. */
const navDrawings: Record<keyof typeof navPictures, string> = {
  village: 'M3 11 12 3l9 8v10h-6v-6H9v6H3z',
  map: 'M3 5l6-2 6 2 6-2v16l-6 2-6-2-6 2zM9 3v16M15 5v16',
  overview: 'M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z',
  reports: 'M6 3h9l4 4v14H6zM9 10h7M9 14h7M9 18h4',
  messages: 'M3 6h18v13H3zM3 6l9 7 9-7',
  rankings: 'M7 4h10v5a5 5 0 0 1-10 0zM12 14v4M7 21h10',
  clan: 'M12 3l8 3v6c0 5-4 8-8 9-4-1-8-4-8-9V6z',
  settings: 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8zM12 2v4M12 18v4M2 12h4M18 12h4M5 5l3 3M16 16l3 3M19 5l-3 3M8 16l-3 3',
}

export default function VillagePage({ onLogout }: { onLogout: () => Promise<void> }) {
  const { villages, loadedAt, elapsed, error, reload } = useVillages()
  const [logoutError, setLogoutError] = useState('')
  const message = logoutError || error
  const page = useLocation().pathname
  const [params, setParams] = useSearchParams()
  const settingsOpen = page === '/' && params.get('ayarlar') === '1'
  const closeSettings = () =>
    setParams((old) => {
      old.delete('ayarlar')
      return old
    })
  const navigate = useNavigate()
  useEffect(() => {
    if (!settingsOpen) return
    const onKey = (event: KeyboardEvent) => event.key === 'Escape' && closeSettings()
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  })

  const notices = useData(getNotices, 'notices', loadedAt).data
  const village = villages?.find((v) => v.id === params.get('koy')) ?? villages?.[0]
  // The village alone fills the screen; the other pages are reached from the menu in the settings popup.
  const immersive = !!village && page === '/' && !params.get('bina')
  const badge = (count: number | string | undefined) => Number(count) > 0 && <b> ({count})</b>

  const link = (to: string, key: keyof typeof navPictures, label: string, count?: number | string, className?: string) => (
    <NavLink to={to} end className={({ isActive }) => [isActive && 'active', className].filter(Boolean).join(' ')}>
      <Asset picture={navPictures[key]}>
        <svg viewBox="0 0 24 24">
          <path d={navDrawings[key]} />
        </svg>
      </Asset>
      <span>{label}</span>
      {badge(count)}
    </NavLink>
  )

  return (
    <main className={immersive ? 'shell immersive' : 'shell'}>
      <TopBar
        village={village}
        villages={villages ?? []}
        elapsed={elapsed}
        notices={notices}
        onSelect={(id) => navigate(`${page}?koy=${id}`)}
        onLogout={() => onLogout().catch((caught: unknown) => setLogoutError(errorText(caught)))}
      />
      <nav className="menu" aria-label={tr.menu}>
        {link('/', 'village', tr.village)}
        {link('/harita', 'map', tr.map)}
        {link('/genel-bakis', 'overview', tr.overview)}
        {link('/raporlar', 'reports', tr.reports, notices?.reports, 'lg:hidden!')}
        {link('/mesajlar', 'messages', tr.messages, notices?.messages, 'lg:hidden!')}
        <button type="button" disabled title={tr.soon} className="lg:hidden!">
          <Asset picture={navPictures.clan}>
            <svg viewBox="0 0 24 24">
              <path d={navDrawings.clan} />
            </svg>
          </Asset>
          <span>{tr.clan}</span>
        </button>
        {link('/siralama', 'rankings', tr.rankings)}
        {link('/ayarlar', 'settings', tr.settings)}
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
      {villages && page !== '/' && page !== '/harita' && (
        <div className="panel">
          {page === '/genel-bakis' && <Overview villages={villages} elapsed={elapsed} />}
          {page === '/raporlar' && <Reports loadedAt={loadedAt} reload={reload} />}
          {page === '/mesajlar' && <Messages loadedAt={loadedAt} reload={reload} />}
          {page === '/siralama' && <Rankings loadedAt={loadedAt} />}
          {page === '/ayarlar' && <Settings loadedAt={loadedAt} reload={reload} />}
        </div>
      )}
      {villages && settingsOpen && (
        <div className="modal-back" onClick={closeSettings}>
          <div className="modal" role="dialog" aria-modal="true" aria-label={tr.settings} onClick={(event) => event.stopPropagation()}>
            <button type="button" className="modal-close" aria-label={tr.close} onClick={closeSettings}>
              ×
            </button>
            <div className="modal-menu">
              <nav aria-label={tr.menu}>
                <NavLink to={`/harita?koy=${village?.id}`}>{tr.map}</NavLink>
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
                <button type="button" onClick={() => onLogout().catch((caught: unknown) => setLogoutError(errorText(caught)))}>
                  {tr.logout}
                </button>
              </nav>
            </div>
            <Settings loadedAt={loadedAt} reload={reload} />
          </div>
        </div>
      )}
      {village && page === '/' && (
        <>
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
