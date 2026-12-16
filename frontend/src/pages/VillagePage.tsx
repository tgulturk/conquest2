import { lazy, Suspense, useState } from 'react'
import { useLocation, useNavigate, useSearchParams } from 'react-router'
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

const settingsTabs = ['profil', 'parola', 'eposta', 'girisler', 'goruntu', 'hesap'] as const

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
  // A profile is opened from a list or a clan, and leads back there.
  const back = () => (location.key !== 'default' ? navigate(-1) : closePage())
  const closePage = () => navigate(village ? `/?koy=${village.id}` : '/')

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
          menu={tabs}
          onBack={player ? back : undefined}
          onClose={closePage}
        >
          {page === '/genel-bakis' && <Overview villages={villages} elapsed={elapsed} />}
          {page === '/raporlar' && <Reports loadedAt={loadedAt} reload={reload} />}
          {page === '/mesajlar' && <Messages loadedAt={loadedAt} reload={reload} />}
          {player && <Profile key={player} name={player} loadedAt={loadedAt} />}
          {page === '/siralama' && <Rankings loadedAt={loadedAt} />}
          {page === '/klan' && <Clan loadedAt={loadedAt} reload={reload} />}
          {page === '/ayarlar' && (
            <>
              <Settings tab={settingsTab} loadedAt={loadedAt} reload={reload} />
              <div className="settings-logout">
                {logoutError && (
                  <p className="error" role="alert">
                    {logoutError}
                  </p>
                )}
                <button type="button" onClick={() => onLogout().catch((caught: unknown) => setLogoutError(errorText(caught)))}>
                  {tr.logout}
                </button>
              </div>
            </>
          )}
        </Popup>
      )}
    </main>
  )
}
