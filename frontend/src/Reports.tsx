import { useMemo, useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import {
  deleteReports,
  getReports,
  getTradeReports,
  readReports,
  type Report,
  type ReportKind,
  type TradeReport,
  type Village,
} from './api/client'
import { resources } from './format'
import { tr } from './i18n/tr'
import { useAction } from './useAction'
import { useData } from './useData'
import Notice from './Notice'

type Tab = 'attack' | 'defence' | 'trade'

interface Props {
  /** The player's own villages, which are not worth a link to the map. */
  villages: Village[]
  loadedAt: number | undefined
  reload: () => Promise<void>
}

const ArchivePage = 20

const when = (at: string) => new Date(at).toLocaleString('tr-TR')

/** A village in a report; another player's village opens on the map. */
function Place({ village, own }: { village: Report['attacker']; own: boolean }) {
  // The server sends an empty name where it hides who attacked the obelisk.
  if (village.name === '') return <>{tr.hiddenAttacker}</>
  const text = `${village.name} (${village.x}|${village.y})`
  if (own) return <>{text}</>
  return (
    <Link className="place-link" to={`/harita?x=${village.x}&y=${village.y}`} title={tr.showOnMap}>
      {text}
    </Link>
  )
}

export default function Reports({ villages, loadedAt, reload }: Props) {
  const [tab, setTab] = useState<Tab>('attack')
  const [picked, setPicked] = useState<number[]>([])
  const [archiveOpen, setArchiveOpen] = useState(false)
  const [archiveShown, setArchiveShown] = useState(ArchivePage)
  const battles = useData(getReports, 'reports', loadedAt)
  const trades = useData(getTradeReports, 'trades', loadedAt)
  const { error, busy, run, clear } = useAction(reload)

  const kind: ReportKind = tab === 'trade' ? 'trade-reports' : 'reports'
  const shown: (Report | TradeReport)[] | undefined =
    tab === 'trade' ? trades.data : battles.data?.filter((r) => r.attacking === (tab === 'attack'))
  const chosen = picked.filter((id) => shown?.some((r) => Number(r.id) === id))
  const message = error || battles.error || trades.error

  const act = (action: (kind: ReportKind, ids: number[]) => Promise<void>) =>
    run(() => action(kind, chosen).then(() => setPicked([])))

  // Counted for every tab, so the ones not shown tell what is waiting in them too.
  const unread: Record<Tab, number> = {
    attack: battles.data?.filter((r) => r.attacking && !r.read).length ?? 0,
    defence: battles.data?.filter((r) => !r.attacking && !r.read).length ?? 0,
    trade: trades.data?.filter((r) => !r.read).length ?? 0,
  }

  const items = shown ?? []
  // What came in the last hour stays on top; the rest waits in the archive, which fills a page at a time.
  // The clock is read again whenever the reports are, so a report ages into the archive on the next refresh.
  // eslint-disable-next-line react-hooks/exhaustive-deps
  const limit = useMemo(() => Date.now() - 60 * 60 * 1000, [battles.data, trades.data])
  const recent = items.filter((r) => Date.parse(r.at) >= limit)
  const old = items.filter((r) => Date.parse(r.at) < limit)
  const oldUnread = old.filter((r) => !r.read).length
  const all = items.length > 0 && chosen.length === items.length

  const isOwn = (village: Report['attacker']) =>
    villages.some((mine) => Number(mine.x) === Number(village.x) && Number(mine.y) === Number(village.y))

  const row = (report: Report | TradeReport) => {
    const id = Number(report.id)
    const good = 'goods' in report || report.attacking === report.attackerWon
    const [from, to] = 'goods' in report ? [report.sender, report.receiver] : [report.attacker, report.defender]
    return (
      <li key={`${kind}:${id}`} className={report.read ? 'mail-item' : 'mail-item unread'}>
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
              <img src={`/assets/panel/${'goods' in report ? 'building-12' : tab === 'attack' ? 'icon-troops' : 'unit-2'}.webp`} alt="" />
            </span>
            <span className="mail-head">
              <b>
                <Place village={from} own={isOwn(from)} /> → <Place village={to} own={isOwn(to)} />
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
            {!report.read && <em className="new-pill">{tr.newReport}</em>}
          </summary>
          <div className="report-body">
            {'goods' in report ? <Goods title={tr.resourcesTitle} value={report.goods} /> : <Battle report={report} />}
          </div>
        </details>
      </li>
    )
  }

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
              setArchiveOpen(false)
              setArchiveShown(ArchivePage)
            }}
          >
            {tr.reportTabs[value]}
            {unread[value] > 0 && (
              <i className="tab-count" aria-label={tr.unreadCount.replace('{count}', String(unread[value]))}>
                {unread[value] > 99 ? '99+' : unread[value]}
              </i>
            )}
          </button>
        ))}
      </div>
      {message && (
        <Notice message={message} onClose={clear} />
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
          {recent.length > 0 && <ul className="mail-list">{recent.map(row)}</ul>}
          {old.length > 0 && (
            <details
              className="report-archive"
              open={archiveOpen}
              onToggle={(e) => setArchiveOpen(e.currentTarget.open)}
            >
              <summary>
                <span>
                  {tr.archive} <b>({old.length})</b>
                </span>
                {oldUnread > 0 && <em className="new-pill">{tr.unreadCount.replace('{count}', String(oldUnread))}</em>}
              </summary>
              {archiveOpen && (
                <>
                  <ul className="mail-list">{old.slice(0, archiveShown).map(row)}</ul>
                  {old.length > archiveShown && (
                    <button type="button" className="archive-more" onClick={() => setArchiveShown(archiveShown + ArchivePage)}>
                      {tr.showMore} ({old.length - archiveShown})
                    </button>
                  )}
                </>
              )}
            </details>
          )}
        </>
      )}
    </section>
  )
}

