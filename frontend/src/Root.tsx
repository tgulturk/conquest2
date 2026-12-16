import { lazy, Suspense } from 'react'
import App from './App'

// The admin panel is a separate app, outside the game's session and routes, and loaded only when opened.
const AdminApp = lazy(() => import('./admin/AdminApp'))

export default function Root() {
  if (!/^\/catalkopru(\/|$)/.test(window.location.pathname)) return <App />
  return (
    <Suspense>
      <AdminApp />
    </Suspense>
  )
}
