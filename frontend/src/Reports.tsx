import { useEffect, useState } from 'react'
import { getReports, type Report } from './api/client'
import { errorText } from './errorText'
import { amounts, army } from './format'
import { tr } from './i18n/tr'
import TradeReports from './TradeReports'

/** Fetched again together with the villages, which change whenever a battle is fought. */
export default function Reports({ loadedAt }: { loadedAt: number | undefined }) {
  const [reports, setReports] = useState<Report[]>()
  const [error, setError] = useState('')

  useEffect(() => {
    let current = true
    getReports().then(
      (result) => {
        if (!current) return
        setReports(result)
        setError('')
      },
      (caught: unknown) => current && setError(errorText(caught)),
    )
    return () => {
      current = false
    }
  }, [loadedAt])

  return (
    <>
      <section>
        <h2>{tr.reports}</h2>
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
        {reports?.length === 0 && <p>{tr.noReports}</p>}
        {reports?.map((report) => (
          <ReportView key={report.id} report={report} />
        ))}
      </section>
      <TradeReports loadedAt={loadedAt} />
    </>
  )
}

const place = (village: Report['attacker']) => `${village.name} (${village.x}|${village.y})`

function ReportView({ report }: { report: Report }) {
  return (
    <details className="report">
      <summary>
        {place(report.attacker)} → {place(report.defender)} ·{' '}
        {report.attackerWon ? tr.attackerWon : tr.defenderWon}
        <br />
        <small>{new Date(report.at).toLocaleString('tr-TR')}</small>
      </summary>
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
    </details>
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
