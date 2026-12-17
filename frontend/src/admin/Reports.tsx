import { Fragment, useState } from 'react'
import { amounts, army, resources } from '../format'
import { tr } from '../i18n/tr'
import { getReports, type Report } from './api'
import { dateTime, useLive } from './hooks'
import ReportDetail from './ReportDetail'
import { Badge, PageHead, Pager } from './shared'

const kinds = ['Attack', 'Support', 'Trade']
const kindTone: Record<string, 'bad' | 'good' | 'info'> = { Attack: 'bad', Support: 'good', Trade: 'info' }

function Side({
  village,
  x,
  y,
  player,
  label,
}: {
  village: string
  x: number | string
  y: number | string
  player?: string | null
  label?: string
}) {
  return (
    <>
      {village} ({x}|{y})
      <br />
      <small>
        {label ? `${label}: ` : ''}
        {player ?? tr.admin.noPlayer}
      </small>
    </>
  )
}

function outcome(report: Report) {
  if (report.attackerWon == null) return null
  return (
    <>
      <Badge tone={report.attackerWon ? 'bad' : 'good'}>
        {report.attackerWon ? tr.admin.attackerWon : tr.admin.defenderWon}
      </Badge>
      {report.conquered && <small> {tr.admin.conquered}</small>}
    </>
  )
}

function details(report: Report) {
  const loot = resources.some(([key]) => Number(report.resources[key]) > 0) ? amounts(report.resources) : ''
  if (!report.attackerUnits) return loot
  const sent = `${tr.admin.attackers}: ${army(report.attackerUnits)} (${tr.admin.losses}: ${army(report.attackerLosses ?? [])})`
  const stood = `${report.kind === 'Support' ? tr.admin.supportTroops : tr.admin.defenders}: ${army(report.defenderUnits ?? [])} (${tr.admin.losses}: ${army(report.defenderLosses ?? [])})`
  return (
    <>
      {sent}
      <br />
      {stood}
      {loot && (
        <>
          <br />
          {loot}
        </>
      )}
    </>
  )
}

export default function Reports() {
  const [kind, setKind] = useState('')
  const [player, setPlayer] = useState('')
  const [page, setPage] = useState(1)
  const [open, setOpen] = useState('')
  const { data, error } = useLive(() => getReports(kind, player, page), `reports ${kind} ${page} ${player}`)

  return (
    <>
      <PageHead title={tr.admin.reports} total={data?.total} />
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
              {tr.admin.reportKinds[value]}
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
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {data && (
        <>
          <div className="admin-scroll">
            <table className="admin-table">
              <thead>
                <tr>
                  <th>{tr.admin.kind}</th>
                  <th>{tr.admin.reportAt}</th>
                  <th>{tr.admin.fromSide}</th>
                  <th>{tr.admin.toSide}</th>
                  <th>{tr.admin.result}</th>
                  <th>{tr.admin.carrying}</th>
                </tr>
              </thead>
              <tbody>
                {data.reports.map((report) => {
                  const key = `${report.kind === 'Trade' ? 'T' : 'B'}${report.id}`
                  const shown = open === key
                  return (
                    <Fragment key={key}>
                      <tr
                        className="admin-clickable"
                        tabIndex={0}
                        aria-expanded={shown}
                        onClick={() => setOpen(shown ? '' : key)}
                        onKeyDown={(event) => {
                          if (event.key === 'Enter' || event.key === ' ') {
                            event.preventDefault()
                            setOpen(shown ? '' : key)
                          }
                        }}
                      >
                        <td data-label={tr.admin.kind}>
                          <Badge tone={kindTone[report.kind] ?? 'info'}>{tr.admin.reportKinds[report.kind] ?? report.kind}</Badge>
                        </td>
                        <td data-label={tr.admin.reportAt}>{dateTime(report.at)}</td>
                        <td data-label={tr.admin.fromSide}>
                          <Side village={report.fromVillage} x={report.fromX} y={report.fromY} player={report.fromPlayer} />
                        </td>
                        <td data-label={tr.admin.toSide}>
                          <Side
                            village={report.toVillage}
                            x={report.toX}
                            y={report.toY}
                            player={report.toPlayer}
                            label={report.kind === 'Support' ? tr.admin.supporter : undefined}
                          />
                        </td>
                        <td data-label={tr.admin.result}>{outcome(report)}</td>
                        <td data-label={tr.admin.carrying}>{details(report)}</td>
                      </tr>
                      {shown && (
                        <tr className="admin-detail">
                          <td colSpan={6}>
                            <ReportDetail report={report} />
                          </td>
                        </tr>
                      )}
                    </Fragment>
                  )
                })}
              </tbody>
            </table>
          </div>
          {data.reports.length === 0 && <p>{tr.admin.noReports}</p>}
          <Pager page={page} total={data.total} pageSize={data.pageSize} onChange={setPage} />
        </>
      )}
    </>
  )
}
