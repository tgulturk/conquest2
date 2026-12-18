import { useCallback, useEffect, useState } from 'react'
import { BrowserRouter, Navigate, Route, Routes } from 'react-router'
import { getLaunch, getMe, logout, type Launch } from './api/client'
import { tr } from './i18n/tr'
import Countdown from './Countdown'
import ConfirmEmail from './pages/ConfirmEmail'
import ConfirmEmailChange from './pages/ConfirmEmailChange'
import ForgotPassword from './pages/ForgotPassword'
import Login from './pages/Login'
import Register from './pages/Register'
import ResetPassword from './pages/ResetPassword'
import VillagePage from './pages/VillagePage'
import { startHeartbeat } from './heartbeat'
import { claimPush, disablePush } from './push'
import Splash from './Splash'

export default function App() {
  // Undefined until the server has said who is signed in.
  const [signedIn, setSignedIn] = useState<boolean>()
  const [unreachable, setUnreachable] = useState(false)
  const [launch, setLaunch] = useState<Launch>()

  const refresh = useCallback(async () => setSignedIn((await getMe()) !== null), [])

  useEffect(() => {
    getLaunch()
      .then(async (state) => {
        setLaunch(state)
        if (state.open) setSignedIn((await getMe()) !== null)
      })
      .catch(() => setUnreachable(true))
  }, [])

  useEffect(() => {
    if (signedIn) claimPush().catch(() => {})
  }, [signedIn])

  useEffect(() => (signedIn ? startHeartbeat() : undefined), [signedIn])

  if (unreachable) return <Splash message={tr.serverDown} retry />
  if (launch === undefined) return <Splash message={tr.loading} />
  if (!launch.open && launch.at) return <Countdown at={launch.at} />
  if (signedIn === undefined) return <Splash message={tr.loading} />

  return (
    <BrowserRouter>
      <Routes>
        {/* One route for both tabs, so that switching keeps the villages and the live connection. */}
        <Route
          path="/:page?"
          element={
            signedIn ? (
              <VillagePage
                onLogout={async () => {
                  // Whoever uses this browser next must not get this player's notifications.
                  await disablePush().catch(() => {})
                  await logout()
                  setSignedIn(false)
                }}
              />
            ) : (
              <Navigate to="/giris" replace />
            )
          }
        />
        <Route path="/giris" element={signedIn ? <Navigate to="/" replace /> : <Login onSignedIn={refresh} />} />
        <Route path="/kayit" element={<Register />} />
        <Route path="/e-posta-dogrula" element={<ConfirmEmail />} />
        <Route path="/e-posta-degistir" element={<ConfirmEmailChange />} />
        <Route path="/parolami-unuttum" element={<ForgotPassword />} />
        <Route path="/parola-sifirla" element={<ResetPassword />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </BrowserRouter>
  )
}
