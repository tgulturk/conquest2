import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { duration } from '../format'
import { tr } from '../i18n/tr'
import type { VillageRef } from './api'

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

export function PageHead({ title, total, hint }: { title: string; total?: number | string; hint?: string }) {
  return (
    <header className="admin-head">
      <div>
        <h2>{title}</h2>
        {hint && <p>{hint}</p>}
      </div>
      {total !== undefined && (
        <div className="admin-stat">
          <small>{tr.admin.total}</small>
          <strong>{Number(total).toLocaleString('tr-TR')}</strong>
        </div>
      )}
    </header>
  )
}

export function Badge({ tone = 'neutral', children }: { tone?: 'neutral' | 'good' | 'bad' | 'warn' | 'info'; children: React.ReactNode }) {
  return <span className={`badge badge-${tone}`}>{children}</span>
}
