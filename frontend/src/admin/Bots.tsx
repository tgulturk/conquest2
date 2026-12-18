import { useState } from 'react'
import { Link, useParams } from 'react-router'
import Empty from '../Empty'
import { tr } from '../i18n/tr'
import { confirm } from '../confirm'
import { getBot, getBots, getBotSettings, setBotSettings, setTrusted, type BotSettings } from './api'
import { dateTime, useCommand, useLive } from './hooks'
import { Badge, PageHead, Pager } from './shared'

const tone = (value: number | string) => {
  const score = Number(value)
  return score >= 60 ? 'bad' : score >= 30 ? 'warn' : 'neutral'
}

function Reasons({ codes }: { codes: string[] }) {
  if (codes.length === 0) return <>{tr.admin.botNone}</>
  return (
    <ul>
      {codes.map((code) => (
        <li key={code}>{tr.admin.botReason[code] ?? code}</li>
      ))}
    </ul>
  )
}

type Trap = NonNullable<Awaited<ReturnType<typeof getBots>>['items'][number]['traps']>[number]

/** One line per trap the player fell into: what it was, how often and when last. */
function Traps({ traps }: { traps?: Trap[] | null }) {
  if (!traps || traps.length === 0) return <>{tr.admin.botNone}</>
  return (
    <ul className="admin-list">
      {traps.map((trap) => (
        <li key={`${trap.kind}${trap.path}`}>
          <strong>{trapName(trap.kind, trap.path)}</strong>
          <br />
          <small>
            {Number(trap.count)} {tr.admin.botTimes} · {dateTime(trap.lastAt)}
          </small>
        </li>
      ))}
    </ul>
  )
}

function Switches() {
  const { data, error: loadError, reload } = useLive(getBotSettings, 'bot-settings')
  const { error, busy, run } = useCommand(reload)

  if (!data) return loadError ? <p className="error">{loadError}</p> : null

  const change = async (next: BotSettings) => {
    if (next.decoys && !data.decoys && !(await confirm(tr.admin.confirmDecoysOn))) return
    await run(() => setBotSettings(next))
  }

  return (
    <div className="admin-card">
      <h3>{tr.admin.botSettings}</h3>
      <label>
        <input
          type="checkbox"
          checked={data.challenge}
          disabled={busy}
          onChange={(event) => change({ ...data, challenge: event.target.checked })}
        />{' '}
        {tr.admin.botChallenge}
      </label>
      <label>
        <input
          type="checkbox"
          checked={data.decoys}
          disabled={busy}
          onChange={(event) => change({ ...data, decoys: event.target.checked })}
        />{' '}
        {tr.admin.botDecoys}
      </label>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
    </div>
  )
}

