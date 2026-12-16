import { tr } from './i18n/tr'

/** The whole screen while the game is loading, or when the server does not answer. */
export default function Splash({ message, retry }: { message: string; retry?: boolean }) {
  return (
    <main className="card splash">
      <img className="card-logo" src="/assets/logo-small.webp" alt="Conquest" />
      {!retry && <span className="splash-spin" aria-hidden="true" />}
      <p role="status">{message}</p>
      {retry && (
        <button type="button" onClick={() => window.location.reload()}>
          {tr.retry}
        </button>
      )}
    </main>
  )
}
