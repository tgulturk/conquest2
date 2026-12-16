import { useState } from 'react'
import { confirm } from '../confirm'
import { amounts, army, resources } from '../format'
import { tr } from '../i18n/tr'
import { arrive, getMovements, type Movement } from './api'
import { dateTime, useCommand, useLive } from './hooks'
import { Countdown, Pager, VillageLink } from './shared'

const kinds = ['Attack', 'Support', 'Return', 'Trade']

function load(movement: Movement) {
  const carried = resources.some(([key]) => Number(movement.resources[key]) > 0) ? amounts(movement.resources) : ''
  if (!movement.units) return carried
  return carried ? `${army(movement.units)} · ${carried}` : army(movement.units)
}

export default function Movements() {
  const [kind, setKind] = useState('')
  const [player, setPlayer] = useState('')
  const [page, setPage] = useState(1)
  const { data, error: loadError, reload } = useLive(
    () => getMovements(kind, player, page),
    `movements ${kind} ${page} ${player}`,
  )
  const { error, busy, run } = useCommand(reload)

  return (
    <>
      <h2>{tr.admin.movements}</h2>
      <div className="admin-row">
        <select
          value={kind}
          aria-label={tr.admin.kind}
          onChange={(event) => {
            setKind(event.target.value)
            setPage(1)
          }}
        >
          <option value="">{tr.admin.allKinds}</option>
          {kinds.map((value) => (
            <option key={value} value={value}>
              {tr.admin.kinds[value]}
            </option>
          ))}
        </select>
        <input
          type="search"
          value={player}
          onChange={(event) => {
            setPlayer(event.target.value)
            setPage(1)
          }}
          placeholder={tr.player}
          aria-label={tr.player}
        />
      </div>
      {(loadError || error) && (
        <p className="error" role="alert">
          {loadError || error}
        </p>
      )}
      {data && (
        <>
          <div className="admin-scroll">
            <table>
              <thead>
                <tr>
                  <th>{tr.admin.kind}</th>
                  <th>{tr.admin.homeVillage}</th>
                  <th>{tr.admin.targetVillage}</th>
                  <th>{tr.admin.carrying}</th>
                  <th>{tr.admin.sentAt}</th>
                  <th>{tr.admin.arrivesAt}</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {data.movements.map((movement) => (
                  <tr key={movement.id}>
                    <td>
                      {tr.admin.kinds[movement.kind] ?? movement.kind}
                      {movement.returning && movement.kind !== 'Return' && <small> · {tr.admin.returning}</small>}
                    </td>
                    <td>
                      <VillageLink village={movement.home} />
                    </td>
                    <td>
                      <VillageLink village={movement.target} />
                    </td>
                    <td>{load(movement)}</td>
                    <td>{dateTime(movement.sentAt)}</td>
                    <td>
                      {dateTime(movement.arrivesAt)}
                      <br />
                      <Countdown to={movement.arrivesAt} />
                    </td>
                    <td>
                      <button
                        type="button"
                        disabled={busy}
                        onClick={async () => {
                          if (await confirm(tr.admin.confirmArrive)) await run(() => arrive(movement.id))
                        }}
                      >
                        {tr.admin.arriveNow}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {data.movements.length === 0 && <p>{tr.admin.noMovements}</p>}
          <Pager page={page} total={data.total} pageSize={data.pageSize} onChange={setPage} />
        </>
      )}
    </>
  )
}
