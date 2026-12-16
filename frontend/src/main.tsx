import { lazy, StrictMode, Suspense } from 'react'
import { createRoot } from 'react-dom/client'
import '@fontsource/cinzel/700.css'
import '@fontsource/inter/400.css'
import '@fontsource/inter/600.css'
import '@fontsource/inter/700.css'
import './index.css'
import App from './App.tsx'
import { initQuality } from './quality'

await initQuality()

// The admin panel is a separate app, outside the game's session and routes, and loaded only when opened.
const AdminApp = lazy(() => import('./admin/AdminApp'))
const admin = /^\/catalkopru(\/|$)/.test(window.location.pathname)

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    {admin ? (
      <Suspense>
        <AdminApp />
      </Suspense>
    ) : (
      <App />
    )}
  </StrictMode>,
)
