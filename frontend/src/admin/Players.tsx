import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { askText, confirm } from '../confirm'
import { tr } from '../i18n/tr'
import { ban, getPlayer, getPlayers, signOutPlayer, unban, type Player, type PlayerSort } from './api'
import { dateTime, useCommand, useLive } from './hooks'
import { Badge, PageHead, Pager } from './shared'
import { VillageCard } from './VillageCard'

type IconName = 'logout' | 'ban' | 'unban'

const iconPaths: Record<IconName, string> = {
  // A door with an arrow leaving it.
  logout: 'M10 4H5v16h5M15 8l4 4-4 4M19 12H9',
  // A circle crossed through.
  ban: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zM5.6 5.6l12.8 12.8',
  // An arrow turning back.
  unban: 'M4 12a8 8 0 1 0 2.4-5.7M4 4v5h5',
}

/** A small round button that says what it does in a tooltip; on a page with room it carries the words as well. */
function IconButton({
  icon,
  label,
  tone,
  wide,
  disabled,
  onClick,
}: {
  icon: IconName
  label: string
  tone?: 'bad'
  wide?: boolean
  disabled?: boolean
  onClick: () => void
}) {
  return (
    <button
      type="button"
      className={`admin-icon${tone ? ` ${tone}` : ''}${wide ? ' wide' : ''}`}
      title={label}
      aria-label={label}
      disabled={disabled}
      onClick={onClick}
    >
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d={iconPaths[icon]} />
      </svg>
      {wide && <span>{label}</span>}
    </button>
  )
}

/** Ends the player's sessions; they sign in again, and nothing else changes. */
function SignOutControl({ player, reload = () => {}, wide }: { player: Player; reload?: () => void; wide?: boolean }) {
  const { error, busy, run } = useCommand(reload)

  return (
    <>
      <IconButton
        icon="logout"
        label={tr.admin.forceLogout}
        wide={wide}
        disabled={busy}
        onClick={async () => {
          if (await confirm(tr.admin.confirmForceLogout.replace('{name}', player.userName))) {
            await run(() => signOutPlayer(player.id))
          }
        }}
      />
      {error && <span className="error">{error}</span>}
    </>
  )
}

/** The ban or, for one who is banned, the way back, with the reason asked for in a window of its own. */
function BanControl({ player, reload, wide }: { player: Player; reload: () => void; wide?: boolean }) {
  const { error, busy, run } = useCommand(reload)

  return (
    <>
      {player.banned ? (
        <IconButton
          icon="unban"
          label={tr.admin.unban}
          wide={wide}
          disabled={busy}
          onClick={() => run(() => unban(player.id))}
        />
      ) : (
        <IconButton
          icon="ban"
          tone="bad"
          label={tr.admin.ban}
          wide={wide}
          disabled={busy}
          onClick={async () => {
            const reason = await askText(tr.admin.banReasonAsk.replace('{name}', player.userName), tr.admin.banReason)
            if (reason !== null) await run(() => ban(player.id, reason))
          }}
        />
      )}
      {error && <span className="error">{error}</span>}
    </>
  )
}

/** What the player's standing is: banned with the reason, or nothing at all. */
function BanState({ player }: { player: Player }) {
  if (!player.banned) return null
  return (
    <span className="admin-ban-state">
      <Badge tone="bad">{tr.admin.banned}</Badge>
      {player.banReason && <small>{player.banReason}</small>}
    </span>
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
  const [sort, setSort] = useState<PlayerSort>('name')
  const [desc, setDesc] = useState(false)
  const { data, error, reload } = useLive(
    () => getPlayers(search, page, sort, desc),
    `players ${page} ${search} ${sort} ${desc}`,
  )

  /** A heading picked again turns the order round; a new one starts with the most natural way for it. */
  const order = (value: PlayerSort) => {
    if (value === sort) setDesc(!desc)
    else {
      setSort(value)
      setDesc(value === 'online' || value === 'registered' || value === 'lastLogin' || value === 'villages')
    }
    setPage(1)
  }
  const heading = (value: PlayerSort, label: string) => (
    <th aria-sort={sort === value ? (desc ? 'descending' : 'ascending') : 'none'}>
      <button type="button" className={`admin-sort${sort === value ? ' on' : ''}`} onClick={() => order(value)}>
        {label}
        <i aria-hidden="true">{sort === value ? (desc ? '▼' : '▲') : ''}</i>
      </button>
    </th>
  )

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
      <div className="admin-sorter">
        <label>
          {tr.admin.sortBy}
          <select
            value={sort}
            onChange={(event) => {
              setSort(event.target.value as PlayerSort)
              setPage(1)
            }}
          >
            {(Object.keys(tr.admin.sortNames) as PlayerSort[]).map((value) => (
              <option key={value} value={value}>
                {tr.admin.sortNames[value]}
              </option>
            ))}
          </select>
        </label>
        <button
          type="button"
          className="admin-icon"
          title={`${tr.admin.sortOrder}: ${desc ? tr.admin.descending : tr.admin.ascending}`}
          aria-label={`${tr.admin.sortOrder}: ${desc ? tr.admin.descending : tr.admin.ascending}`}
          onClick={() => {
            setDesc(!desc)
            setPage(1)
          }}
        >
          <svg viewBox="0 0 24 24" aria-hidden="true">
            <path d={desc ? 'M12 4v16M6 14l6 6 6-6' : 'M12 20V4M6 10l6-6 6 6'} />
          </svg>
        </button>
      </div>
      {error && <p className="error">{error}</p>}
      {data && (
        <>
          <div className="admin-scroll">
            <table className="admin-table">
              <thead>
                <tr>
                  {heading('name', tr.player)}
                  {heading('email', tr.email)}
                  {heading('registered', tr.admin.registeredAt)}
                  {heading('villages', tr.villageCount)}
                  {heading('lastLogin', tr.admin.lastLogin)}
                  {heading('banned', tr.admin.banStatus)}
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
                      <div className="admin-actions">
                        <BanState player={player} />
                        {player.online && <SignOutControl player={player} reload={reload} />}
                        <BanControl player={player} reload={reload} />
                      </div>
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
        <BanState player={player} />
        <div className="admin-actions">
          {player.online && <SignOutControl player={player} reload={reload} wide />}
          <BanControl player={player} reload={reload} wide />
        </div>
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
