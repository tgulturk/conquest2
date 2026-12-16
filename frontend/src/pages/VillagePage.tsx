import { lazy, Suspense, useState } from 'react'
import { NavLink, useLocation, useNavigate, useSearchParams } from 'react-router'
import { getNotices } from '../api/client'
import { errorText } from '../errorText'
import { tr } from '../i18n/tr'
import Popup from '../Popup'
import Clan from '../Clan'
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

const titles: Record<string, string> = {
  '/harita': tr.map,
  '/genel-bakis': tr.overview,
  '/raporlar': tr.reports,
  '/mesajlar': tr.messages,
  '/siralama': tr.rankings,
  '/klan': tr.clan,
  '/ayarlar': tr.settings,
}

function showActiveTab(menu: HTMLElement | null) {
  const tab = menu?.querySelector<HTMLElement>('a.active')
  if (menu && tab) menu.scrollLeft = tab.offsetLeft - menu.offsetLeft - (menu.clientWidth - tab.offsetWidth) / 2
}

export default function VillagePage({ onLogout }: { onLogout: () => Promise<void> }) {
  const { villages, loadedAt, elapsed, error, reload } = useVillages()
  const [logoutError, setLogoutError] = useState('')
  const message = logoutError || error
  const page = useLocation().pathname
  const [params] = useSearchParams()
  const navigate = useNavigate()

  const notices = useData(getNotices, 'notices', loadedAt).data
  const village = villages?.find((v) => v.id === params.get('koy')) ?? villages?.[0]
  const title = titles[page]
  const badge = (count: number | string | undefined) => Number(count) > 0 && <b> ({count})</b>
  const closePage = () => navigate(village ? `/?koy=${village.id}` : '/')
  const query = village ? `?koy=${village.id}` : ''

  // On a phone the tabs scroll sideways, and the open one may start off the screen.
  const menu = (
    <nav key={page} ref={showActiveTab} className="pop-menu" aria-label={tr.menu}>
      <NavLink to={`/harita${query}`}>{tr.map}</NavLink>
      <NavLink to={`/genel-bakis${query}`}>{tr.overview}</NavLink>
      <NavLink to={`/raporlar${query}`}>
        {tr.reports}
        {badge(notices?.reports)}
      </NavLink>
      <NavLink to={`/mesajlar${query}`}>
        {tr.messages}
        {badge(notices?.messages)}
      </NavLink>
      <NavLink to={`/siralama${query}`}>{tr.rankings}</NavLink>
      <NavLink to={`/klan${query}`}>
        {tr.clan}
        {badge(notices?.clan)}
      </NavLink>
      <NavLink to={`/ayarlar${query}`}>{tr.settings}</NavLink>
      <button type="button" className="logout" onClick={() => onLogout().catch((caught: unknown) => setLogoutError(errorText(caught)))}>
        {tr.logout}
      </button>
    </nav>
  )

  return (
    <main className="shell immersive">
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
      {!villages && !message && <p>{tr.loading}</p>}
      {village && (
        <VillageView
          key={village.id}
          village={village}
          others={villages?.filter((other) => other.id !== village.id) ?? []}
          villages={villages ?? []}
          elapsed={elapsed}
          reload={reload}
        />
      )}
      {villages && page === '/harita' && (
        <Suspense fallback={<p className="map-loading">{tr.loading}</p>}>
          <MapView villages={villages} loadedAt={loadedAt} reload={reload} onBack={closePage} />
        </Suspense>
      )}
      {villages && title && page !== '/harita' && (
        <Popup title={title} menu={menu} onClose={closePage}>
          {page === '/genel-bakis' && <Overview villages={villages} elapsed={elapsed} />}
          {page === '/raporlar' && <Reports loadedAt={loadedAt} reload={reload} />}
          {page === '/mesajlar' && <Messages loadedAt={loadedAt} reload={reload} />}
          {page === '/siralama' && <Rankings loadedAt={loadedAt} />}
          {page === '/klan' && <Clan loadedAt={loadedAt} reload={reload} />}
          {page === '/ayarlar' && <Settings loadedAt={loadedAt} reload={reload} />}
        </Popup>
      )}
    </main>
  )
}
