import { Link } from 'react-router'
import { getPlayer } from './api/client'
import Avatar from './Avatar'
import { tr } from './i18n/tr'
import { useData } from './useData'

/** What anyone can see of a player. */
export default function Profile({ name, loadedAt }: { name: string; loadedAt: number | undefined }) {
  const { data: player, error } = useData(() => getPlayer(name), name, loadedAt)

  if (error)
    return (
      <p className="error" role="alert">
        {error}
      </p>
    )
  if (!player) return <p>{tr.loading}</p>

  return (
    <article className="profile">
      <header>
        <Avatar name={player.name} version={player.avatarVersion} large />
        <dl className="stats">
          <div>
            <dt>{tr.rank}</dt>
            <dd>{player.rank}</dd>
          </div>
          <div>
            <dt>{tr.points}</dt>
            <dd>{Number(player.points).toLocaleString('tr-TR')}</dd>
          </div>
          <div>
            <dt>{tr.villageCount}</dt>
            <dd>{player.villages.length}</dd>
          </div>
        </dl>
      </header>
      {player.clanId && (
        <p>
          {tr.clan}:{' '}
          <Link to={`/klan?klan=${player.clanId}`}>
            {player.clanName} [{player.clanTag}]
          </Link>
        </p>
      )}
      {player.about && <p className="profile-about">{player.about}</p>}
      <Link className="profile-message" to={`/mesajlar?kime=${encodeURIComponent(player.name)}`}>
        {tr.writeMessage}
      </Link>
      <h3>{tr.villages}</h3>
      <div className="profile-villages">
        <table>
          <thead>
            <tr>
              <th>{tr.village}</th>
              <th>{tr.coordinates}</th>
              <th>{tr.points}</th>
            </tr>
          </thead>
          <tbody>
            {player.villages.map((village) => (
              <tr key={`${village.x}|${village.y}`}>
                <td>
                  <Link to={`/harita?x=${village.x}&y=${village.y}`}>{village.name}</Link>
                </td>
                <td>
                  <span className="coords">
                    {village.x} | {village.y}
                  </span>
                </td>
                <td>{Number(village.points).toLocaleString('tr-TR')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </article>
  )
}
