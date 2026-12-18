import { useEffect, useState, type ReactNode } from 'react'
import { tr } from './i18n/tr'
import { claimPush, disablePush, enablePush, pushSupported, setMutedPush, type PushKind } from './push'
import { useAction } from './useAction'
import Notice from './Notice'

const kinds = Object.keys(tr.push.kinds) as PushKind[]

const icons: Record<PushKind | 'bell', ReactNode> = {
  bell: <path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9M10.3 21a1.94 1.94 0 0 0 3.4 0" />,
  Attack: <path d="M14.5 17.5 3 6V3h3l11.5 11.5M13 19l6-6M16 16l4 4M19 21l2-2M14.5 6.5 18 3h3v3l-3.5 3.5M5 14l4 4M7 17l-3 3M3 19l2 2" />,
  Construction: <path d="m15 12-8.5 8.5a2.12 2.12 0 0 1-3-3L12 9M17.6 15 22 10.6M20.9 11.7 19.700 10.500a3 3 0 0 1-.9-2.100V7l-2.200-2.200A6 6 0 0 0 12.400 3H9l.9.8A6.200 6.200 0 0 1 12 8.400V10l2 2h1.500a3 3 0 0 1 2.100.9l1.200 1.200" />,
  Trade: <path d="M8 3 4 7l4 4M4 7h16M16 21l4-4-4-4M20 17H4" />,
  Message: <path d="M4 5h16v14H4zM4 7l8 6 8-6" />,
  Support: <path d="M20 13c0 5-3.500 7.500-8 9-4.500-1.500-8-4-8-9V5l8-3 8 3zM9 12l2 2 4-4" />,
  Warehouse: <path d="M22 8.350V21H2V8.350L12 3zM6 21V11h12v10M6 16h12" />,
}

function Icon({ name }: { name: PushKind | 'bell' }) {
  return (
    <span className="push-icon" aria-hidden="true">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
        {icons[name]}
      </svg>
    </span>
  )
}

const ua = navigator.userAgent
// An iPad introduces itself as a Mac, but no Mac has a touch screen.
const onIos = /iPhone|iPad|iPod/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1)
const onAndroid = /Android/.test(ua)

export default function PushSettings({ reload }: { reload: () => Promise<void> }) {
  // Undefined while finding out, null when notifications are off on this device.
  const [muted, setMuted] = useState<string[] | null>()
  const [denied, setDenied] = useState(false)
  const { error, busy, run, clear } = useAction(reload)

  useEffect(() => {
    claimPush().then(setMuted, () => setMuted(null))
  }, [])

  const supported = pushSupported()
  const enabled = Boolean(muted)
  const toggle = () =>
    void run(async () => {
      setDenied(false)
      try {
        if (enabled) await disablePush()
        else setDenied(!(await enablePush()))
      } finally {
        setMuted(await claimPush())
      }
    })

  const choose = (kind: PushKind, on: boolean) =>
    void run(async () => {
      const current = muted ?? []
      setMuted(await setMutedPush(on ? current.filter((k) => k !== kind) : [...current, kind]))
    })

  return (
    <div className="push">
      <label className="push-row push-master">
        <Icon name="bell" />
        <span className="push-text">
          <strong>{tr.push.master}</strong>
          <small role="status">{!supported ? tr.push.unsupported : enabled ? tr.push.on : tr.push.off}</small>
        </span>
        <input type="checkbox" role="switch" checked={enabled} disabled={!supported || busy || muted === undefined} onChange={toggle} />
      </label>

      {(denied || error) && (
        <Notice message={denied ? tr.push.denied : error} onClose={clear} />
      )}

      <h3>{tr.push.which}</h3>
      <fieldset className="push-kinds" disabled={!muted || busy}>
        {kinds.map((kind) => (
          <label key={kind} className="push-row">
            <Icon name={kind} />
            <span className="push-text">
              <strong>{tr.push.kinds[kind][0]}</strong>
              <small>{tr.push.kinds[kind][1]}</small>
            </span>
            <input type="checkbox" role="switch" checked={!muted?.includes(kind)} onChange={(e) => choose(kind, e.target.checked)} />
          </label>
        ))}
      </fieldset>

      <h3>{tr.push.how}</h3>
      {([
        ['ios', onIos, tr.push.ios],
        ['android', onAndroid, tr.push.android],
      ] as const).map(([key, here, guide]) => (
        <details key={key} className="push-guide" open={here}>
          <summary>{guide.title}</summary>
          <ol>
            {guide.steps.map((step) => (
              <li key={step}>{step}</li>
            ))}
          </ol>
          <p>{guide.trouble}</p>
        </details>
      ))}
    </div>
  )
}
