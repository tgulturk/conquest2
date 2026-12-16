import { useState } from 'react'
import { Link } from 'react-router'
import Empty from '../Empty'
import { tr } from '../i18n/tr'
import { getFeedback } from './api'
import { dateTime, useLive } from './hooks'
import { Pager } from './shared'

export default function Feedback() {
  const [page, setPage] = useState(1)
  const { data, error } = useLive(() => getFeedback(page), `feedback ${page}`)

  return (
    <>
      <h2>{tr.admin.feedback}</h2>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {data?.items.length === 0 && <Empty text={tr.admin.noFeedback} />}
      {data && data.items.length > 0 && (
        <>
          <div className="admin-scroll">
            <table className="admin-feedback">
              <thead>
                <tr>
                  <th>{tr.player}</th>
                  <th>{tr.admin.feedbackAt}</th>
                  <th>{tr.admin.kind}</th>
                  <th>{tr.feedback.message}</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((item) => (
                  <tr key={item.id}>
                    <td>
                      {item.playerId && item.player ? (
                        <Link to={`/oyuncular/${item.playerId}`}>{item.player}</Link>
                      ) : (
                        tr.deletedPlayer
                      )}
                    </td>
                    <td>{dateTime(item.at)}</td>
                    <td>{tr.feedback.kinds[item.kind] ?? item.kind}</td>
                    <td>{item.body}</td>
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
