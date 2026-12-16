import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { confirm } from '../confirm'
import { army, resources } from '../format'
import { tr } from '../i18n/tr'
import { ban, getPlayer, getPlayers, unban, type Player } from './api'
import { dateTime, useCommand, useLive } from './hooks'
import { Pager } from './shared'

function BanControl({ player, reload }: { player: Player; reload: () => void }) {
  const { error, busy, run } = useCommand(reload)
  const [reason, setReason] = useState('')

  if (player.banned)
    return (
      <div className="admin-ban">
        <span>
          <em>{tr.admin.banned}</em>
          {player.banReason && ` · ${player.banReason}`}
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

function Logins({ player }: { player: Player }) {
  if (player.logins.length === 0) return tr.none
  return (
    <ul className="admin-logins">
      {player.logins.map((login, i) => (
        <li key={i}>
          {dateTime(login.at)} · {login.ipAddress}
          {!login.succeeded && <em> · {tr.failed}</em>}
        </li>
      ))}
    </ul>
  )
}

export function PlayerList() {
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const { data, error, reload } = useLive(() => getPlayers(search, page), `players ${page} ${search}`)

  return (
    <>
      <h2>{tr.admin.players}</h2>
      <input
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
            <table>
              <thead>
                <tr>
                  <th>{tr.player}</th>
                  <th>{tr.email}</th>
                  <th>{tr.admin.registeredAt}</th>
                  <th>{tr.villageCount}</th>
                  <th>{tr.logins}</th>
                  <th>{tr.admin.banStatus}</th>
                </tr>
              </thead>
              <tbody>
                {data.players.map((player) => (
                  <tr key={player.id}>
                    <td>
                      <Link to={`/oyuncular/${player.id}`}>{player.userName}</Link>
                    </td>
                    <td>
                      {player.email}
                      {!player.emailConfirmed && <small> · {tr.admin.unconfirmed}</small>}
                    </td>
                    <td>{dateTime(player.createdAt)}</td>
                    <td>{player.villages}</td>
                    <td>
                      <Logins player={player} />
                    </td>
                    <td>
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
      <h2>{player.userName}</h2>
      <p>
        {player.email}
        {!player.emailConfirmed && <small> · {tr.admin.unconfirmed}</small>}
      </p>
      <p>
        {tr.admin.registeredAt}: {dateTime(player.createdAt)}
      </p>
      <BanControl player={player} reload={reload} />

      <h3>{tr.logins}</h3>
      <Logins player={player} />

      <h3>{tr.villages}</h3>
      {villages.length === 0 ? (
        <p>{tr.none}</p>
      ) : (
        <div className="admin-scroll">
          <table>
            <thead>
              <tr>
                <th>{tr.village}</th>
                <th>{tr.coordinates}</th>
                <th>{tr.points}</th>
                {resources.map(([key, label]) => (
                  <th key={key}>{label}</th>
                ))}
                <th>{tr.admin.totalTroops}</th>
              </tr>
            </thead>
            <tbody>
              {villages.map((village) => (
                <tr key={village.id}>
                  <td>
                    <Link to={`/koyler/${village.id}`}>{village.name}</Link>
                  </td>
                  <td>
                    {village.x}|{village.y}
                  </td>
                  <td>{village.points}</td>
                  {resources.map(([key]) => (
                    <td key={key}>{Math.floor(Number(village.resources[key]))}</td>
                  ))}
                  <td>{army(village.units)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}
