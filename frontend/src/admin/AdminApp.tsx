import { useCallback, useEffect, useState } from 'react'
import { BrowserRouter, Navigate, NavLink, Route, Routes } from 'react-router'
import AuthForm from '../AuthForm'
import { confirm } from '../confirm'
import { errorText } from '../errorText'
import { tr } from '../i18n/tr'
import Splash from '../Splash'
import { getWorld, hasSession, login, logout, onSignedOut, setSpeed } from './api'
import Feedback from './Feedback'
import Movements from './Movements'
import { PlayerList, PlayerPage } from './Players'
import { useCommand, useLive } from './hooks'
import VillagePage from './Village'

function World() {
  const { data, error: loadError, reload } = useLive(getWorld, 'world')
  const { error, busy, run } = useCommand(reload)
  const [draft, setDraft] = useState('')

  return (
    <>
      <h2>{tr.admin.world}</h2>
      {loadError && <p className="error">{loadError}</p>}
      {data && (
        <p>
          {tr.admin.currentSpeed}: <strong>{data.speed}</strong>
        </p>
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
      {/* The game's own window, so that the panel wears the same brown and gold. */}
      <main className="admin">
        <div className="pop wide">
        <header className="pop-head">
          <h1 className="pop-title">{tr.admin.title}</h1>
        </header>
        <div className="pop-body">
        <nav className="admin-nav">
          <NavLink to="/" end>
            {tr.admin.players}
          </NavLink>
          <NavLink to="/hareketler">{tr.admin.movements}</NavLink>
          <NavLink to="/bildirimler">{tr.admin.feedback}</NavLink>
          <NavLink to="/dunya">{tr.admin.world}</NavLink>
          <button
            type="button"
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
        </nav>
        {error && <p className="error">{error}</p>}
        <div className="sheet">
          <Routes>
            <Route path="/" element={<PlayerList />} />
            <Route path="/oyuncular/:id" element={<PlayerPage />} />
            <Route path="/koyler/:id" element={<VillagePage />} />
            <Route path="/hareketler" element={<Movements />} />
            <Route path="/bildirimler" element={<Feedback />} />
            <Route path="/dunya" element={<World />} />
            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </div>
        </div>
        </div>
      </main>
    </BrowserRouter>
  )
}
