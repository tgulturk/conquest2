import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router'
import { getClanRankings, getMe, getMyClan, getRankings } from './api/client'
import Avatar from './Avatar'
import { tr } from './i18n/tr'
import { useData } from './useData'

export default function Rankings({ loadedAt }: { loadedAt: number | undefined }) {
  const rankings = useData(getRankings, 'rankings', loadedAt)
  const clans = useData(getClanRankings, 'clan-rankings', loadedAt)
  const me = useData(getMe, 'rankings-me', loadedAt).data?.userName
  const myClan = useData(getMyClan, 'rankings-my-clan', loadedAt).data?.id
  const mine = useRef<HTMLTableRowElement>(null)
  const message = rankings.error || clans.error
  const [tab, setTab] = useState<'players' | 'clans'>('players')

  // The row can be far down a long list.
  useEffect(() => {
    mine.current?.scrollIntoView({ block: 'center' })
  }, [tab, rankings.data, clans.data, me, myClan])

  return (
    <section>
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
      <div className="subtabs">
        <button type="button" aria-pressed={tab === 'players'} onClick={() => setTab('players')}>
          {tr.playersTab}
        </button>
        <button type="button" aria-pressed={tab === 'clans'} onClick={() => setTab('clans')}>
          {tr.clansTab}
        </button>
      </div>
      {tab === 'players' && (
      <div className="scroll">
        <table className="ranking">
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
              <tr key={row.name} ref={row.name === me ? mine : undefined} className={row.name === me ? 'selected own-row' : undefined}>
                <td>{row.rank}</td>
                <td>
                  <Link className="player-link" to={`/oyuncu?ad=${encodeURIComponent(row.name)}`}>
                    <Avatar name={row.name} version={row.avatarVersion} />
                    {row.name}
                  </Link>
                  {row.name === me && <span className="own-badge">{tr.you}</span>}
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
      )}
      {tab === 'clans' && clans.data?.length === 0 && (
        <div className="mail-empty">
          <p>{tr.noClans}</p>
        </div>
      )}
      {tab === 'clans' && clans.data && clans.data.length > 0 && (
          <div className="scroll">
            <table className="ranking">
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
                  <tr key={row.id} ref={row.id === myClan ? mine : undefined} className={row.id === myClan ? 'selected own-row' : undefined}>
                    <td>{row.rank}</td>
                    <td>
                      <Link to={`/klan?klan=${row.id}`}>
                        {row.name} [{row.tag}]
                      </Link>
                      {row.id === myClan && <span className="own-badge">{tr.you}</span>}
                    </td>
                    <td>{row.members}</td>
                    <td>{row.points}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
      )}
    </section>
  )
}