const buildingFiles: Record<number, string> = {
  1: 'headquarters',
  2: 'woodcutter',
  3: 'clay-pit',
  4: 'iron-mine',
  5: 'farm',
  6: 'rally-point',
  7: 'warehouse',
  8: 'barracks',
  9: 'stable',
  10: 'smithy',
  11: 'wall',
  12: 'market',
  13: 'palace',
  14: 'workshop',
  15: 'hidden-stash',
}

type Amounts = TradeReport['goods']

function Goods({ title, value }: { title: string; value: Amounts }) {
  return (
    <div className="report-line">
      <span>{title}</span>
      <span className="cost">
        {resources.map(([key, label]) => (
          <span key={key} title={label}>
            <img className="cost-icon" src={`/assets/hud/icon-${key}.webp`} alt="" />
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
      <Side title={tr.attacker} units={report.attackerUnits} losses={report.attackerLosses} bonus={Number(report.attackerBonus)} />
      {report.defenderUnits && report.defenderLosses ? (
        <Side title={tr.defender} units={report.defenderUnits} losses={report.defenderLosses} bonus={Number(report.defenderBonus)} />
      ) : (
        <>
          {Number(report.defenderBonus) > 0 && (
            <h4>
              {tr.defender} <Bonus percent={Number(report.defenderBonus)} />
            </h4>
          )}
          <p>{tr.unknownDefenders}</p>
        </>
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
        <div className="report-side">
          <h4>{tr.seenBuildings}</h4>
          <ul className="report-buildings">
            {report.seenBuildings
              .map((level, i) => [i + 1, Number(level)] as const)
              .filter(([, level]) => level > 0)
              .map(([id, level]) => (
                <li key={id}>
                  <img src={`/assets/buildings/${buildingFiles[id]}.webp`} alt="" />
                  <span>{tr.buildingNames[id]}</span>
                  <b>{level}</b>
                </li>
              ))}
          </ul>
        </div>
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
          <img src={`/assets/panel/unit-${i + 1}.webp`} alt={tr.unitNames[i + 1]} />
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
  /** The obelisk bonus this side fought with, in percent. */
  bonus?: number
}

/** The sign of a side that fought with the bonus of the obelisk. */
function Bonus({ percent }: { percent: number }) {
  return (
    <span className="bonus-pill" title={tr.obelisk.bonusTitle}>
      {tr.obelisk.title} +%{percent}
    </span>
  )
}

function Side({ title, units, losses, bonus = 0 }: SideProps) {
  return (
    <div className="report-side">
      <h4>
        {title}
        {bonus > 0 && <Bonus percent={bonus} />}
      </h4>
      <Army units={units} losses={losses} />
    </div>
  )
}
