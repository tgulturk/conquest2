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
      <ul className="rows">
        {player.villages.map((village) => (
          <li key={`${village.x}|${village.y}`}>
            <span>
              <Link to={`/harita?x=${village.x}&y=${village.y}`}>
                {village.name} ({village.x}|{village.y})
              </Link>
            </span>
            <b>
              {Number(village.points).toLocaleString('tr-TR')} {tr.points.toLocaleLowerCase('tr-TR')}
            </b>
          </li>
        ))}
      </ul>
    </article>
  )
}
