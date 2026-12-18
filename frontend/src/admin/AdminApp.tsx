import { useCallback, useEffect, useState } from 'react'
import { BrowserRouter, Navigate, NavLink, Route, Routes } from 'react-router'
import AuthForm from '../AuthForm'
import { confirm } from '../confirm'
import { errorText } from '../errorText'
import { tr } from '../i18n/tr'
import Splash from '../Splash'
import { getWorld, hasSession, login, logout, onSignedOut, setExchange, setSpeed, type Exchange } from './api'
import { BotList, BotPage } from './Bots'
import Feedback from './Feedback'
import Movements from './Movements'
import Reports from './Reports'
import { PlayerList, PlayerPage } from './Players'
import { useCommand, useLive } from './hooks'
import { PageHead } from './shared'
import VillagePage from './Village'

const icons = {
  players: 'M16 19v-1.5a3.5 3.5 0 0 0-3.5-3.5h-5A3.5 3.5 0 0 0 4 17.5V19M10 11a3.2 3.2 0 1 0 0-6.4 3.2 3.2 0 0 0 0 6.4M20 19v-1.5a3.5 3.5 0 0 0-2.5-3.35M15.5 4.7a3.2 3.2 0 0 1 0 6.2',
  movements: 'M5 21V4m0 0h11l-2 4 2 4H5',
  reports: 'M7 3h8l4 4v14H7zM14 3v5h5M10 12h6M10 16h6',
  feedback: 'M4 5h16v11H9l-5 4z',
  bots: 'M12 3l8 3v6c0 4.500-3.200 7.800-8 9-4.800-1.200-8-4.500-8-9V6zM9 12l2 2 4-4',
  world: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18M3 12h18M12 3c2.5 2.6 3.7 5.6 3.7 9s-1.2 6.4-3.7 9c-2.5-2.6-3.7-5.6-3.7-9S9.500 5.600 12 3',
}

function Icon({ name }: { name: keyof typeof icons }) {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true">
      <path d={icons[name]} />
    </svg>
  )
}

function ExchangeForm({ current, reload }: { current: Exchange; reload: () => void }) {
  const { error, busy, run } = useCommand(reload)
  const [draft, setDraft] = useState({
    enabled: current.enabled,
    distance: String(current.distance),
    rate: String(current.rate),
    minimum: String(current.minimum),
  })
  const field = (name: 'distance' | 'rate' | 'minimum', label: string, hint?: string) => (
    <label>
      {label}
      <input
        type="number"
        step="any"
        required
        value={draft[name]}
        onChange={(event) => setDraft({ ...draft, [name]: event.target.value })}
      />
      {hint && <small>{hint}</small>}
    </label>
  )

  return (
    <form
      className="admin-narrow"
      onSubmit={async (event) => {
        event.preventDefault()
        if (!(await confirm(tr.admin.confirmExchange))) return
        await run(() =>
          setExchange({
            enabled: draft.enabled,
            distance: Number(draft.distance),
            rate: Number(draft.rate),
            minimum: Number(draft.minimum),
          }),
        )
      }}
    >
      <h3>{tr.admin.exchange}</h3>
      <label>
        <input
          type="checkbox"
          checked={draft.enabled}
          onChange={(event) => setDraft({ ...draft, enabled: event.target.checked })}
        />{' '}
        {tr.admin.exchangeEnabled}
      </label>
      {field('distance', tr.admin.exchangeDistance, tr.admin.exchangeDistanceHint)}
      {field('rate', tr.admin.exchangeRate, tr.admin.exchangeRateHint)}
      {field('minimum', tr.admin.exchangeMinimum)}
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <div>
        <button type="submit" disabled={busy}>
          {tr.save}
        </button>
      </div>
    </form>
  )
}

