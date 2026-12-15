import { Link, useSearchParams } from 'react-router'
import { getClanRankings, getPlayer, getRankings } from './api/client'
import { tr } from './i18n/tr'
import { useData } from './useData'

export default function Rankings({ loadedAt }: { loadedAt: number | undefined }) {
  const name = useSearchParams()[0].get('oyuncu')
  const rankings = useData(getRankings, 'rankings', loadedAt)
  const clans = useData(getClanRankings, 'clan-rankings', loadedAt)
  const profile = useData(() => (name ? getPlayer(name) : Promise.resolve(null)), name ?? '', loadedAt)
  const message = rankings.error || profile.error || clans.error
  const player = profile.data

  return (
    <section>
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
      {player && (
        <article>
          <h2>{player.name}</h2>
          <p>
            {tr.rank}: {player.rank} · {tr.points}: {player.points} · {tr.villageCount}: {player.villages.length}
          </p>
          {player.clanId && (
            <p>
              {tr.clan}: <Link to={`/klan?klan=${player.clanId}`}>{player.clanName} [{player.clanTag}]</Link>
            </p>
          )}
          <p>
            <Link to={`/mesajlar?kime=${encodeURIComponent(player.name)}`}>{tr.writeMessage}</Link>
          </p>
          <ul className="rows">
            {player.villages.map((village) => (
              <li key={`${village.x}|${village.y}`}>
                <Link to={`/harita?x=${village.x}&y=${village.y}`}>
                  {village.name} ({village.x}|{village.y})
                </Link>
                <span>{village.points}</span>
              </li>
            ))}
          </ul>
        </article>
      )}
      <h2>{tr.rankings}</h2>
      <div className="scroll">
        <table>
          <thead>
            <tr>
              <th>{tr.rank}</th>
              <th>{tr.player}</th>
              <th>{tr.points}</th>
              <th>{tr.villageCount}</th>
              <th>{tr.averagePoints}</th>
            </tr>
          </thead>
          <tbody>
            {rankings.data?.map((row) => (
              <tr key={row.name} className={row.name === name ? 'selected' : ''}>
                <td>{row.rank}</td>
                <td>
                  <Link to={`/siralama?oyuncu=${encodeURIComponent(row.name)}`}>{row.name}</Link>
                  {row.clan && <small> [{row.clan}]</small>}
                </td>
                <td>{row.points}</td>
                <td>{row.villages}</td>
                <td>{row.average}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {clans.data && clans.data.length > 0 && (
        <>
          <h2>{tr.clanRankings}</h2>
          <div className="scroll">
            <table>
              <thead>
                <tr>
                  <th>{tr.rank}</th>
                  <th>{tr.clan}</th>
                  <th>{tr.clanMembersCount}</th>
                  <th>{tr.points}</th>
                </tr>
              </thead>
              <tbody>
                {clans.data.map((row) => (
                  <tr key={row.id}>
                    <td>{row.rank}</td>
                    <td>
                      <Link to={`/klan?klan=${row.id}`}>
                        {row.name} [{row.tag}]
                      </Link>
                    </td>
                    <td>{row.members}</td>
                    <td>{row.points}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </section>
  )
}
