import { useEffect, useRef, useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import type { Village } from './api/client'
import { tr } from './i18n/tr'

interface Props {
  village: Village
  /** All the player's villages, in the order the server gives them. */
  villages: Village[]
}

const number = (value: number | string) => Number(value).toLocaleString('tr-TR')

/** Which village this is, with its points and loyalty; pressing it lists the player's villages. */
export default function VillagePicker({ village, villages }: Props) {
  const [open, setOpen] = useState(false)
  const [, setParams] = useSearchParams()
  const navigate = useNavigate()
  const root = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!open) return
    const away = (event: Event) => !root.current?.contains(event.target as Node) && setOpen(false)
    const escape = (event: KeyboardEvent) => event.key === 'Escape' && setOpen(false)
    document.addEventListener('pointerdown', away)
    document.addEventListener('keydown', escape)
    return () => {
      document.removeEventListener('pointerdown', away)
      document.removeEventListener('keydown', escape)
    }
  }, [open])

  const choose = (id: string) => {
    setOpen(false)
    setParams((old) => {
      old.set('koy', id)
      old.delete('bina')
      return old
    })
  }

  return (
    <div className="picker" ref={root}>
      <button
        type="button"
        className="picker-overview"
        aria-label={tr.overview}
        data-tip={tr.overview}
        onClick={() => {
          setOpen(false)
          navigate(`/genel-bakis?koy=${village.id}`)
        }}
      >
        <svg viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
          <rect x="3" y="3" width="7" height="7" rx="1.5" />
          <rect x="14" y="3" width="7" height="7" rx="1.5" />
          <rect x="3" y="14" width="7" height="7" rx="1.5" />
          <rect x="14" y="14" width="7" height="7" rx="1.5" />
        </svg>
      </button>
      <button type="button" className="picker-head" aria-haspopup="listbox" aria-expanded={open} onClick={() => setOpen(!open)}>
        <span className="picker-name">
          <span className="picker-title">{village.name}</span>
          <i aria-hidden="true" />
        </span>
        <span className="picker-meta">
          <b>
            {village.x} | {village.y}
          </b>
          <span>
            {tr.points} <b>{number(village.points)}</b>
          </span>
          <span>
            {tr.loyalty} <b>{number(village.loyalty)}</b>
          </span>
        </span>
      </button>
      {open && (
        <ul className="picker-list" role="listbox" aria-label={tr.village}>
          {villages.map((v) => (
            <li key={v.id} role="option" aria-selected={v.id === village.id}>
              <button type="button" onClick={() => choose(v.id)}>
                <span>{v.name}</span>
                <small>
                  {v.x} | {v.y}
                </small>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