export function BotList() {
  const [page, setPage] = useState(1)
  const { data, error } = useLive(() => getBots(page), `bots ${page}`)

  return (
    <>
      <PageHead title={tr.admin.bots} total={data?.total} hint={tr.admin.botHint} />
      <Switches />
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {data?.items.length === 0 && <Empty text={tr.admin.noBots} />}
      {data && data.items.length > 0 && (
        <>
          <div className="admin-scroll">
            <table className="admin-table">
              <thead>
                <tr>
                  <th>{tr.player}</th>
                  <th>{tr.admin.botScore}</th>
                  <th>{tr.admin.botReasons}</th>
                  <th>{tr.admin.botFellInto}</th>
                  <th>{tr.admin.botCommands}</th>
                  <th>{tr.admin.botPerHour}</th>
                  <th>{tr.admin.botAttacks}</th>
                  <th>{tr.admin.botBeats}</th>
                  <th>{tr.admin.botHours}</th>
                  <th>{tr.admin.botLastSeen}</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((bot) => (
                  <tr key={bot.playerId}>
                    <td data-label={tr.player}>
                      <Link to={`/botlar/${bot.playerId}`}>{bot.player}</Link>
                    </td>
                    <td data-label={tr.admin.botScore}>
                      <Badge tone={tone(bot.score)}>{bot.score}</Badge>
                    </td>
                    <td data-label={tr.admin.botReasons}>
                      <Reasons codes={bot.reasons} />
                    </td>
                    <td data-label={tr.admin.botFellInto}>
                      <Traps traps={bot.traps} />
                    </td>
                    <td data-label={tr.admin.botCommands}>{bot.commands}</td>
                    <td data-label={tr.admin.botPerHour}>
                      {bot.commandsPerHour} ({bot.peakPerHour})
                    </td>
                    <td data-label={tr.admin.botAttacks}>
                      {bot.attacks} ({bot.targets})
                    </td>
                    <td data-label={tr.admin.botBeats}>{bot.beats}</td>
                    <td data-label={tr.admin.botHours}>{bot.activeHours}</td>
                    <td data-label={tr.admin.botLastSeen}>{dateTime(bot.lastSeen)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pager page={page} total={data.total} pageSize={data.pageSize} onChange={setPage} />
        </>
      )}
    </>
  )
}

/** Which trap a sample is: the address for a honeypot, the made-up place for the bait. */
function trapName(kind: string, path: string) {
  const names = tr.admin.botTraps
  const place = path.match(/(\d+)\|(\d+)/)?.slice(1, 3).join(', ')
  const withPlace = (name: string) => (place ? `${name} (${place})` : name)

  switch (kind) {
    case 'Honeypot':
      return names[path.toLowerCase()] ?? path
    case 'DecoyShown':
      return withPlace(names.shown)
    case 'DecoyOffered':
      return names.offered
    case 'DecoyTargeted':
      return withPlace(names.aimed)
    case 'DecoyResources':
      return names.resources
    default:
      return ''
  }
}

export function BotPage() {
  const { id = '' } = useParams()
  const { data, error, reload } = useLive(() => getBot(id), `bot ${id}`)
  const { error: trustError, busy, run } = useCommand(reload)

  return (
    <>
      <PageHead title={data?.bot.player ?? tr.admin.bots} />
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {data && (
        <>
          <p>
            <Badge tone={tone(data.bot.score)}>{data.bot.score}</Badge>{' '}
            {data.bot.trusted && <Badge tone="neutral">{tr.admin.botTrusted}</Badge>}{' '}
            <Link to={`/oyuncular/${data.bot.playerId}`}>{tr.admin.openPlayer}</Link>{' '}
            <button type="button" disabled={busy} onClick={() => run(() => setTrusted(id, !data.bot.trusted))}>
              {data.bot.trusted ? tr.admin.botUntrust : tr.admin.botTrust}
            </button>
          </p>
          <small>{tr.admin.botTrustHint}</small>
          {trustError && (
            <p className="error" role="alert">
              {trustError}
            </p>
          )}
          <h3>{tr.admin.botFindings}</h3>
          {data.findings.length === 0 ? (
            <p>{tr.admin.botNone}</p>
          ) : (
            <div className="admin-scroll">
              <table className="admin-table">
                <thead>
                  <tr>
                    <th>{tr.admin.botWhen}</th>
                    <th>{tr.admin.botReasonCol}</th>
                    <th>{tr.admin.botPoints}</th>
                  </tr>
                </thead>
                <tbody>
                  {data.findings.map((finding) => (
                    <tr key={finding.reason}>
                      <td data-label={tr.admin.botWhen}>
                        {finding.at ? dateTime(finding.at) : tr.admin.botWholeDay}
                      </td>
                      <td data-label={tr.admin.botReasonCol}>{tr.admin.botReason[finding.reason] ?? finding.reason}</td>
                      <td data-label={tr.admin.botPoints}>+{Number(finding.points)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <h3>{tr.admin.botHourly}</h3>
          <Hourly utc={data.hourly.map(Number)} />
          <h3>{tr.admin.botEvents}</h3>
          {data.events.length === 0 ? (
            <p>{tr.admin.botNoEvents}</p>
          ) : (
            <div className="admin-scroll">
              <table className="admin-table">
                <thead>
                  <tr>
                    <th>{tr.admin.botWhen}</th>
                    <th>{tr.admin.botKind}</th>
                    <th>{tr.admin.botTrap}</th>
                    <th>{tr.admin.botPath}</th>
                  </tr>
                </thead>
                <tbody>
                  {data.events.map((event, index) => (
                    <tr key={index}>
                      <td>{dateTime(event.at)}</td>
                      <td>{tr.admin.botEventKinds[event.kind] ?? event.kind}</td>
                      <td>{trapName(event.kind, event.path)}</td>
                      <td>{event.path}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <h3>{tr.admin.botAddresses}</h3>
          <ValueTable values={data.addresses} />
          <h3>{tr.admin.botAgents}</h3>
          <ValueTable values={data.userAgents} />
        </>
      )}
    </>
  )
}

const shift = -new Date().getTimezoneOffset() / 60

/** Commands per hour of the day as bars. The server counts by UTC hour; this turns them to the admin's clock. */
function Hourly({ utc }: { utc: number[] }) {
  const local = utc.map((_, hour) => utc[(((hour - shift) % 24) + 24) % 24])
  const top = Math.max(1, ...local)

  return (
    <div style={{ display: 'flex', alignItems: 'flex-end', gap: 3, height: 90 }}>
      {local.map((count, hour) => (
        <div key={hour} title={`${hour}:00 — ${count}`} style={{ flex: 1, textAlign: 'center', fontSize: 10 }}>
          <div style={{ height: Math.max(1, (count / top) * 70), background: count ? '#c9a24a' : '#444' }} />
          {hour}
        </div>
      ))}
    </div>
  )
}

function ValueTable({ values }: { values: { value: string; count: number | string }[] }) {
  return (
    <div className="admin-scroll">
      <table className="admin-table">
        <tbody>
          {values.map((v) => (
            <tr key={v.value}>
              <td>{v.value || tr.admin.botNone}</td>
              <td>{v.count}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
