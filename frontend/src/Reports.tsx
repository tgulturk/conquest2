import { useState, type ReactNode } from 'react'
import {
  deleteReports,
  getReports,
  getTradeReports,
  readReports,
  type Report,
  type ReportKind,
  type TradeReport,
} from './api/client'
import { resources } from './format'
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

  const items = shown ?? []
  const all = items.length > 0 && chosen.length === items.length

  return (
    <section className="reports">
      <div className="subtabs">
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
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
      {shown?.length === 0 && (
        <div className="mail-empty">
          <p>{tr.noReports}</p>
        </div>
      )}
      {items.length > 0 && (
        <>
          <div className="mail-actions">
            <label>
              <input
                type="checkbox"
                checked={all}
                onChange={(e) => setPicked(e.target.checked ? items.map((r) => Number(r.id)) : [])}
              />
              {tr.selectAll}
            </label>
            {chosen.length > 0 && (
              <>
                <button type="button" disabled={busy} onClick={() => act(readReports)}>
                  {tr.markRead}
                </button>
                <button type="button" disabled={busy} onClick={() => act(deleteReports)}>
                  {tr.delete} ({chosen.length})
                </button>
              </>
            )}
          </div>
          <ul className="mail-list">
            {items.map((report) => {
              const id = Number(report.id)
              const good = 'goods' in report || report.attacking === report.attackerWon
              const [from, to] = 'goods' in report ? [report.sender, report.receiver] : [report.attacker, report.defender]
              return (
                <li key={`${kind}:${id}`} className={report.read ? 'mail-item report' : 'mail-item report unread'}>
                  <input
                    type="checkbox"
                    aria-label={tr.select}
                    checked={picked.includes(id)}
                    onChange={(e) => setPicked(e.target.checked ? [...picked, id] : picked.filter((other) => other !== id))}
                  />
                  <details
                    onToggle={(e) => {
                      if (e.currentTarget.open && !report.read) void run(() => readReports(kind, [id]))
                    }}
                  >
                    <summary>
                      <span className={`report-mark ${'goods' in report ? 'trade' : good ? 'good' : 'bad'}`}>
                        <img src={`/assets/panel/${'goods' in report ? 'building-12' : tab === 'attack' ? 'icon-troops' : 'unit-2'}.png`} alt="" />
                      </span>
                      <span className="mail-head">
                        <b>
                          {place(from)} → {place(to)}
                        </b>
                        <small>
                          {!('goods' in report) && (
                            <span className={good ? 'report-won' : 'report-lost'}>
                              {report.attackerWon ? tr.attackerWon : tr.defenderWon}
                              {' · '}
                            </span>
                          )}
                          {when(report.at)}
                        </small>
                      </span>
                    </summary>
                    <div className="report-body">
                      {'goods' in report ? <Goods title={tr.resourcesTitle} value={report.goods} /> : <Battle report={report} />}
                    </div>
                  </details>
                </li>
              )
            })}
          </ul>
        </>
      )}
    </section>
  )
}

type Amounts = TradeReport['goods']

function Goods({ title, value }: { title: string; value: Amounts }) {
  return (
    <div className="report-line">
      <span>{title}</span>
      <span className="cost">
        {resources.map(([key, label]) => (
          <span key={key} title={label}>
            <img className="cost-icon" src={`/assets/hud/icon-${key}.png`} alt="" />
            <span className="sr-only">{label} </span>
            {Math.floor(Number(value[key]))}
          </span>
        ))}
      </span>
    </div>
  )
}

function Battle({ report }: { report: Report }) {
  return (
    <>
      <Side title={tr.attacker} units={report.attackerUnits} losses={report.attackerLosses} />
      {report.defenderUnits && report.defenderLosses ? (
        <Side title={tr.defender} units={report.defenderUnits} losses={report.defenderLosses} />
      ) : (
        <p>{tr.unknownDefenders}</p>
      )}
      <Goods title={tr.loot} value={report.loot} />
      <Line title={tr.luck}>%{report.luck}</Line>
      {report.wallBefore !== null && (
        <Line title={tr.wallDown}>
          {report.wallBefore} → {report.wallAfter}
        </Line>
      )}
      {report.targetBuildingId !== null && (
        <Line title={tr.buildingDown}>
          {tr.buildingNames[Number(report.targetBuildingId)]}{' '}
          {report.targetBefore === null ? tr.notHit : `${report.targetBefore} → ${report.targetAfter}`}
        </Line>
      )}
      {report.loyaltyBefore !== null && (
        <Line title={tr.loyalty}>
          {report.loyaltyBefore} → {report.loyaltyAfter}
          {report.conquered && <strong> · {tr.conquered}</strong>}
        </Line>
      )}
      {report.seenResources && <Goods title={tr.seenResources} value={report.seenResources} />}
      {report.seenBuildings && (
        <Line title={tr.seenBuildings}>
          {report.seenBuildings
            .map((level, i) => (Number(level) > 0 ? `${tr.buildingNames[i + 1]} ${level}` : ''))
            .filter(Boolean)
            .join(', ')}
        </Line>
      )}
      {report.seenOutsideUnits && (
        <div className="report-side">
          <h4>{tr.seenOutside}</h4>
          <Army units={report.seenOutsideUnits} />
        </div>
      )}
    </>
  )
}

function Line({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="report-line">
      <span>{title}</span>
      <span>{children}</span>
    </div>
  )
}

function Army({ units, losses }: { units: (number | string)[]; losses?: (number | string)[] }) {
  const present = units.map((count, i) => [i, Number(count)] as const).filter(([, count]) => count > 0)
  if (present.length === 0) return <p>{tr.none}</p>
  return (
    <ul className="report-army">
      {present.map(([i, count]) => (
        <li key={i} title={tr.unitNames[i + 1]}>
          <img src={`/assets/panel/unit-${i + 1}.png`} alt={tr.unitNames[i + 1]} />
          <b>{count}</b>
          {losses && <i className={Number(losses[i]) > 0 ? 'bad' : undefined}>{Number(losses[i]) > 0 ? `−${losses[i]}` : '0'}</i>}
        </li>
      ))}
    </ul>
  )
}

interface SideProps {
  title: string
  units: (number | string)[]
  losses: (number | string)[]
}

function Side({ title, units, losses }: SideProps) {
  return (
    <div className="report-side">
      <h4>{title}</h4>
      <Army units={units} losses={losses} />
    </div>
  )
}
