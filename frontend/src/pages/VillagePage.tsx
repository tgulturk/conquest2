import { lazy, Suspense, useState } from 'react'
import { NavLink, useLocation, useNavigate, useSearchParams } from 'react-router'
import { getNotices } from '../api/client'
import { errorText } from '../errorText'
import { tr } from '../i18n/tr'
import Popup from '../Popup'
import Clan from '../Clan'
import Messages from '../Messages'
import Overview from '../Overview'
import Profile from '../Profile'
import Rankings from '../Rankings'
import Reports from '../Reports'
import Settings from '../Settings'
import Splash from '../Splash'
import { useData } from '../useData'
import { useVillages } from '../useVillages'
import VillageView from '../VillageView'

const settingsTabs = ['profil', 'parola', 'eposta', 'girisler', 'hesap'] as const

// PixiJS is large, and only the map needs it.
const MapView = lazy(() => import('../MapView'))

const titles: Record<string, string> = {
  '/menu': tr.menu,
  '/harita': tr.map,
  '/genel-bakis': tr.overview,
  '/raporlar': tr.reports,
  '/mesajlar': tr.messages,
  '/siralama': tr.rankings,
  '/klan': tr.clan,
  '/ayarlar': tr.settings,
}

function showActiveTab(menu: HTMLElement | null) {
  const tab = menu?.querySelector<HTMLElement>('[aria-current]')
  if (menu && tab) menu.scrollLeft = tab.offsetLeft - menu.offsetLeft - (menu.clientWidth - tab.offsetWidth) / 2
}

export default function VillagePage({ onLogout }: { onLogout: () => Promise<void> }) {
  const { villages, loadedAt, elapsed, error, reload } = useVillages()
  const [logoutError, setLogoutError] = useState('')
  const message = logoutError || error
  const location = useLocation()
  const page = location.pathname
  const [params, setParams] = useSearchParams()
  const navigate = useNavigate()

  const notices = useData(getNotices, 'notices', loadedAt).data
  const village = villages?.find((v) => v.id === params.get('koy')) ?? villages?.[0]
  const player = page === '/oyuncu' ? params.get('ad') : null
  const title = player || titles[page]
  // A profile is opened from a list or a clan, and leads back there; the other windows come from the menu.
  const back = () => (player && location.key !== 'default' ? navigate(-1) : navigate(`/menu${query}`))
  const badge = (count: number | string | undefined) => Number(count) > 0 && <b> ({count})</b>
  const closePage = () => navigate(village ? `/?koy=${village.id}` : '/')
  const query = village ? `?koy=${village.id}` : ''

  const menu = (
    <nav className="game-menu" aria-label={tr.menu}>
      <NavLink to={`/ayarlar${query}`}>{tr.settings}</NavLink>
      <NavLink to={`/harita${query}`}>{tr.map}</NavLink>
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
      <button type="button" className="logout" onClick={() => onLogout().catch((caught: unknown) => setLogoutError(errorText(caught)))}>
        {tr.logout}
      </button>
    </nav>
  )

  const settingsTab = settingsTabs.find((key) => key === params.get('sekme')) ?? settingsTabs[0]
  const openTab = (key: string) =>
    setParams(
      (old) => {
        old.set('sekme', key)
        return old
      },
      { replace: true },
    )
  // On a phone the tabs scroll sideways, and the open one may start off the screen.
  const tabs = page === '/ayarlar' && (
    <nav key={settingsTab} ref={showActiveTab} className="pop-menu" aria-label={tr.settings}>
      {settingsTabs.map((key) => (
        <button key={key} type="button" aria-current={key === settingsTab || undefined} onClick={() => openTab(key)}>
          {tr.settingsTabs[key]}
        </button>
      ))}
    </nav>
  )

  return (
    <main className="shell immersive">
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
      {!villages && !message && <Splash message={tr.loading} />}
      {village && (
        <VillageView
          key={village.id}
          village={village}
          others={villages?.filter((other) => other.id !== village.id) ?? []}
          villages={villages ?? []}
          notices={notices}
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
        <Popup
          title={title}
          narrow={page === '/menu'}
          menu={tabs}
          onBack={page === '/menu' || page === '/genel-bakis' ? undefined : back}
          onClose={closePage}
        >
          {page === '/menu' && menu}
          {page === '/genel-bakis' && <Overview villages={villages} elapsed={elapsed} />}
          {page === '/raporlar' && <Reports loadedAt={loadedAt} reload={reload} />}
          {page === '/mesajlar' && <Messages loadedAt={loadedAt} reload={reload} />}
          {player && <Profile key={player} name={player} loadedAt={loadedAt} />}
          {page === '/siralama' && <Rankings loadedAt={loadedAt} />}
          {page === '/klan' && <Clan loadedAt={loadedAt} reload={reload} />}
          {page === '/ayarlar' && <Settings tab={settingsTab} loadedAt={loadedAt} reload={reload} />}
        </Popup>
      )}
    </main>
  )
}
