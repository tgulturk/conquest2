import { useState } from 'react'
import { confirm } from '../confirm'
import { amounts, army, resources } from '../format'
import { tr } from '../i18n/tr'
import { arrive, getMovements, type Movement } from './api'
import { dateTime, useCommand, useLive } from './hooks'
import { Badge, Countdown, PageHead, Pager, VillageLink } from './shared'

const kinds = ['Attack', 'Support', 'Return', 'Trade']
const kindTone: Record<string, 'bad' | 'good' | 'neutral' | 'info'> = {
  Attack: 'bad',
  Support: 'good',
  Return: 'neutral',
  Trade: 'info',
}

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
      <PageHead title={tr.admin.movements} total={data?.total} />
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
            <table className="admin-table">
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
                    <td data-label={tr.admin.kind}>
                      <Badge tone={kindTone[movement.kind] ?? 'neutral'}>{tr.admin.kinds[movement.kind] ?? movement.kind}</Badge>
                      {movement.returning && movement.kind !== 'Return' && <small> {tr.admin.returning}</small>}
                    </td>
                    <td data-label={tr.admin.homeVillage}>
                      <VillageLink village={movement.home} />
                    </td>
                    <td data-label={tr.admin.targetVillage}>
                      <VillageLink village={movement.target} />
                    </td>
                    <td data-label={tr.admin.carrying}>{load(movement)}</td>
                    <td data-label={tr.admin.sentAt}>{dateTime(movement.sentAt)}</td>
                    <td data-label={tr.admin.arrivesAt}>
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
