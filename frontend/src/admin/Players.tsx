import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { confirm } from '../confirm'
import { tr } from '../i18n/tr'
import { ban, getPlayer, getPlayers, signOutPlayer, unban, type Player } from './api'
import { dateTime, useCommand, useLive } from './hooks'
import { Badge, PageHead, Pager } from './shared'
import { VillageCard } from './VillageCard'

/** Ends the player's sessions; they sign in again, and nothing else changes. */
function SignOutControl({ player, reload = () => {} }: { player: Player; reload?: () => void }) {
  const { error, busy, run } = useCommand(reload)

  return (
    <>
      <button
        type="button"
        disabled={busy}
        onClick={async () => {
          if (await confirm(tr.admin.confirmForceLogout.replace('{name}', player.userName))) {
            await run(() => signOutPlayer(player.id))
          }
        }}
      >
        {tr.admin.forceLogout}
      </button>
      {error && <span className="error">{error}</span>}
    </>
  )
}

function BanControl({ player, reload }: { player: Player; reload: () => void }) {
  const { error, busy, run } = useCommand(reload)
  const [reason, setReason] = useState('')

  if (player.banned)
    return (
      <div className="admin-ban">
        <span>
          <Badge tone="bad">{tr.admin.banned}</Badge>
          {player.banReason && <small> {player.banReason}</small>}
        </span>
        <button type="button" disabled={busy} onClick={() => run(() => unban(player.id))}>
          {tr.admin.unban}
        </button>
        {error && <span className="error">{error}</span>}
      </div>
    )

  return (
    <form
      className="admin-row"
      onSubmit={async (event) => {
        event.preventDefault()
        if (!(await confirm(tr.admin.confirmBan.replace('{name}', player.userName)))) return
        if (await run(() => ban(player.id, reason.trim()))) setReason('')
      }}
    >
      <input
        value={reason}
        onChange={(event) => setReason(event.target.value)}
        placeholder={tr.admin.banReason}
        aria-label={tr.admin.banReason}
      />
      <button type="submit" disabled={busy}>
        {tr.admin.ban}
      </button>
      {error && <span className="error">{error}</span>}
    </form>
  )
}

function LastLogin({ player }: { player: Player }) {
  const last = player.logins[0]
  if (!last) return <small>{tr.none}</small>
  return (
    <span className="admin-last">
      {dateTime(last.at)}
      <small>
        {last.ipAddress}
        {!last.succeeded && <em> · {tr.failed}</em>}
      </small>
    </span>
  )
}

export function PlayerList() {
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const { data, error, reload } = useLive(() => getPlayers(search, page), `players ${page} ${search}`)

  return (
    <>
      <PageHead title={tr.admin.players} total={data?.total} />
      <input
        className="admin-search"
        type="search"
        value={search}
        onChange={(event) => {
          setSearch(event.target.value)
          setPage(1)
        }}
        placeholder={tr.admin.searchPlayers}
        aria-label={tr.admin.searchPlayers}
      />
      {error && <p className="error">{error}</p>}
      {data && (
        <>
          <div className="admin-scroll">
            <table className="admin-table">
              <thead>
                <tr>
                  <th>{tr.player}</th>
                  <th>{tr.email}</th>
                  <th>{tr.admin.registeredAt}</th>
                  <th>{tr.villageCount}</th>
                  <th>{tr.admin.lastLogin}</th>
                  <th>{tr.admin.banStatus}</th>
                </tr>
              </thead>
              <tbody>
                {data.players.map((player) => (
                  <tr key={player.id}>
                    <td data-label={tr.player}>
                      <Link className="admin-user" to={`/oyuncular/${player.id}`}>
                        <span className="admin-avatar">{player.userName.slice(0, 1).toUpperCase()}</span>
                        <span
                          className={`admin-dot ${player.online ? 'on' : 'off'}`}
                          role="img"
                          aria-label={player.online ? tr.admin.online : tr.admin.offline}
                          title={player.online ? tr.admin.online : tr.admin.offline}
                        />
                        {player.userName}
                      </Link>
                    </td>
                    <td data-label={tr.email}>
                      {player.email}
                      {!player.emailConfirmed && (
                        <>
                          {' '}
                          <Badge tone="warn">{tr.admin.unconfirmed}</Badge>
                        </>
                      )}
                    </td>
                    <td data-label={tr.admin.registeredAt}>{dateTime(player.createdAt)}</td>
                    <td data-label={tr.villageCount}>{player.villages}</td>
                    <td data-label={tr.admin.lastLogin}>
                      <LastLogin player={player} />
                    </td>
                    <td data-label={tr.admin.banStatus}>
                      {player.online && <SignOutControl player={player} reload={reload} />}
                      <BanControl player={player} reload={reload} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {data.players.length === 0 && <p>{tr.admin.noPlayers}</p>}
          <Pager page={page} total={data.total} pageSize={data.pageSize} onChange={setPage} />
        </>
      )}
    </>
  )
}

export function PlayerPage() {
  const id = useParams().id!
  const { data, error, reload } = useLive(() => getPlayer(id), `player ${id}`)

  if (error) return <p className="error">{error}</p>
  if (!data) return <p>{tr.loading}</p>

  const { player, villages } = data
  return (
    <>
      <Link className="admin-back" to="/">
        ← {tr.admin.players}
      </Link>
      <header className="admin-head">
        <div className="admin-who">
          <span className="admin-avatar big">{player.userName.slice(0, 1).toUpperCase()}</span>
          <div>
            <h2>{player.userName}</h2>
            <p>
              {player.email}
              {!player.emailConfirmed && (
                <>
                  {' '}
                  <Badge tone="warn">{tr.admin.unconfirmed}</Badge>
                </>
              )}
              <small>
                {' '}
                · {tr.admin.registeredAt}: {dateTime(player.createdAt)}
              </small>
            </p>
          </div>
        </div>
      </header>
      <div className="admin-card admin-ban-card">
        {player.online && <SignOutControl player={player} reload={reload} />}
                      <BanControl player={player} reload={reload} />
      </div>

      <p className="admin-lastline">
        {tr.admin.lastLogin}: <LastLogin player={player} />
      </p>

      <h3>{tr.villages}</h3>
      {villages.length === 0 ? (
        <p>{tr.none}</p>
      ) : (
        <div className="admin-vgrid">
          {villages.map((village) => (
            <VillageCard
              key={village.id}
              id={village.id}
              name={village.name}
              x={Number(village.x)}
              y={Number(village.y)}
              points={Number(village.points)}
            />
          ))}
        </div>
      )}
    </>
  )
}
