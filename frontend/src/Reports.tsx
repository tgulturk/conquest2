import { useState } from 'react'
import {
  deleteReports,
  getReports,
  getTradeReports,
  readReports,
  type Report,
  type ReportKind,
  type TradeReport,
} from './api/client'
import { amounts, army } from './format'
import { tr } from './i18n/tr'
import { useAction } from './useAction'
import { useData } from './useData'

type Tab = 'attack' | 'defence' | 'trade'

interface Props {
  loadedAt: number | undefined
  reload: () => Promise<void>
}

const place = (village: Report['attacker']) => `${village.name} (${village.x}|${village.y})`
const when = (at: string) => new Date(at).toLocaleString('tr-TR')

export default function Reports({ loadedAt, reload }: Props) {
  const [tab, setTab] = useState<Tab>('attack')
  const [picked, setPicked] = useState<number[]>([])
  const battles = useData(getReports, 'reports', loadedAt)
  const trades = useData(getTradeReports, 'trades', loadedAt)
  const { error, busy, run } = useAction(reload)

  const kind: ReportKind = tab === 'trade' ? 'trade-reports' : 'reports'
  const shown: (Report | TradeReport)[] | undefined =
    tab === 'trade' ? trades.data : battles.data?.filter((r) => r.attacking === (tab === 'attack'))
  const chosen = picked.filter((id) => shown?.some((r) => Number(r.id) === id))
  const message = error || battles.error || trades.error

  const act = (action: (kind: ReportKind, ids: number[]) => Promise<void>) =>
    run(() => action(kind, chosen).then(() => setPicked([])))

  return (
    <section>
      <h2>{tr.reports}</h2>
      <div className="toolbar">
        {(['attack', 'defence', 'trade'] as const).map((value) => (
          <button
            key={value}
            type="button"
            aria-pressed={tab === value}
            onClick={() => {
              setTab(value)
              setPicked([])
            }}
          >
            {tr.reportTabs[value]}
          </button>
        ))}
      </div>
      <div className="toolbar">
        <button type="button" disabled={busy || chosen.length === 0} onClick={() => act(deleteReports)}>
          {tr.delete}
        </button>
        <button type="button" disabled={busy || chosen.length === 0} onClick={() => act(readReports)}>
          {tr.markRead}
        </button>
        <button
          type="button"
          disabled={!shown?.length}
          onClick={() => setPicked(chosen.length === shown?.length ? [] : (shown ?? []).map((r) => Number(r.id)))}
        >
          {tr.selectAll}
        </button>
      </div>
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
      {shown?.length === 0 && <p>{tr.noReports}</p>}
      {shown?.map((report) => {
        const id = Number(report.id)
        return (
          <div key={`${kind}:${id}`} className="report pick">
            <input
              type="checkbox"
              aria-label={tr.select}
              checked={picked.includes(id)}
              onChange={(e) => setPicked(e.target.checked ? [...picked, id] : picked.filter((other) => other !== id))}
            />
            <details
              className={report.read ? '' : 'unread'}
              onToggle={(e) => {
                if (e.currentTarget.open && !report.read) void run(() => readReports(kind, [id]))
              }}
            >
              <summary>
                {'goods' in report ? (
                  <>
                    {place(report.sender)} → {place(report.receiver)}
                  </>
                ) : (
                  <>
                    {place(report.attacker)} → {place(report.defender)} ·{' '}
                    {report.attackerWon ? tr.attackerWon : tr.defenderWon}
                  </>
                )}
                <br />
                <small>{when(report.at)}</small>
              </summary>
              {'goods' in report ? <p>{amounts(report.goods)}</p> : <Battle report={report} />}
            </details>
          </div>
        )
      })}
    </section>
  )
}

function Battle({ report }: { report: Report }) {
  return (
    <>
      <p>
        {tr.luck}: %{report.luck}
      </p>
      <Side title={tr.attacker} units={report.attackerUnits} losses={report.attackerLosses} />
      {report.defenderUnits && report.defenderLosses ? (
        <Side title={tr.defender} units={report.defenderUnits} losses={report.defenderLosses} />
      ) : (
        <p>{tr.unknownDefenders}</p>
      )}
      <p>
        {tr.loot}: {amounts(report.loot)}
      </p>
      {report.wallBefore !== null && (
        <p>
          {tr.wallDown}: {report.wallBefore} → {report.wallAfter}
        </p>
      )}
      {report.targetBuildingId !== null && (
        <p>
          {tr.buildingDown}: {tr.buildingNames[Number(report.targetBuildingId)]}{' '}
          {report.targetBefore === null ? tr.notHit : `${report.targetBefore} → ${report.targetAfter}`}
        </p>
      )}
      {report.loyaltyBefore !== null && (
        <p>
          {tr.loyalty}: {report.loyaltyBefore} → {report.loyaltyAfter}
          {report.conquered && <strong> · {tr.conquered}</strong>}
        </p>
      )}
      {report.seenResources && (
        <p>
          {tr.seenResources}: {amounts(report.seenResources)}
        </p>
      )}
      {report.seenBuildings && (
        <p>
          {tr.seenBuildings}:{' '}
          {report.seenBuildings
            .map((level, i) => (Number(level) > 0 ? `${tr.buildingNames[i + 1]} ${level}` : ''))
            .filter(Boolean)
            .join(', ')}
        </p>
      )}
      {report.seenOutsideUnits && (
        <p>
          {tr.seenOutside}: {army(report.seenOutsideUnits)}
        </p>
      )}
    </>
  )
}

interface SideProps {
  title: string
  units: (number | string)[]
  losses: (number | string)[]
}

function Side({ title, units, losses }: SideProps) {
  return (
    <p>
      <strong>{title}</strong>
      <br />
      {tr.sent}: {army(units)}
      <br />
      {tr.lost}: {army(losses)}
    </p>
  )
}
