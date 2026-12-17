import type { ReactNode } from 'react'
import { resources } from '../format'
import { tr } from '../i18n/tr'
import type { Report } from './api'

type Amounts = Report['resources']
type Count = number | string

function Line({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="report-line">
      <span>{title}</span>
      <span>{children}</span>
    </div>
  )
}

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

function Army({ units, losses }: { units: Count[]; losses?: Count[] }) {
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

function Side({ title, units, losses }: { title: string; units: Count[]; losses: Count[] }) {
  return (
    <div className="report-side">
      <h4>{title}</h4>
      <Army units={units} losses={losses} />
    </div>
  )
}

/** Everything the report kept, with nothing hidden from the admin: the defenders and what the spies saw. */
export default function ReportDetail({ report }: { report: Report }) {
  if (!report.attackerUnits) {
    return (
      <div className="report-body">
        <Goods title={tr.resourcesTitle} value={report.resources} />
      </div>
    )
  }

  return (
    <div className="report-body">
      <Side title={tr.attacker} units={report.attackerUnits} losses={report.attackerLosses ?? []} />
      <Side title={report.kind === 'Support' ? tr.admin.supportTroops : tr.defender} units={report.defenderUnits ?? []} losses={report.defenderLosses ?? []} />
      <Goods title={tr.loot} value={report.resources} />
      <Line title={tr.luck}>%{report.luck}</Line>
      {report.wallBefore != null && (
        <Line title={tr.wallDown}>
          {report.wallBefore} → {report.wallAfter}
        </Line>
      )}
      {report.targetBuildingId != null && (
        <Line title={tr.buildingDown}>
          {tr.buildingNames[Number(report.targetBuildingId)]}{' '}
          {report.targetBefore == null ? tr.notHit : `${report.targetBefore} → ${report.targetAfter}`}
        </Line>
      )}
      {report.loyaltyBefore != null && (
        <Line title={tr.loyalty}>
          {report.loyaltyBefore} → {report.loyaltyAfter}
          {report.conquered && <strong> · {tr.conquered}</strong>}
        </Line>
      )}
      {report.seen && <Goods title={tr.seenResources} value={report.seen} />}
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
    </div>
  )
}
