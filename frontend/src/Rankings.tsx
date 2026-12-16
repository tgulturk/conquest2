import { Link } from 'react-router'
import { getClanRankings, getRankings } from './api/client'
import Avatar from './Avatar'
import { tr } from './i18n/tr'
import { useData } from './useData'

export default function Rankings({ loadedAt }: { loadedAt: number | undefined }) {
  const rankings = useData(getRankings, 'rankings', loadedAt)
  const clans = useData(getClanRankings, 'clan-rankings', loadedAt)
  const message = rankings.error || clans.error

  return (
    <section>
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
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
              <tr key={row.name}>
                <td>{row.rank}</td>
                <td>
                  <Link className="player-link" to={`/oyuncu?ad=${encodeURIComponent(row.name)}`}>
                    <Avatar name={row.name} version={row.avatarVersion} />
                    {row.name}
                  </Link>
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
