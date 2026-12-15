import type { ReactNode } from 'react'
import { NavLink } from 'react-router'
import type { Village } from './api/client'
import Asset from './Asset'
import { resourcePictures, type Picture } from './assets'
import { resources, stockAt } from './format'
import { resourceIcons } from './icons'
import { tr } from './i18n/tr'

interface Props {
  /** Undefined until the villages have arrived. */
  village?: Village
  villages: Village[]
  elapsed: number
  notices?: { reports: number | string; messages: number | string }
  onSelect: (id: string) => void
  onLogout: () => void
}

interface StockProps {
  picture: Picture
  icon: ReactNode
  label: string
  value: number
  max?: number
  note?: string
  showMax?: boolean
}

/** A number with what it counts, its hourly gain and how full the room for it is. */
function Stock({ picture, icon, label, value, max, note, showMax }: StockProps) {
  const full = max !== undefined && value >= max
  return (
    <li className="min-w-0 flex-1 lg:flex-none lg:w-32" title={max === undefined ? label : `${label}: ${value} / ${max}`}>
      <div className="flex items-center gap-1.5 text-[0.7rem] text-muted">
        <Asset picture={picture} className="size-4">
          {icon}
        </Asset>
        <span className="truncate">{label}</span>
      </div>
      <div className="flex flex-wrap items-baseline justify-between gap-x-1">
        <b className={full ? 'text-bad' : undefined}>
          {value}
          {showMax && `/${max}`}
        </b>
        {note && <span className="text-[0.7rem] text-good">{note}</span>}
      </div>
      {max !== undefined && (
        <div className="h-1 overflow-hidden rounded-full bg-raised" role="progressbar" aria-label={label} aria-valuenow={value} aria-valuemax={max}>
          <div className={`h-full ${full ? 'bg-bad' : 'bg-gold-strong'}`} style={{ width: `${Math.min(100, (value / max) * 100)}%` }} />
        </div>
      )}
    </li>
  )
}

const quick = 'rounded-md border border-line px-2.5 py-1.5 text-sm no-underline text-ink hover:border-line-strong aria-[current=page]:border-gold aria-[current=page]:text-gold'

/** One bar: what the village holds, which village it is and the things that arrive from others. */
export default function TopBar({ village, villages, elapsed, notices, onSelect, onLogout }: Props) {
  const count = (value: number | string | undefined) => Number(value) > 0 && <b className="text-gold"> ({value})</b>

  return (
    <header className="mb-2 flex flex-wrap items-center gap-x-5 gap-y-2 rounded-lg border border-line bg-surface px-3 py-2">
      <h1 className="text-gold">{tr.title}</h1>

      {village && (
        <ul className="topbar-stock order-last flex w-full gap-3 lg:order-none lg:w-auto">
          {resources.map(([key, label]) => (
            <Stock
              key={key}
              picture={resourcePictures[key]}
              icon={resourceIcons[key]}
              label={label}
              value={stockAt(village, key, elapsed)}
              max={Number(village.capacity)}
              note={`+${Math.round(Number(village.perHour[key]))}${tr.perHour}`}
            />
          ))}
          <Stock
            picture={resourcePictures.population}
            icon={resourceIcons.population}
            label={tr.population}
            value={Number(village.population)}
            max={Number(village.populationCapacity)}
            showMax
          />
          <Stock
            picture={resourcePictures.capacity}
            icon={resourceIcons.capacity}
            label={tr.depot}
            value={Number(village.capacity)}
          />
        </ul>
      )}

      <div className="ml-auto flex flex-wrap items-center gap-2">
        {village && (
          <select aria-label={tr.village} className="max-w-72 font-semibold" value={village.id} onChange={(event) => onSelect(event.target.value)}>
            {villages.map((v) => (
              <option key={v.id} value={v.id}>
                {v.name} ({v.x}|{v.y})
              </option>
            ))}
          </select>
        )}
        {/* On narrow screens these are in the dock instead, so that each appears once. */}
        <div className="hidden gap-2 lg:flex">
          <NavLink to="/raporlar" className={quick}>
            {tr.reports}
            {count(notices?.reports)}
          </NavLink>
          <NavLink to="/mesajlar" className={quick}>
            {tr.messages}
            {count(notices?.messages)}
          </NavLink>
          <button type="button" disabled title={tr.soon} className="text-sm">
            {tr.clan}
          </button>
        </div>
        <button type="button" className="text-sm" onClick={onLogout}>
          {tr.logout}
        </button>
      </div>
    </header>
  )
}