function World() {
  const { data, error: loadError, reload } = useLive(getWorld, 'world')
  const { error, busy, run } = useCommand(reload)
  const [draft, setDraft] = useState('')

  return (
    <>
      <PageHead title={tr.admin.world} />
      {loadError && <p className="error">{loadError}</p>}
      {data && (
        <div className="admin-card admin-speed">
          <small>{tr.admin.currentSpeed}</small>
          <strong>×{data.speed}</strong>
        </div>
      )}
      <form
        className="admin-narrow"
        onSubmit={async (event) => {
          event.preventDefault()
          if (!(await confirm(tr.admin.confirmSpeed.replace('{speed}', draft)))) return
          if (await run(() => setSpeed(Number(draft)))) setDraft('')
        }}
      >
        <label>
          {tr.admin.newSpeed}
          <input
            type="number"
            step="any"
            required
            value={draft}
            onChange={(event) => setDraft(event.target.value)}
          />
          <small>{tr.admin.speedHint}</small>
        </label>
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
        <div>
          <button type="submit" disabled={busy}>
            {tr.save}
          </button>
        </div>
      </form>
      {data && <ExchangeForm key={JSON.stringify(data.exchange)} current={data.exchange} reload={reload} />}
    </>
  )
}

export default function AdminApp() {
  // Undefined until the server has said whether the panel's cookie is good.
  const [signedIn, setSignedIn] = useState<boolean>()
  const [unreachable, setUnreachable] = useState(false)
  const [error, setError] = useState('')

  useEffect(() => {
    onSignedOut(() => setSignedIn(false))
    hasSession().then(setSignedIn, () => setUnreachable(true))
  }, [])

  const signIn = useCallback(async (values: Record<string, string>) => {
    await login(values.userName, values.password)
    setSignedIn(true)
  }, [])

  if (unreachable) return <Splash message={tr.serverDown} retry />
  if (signedIn === undefined) return <Splash message={tr.loading} />
  if (!signedIn)
    return (
      <AuthForm
        title={tr.admin.title}
        submit={tr.login}
        fields={[
          { name: 'userName', label: tr.userName, type: 'text', autoComplete: 'username' },
          { name: 'password', label: tr.password, type: 'password', autoComplete: 'current-password' },
        ]}
        onSubmit={signIn}
      />
    )

  return (
    <BrowserRouter basename="/catalkopru">
      <div className="admin">
        <aside className="admin-side">
          <div className="admin-brand">
            <span className="admin-logo" aria-hidden="true">C</span>
            <span>{tr.admin.title}</span>
          </div>
          <nav className="admin-nav" aria-label={tr.admin.title}>
            <NavLink to="/" end>
              <Icon name="players" />
              {tr.admin.players}
            </NavLink>
            <NavLink to="/hareketler">
              <Icon name="movements" />
              {tr.admin.movements}
            </NavLink>
            <NavLink to="/raporlar">
              <Icon name="reports" />
              {tr.admin.reports}
            </NavLink>
            <NavLink to="/bildirimler">
              <Icon name="feedback" />
              {tr.admin.feedback}
            </NavLink>
            <NavLink to="/botlar">
              <Icon name="bots" />
              {tr.admin.bots}
            </NavLink>
            <NavLink to="/dunya">
              <Icon name="world" />
              {tr.admin.world}
            </NavLink>
          </nav>
          <button
            type="button"
            className="admin-logout"
            onClick={() => {
              setError('')
              logout().then(
                () => setSignedIn(false),
                (caught: unknown) => setError(errorText(caught)),
              )
            }}
          >
            {tr.admin.logout}
          </button>
        </aside>
        <main className="admin-main">
          <div className="admin-top">
            <span>{tr.admin.title}</span>
            <span className="admin-me" aria-hidden="true">A</span>
          </div>
          {error && <p className="error">{error}</p>}
          <div className="admin-page">
            <Routes>
              <Route path="/" element={<PlayerList />} />
              <Route path="/oyuncular/:id" element={<PlayerPage />} />
              <Route path="/koyler/:id" element={<VillagePage />} />
              <Route path="/hareketler" element={<Movements />} />
              <Route path="/raporlar" element={<Reports />} />
              <Route path="/bildirimler" element={<Feedback />} />
              <Route path="/botlar" element={<BotList />} />
              <Route path="/botlar/:id" element={<BotPage />} />
              <Route path="/dunya" element={<World />} />
              <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
          </div>
        </main>
      </div>
    </BrowserRouter>
  )
}
