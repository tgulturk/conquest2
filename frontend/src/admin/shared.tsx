import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router'
import { errorText } from '../errorText'
import { duration } from '../format'
import { tr } from '../i18n/tr'
import { useData } from '../useData'
import type { VillageRef } from './api'

/** Data that is fetched again every few seconds, and on demand. */
export function useLive<T>(fetch: () => Promise<T>, key: string) {
  const [version, setVersion] = useState(0)
  const reload = useCallback(() => setVersion((v) => v + 1), [])
  useEffect(() => {
    const timer = setInterval(reload, 5000)
    return () => clearInterval(timer)
  }, [reload])
  return { ...useData(fetch, key, version), reload }
}

export function useCommand(reload: () => void) {
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  /** True when the command went through. */
  async function run(command: () => Promise<void>): Promise<boolean> {
    setBusy(true)
    setError('')
    let succeeded = true
    try {
      await command()
    } catch (caught) {
      succeeded = false
      setError(errorText(caught))
    }
    reload()
    // What was only made due now is applied by the worker, which looks once a second.
    setTimeout(reload, 1500)
    setBusy(false)
    return succeeded
  }

  return { error, busy, run }
}

export const dateTime = (value: string) => new Date(value).toLocaleString('tr-TR')

export function Countdown({ to }: { to: string }) {
  const [now, setNow] = useState(Date.now)
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(timer)
  }, [])
  return <time dateTime={to}>{duration(Math.max(0, (Date.parse(to) - now) / 1000))}</time>
}

export function VillageLink({ village }: { village: VillageRef }) {
  return (
    <span>
      <Link to={`/koyler/${village.id}`}>
        {village.name} ({village.x}|{village.y})
      </Link>{' '}
      {village.ownerId ? (
        <Link to={`/oyuncular/${village.ownerId}`}>{village.owner}</Link>
      ) : (
        <small>{tr.bandit}</small>
      )}
    </span>
  )
}

export function Pager({
  page,
  total,
  pageSize,
  onChange,
}: {
  page: number
  total: number | string
  pageSize: number | string
  onChange: (page: number) => void
}) {
  const pages = Math.max(1, Math.ceil(Number(total) / Number(pageSize)))
  if (pages === 1 && page === 1) return null
  return (
    <div className="admin-row admin-pager">
      <button type="button" disabled={page <= 1} onClick={() => onChange(page - 1)}>
        {tr.admin.previous}
      </button>
      <span>
        {page} / {pages}
      </span>
      <button type="button" disabled={page >= pages} onClick={() => onChange(page + 1)}>
        {tr.admin.next}
      </button>
    </div>
  )
}
