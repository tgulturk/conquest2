import { useEffect, useState } from 'react'
import { getTradeReports, type TradeReport } from './api/client'
import { errorText } from './errorText'
import { amounts } from './format'
import { tr } from './i18n/tr'

const place = (village: TradeReport['sender']) => `${village.name} (${village.x}|${village.y})`

/** Fetched again together with the villages, like the battle reports. */
export default function TradeReports({ loadedAt }: { loadedAt: number | undefined }) {
  const [reports, setReports] = useState<TradeReport[]>()
  const [error, setError] = useState('')

  useEffect(() => {
    let current = true
    getTradeReports().then(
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
    <section>
      <h2>{tr.tradeReports}</h2>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {reports?.length === 0 && <p>{tr.noReports}</p>}
      {reports?.map((report) => (
        <p key={report.id} className="report">
          {place(report.sender)} → {place(report.receiver)}
          <br />
          {amounts(report.goods)}
          <br />
          <small>{new Date(report.at).toLocaleString('tr-TR')}</small>
        </p>
      ))}
    </section>
  )
}
